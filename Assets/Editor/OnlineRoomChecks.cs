using System;
using System.Linq;
using Framework.Network.Integrations.Mirror;
using Game.Online;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>通信やEasySaveを使用しない、開局契約のチェック。</summary>
    public static class OnlineRoomChecks
    {
        [MenuItem("Tools/Card Games/Online/4. Test Room Opening (No Save)")]
        public static void Run()
        {
            var rules=LobbyPokerRules.Default;
            Require(rules.Valid && rules.Rounds==8 && rules.InitialPoints==20,"既定ルール");
            var invalid=rules;invalid.Rounds=0;Require(!invalid.Valid,"局数下限");
            invalid=rules;invalid.InitialPoints=1001;Require(!invalid.Valid,"初期点上限");
            invalid=rules;invalid.Abilities=false;invalid.Bonds=true;Require(!invalid.Valid,"能力なし・絆あり禁止");
            invalid.Bonds=false;Require(invalid.Valid&&invalid.Same(rules),"ノーマルルール");
            var room=new LobbyRoomState { Game=LobbyGameKind.Poker,Phase=LobbyRoomPhase.ChooseGame,Rules=rules,Revision=2 };
            Require(LobbyRoomPolicy.Allows(room,true,LobbyRoomAction.ChoosePoker,2),"ゲーム選択");
            Require(!LobbyRoomPolicy.Allows(room,false,LobbyRoomAction.ChoosePoker,2),"ゲストの操作拒否");
            Require(!LobbyRoomPolicy.Allows(room,true,LobbyRoomAction.ChoosePoker,1),"古い要求拒否");
            Require(!LobbyRoomPolicy.Allows(room,true,LobbyRoomAction.Start,2),"段階外の開始拒否");
            room.Phase=LobbyRoomPhase.Ready;
            var players=new[]{new LobbyMember { Id=0,Host=true,Ready=true,Appearance=new LobbyAppearance { CharacterId="a" }},
                new LobbyMember { Id=1,Ready=false,Appearance=new LobbyAppearance { CharacterId="b" }}};
            Require(!LobbyRoomPolicy.CanStart(room,players),"準備待ち");
            players[1].Ready=true;
            Require(LobbyRoomPolicy.CanStart(room,players),"全員準備完了");
            players[1].Appearance=default;
            Require(!LobbyRoomPolicy.CanStart(room,players),"キャラ未選択拒否");
            room.Phase=LobbyRoomPhase.Playing;
            Require(LobbyRoomPolicy.Allows(room,true,LobbyRoomAction.Return,2),"ロビーへ戻る");
            foreach(bool joker in new[]{false,true})
                for(int seed=0;seed<64;seed++)
                {
                    var deal=new OnlinePokerOpeningDeal(joker,new System.Random(seed));
                    var hands=deal.CopyHands();
                    Require(FriendNetworkManager.ValidOpening(hands,joker),"4席の配札・重複なし");
                    Require(deal.RemainingCount==(joker?33:32),"山札残数");
                    hands[0][0]=hands[1][0];
                    Require(!FriendNetworkManager.ValidOpening(hands,joker),"カード重複拒否");
                    Require(FriendNetworkManager.ValidOpening(deal.CopyHands(),joker),"コピーから正本が変更されない");
                }
            Debug.Log("Online Room Opening Check: PASS (No Save)");
        }

        private static void Require(bool ok,string test)
        {
            if(!ok)throw new InvalidOperationException("Online Room Opening Check: FAIL / "+test);
        }
    }
}
