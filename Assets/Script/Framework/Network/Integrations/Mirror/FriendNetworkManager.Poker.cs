using System;
using System.Linq;
using Mirror;
using UnityEngine;

namespace Framework.Network.Integrations.Mirror
{
    public sealed partial class FriendNetworkManager
    {
        private IOnlinePokerSession serverPoker;
        private int pokerSerial,waitingPoker;
        private float pokerRequestStarted;
        public bool HasPokerSnapshot { get; private set; }
        public OnlinePokerSnapshot Poker { get; private set; }
        public bool PokerPending=>waitingPoker!=0;
        public string PokerError { get; private set; }="";
        /// <summary>検証済みの個別盤面を受信した順に、演出側へ通知する。</summary>
        public event Action<OnlinePokerSnapshot> PokerSnapshotReceived;

        private void ResetPokerClient()
        {
            HasPokerSnapshot=false;Poker=default;waitingPoker=0;pokerSerial=0;PokerError="";
            ResetStampClient();
        }

        /// <summary>要求に自席番号を含めない。返事が来るまで操作を重複送信しない。</summary>
        public bool RequestPoker(OnlinePokerAction action,int amount=0,int[] cards=null)
        {
            if(!Joined||Room.Phase!=LobbyRoomPhase.Playing||!HasPokerSnapshot||PokerPending)return false;
            if(action==OnlinePokerAction.Advance?!Hosting||Poker.Phase!=OnlinePokerPhase.Result:!Poker.CanAct)return false;
            if(++pokerSerial<=0)pokerSerial=1;
            waitingPoker=pokerSerial;PokerError="";pokerRequestStarted=Time.realtimeSinceStartup;
            NetworkClient.Send(new OnlinePokerRequest { MatchId=Room.MatchId,Step=Poker.Step,Serial=pokerSerial,
                Action=action,Amount=amount,Cards=cards??Array.Empty<int>() });
            return true;
        }

        private void ReceivePokerRequest(NetworkConnectionToClient conn,OnlinePokerRequest msg)
        {
            if(serverRoom.Phase!=LobbyRoomPhase.Playing||serverPoker==null||msg.MatchId!=serverRoom.MatchId||
                !serverMembers.TryGetValue(conn.connectionId,out var member))return;
            int seat=Array.FindIndex(serverRoom.Seats,s=>!s.Cpu&&s.Id==conn.connectionId);
            if(seat<0)return;
            try
            {
                bool accepted=(msg.Action!=OnlinePokerAction.Advance||member.Host)&&
                    (msg.Cards==null||msg.Cards.Length<=(serverRoom.Game==LobbyGameKind.Poker?5:53))&&
                    serverPoker.TryAct(seat,msg.Step,msg.Action,msg.Amount,msg.Cards);
                if(accepted)PublishPoker();
                else SendPoker(conn,seat);
                conn.Send(new OnlinePokerReply { MatchId=msg.MatchId,Serial=msg.Serial,Accepted=accepted,
                    Message=accepted?"":"操作が無効、または局面が切り替わりました。" });
            }
            catch(Exception e){Debug.LogException(e);ReturnRoom("対戦処理でエラーが発生したためロビーへ戻りました。");}
        }

        private void PublishPoker()
        {
            TrackOnlineRecords(serverPoker.Snapshot(0));
            for(int i=0;i<serverRoom.Seats.Length;i++)
            {
                var seat=serverRoom.Seats[i];
                if(!seat.Cpu&&NetworkServer.connections.TryGetValue(seat.Id,out var connection))SendPoker(connection,i);
            }
        }

        private void SendPoker(NetworkConnectionToClient connection,int seat)
        {
            var snapshot=serverPoker.Snapshot(seat);
            snapshot.MatchId=serverRoom.MatchId;
            snapshot.Game=serverRoom.Game;
            AttachOnlineResult(ref snapshot,seat);
            connection.Send(snapshot);
        }

        private void ReceivePokerSnapshot(OnlinePokerSnapshot snapshot)
        {
            if(Room.Phase!=LobbyRoomPhase.Playing||snapshot.MatchId!=Room.MatchId||Room.Seats==null||
                snapshot.Seats==null||snapshot.Seats.Length!=LobbyRoomPolicy.SeatCount(Room.Game)||snapshot.Viewer<0||snapshot.Viewer>=snapshot.Seats.Length||
                Room.Seats.Length!=snapshot.Seats.Length||snapshot.Game!=Room.Game||Room.Seats[snapshot.Viewer].Id!=SelfId||
                (HasPokerSnapshot&&snapshot.Version<Poker.Version))return;
            Poker=snapshot;HasPokerSnapshot=true;
            try { PokerSnapshotReceived?.Invoke(snapshot); } catch(Exception e) { Debug.LogException(e); }
            if(snapshot.Phase==OnlinePokerPhase.Finished&&!string.IsNullOrEmpty(snapshot.FinalId))
                try { PokerFinished?.Invoke(snapshot); } catch(Exception e) { Debug.LogException(e); }
        }

        private void PollPokerRequest()
        {
            if(waitingPoker==0||Time.realtimeSinceStartup-pokerRequestStarted<10f)return;
            waitingPoker=0;PokerError="操作の応答がありません。盤面を確認してください。";
            Debug.LogWarning("Online: 操作応答タイムアウト。自動再送は行いません。",this);
        }

        private void ReceivePokerReply(OnlinePokerReply reply)
        {
            if(reply.MatchId!=Room.MatchId||reply.Serial!=waitingPoker)return;
            waitingPoker=0;PokerError=reply.Accepted?"":reply.Message;
        }
    }
}
