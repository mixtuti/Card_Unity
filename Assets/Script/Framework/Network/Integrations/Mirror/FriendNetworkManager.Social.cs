using System;
using System.Collections.Generic;
using System.Linq;
using Mirror;
using UnityEngine;

namespace Framework.Network.Integrations.Mirror
{
    /// <summary>公開スタンプの要求。任意の画像・文章・席番号は送信させない。</summary>
    public struct OnlineStampRequest : NetworkMessage
    {
        public int MatchId;
        public string StampId;
    }

    /// <summary>ホストが検証済みのスタンプ表示通知。</summary>
    public struct OnlineStampNotice : NetworkMessage
    {
        public int MatchId, Serial, Seat;
        public string StampId;
    }

    public sealed partial class FriendNetworkManager
    {
        // サーバー側の試合単位の記録。接続を作り直しても衝突しないGUIDを利用する。
        private string finalId = "";
        private bool rematch;
        private int[] previousCompletedHumans = Array.Empty<int>();
        private readonly int[] recordedRoundWins = new int[5];
        private readonly int[] recordedAbilities = new int[5];
        private readonly int[] recordedBonds = new int[5];
        private readonly bool[] lastAtRoundStart = new bool[5];
        private int trackedRound, measuredRound, trackedAbilitySerial;
        private bool finalTracked;
        private readonly Dictionary<int,float> nextStamp = new Dictionary<int,float>();
        private int serverStampSerial, receivedStampSerial;
        public Func<string,bool> StampValidator { get; set; }
        public float StampCooldownSeconds { get; set; } = 2.5f;
        public event Action<OnlineStampNotice> StampReceived;
        public event Action<OnlinePokerSnapshot> PokerFinished;

        private void ResetOnlineServerRecords()
        {
            previousCompletedHumans = Array.Empty<int>();
            EndOnlineRecords();
        }

        private void BeginOnlineRecords(LobbyMatchSeat[] seats)
        {
            EndOnlineRecords();
            finalId = Guid.NewGuid().ToString("N");
            int[] humans = seats.Where(s => !s.Cpu).Select(s => s.Id).OrderBy(id => id).ToArray();
            rematch = humans.Length >= 2 && humans.SequenceEqual(previousCompletedHumans);
            // 中断した次の対戦を再戦として扱わない。
            previousCompletedHumans = Array.Empty<int>();
        }

        private void EndOnlineRecords()
        {
            finalId = ""; rematch = false; finalTracked = false;
            trackedRound = measuredRound = trackedAbilitySerial = serverStampSerial = 0;
            nextStamp.Clear();
            Array.Clear(recordedRoundWins, 0, 5);
            Array.Clear(recordedAbilities, 0, 5);
            Array.Clear(recordedBonds, 0, 5);
            Array.Clear(lastAtRoundStart, 0, 5);
        }

        /// <summary>ホストが公開した確定結果・公開能力通知を一度ずつ数える。</summary>
        private void TrackOnlineRecords(OnlinePokerSnapshot s)
        {
            if (s.Round != trackedRound)
            {
                trackedRound = s.Round;
                int min = s.Seats.Min(x => x.Points), max = s.Seats.Max(x => x.Points);
                for (int i = 0; i < s.Seats.Length; i++)
                    lastAtRoundStart[i] = min < max && s.Seats[i].Points == min && s.Seats[i].Active;
            }
            if (s.Phase == OnlinePokerPhase.Result && s.Round > measuredRound)
            {
                measuredRound = s.Round;
                for (int i = 0; i < s.Seats.Length; i++) if (s.Seats[i].Won) recordedRoundWins[i]++;
            }
            foreach (var n in s.Notices ?? Array.Empty<OnlinePokerNotice>())
            {
                if (n.Serial <= trackedAbilitySerial) continue;
                trackedAbilitySerial = n.Serial;
                if (n.Kind != 0 || n.Actor < 0 || n.Actor >= s.Seats.Length) continue;
                if (n.Partner >= 0 && n.Partner < s.Seats.Length)
                { recordedBonds[n.Actor]++; if(n.Partner!=n.Actor)recordedBonds[n.Partner]++; }
                else recordedAbilities[n.Actor]++;
            }
            if (s.Phase == OnlinePokerPhase.Finished && !finalTracked)
            {
                finalTracked = true;
                previousCompletedHumans = serverRoom.Seats.Any(x => x.Substituted) ? Array.Empty<int>() :
                    serverRoom.Seats.Where(x => !x.Cpu).Select(x => x.Id).OrderBy(x => x).ToArray();
            }
        }

