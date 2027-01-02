#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Framework.Customization;
using Framework.Match;
using Game.Characters;
using Game.Progression;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>実データ・セーブを変更せず、一覧と抽選の確率計算を確認する。</summary>
    public static class GachaCollectionChecks
    {
        [MenuItem("Tools/Card Games/Customization Setup/11. Check Gacha Collection")]
        public static void Run()
        {
            var catalog=ScriptableObject.CreateInstance<CharacterCatalog>();
            var item=ScriptableObject.CreateInstance<CustomizationItemData>();
            var seasonal=ScriptableObject.CreateInstance<CustomizationItemData>();
            var rewardOnly=ScriptableObject.CreateInstance<CustomizationItemData>();
            try
            {
                item.GachaEligible=seasonal.GachaEligible=true;
                rewardOnly.GachaEligible=false;
                var normal=new GachaPrize{Kind=PrizeKind.Title,Id="test.normal",Weight=100,Customization=item};
                var rare=new GachaPrize{Kind=PrizeKind.Title,Id="test.rare",Weight=25,Customization=item};
                var zero=new GachaPrize{Kind=PrizeKind.Title,Id="test.zero",Weight=0,Customization=item};
                var winter=new GachaPrize{Kind=PrizeKind.Title,Id="season.8.test",Weight=3,Customization=seasonal};
                var excluded=new GachaPrize{Kind=PrizeKind.Title,Id="test.reward",Weight=100,Customization=rewardOnly};
                var a=new GachaPrize{Kind=PrizeKind.Character,Id="a"};
                var b=new GachaPrize{Kind=PrizeKind.Character,Id="b"};
                var all=new List<GachaPrize>{a,b,normal,rare,zero,winter,excluded};
                var settings=new GachaSettings{CharacterWeight=70,DesignWeight=20,EmptyWeight=10};
                var method=typeof(GachaService).GetMethod("BuildPool",BindingFlags.Static|BindingFlags.NonPublic);
                Require(method!=null,"共通確率API");
                List<GachaPoolEntry> Pool(int season,out double empty)
                {
                    object[] args={settings,all,season,0d};
                    var result=(List<GachaPoolEntry>)method.Invoke(null,args);
                    empty=(double)args[3];return result;
                }
                double P(List<GachaPoolEntry> pool,string id)=>pool.Find(x=>x.Prize.Id==id)?.Chance??0;
                var entries=Pool(0,out double miss);
                Require(entries.Count==4,"通常対象・0重み・報酬専用除外");
                Require(Near(P(entries,"a"),.35)&&Near(P(entries,"b"),.35),"キャラ均等");
                Require(Near(P(entries,"test.normal"),.16)&&Near(P(entries,"test.rare"),.04),"外観個別重み");
                Require(Near(entries.Sum(x=>x.Chance)+miss,1),"確率合計");
                entries=Pool(8,out miss);
                Require(entries.Count==1&&Near(P(entries,"season.8.test"),.9)&&Near(miss,.1),"季節分離・グループ重み移動");
                Require(Pool(1,out miss).Count==0&&Near(miss,1),"景品未登録");
                settings.DesignWeight=0;
                Require(Pool(0,out miss).Count==2,"0%グループ除外");
                settings.CharacterWeight=settings.EmptyWeight=0;
                Require(Pool(0,out miss).Count==0&&Near(miss,0),"全重み0");
                catalog.DebugUnlockAll=true;
                catalog.InitialCharacterIds=new[]{"a"};
                var progress=new PlayerProgress();
                Require(GachaService.IsOwned(catalog,progress,a)&&!GachaService.IsOwned(catalog,progress,b),"デバッグ全解放は所持に含めない");
                progress.CharacterIds.Add("b");
                Require(GachaService.IsOwned(catalog,progress,b),"実所有");
                var defs=GachaCollectionAchievements.BuildDefaults().ToArray();
                Require(defs.Length==26&&defs.Select(d=>d.Id).Distinct().Count()==defs.Length,"実績ID重複なし");
                Debug.Log("Gacha Collection Checks: PASS");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(catalog);
                UnityEngine.Object.DestroyImmediate(item);
                UnityEngine.Object.DestroyImmediate(seasonal);
                UnityEngine.Object.DestroyImmediate(rewardOnly);
            }
        }
        private static bool Near(double a,double b)=>Math.Abs(a-b)<.00000001;
        private static void Require(bool ok,string label)
        {
            if(!ok)throw new InvalidOperationException("Gacha Collection Checks: FAIL / "+label);
        }
    }
}
#endif
