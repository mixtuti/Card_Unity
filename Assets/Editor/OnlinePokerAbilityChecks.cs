using System;
using System.Linq;
using Framework.Network.Integrations.Mirror;
using Game.Online;
using Game.Poker.Abilities;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>通信を開始せずに個別の能力、CPU、非公開情報、連携と進行を確認する。</summary>
    public static class OnlinePokerAbilityChecks
    {
        [MenuItem("Tools/Card Games/Online/6. Test Poker Abilities (No Save)")]
        public static void Run()
        {
            CheckPrivacyAndCpu();
            CheckDrawChoice();
            Debug.Log("Online Poker Ability Check: PASS (No Save)");
        }

        private static PokerAbilitySetData Set(string id, params PokerAbilityRule[] rules) => new PokerAbilitySetData(id, id, rules);
        private static PokerAbilityRule Action(string id, PokerAbilityAction action, int amount = 1) =>
            new PokerAbilityRule { AbilityId = id, DisplayName = id, Action = action, ActionAmount = amount, MaxUses = 1 };

        private static LobbyPokerRules Rules(bool bonds = false)
        {
            var rules = LobbyPokerRules.Default;
            rules.Abilities = true; rules.Bonds = bonds; rules.Raise = false; rules.Multiplier = false; rules.Rounds = 1;
            return rules;
        }

        private static void CheckPrivacyAndCpu()
        {
            var sets = new[] { Set("host", Action("hostPeek", PokerAbilityAction.PeekOpponentCards, 2)),
                Set("guest", Action("guestPeek", PokerAbilityAction.PeekDeck, 2)),
                Set("cpu1", Action("cpuReverse", PokerAbilityAction.ReverseNumbers)),
                Set("cpu2", Action("cpuRole", PokerAbilityAction.PeekRole),
                    new PokerAbilityRule { AbilityId="cpuAuto", DisplayName="cpuAuto", Condition=PokerAbilityCondition.Participation, MaxUses=1,
                        Effects=new[]{new PokerAbilityEffect { Target=PokerAbilityTarget.Self, Type=PokerAbilityEffectType.Points, Points=2 }} }) };
            var bond = new PokerBondRule { BondId = "testBond", DisplayName = "testBond", FirstCharacterId = "host",
                SecondCharacterId = "cpu1", Condition = PokerBondCondition.StartModifier, FirstAbilityId="hostPeek", ExtraUses=1 };
            var m = new OnlinePokerAbilityMatch(Rules(true), new[]{false,false,true,true}, sets, new[]{bond}, random:new System.Random(21));
            var a = m.Snapshot(0); var b = m.Snapshot(1);
            Require(a.Notices.Any(n=>n.Id=="bond:testBond"&&n.Partner==2),"連携開始時補正");
            Require(a.Notices.Any(n=>n.Id=="cpuRole" && n.Actor==3),"CPUの自動任意発動");
            Require(a.AbilityCanUse && m.TryAct(0,a.Step,OnlinePokerAction.Ability,0,null),"本人の先読み");
            a=m.Snapshot(0);b=m.Snapshot(1);
            Require(!string.IsNullOrEmpty(a.PrivateInfo) && string.IsNullOrEmpty(b.PrivateInfo),"先読み内容は本人だけ");
            Require(!a.AbilityCanUse && a.Notices.Any(n=>n.Id=="hostPeek"),"能力消費と公開通知");
            Require(!m.TryAct(0,a.Step,OnlinePokerAction.Ability,0,null),"同局の二重発動拒否");
            Require(m.TryAct(0,a.Step,OnlinePokerAction.Bet,1,null) && m.TryAct(1,b.Step,OnlinePokerAction.Bet,1,null),"同時参加料");
            a=m.Snapshot(0);b=m.Snapshot(1);
            Require(a.ReverseNumbers && a.Notices.Any(n=>n.Id=="cpuReverse"),"CPUの数字反転");
            Require(a.CanAct && !b.CanAct,"山札操作を直列化");
            Require(!m.TryAct(1,b.Step,OnlinePokerAction.Ability,0,null),"手番外拒否");
            Require(m.TryAct(0,a.Step,OnlinePokerAction.Exchange,0,null),"ホスト交換確定");
            b=m.Snapshot(1);a=m.Snapshot(0);
            Require(b.CanAct && b.AbilityCanUse,"ゲスト能力使用可");
            Require(m.TryAct(1,b.Step,OnlinePokerAction.Ability,0,null),"ゲストの山札確認");
            b=m.Snapshot(1);a=m.Snapshot(0);
            Require(!string.IsNullOrEmpty(b.PrivateInfo)&&string.IsNullOrEmpty(a.PrivateInfo),"ゲストの非公開情報");
            Require(m.TryAct(1,b.Step,OnlinePokerAction.Exchange,0,null),"ゲスト交換確定");
            a=m.Snapshot(0);
            Require(a.Phase==OnlinePokerPhase.Result && a.Seats.SelectMany(s=>s.Cards).Distinct().Count()==20,"CPU交換と公開完了");
            Require(a.Notices.Any(n=>n.Id=="cpuAuto"&&n.Actor==3),"CPUの自動精算能力");
            Require(m.TryAct(0,a.Step,OnlinePokerAction.Advance,0,null)&&m.Snapshot(0).Phase==OnlinePokerPhase.Finished,"終局");
        }

        private static void CheckDrawChoice()
        {
            var sets=new[]{Set("host",Action("choose",PokerAbilityAction.ChooseDraw,2)),Set("guest"),Set("c1"),Set("c2")};
            var m=new OnlinePokerAbilityMatch(Rules(),new[]{false,false,true,true},sets,null,random:new System.Random(94));
            for(int i=0;i<2;i++)Require(m.TryAct(i,m.Snapshot(i).Step,OnlinePokerAction.Bet,1,null),"参加料");
            var a=m.Snapshot(0);var ids=a.Seats[0].Cards.Take(1).ToArray();
            Require(m.TryAct(0,a.Step,OnlinePokerAction.Ability,0,ids),"選択ドロー開始");
            a=m.Snapshot(0);
            Require(a.AbilityMustChoose && a.AbilityCanUse && !string.IsNullOrEmpty(a.AbilityOption),"候補選択中");
            Require(!m.TryAct(0,a.Step,OnlinePokerAction.Exchange,0,ids),"候補選択中の通常確定禁止");
            Require(!m.TryAct(0,a.Step,OnlinePokerAction.Fold,0,null),"候補選択中の降りる操作禁止");
            Require(m.TryAct(0,a.Step,OnlinePokerAction.CycleOption,0,null),"候補切替");
            Require(m.TryAct(0,m.Snapshot(0).Step,OnlinePokerAction.Ability,0,null),"候補確定");
            var b=m.Snapshot(1);
            Require(b.CanAct && string.IsNullOrEmpty(b.PrivateInfo) && string.IsNullOrEmpty(b.AbilityOption),"次席に候補を送らない");
            Require(m.TryAct(1,b.Step,OnlinePokerAction.Exchange,0,null),"次席交換");
            Require(m.Snapshot(0).Phase==OnlinePokerPhase.Result,"結果まで進行");
        }

        private static void Require(bool condition,string label)
        { if(!condition)throw new InvalidOperationException("Online Poker Ability Check: FAIL / "+label); }
    }
}
