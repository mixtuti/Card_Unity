#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using Framework.Match;
using Game.Characters;
using UnityEngine;

namespace Game.Progression
{
    /// <summary>本番セーブを使用せず、固定乱数で表示順・抽選・選択権を確認する。</summary>
    public static class ProgressionSelfTest
    {
        private sealed class FixedRandom : System.Random
        {
            private readonly double roll;
            private readonly int index;
            public FixedRandom(double value,int candidate=0) { roll=value; index=candidate; }
            public override double NextDouble()=>roll;
            public override int Next(int maxValue)=>Math.Min(index,maxValue-1);
        }

        private static void Require(bool condition,string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        /// <summary>Editorメニューから実行する。アセットおよびEasy Saveへ書き込まない。</summary>
        public static void Run()
        {
            var catalog=ScriptableObject.CreateInstance<CharacterCatalog>();
            var first=ScriptableObject.CreateInstance<CharacterData>();
            var extra=ScriptableObject.CreateInstance<CharacterData>();
            var third=ScriptableObject.CreateInstance<CharacterData>();
            var back=ScriptableObject.CreateInstance<Game.Cards.Design.CardBackDesign>();
            try
            {
                first.CharacterId="tianlu"; extra.CharacterId="new"; third.CharacterId="third";
                catalog.Characters=new[]{extra,third,first,extra};
                catalog.InitialCharacterIds=new[]{"tianlu"};
                Require(catalog.GetOrderedCharacters()[0]==first&&catalog.GetOrderedCharacters().Count==3,"初期順/重複");
                catalog.InitialCharactersFirst=false;
                Require(catalog.GetOrderedCharacters()[0]==extra,"手動順");
                catalog.InitialCharactersFirst=true;
                var old=JsonUtility.FromJson<CoinWallet.State>("{\"Balance\":1234,\"Claims\":[\"old\"]}");
                if (old.Progress==null) old.Progress=new PlayerProgress();
                old.Progress.Normalize();
                Require(old.Balance==1234&&old.Claims.Contains("old")&&old.Progress.Draws==0,"旧セーブ互換");
                var progress=new PlayerProgress();
                Require(!GachaService.CanUseCharacter(catalog,progress,extra.CharacterId,false),"未解放制限");
                catalog.DebugUnlockAll=true;
                Require(GachaService.CanUseCharacter(catalog,progress,extra.CharacterId,false)&&
                    !GachaService.IsCharacterOwned(catalog,progress,extra.CharacterId),"デバッグ解放と所有の分離");
                catalog.DebugUnlockAll=false;
                GachaService.GetWeights(catalog,out long cw,out long dw,out long ew);
                Require(cw==90&&dw==0&&ew==10,"デザインなしの重み");
                long balance=5000;
                var results=new List<GachaDrawResult>();
                for (int i=0;i<4;i++)
                    Require(GachaService.TryResolveDraw(catalog,progress,ref balance,1,new FixedRandom(.99),results,out _),"空振り");
                Require(progress.MissProgress==4&&progress.SelectionTickets==0,"救済進行");
                Require(GachaService.TryResolveDraw(catalog,progress,ref balance,1,new FixedRandom(0,1),results,out _),"新規獲得");
                Require(progress.MissProgress==4&&progress.CharacterIds.Contains("new")&&results[4].IsNew,"新規後も累積");
                Require(GachaService.TryResolveDraw(catalog,progress,ref balance,1,new FixedRandom(0,1),results,out _),"重複抽選");
                Require(progress.SelectionTickets==1&&progress.MissProgress==0&&progress.Draws==6&&balance==3800,"選択権付与/消費");
                Require(!GachaService.ResolveRedeem(catalog,progress,"tianlu")&&progress.SelectionTickets==1,"初期キャラに券を消費しない");
                long poor=10;
                Require(!GachaService.TryResolveDraw(catalog,progress,ref poor,1,new FixedRandom(0),new List<GachaDrawResult>(),out _)&&poor==10,"残高不足");
                Require(GachaService.TryResolveDraw(catalog,progress,ref balance,10,new FixedRandom(.99),results,out _)&&
                    progress.SelectionTickets==3&&balance==1800,"10連/複数選択権");
                Require(GachaService.ResolveRedeem(catalog,progress,"third")&&!GachaService.ResolveRedeem(catalog,progress,"third")&&
                    progress.SelectionTickets==2,"選択権使用/二重使用防止");
                Require(!GachaService.TryResolveDraw(catalog,progress,ref balance,1,new FixedRandom(0),results,out _)&&balance==1800,"コンプリート後は消費しない");
                var roundtrip=JsonUtility.FromJson<PlayerProgress>(JsonUtility.ToJson(progress));
                Require(roundtrip.SelectionTickets==2&&roundtrip.CharacterIds.Count==2&&roundtrip.Draws==16,"JSON往復");
                // 追加デザインを登録すると70/20/10に戻り、実アセットのIDが保存対象になる。
                catalog.Gacha.BackRewards=new[]{back};
                GachaService.GetWeights(catalog,out cw,out dw,out ew);
                Require(cw==70&&dw==20&&ew==10,"デザイン登録時の重み");
                Require(GachaService.TryResolveDraw(catalog,progress,ref balance,1,new FixedRandom(.8),results,out _)&&
                    progress.DesignIds.Contains("Back:"+back.DesignId)&&progress.NewDesigns==1&&balance==1600,"デザイン解放");
                Debug.Log("Progression Self-Test: PASS (No Save)");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(back);
                UnityEngine.Object.DestroyImmediate(catalog);UnityEngine.Object.DestroyImmediate(first);
                UnityEngine.Object.DestroyImmediate(extra);UnityEngine.Object.DestroyImmediate(third);
            }
        }
    }
}
#endif
