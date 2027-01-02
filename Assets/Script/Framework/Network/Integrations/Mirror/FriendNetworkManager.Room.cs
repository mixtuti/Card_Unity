using System;
using System.Collections.Generic;
using System.Linq;
using Mirror;
using UnityEngine;

namespace Framework.Network.Integrations.Mirror
{
    public sealed partial class FriendNetworkManager
    {
        public const int PokerSeats = 4;
        // 最大5人。実際の卓の人数制限はゲーム選択後に検証する。
        private int RoomCapacity => Mathf.Clamp(maxConnections,1,5);
        [SerializeField, Min(10f)] private float matchLoadTimeoutSeconds = 60f;

        private LobbyRoomState serverRoom;
        private int matchSequence;
        private float loadingSince, nextTurnAt;
        private readonly HashSet<int> loaded = new HashSet<int>();
        // ゲーム側からCPUの外観決定と配札を注入し、通信基盤をゲームロジックから分離。
        public Func<LobbyMember[],LobbyMatchSeat[]> BuildMatchSeats { get; set; }
        public Func<LobbyPokerRules,LobbyMatchSeat[],IOnlinePokerSession> CreatePokerSession { get; set; }
        public LobbyRoomState Room { get; private set; }
        
        public bool CanStart => Hosting && Joined && LobbyRoomPolicy.CanStart(Room,Members);

        private void ResetServerRoom()
        {
            serverRoom = new LobbyRoomState { Phase=LobbyRoomPhase.ChooseGame,Rules=LobbyPokerRules.Default,
                Revision=1,Seats=Array.Empty<LobbyMatchSeat>() };
            matchSequence=0;
            serverPoker=null;
            ResetOnlineServerRecords();
            loaded.Clear();
        }

        private void ResetClientRoom()
        {
            Room=default;
            ResetPokerClient();
        }

        private void ReceiveRoomSnapshot(LobbyRoomState state)
        {
            if (state.MatchId!=Room.MatchId || state.Phase<LobbyRoomPhase.Loading)
                ResetPokerClient();
            Room=state;
        }

        /// <summary>UIからの操作。実際の変更はサーバーが接続元と段階を検証する。</summary>
        public void RequestRoom(LobbyRoomAction action,LobbyPokerRules rules=default)
        {
            if(!Hosting || !Joined)return;
            NetworkClient.Send(new LobbyRoomRequest { Action=action, Revision=Room.Revision, Rules=rules });
        }

        private void ReceiveRoomRequest(NetworkConnectionToClient conn,LobbyRoomRequest msg)
        {
            if (!serverMembers.TryGetValue(conn.connectionId,out var sender) || !LobbyRoomPolicy.Allows(serverRoom,sender.Host,msg.Action,msg.Revision)) return;
            switch(msg.Action)
            {
                case LobbyRoomAction.ChooseDaifugo:case LobbyRoomAction.ChooseSeven:case LobbyRoomAction.ChooseBlackjack:case LobbyRoomAction.ChooseSevenBridge:case LobbyRoomAction.ChooseSnack:
                case LobbyRoomAction.ChoosePoker:
                    if(serverRoom.Phase!=LobbyRoomPhase.ChooseGame)return;
                    serverRoom.Game=LobbyRoomPolicy.ChosenGame(msg.Action);
                    serverRoom.Rules=LobbyPokerRules.For(serverRoom.Game);
                    serverRoom.Phase=LobbyRoomPhase.Rules;
                    ChangeRoom();break;
                case LobbyRoomAction.ChangeRules:
                    if(serverRoom.Phase!=LobbyRoomPhase.Rules || !msg.Rules.ValidFor(serverRoom.Game) || serverRoom.Rules.Same(msg.Rules))return;
                    serverRoom.Rules=msg.Rules;ChangeRoom();break;
                case LobbyRoomAction.ConfirmRules:
                    if(serverRoom.Phase!=LobbyRoomPhase.Rules || !serverRoom.Rules.ValidFor(serverRoom.Game))return;
                    serverRoom.Phase=LobbyRoomPhase.Ready;ChangeRoom();break;
                case LobbyRoomAction.Back:
                    if(serverRoom.Phase==LobbyRoomPhase.Ready)serverRoom.Phase=LobbyRoomPhase.Rules;
                    else if(serverRoom.Phase==LobbyRoomPhase.Rules){serverRoom.Phase=LobbyRoomPhase.ChooseGame;serverRoom.Game=LobbyGameKind.None;}
                    else return;
                    ChangeRoom();break;
                case LobbyRoomAction.Start:
                    if(serverRoom.Phase==LobbyRoomPhase.Ready)BeginMatch();
                    break;
                case LobbyRoomAction.Return:
                    if(serverRoom.Phase>=LobbyRoomPhase.Loading)ReturnRoom("ロビーに戻りました。");
                    break;
            }
        }

