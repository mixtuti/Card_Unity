using System;
using System.Linq;
using Mirror;

namespace Framework.Network.Integrations.Mirror
{
    public enum LobbyRoomPhase : byte { ChooseGame, Rules, Ready, Loading, Playing }
    public enum LobbyGameKind : byte { None, Poker, Daifugo, Seven, Blackjack, SevenBridge, Snack }
    public enum LobbyRoomAction : byte { ChoosePoker, ChangeRules, ConfirmRules, Back, Start, Return, ChooseDaifugo, ChooseSeven, ChooseBlackjack, ChooseSevenBridge, ChooseSnack }

    /// <summary>公開ルール。今後ゲーム種別ごとに拡張する。コインとは独立した試合点。</summary>
    [Serializable]
    public struct LobbyPokerRules
    {
        public int Rounds, InitialPoints;
        public bool Joker, Raise, Multiplier, Abilities, Bonds;
        public bool Revolution, EightCut, SpadeThree, Run, SuitLock, RankLock, ElevenBack, SevenGive, TenDiscard, Exchange, Fall;
        public bool Tunnel, Double, Split, Surrender, Insurance, RandomDealer;
        public int PassLimit;
        public static LobbyPokerRules For(LobbyGameKind game)
        {
            var r=Default; r.PassLimit=3;
            r.Revolution=r.EightCut=r.SpadeThree=r.Double=r.Split=r.Surrender=r.Insurance=true;
            if(game==LobbyGameKind.Blackjack){r.InitialPoints=60;r.Joker=false;}
            if(game==LobbyGameKind.Snack){r.Rounds=7;r.Joker=false;}
            return r;
        }
        public bool ValidFor(LobbyGameKind game) => Valid && (game!=LobbyGameKind.Seven || PassLimit>=0 && PassLimit<=10) &&
            (game!=LobbyGameKind.Snack || Rounds==4 || Rounds==7 || Rounds==10 || Rounds==13) &&
            (game!=LobbyGameKind.Blackjack || InitialPoints>=3 && !Bonds);

        public static LobbyPokerRules Default => new LobbyPokerRules {
            Rounds=8,InitialPoints=20,Joker=true,Raise=true,Multiplier=true,Abilities=false,Bonds=false
        };

        public bool Valid => Rounds>=1 && Rounds<=100 && InitialPoints>=1 && InitialPoints<=1000 && (Abilities || !Bonds);
        public bool Same(LobbyPokerRules other) => Rounds==other.Rounds && InitialPoints==other.InitialPoints &&
            Joker==other.Joker && Raise==other.Raise && Multiplier==other.Multiplier &&
            Abilities==other.Abilities && Bonds==other.Bonds && Equals(other);
    }

    /// <summary>対戦開始時に固定される公開席。CPUは負の接続ID、プレイヤーは実接続ID。</summary>
    [Serializable]
    public struct LobbyMatchSeat
    {
        public int Id;
        public string Name;
        public bool Cpu;
        // 途中退出したプレイヤーの席をCPUが引き継いだか。
        public bool Substituted;
        public LobbyAppearance Appearance;
    }

    /// <summary>ロビーの正本。Revisionは古い操作の拒否、MatchIdは開始/ロード完了の照合用。</summary>
    [Serializable]
    public struct LobbyRoomState
    {
        public LobbyGameKind Game;
        public LobbyRoomPhase Phase;
        public LobbyPokerRules Rules;
        public int Revision, MatchId;
        public LobbyMatchSeat[] Seats;
        public int LoadedCount;
        public string Notice;
    }


    /// <summary>ロビー遷移の共通検証。クライアント表示とホスト判定を同じ条件にする。</summary>
    public static class LobbyRoomPolicy
    {
        public static bool Allows(LobbyRoomState room,bool isHost,LobbyRoomAction action,int revision)
        {
            if(!isHost || revision!=room.Revision)return false;
            switch(action)
            {
                case LobbyRoomAction.ChooseDaifugo:case LobbyRoomAction.ChooseSeven:case LobbyRoomAction.ChooseBlackjack:case LobbyRoomAction.ChooseSevenBridge:case LobbyRoomAction.ChooseSnack:
                case LobbyRoomAction.ChoosePoker:return room.Phase==LobbyRoomPhase.ChooseGame;
                case LobbyRoomAction.ChangeRules:case LobbyRoomAction.ConfirmRules:return room.Phase==LobbyRoomPhase.Rules;
                case LobbyRoomAction.Back:return room.Phase==LobbyRoomPhase.Rules||room.Phase==LobbyRoomPhase.Ready;
                case LobbyRoomAction.Start:return room.Phase==LobbyRoomPhase.Ready;
                case LobbyRoomAction.Return:return room.Phase==LobbyRoomPhase.Loading||room.Phase==LobbyRoomPhase.Playing;
                default:return false;
            }
        }

        public static int SeatCount(LobbyGameKind game) => game==LobbyGameKind.Daifugo||game==LobbyGameKind.Seven||game==LobbyGameKind.Blackjack?5:game==LobbyGameKind.None?0:4;
        public static string GameName(LobbyGameKind game) => game==LobbyGameKind.Poker?"ポーカー":game==LobbyGameKind.Daifugo?"大富豪":game==LobbyGameKind.Seven?"7並べ":game==LobbyGameKind.Blackjack?"ブラックジャック":game==LobbyGameKind.SevenBridge?"セブンブリッジ":game==LobbyGameKind.Snack?"おやつ取り合い":"未選択";
        public static LobbyGameKind ChosenGame(LobbyRoomAction action) => action==LobbyRoomAction.ChoosePoker?LobbyGameKind.Poker:
            action>=LobbyRoomAction.ChooseDaifugo&&action<=LobbyRoomAction.ChooseSnack?(LobbyGameKind)((int)action-(int)LobbyRoomAction.ChooseDaifugo+2):LobbyGameKind.None;
        public static bool CanStart(LobbyRoomState room,LobbyMember[] members)
            => SeatCount(room.Game)>0 && room.Phase==LobbyRoomPhase.Ready && room.Rules.ValidFor(room.Game) &&
            members!=null && members.Length>0 && members.Length<=SeatCount(room.Game) &&
            members.All(m=>m.Ready && !string.IsNullOrEmpty(m.Appearance.CharacterId));
    }

    public struct LobbyRoomRequest : NetworkMessage
    {
        public LobbyRoomAction Action;
        public int Revision;
        public LobbyPokerRules Rules;
    }

    public struct LobbyMatchLoaded : NetworkMessage
    {
        public int MatchId;
        public bool Success;
    }

    /// <summary>接続元の席に対応する5枚だけを送る。山札・他人の手札は送信しない。</summary>
    public struct LobbyPokerOpening : NetworkMessage
    {
        public int MatchId;
        public int[] OwnCards;
    }
}
