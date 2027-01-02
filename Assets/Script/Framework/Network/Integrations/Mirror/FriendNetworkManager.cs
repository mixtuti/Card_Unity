using System;
using System.Collections.Generic;
using System.Linq;
using Mirror;
using kcp2k;
using UnityEngine;

namespace Framework.Network.Integrations.Mirror
{
    /// <summary>友人向け接続とロビーを管理。ゲーム固有ルール・ES3・UIから独立する。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(KcpTransport))]
    public sealed partial class FriendNetworkManager : NetworkManager
    {
        // 通信内容を変更した際は増やす。同じ版のゲーム同士だけで接続する。
        public const int ProtocolVersion = 8;
        public const int MaxNameLength = 20;
        [Header("Private Lobby")]
        [SerializeField, Min(5f)] private float connectTimeoutSeconds = 15f;

        // ホスト側の正本。クライアントは受信スナップショットのみ表示する。
        private readonly Dictionary<int, LobbyMember> serverMembers = new Dictionary<int, LobbyMember>();
        private string requestedName = "プレイヤー";
        private LobbyAppearance requestedAppearance;
        // ゲーム固有の素材カタログ検証は呼び出し側で注入する。
        public Func<LobbyAppearance, LobbyAppearance> AppearanceValidator { get; set; }
        private float startedAt;
        private bool stopping;
        private int pingSerial;
        private int waitingPing;
        private float pingStarted;

        public string Status { get; private set; } = "未接続";
        public LobbyMember[] Members { get; private set; } = Array.Empty<LobbyMember>();
        public int SelfId { get; private set; } = -1;
        public int Capacity { get; private set; }
        public int LastPingMs { get; private set; } = -1;
        public bool Busy => mode != NetworkManagerMode.Offline || NetworkClient.active || NetworkServer.active;
        public bool Joined => SelfId >= 0 && NetworkClient.isConnected;
        public bool Hosting => mode == NetworkManagerMode.Host;
        public ushort Port => GetComponent<KcpTransport>().Port;

        /// <summary>表示名をサーバーでも検証する。制御文字・不正なUTF-16は禁止。</summary>
        public static bool TryName(string input, out string name)
        {
            name = (input ?? "").Trim();
            if (name.Length == 0 || name.Length > MaxNameLength) return false;
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                if (char.IsControl(c) || c == '<' || c == '>') return false;
                if (char.IsHighSurrogate(c))
                {
                    if (i + 1 >= name.Length || !char.IsLowSurrogate(name[++i])) return false;
                }
                else if (char.IsLowSurrogate(c)) return false;
            }
            return true;
        }

        /// <summary>ホスト（サーバー＋自分のクライアント）を開始する。</summary>
        public bool CreateRoom(string name, ushort port) => Begin(name, "localhost", port, true);

        /// <summary>指定されたIPまたはホスト名へ接続する。</summary>
        public bool JoinRoom(string name, string address, ushort port) => Begin(name, address, port, false);

        private bool Begin(string name, string address, ushort port, bool host)
        {
            if (Busy) return false;
            if (!TryName(name, out requestedName)) { Status = "表示名は1～20文字で入力してください。"; return false; }
            address = (address ?? "").Trim();
            if (address.Length == 0 || address.Length > 253 || Uri.CheckHostName(address) == UriHostNameType.Unknown || port == 0)
            { Status = "IPアドレスまたはホスト名・ポートを確認してください。"; return false; }
            var kcp = GetComponent<KcpTransport>();
            if (!dontDestroyOnLoad || transport != kcp || !kcp.enabled || !string.IsNullOrEmpty(onlineScene) || !string.IsNullOrEmpty(offlineScene) || autoCreatePlayer)
            { Status = "NetworkManagerの設定を確認してください。"; return false; }

            ResetClientState();
            stopping = false;
            networkAddress = address;
            kcp.Port = port;
            startedAt = Time.realtimeSinceStartup;
            Status = host ? "ルームを作成中…" : "接続中…";
            try
            {
                if (host) StartHost(); else StartClient();
                return true;
            }
            catch (Exception e)
            {
                Debug.LogException(e, this);
                Leave("開始に失敗しました。ポートや設定を確認してください。");
                return false;
            }
        }

        /// <summary>UI表示中に接続タイムアウト・通信確認の期限を監視する。</summary>
        public void Poll()
        {
            if (Busy && !Joined && !stopping && Time.realtimeSinceStartup - startedAt > connectTimeoutSeconds)
                Leave("接続がタイムアウトしました。IP・ポート・ホストの起動を確認してください。");
            PollRoom();
            PollPokerRequest();
            if (waitingPing != 0 && Time.realtimeSinceStartup - pingStarted > 5f)
            { waitingPing = 0; Status = "通信テストがタイムアウトしました。"; }
        }