        /// <summary>ルールや段階変更後の準備完了は再確認する。</summary>
        private void ChangeRoom()
        {
            foreach(int id in serverMembers.Keys.ToArray())
            {
                var m=serverMembers[id];m.Ready=false;serverMembers[id]=m;
            }
            serverRoom.Notice="";
            serverRoom.Revision++;
            PublishRoster();
        }

        private void BeginMatch()
        {
            var members=serverMembers.Values.OrderByDescending(m=>m.Host).ThenBy(m=>m.Id).ToArray();
            if(!LobbyRoomPolicy.CanStart(serverRoom,members))return;
            LobbyMatchSeat[] seats;
            try { seats=BuildMatchSeats?.Invoke(members); }
            catch(Exception e){Debug.LogException(e);seats=null;}
            if(seats==null || seats.Length!=LobbyRoomPolicy.SeatCount(serverRoom.Game) ||
                !seats.Where(s=>!s.Cpu).Select(s=>s.Id).SequenceEqual(members.Select(m=>m.Id)) ||
                seats.Select(s=>s.Id).Distinct().Count()!=LobbyRoomPolicy.SeatCount(serverRoom.Game) ||
                seats.Any(s=>string.IsNullOrEmpty(s.Appearance.CharacterId)))
            {serverRoom.Notice="席の準備に失敗しました。キャラカタログを確認してください。";PublishRoster();return;}
            loaded.Clear();
            serverRoom.Seats=seats;
            serverRoom.MatchId=++matchSequence;
            BeginOnlineRecords(seats);
            serverRoom.LoadedCount=0;
            serverRoom.Phase=LobbyRoomPhase.Loading;
            serverRoom.Revision++;
            serverRoom.Notice="";
            loadingSince=Time.realtimeSinceStartup;
            PublishRoster();
        }

        /// <summary>ロード完了は各接続から1回だけ受理し、全員完了するまで山札を作らない。</summary>
        public void ReportMatchLoaded(int matchId,bool success)
        {
            if(Joined)NetworkClient.Send(new LobbyMatchLoaded { MatchId=matchId,Success=success });
        }

        private void ReceiveMatchLoaded(NetworkConnectionToClient conn,LobbyMatchLoaded msg)
        {
            if(serverRoom.Phase!=LobbyRoomPhase.Loading || msg.MatchId!=serverRoom.MatchId ||
                !serverMembers.ContainsKey(conn.connectionId))return;
            if(!msg.Success){ReturnRoom("対戦シーンを読み込めない参加者がいます。Build Profilesを確認してください。");return;}
            if(!loaded.Add(conn.connectionId))return;
            TryStartLoadedMatch();
        }

        /// <summary>残った全接続のロード完了後にのみ試合を開始する。</summary>
        private void TryStartLoadedMatch()
        {
            if(serverRoom.Phase!=LobbyRoomPhase.Loading)return;
            serverRoom.LoadedCount=loaded.Count;
            if(!serverMembers.Keys.All(loaded.Contains)){PublishRoster();return;}

            // 全員ロード済み。初期配札と試合の正本はホストでのみ生成する。
            try
            {
                serverPoker=CreatePokerSession?.Invoke(serverRoom.Rules,serverRoom.Seats);
                if(serverPoker==null)throw new InvalidOperationException("対戦ロジック未登録");
                serverRoom.Phase=LobbyRoomPhase.Playing;
                serverRoom.Revision++;
                PublishRoster();
                PublishPoker();
            }
            catch(Exception e)
            {Debug.LogException(e);ReturnRoom("対戦初期化に失敗しました。");}
        }