        private void AttachOnlineResult(ref OnlinePokerSnapshot s, int seat)
        {
            if (s.Phase != OnlinePokerPhase.Finished || !finalTracked) return;
            int myPoints = s.Seats[seat].Points;
            int bestOther = s.Seats.Where((x,i) => i != seat).Max(x => x.Points);
            s.FinalId = finalId;
            s.RoundWins = recordedRoundWins[seat]; s.AbilityUses = recordedAbilities[seat]; s.BondUses = recordedBonds[seat];
            s.Rematch = rematch; s.Comeback = trackedRound == s.Round && lastAtRoundStart[seat] && myPoints > bestOther;
            s.CloseWin = myPoints - bestOther == 1;
        }

        private void ResetStampClient() => receivedStampSerial = 0;

        /// <summary>本人が選択したスタンプIDのみ送信する。手番と独立した操作。</summary>
        public bool RequestStamp(string id)
        {
            if (!Joined || Room.Phase != LobbyRoomPhase.Playing || !HasPokerSnapshot ||
                Poker.Phase == OnlinePokerPhase.Finished || !ValidStampId(id)) return false;
            NetworkClient.Send(new OnlineStampRequest { MatchId = Room.MatchId, StampId = id });
            return true;
        }

        public static bool ValidStampId(string id) => !string.IsNullOrWhiteSpace(id) && id.Length <= 256 && !id.Any(char.IsControl);

        /// <summary>本人の接続・素材登録・連投制限をホストで検証する。</summary>
        private void ReceiveStampRequest(NetworkConnectionToClient conn, OnlineStampRequest msg)
        {
            if (serverRoom.Phase != LobbyRoomPhase.Playing || serverPoker == null || msg.MatchId != serverRoom.MatchId ||
                !serverMembers.ContainsKey(conn.connectionId) || finalTracked || !ValidStampId(msg.StampId)) return;
            int seat = Array.FindIndex(serverRoom.Seats, s => !s.Cpu && s.Id == conn.connectionId);
            if (seat < 0 || StampValidator == null) return;
            try { if(!StampValidator(msg.StampId))return; }
            catch(Exception e) { Debug.LogWarning("スタンプ素材の確認失敗: "+e.Message);return; }
            float now = Time.realtimeSinceStartup;
            if (nextStamp.TryGetValue(conn.connectionId, out float until) && now < until) return;
            nextStamp[conn.connectionId] = now + Mathf.Max(.1f, StampCooldownSeconds);
            var notice = new OnlineStampNotice { MatchId = msg.MatchId, Serial = ++serverStampSerial, Seat = seat, StampId = msg.StampId };
            foreach (var s in serverRoom.Seats)
                if (!s.Cpu && NetworkServer.connections.TryGetValue(s.Id, out var connection)) connection.Send(notice);
        }

        private void ReceiveStampNotice(OnlineStampNotice msg)
        {
            if (Room.Phase != LobbyRoomPhase.Playing || msg.MatchId != Room.MatchId || msg.Serial <= receivedStampSerial ||
                Room.Seats == null || msg.Seat < 0 || msg.Seat >= Room.Seats.Length || Room.Seats[msg.Seat].Cpu ||
                !ValidStampId(msg.StampId)) return;
            receivedStampSerial = msg.Serial;
            try { StampReceived?.Invoke(msg); } catch(Exception e) { Debug.LogException(e); }
        }
    }
}