        /// <summary>ホスト終了または参加者の退出。オンラインシーンは切り替えない。</summary>
        public void Leave(string reason = "切断しました。")
        {
            if (stopping) return;
            stopping = true;
            try
            {
                if (mode == NetworkManagerMode.Host) StopHost();
                else if (mode == NetworkManagerMode.ClientOnly) StopClient();
                else if (mode == NetworkManagerMode.ServerOnly) StopServer();
            }
            finally
            {
                ResetClientState();
                Status = reason;
                stopping = false;
            }
        }

        private void ResetClientState()
        {
            Members = Array.Empty<LobbyMember>();
            ResetClientRoom();
            SelfId = -1; Capacity = 0; LastPingMs = -1; waitingPing = 0;
        }

        /// <summary>サーバーのメッセージ受信先を登録。Mirrorが接続元を与える。</summary>
        public override void OnStartServer()
        {
            base.OnStartServer();
            serverMembers.Clear();
            ResetServerRoom();
            NetworkServer.RegisterHandler<LobbyHello>(ReceiveHello);
            NetworkServer.RegisterHandler<LobbyReady>(ReceiveReady);
            NetworkServer.RegisterHandler<LobbyAppearanceChange>(ReceiveAppearance);
            NetworkServer.RegisterHandler<LobbyPing>(ReceivePing);
            NetworkServer.RegisterHandler<LobbyRoomRequest>(ReceiveRoomRequest);
            NetworkServer.RegisterHandler<LobbyMatchLoaded>(ReceiveMatchLoaded);
            NetworkServer.RegisterHandler<OnlinePokerRequest>(ReceivePokerRequest);
            NetworkServer.RegisterHandler<OnlineStampRequest>(ReceiveStampRequest);
        }

        /// <summary>全クライアント（ホスト本人を含む）の受信先を登録。</summary>
        public override void OnStartClient()
        {
            base.OnStartClient();
            NetworkClient.RegisterHandler<LobbyRoster>(ReceiveRoster);
            NetworkClient.RegisterHandler<LobbyPong>(ReceivePong);
            NetworkClient.RegisterHandler<OnlinePokerSnapshot>(ReceivePokerSnapshot);
            NetworkClient.RegisterHandler<OnlinePokerReply>(ReceivePokerReply);
            NetworkClient.RegisterHandler<OnlineStampNotice>(ReceiveStampNotice);
        }

        public override void OnClientConnect()
        {
            base.OnClientConnect();
            Status = "接続しました。参加情報を確認中…";
            NetworkClient.Send(new LobbyHello { Protocol = ProtocolVersion, Name = requestedName, Appearance = requestedAppearance });
        }

        private void ReceiveHello(NetworkConnectionToClient conn, LobbyHello msg)
        {
            if (msg.Protocol != ProtocolVersion || !TryName(msg.Name, out string name))
            { conn.Disconnect(); return; }
            if (serverMembers.ContainsKey(conn.connectionId)) return;
            if (serverRoom.Phase >= LobbyRoomPhase.Loading || serverMembers.Count >= RoomCapacity) { conn.Disconnect(); return; }
            serverMembers.Add(conn.connectionId, new LobbyMember {
                Id = conn.connectionId, Name = name, Host = conn is LocalConnectionToClient, Ready = false, Appearance = ValidateAppearance(msg.Appearance)
            });
            PublishRoster();
        }

        /// <summary>接続前は初期値、参加後は本人の見た目変更要求として送信する。</summary>
        public void SetAppearance(LobbyAppearance appearance)
        {
            if (!Busy) requestedAppearance = appearance;
            else if (Joined) NetworkClient.Send(new LobbyAppearanceChange { Appearance = appearance });
        }

        /// <summary>文字列のサイズと素材IDを検証。リモートのセーブ所有権は認証しない。</summary>
        private LobbyAppearance ValidateAppearance(LobbyAppearance appearance)
        {
            string Safe(string id)
            {
                if (string.IsNullOrEmpty(id) || id.Length > 256 || id.Any(char.IsControl)) return "";
                return id;
            }
            appearance.CharacterId = Safe(appearance.CharacterId);
            appearance.CostumeId = Safe(appearance.CostumeId);
            appearance.TitleId = Safe(appearance.TitleId);
            try { return AppearanceValidator != null ? AppearanceValidator(appearance) : default; }
            catch (Exception e) { Debug.LogWarning("ロビー素材検証失敗: " + e.Message); return default; }
        }