        /// <summary>ゲスト切断時も同一の席・外見・ゲーム状態を保持する。新規接続の割当は行わない。</summary>
        private bool TrySubstituteGuest(int connectionId)
        {
            if(serverRoom.Seats==null)return false;
            int index=Array.FindIndex(serverRoom.Seats,s=>!s.Cpu&&s.Id==connectionId);
            if(index<=0)return false;
            try
            {
                if(serverRoom.Phase==LobbyRoomPhase.Playing)
                {
                    if(serverPoker==null)return false;
                    // 終局済みの場合は確定した参加人数・報酬・順位をさかのぼって変更しない。
                    if(serverPoker.Snapshot(0).Phase==OnlinePokerPhase.Finished)
                    {
                        nextStamp.Remove(connectionId);
                        serverRoom.Revision++;PublishRoster();return true;
                    }
                    if(!serverPoker.TryTakeOver(index))return false;
                }
                var seats=serverRoom.Seats.ToArray();
                var seat=seats[index];
                seat.Cpu=true;seat.Substituted=true;seat.Id=-1-index;
                seats[index]=seat;serverRoom.Seats=seats;
                loaded.Remove(connectionId);nextStamp.Remove(connectionId);
                rematch=false;
                serverRoom.Notice=seat.Name+" が退出しました。CPUが代打します。";
                serverRoom.Revision++;
                if(serverRoom.Phase==LobbyRoomPhase.Loading)TryStartLoadedMatch();
                else {PublishRoster();PublishPoker();}
                return true;
            }
            catch(Exception e){Debug.LogException(e);return false;}
        }

        /// <summary>通常52枚＋任意のジョーカーで重複のない4人×5枚か検査。</summary>
        public static bool ValidOpening(int[][] hands,bool joker)
        {
            return hands!=null && hands.Length==PokerSeats && hands.All(h=>h!=null && h.Length==5) &&
                hands.SelectMany(h=>h).All(id=>id>=0 && id<=(joker?52:51)) &&
                hands.SelectMany(h=>h).Distinct().Count()==PokerSeats*5;
        }

        private void ReturnRoom(string notice)
        {
            serverPoker=null;
            EndOnlineRecords();
            loaded.Clear();
            serverRoom.Phase=LobbyRoomPhase.Ready;
            serverRoom.MatchId=0;
            serverRoom.Seats=Array.Empty<LobbyMatchSeat>();
            serverRoom.LoadedCount=0;
            ChangeRoomWithNotice(notice);
        }

        private void ChangeRoomWithNotice(string notice)
        {
            foreach(int id in serverMembers.Keys.ToArray())
            { var m=serverMembers[id];m.Ready=false;serverMembers[id]=m; }
            serverRoom.Notice=notice;
            serverRoom.Revision++;
            PublishRoster();
        }

        private void PollRoom()
        {
            // CPU・自動配札はホストだけが実行する。毎フレームの進行を避ける。
            if(NetworkServer.active && serverRoom.Phase==LobbyRoomPhase.Playing &&
                serverPoker is IOnlineTurnSession turn && Time.realtimeSinceStartup>=nextTurnAt)
            {
                nextTurnAt=Time.realtimeSinceStartup+.55f;
                try { if(turn.StepCpu())PublishPoker(); }
                catch(Exception e){Debug.LogException(e);ReturnRoom("対戦処理でエラーが発生しました。");}
            }
            if(NetworkServer.active && serverRoom.Phase==LobbyRoomPhase.Loading &&
                Time.realtimeSinceStartup-loadingSince>matchLoadTimeoutSeconds)
                ReturnRoom("ロード待機がタイムアウトしました。ロビーへ戻ります。");
        }
    }
}
