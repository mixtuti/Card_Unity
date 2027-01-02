#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using Framework.Match;
using Framework.Customization;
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
            var custom=ScriptableObject.CreateInstance<CustomizationCatalog>();
            var title=ScriptableObject.CreateInstance<CustomizationItemData>();
            var stamp=ScriptableObject.CreateInstance<CustomizationItemData>();
            var bgm=ScriptableObject.CreateInstance<CustomizationItemData>();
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
                GachaService.GetWeights(catalog,custom,out long cw,out long dw,out long ew);
                Require(cw==90&&dw==0&&ew==10,"デザインなしの重み");
                long balance=5000;
                var results=new List<GachaDrawResult>();
                for (int i=0;i<4;i++)
                    Require(GachaService.TryResolveDraw(catalog,progress,ref balance,1,new FixedRandom(.99),results,out _,custom),"空振り");
                Require(progress.MissProgress==4&&progress.SelectionTickets==0,"救済進行");
                Require(GachaService.TryResolveDraw(catalog,progress,ref balance,1,new FixedRandom(0,1),results,out _,custom),"新規獲得");
                Require(progress.MissProgress==4&&progress.CharacterIds.Contains("new")&&results[4].IsNew,"新規後も累積");
                Require(GachaService.TryResolveDraw(catalog,progress,ref balance,1,new FixedRandom(0,1),results,out _,custom),"重複抽選");
                Require(progress.SelectionTickets==1&&progress.MissProgress==0&&progress.Draws==6&&balance==3800,"選択権付与/消費");
                Require(!GachaService.ResolveRedeem(catalog,progress,"tianlu")&&progress.SelectionTickets==1,"初期キャラに券を消費しない");
                long poor=10;
                Require(!GachaService.TryResolveDraw(catalog,progress,ref poor,1,new FixedRandom(0),new List<GachaDrawResult>(),out _,custom)&&poor==10,"残高不足");
                Require(GachaService.TryResolveDraw(catalog,progress,ref balance,10,new FixedRandom(.99),results,out _,custom)&&
                    progress.SelectionTickets==3&&balance==1800,"10連/複数選択権");
                Require(GachaService.ResolveRedeem(catalog,progress,"third")&&!GachaService.ResolveRedeem(catalog,progress,"third")&&
                    progress.SelectionTickets==2,"選択権使用/二重使用防止");
                Require(!GachaService.TryResolveDraw(catalog,progress,ref balance,1,new FixedRandom(0),results,out _,custom)&&balance==1800,"コンプリート後は消費しない");
                var roundtrip=JsonUtility.FromJson<PlayerProgress>(JsonUtility.ToJson(progress));
                Require(roundtrip.SelectionTickets==2&&roundtrip.CharacterIds.Count==2&&roundtrip.Draws==16,"JSON往復");
                // 追加デザインを登録すると70/20/10に戻り、実アセットのIDが保存対象になる。
                catalog.Gacha.BackRewards=new[]{back};
                GachaService.GetWeights(catalog,custom,out cw,out dw,out ew);
                Require(cw==70&&dw==20&&ew==10,"デザイン登録時の重み");
                Require(GachaService.TryResolveDraw(catalog,progress,ref balance,1,new FixedRandom(.8),results,out _,custom)&&
                    progress.DesignIds.Contains("Back:"+back.DesignId)&&progress.NewDesigns==1&&balance==1600,"デザイン解放");
                // 収集品のみを抽選候補にし、選択権限定・無効素材・個別重み0を区別する。
                catalog.Gacha.BackRewards=Array.Empty<Game.Cards.Design.CardBackDesign>();
                title.Id="test.title"; title.DisplayName="Title"; title.Category=CustomizationCategory.Title;
                title.Rarity=CustomizationRarity.Legendary; title.GachaEligible=true;
                stamp.Id="test.stamp"; stamp.DisplayName="Stamp"; stamp.Category=CustomizationCategory.Stamp;
                stamp.StampText="test"; stamp.TicketEligible=true;
                bgm.Id="test.bgm"; bgm.DisplayName="BGM"; bgm.Category=CustomizationCategory.Bgm; bgm.GachaEligible=true;
                custom.Items=new[]{title,stamp,bgm};
                var customPrizes=GachaService.GetPrizes(catalog,custom);
                Require(customPrizes.Exists(x=>x.Id==title.Id&&x.Weight==catalog.Gacha.LegendaryWeight),"レアリティ重み");
                Require(!customPrizes.Exists(x=>x.Id==bgm.Id),"BGM ID未設定は除外");
                GachaService.GetWeights(catalog,custom,out cw,out dw,out ew);
                Require(cw==70&&dw==20&&ew==10,"収集品グループ比率");
                title.OverrideGachaWeight=true; title.GachaWeight=0;
                GachaService.GetWeights(catalog,custom,out cw,out dw,out ew);
                Require(cw==90&&dw==0&&ew==10,"選択権限定・重み0は抽選対象外");
                title.OverrideGachaWeight=false;
                long before=balance;
                Require(GachaService.TryResolveDraw(catalog,progress,ref balance,1,new FixedRandom(.8),results,out _,custom)
                    &&results[results.Count-1].Prize.Id==title.Id&&progress.Customization.Owned.Contains(title.Id)
                    &&!progress.DesignIds.Contains("Title:"+title.Id)&&progress.NewCustomizations==1&&balance==before-200,"収集品抽選・正しい台帳");
                // BGMを有効にし、タイトルと異なる重みの抽選を確認する。
                bgm.SoundId="bgm.test"; bgm.OverrideGachaWeight=true; bgm.GachaWeight=100;
                Require(GachaService.TryResolveDraw(catalog,progress,ref balance,1,new FixedRandom(.8),results,out _,custom)
                    &&results[results.Count-1].Prize.Id==bgm.Id&&progress.Customization.Owned.Contains(bgm.Id)
                    &&progress.NewCustomizations==2,"重み付き収集品抽選");
                long tickets=progress.SelectionTickets;
                Require(!GachaService.ResolveRedeem(catalog,progress,PrizeKind.Title,title.Id,custom)&&progress.SelectionTickets==tickets,"所持済みの選択権消費禁止");
                Require(GachaService.ResolveRedeem(catalog,progress,PrizeKind.Stamp,stamp.Id,custom)
                    &&progress.Customization.Owned.Contains(stamp.Id)&&progress.SelectionTickets==tickets-1
                    &&!GachaService.ResolveRedeem(catalog,progress,PrizeKind.Stamp,stamp.Id,custom),"選択権限定解放・二重消費防止");
                var saved=JsonUtility.FromJson<PlayerProgress>(JsonUtility.ToJson(progress)); saved.Normalize();
                Require(saved.NewCustomizations==2&&saved.Customization.Owned.Contains(stamp.Id)&&saved.Customization.Owned.Contains(title.Id),"追加素材のJSON往復");
                Debug.Log("Progression Self-Test: PASS (No Save)");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(title); UnityEngine.Object.DestroyImmediate(stamp);
                UnityEngine.Object.DestroyImmediate(bgm); UnityEngine.Object.DestroyImmediate(custom);
                UnityEngine.Object.DestroyImmediate(back);
                UnityEngine.Object.DestroyImmediate(catalog);UnityEngine.Object.DestroyImmediate(first);
                UnityEngine.Object.DestroyImmediate(extra);UnityEngine.Object.DestroyImmediate(third);
            }
        }
    }
}
#endif