        private void ReceiveAppearance(NetworkConnectionToClient conn, LobbyAppearanceChange msg)
        {
            if (serverRoom.Phase >= LobbyRoomPhase.Loading || !serverMembers.TryGetValue(conn.connectionId, out var member)) return;
            var appearance = ValidateAppearance(msg.Appearance);
            if (member.Appearance.Same(appearance)) return;
            member.Appearance = appearance;
            member.Ready = false;
            serverMembers[conn.connectionId] = member;
            PublishRoster();
        }

        private void ReceiveReady(NetworkConnectionToClient conn, LobbyReady msg)
        {
            if (serverRoom.Phase != LobbyRoomPhase.Ready || msg.Revision != serverRoom.Revision ||
                !serverMembers.TryGetValue(conn.connectionId, out var member) || member.Ready == msg.Ready) return;
            if (msg.Ready && string.IsNullOrEmpty(member.Appearance.CharacterId)) return;
            member.Ready = msg.Ready;
            serverMembers[conn.connectionId] = member;
            PublishRoster();
        }

        /// <summary>公開情報だけ全員へ配信し、各人の自分IDは個別に設定する。</summary>
        private void PublishRoster()
        {
            var snapshot = serverMembers.Values.OrderByDescending(m => m.Host).ThenBy(m => m.Id).ToArray();
            foreach (var m in snapshot)
                if (NetworkServer.connections.TryGetValue(m.Id, out var connection))
                    connection.Send(new LobbyRoster { SelfId = m.Id, Members = snapshot, Capacity = RoomCapacity, Room = serverRoom });
        }

        private void ReceiveRoster(LobbyRoster msg)
        {
            if (msg.Members == null || msg.Capacity < 1 || msg.Members.Length > msg.Capacity ||
                !msg.Members.Any(m => m.Id == msg.SelfId)) return;
            Members = msg.Members;
            SelfId = msg.SelfId;
            Capacity = msg.Capacity;
            ReceiveRoomSnapshot(msg.Room);
            Status = Hosting ? "ルームを公開中（LAN／VPN）" : "ルームに参加しました。";
        }

        /// <summary>準備状態はサーバーの返信を待って表示を切り替える。</summary>
        public void ToggleReady()
        {
            if (!Joined || Room.Phase != LobbyRoomPhase.Ready) return;
            var own = Members.FirstOrDefault(m => m.Id == SelfId);
            NetworkClient.Send(new LobbyReady { Ready = !own.Ready, Revision=Room.Revision });
        }

        public void SendPing()
        {
            if (!Joined || waitingPing != 0) return;
            if (++pingSerial <= 0) pingSerial = 1;
            waitingPing = pingSerial;
            pingStarted = Time.realtimeSinceStartup;
            Status = "通信テスト中…";
            NetworkClient.Send(new LobbyPing { Serial = waitingPing });
        }

        private void ReceivePing(NetworkConnectionToClient conn, LobbyPing msg)
        {
            if (serverMembers.ContainsKey(conn.connectionId))
                conn.Send(new LobbyPong { Serial = msg.Serial });
        }

        private void ReceivePong(LobbyPong msg)
        {
            if (waitingPing == 0 || msg.Serial != waitingPing) return;
            LastPingMs = Mathf.RoundToInt((Time.realtimeSinceStartup - pingStarted) * 1000f);
            waitingPing = 0;
            Status = "通信テスト成功（往復 " + LastPingMs + " ms）";
        }

        public override void OnServerDisconnect(NetworkConnectionToClient conn)
        {
            bool removed = serverMembers.TryGetValue(conn.connectionId, out var member);
            serverMembers.Remove(conn.connectionId);
            base.OnServerDisconnect(conn);
            if (removed && !stopping && NetworkServer.active)
            {
                previousCompletedHumans=Array.Empty<int>();
                if (serverRoom.Phase >= LobbyRoomPhase.Loading)
                {
                    if (member.Host || !serverMembers.Values.Any(m => m.Host) || !TrySubstituteGuest(conn.connectionId))
                        ReturnRoom("参加者の切断により対戦を継続できませんでした。");
                }
                else PublishRoster();
            }
        }

        public override void OnClientDisconnect()
        {
            base.OnClientDisconnect();
            ResetClientState();
            if (!stopping) Status = "接続が切断されました。ホスト・通信設定を確認してください。";
        }

        public override void OnStopClient()
        {
            base.OnStopClient();
            ResetClientState();
        }

        public override void OnStopServer()
        {
            serverMembers.Clear();
            ResetServerRoom();
            base.OnStopServer();
        }
    }
}
