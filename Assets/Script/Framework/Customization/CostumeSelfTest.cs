#if UNITY_EDITOR
using System;
using Framework.Abilities.UI;
using UnityEngine;

namespace Framework.Customization
{
    /// <summary>衣装の画像補完と金銀切替を、ゲーム・実セーブに触れず検査する。</summary>
    public static class CostumeSelfTest
    {
        private static void Require(bool condition,string label){if(!condition)throw new InvalidOperationException(label);}
        public static void Run()
        {
            var texture=new Texture2D(4,4,TextureFormat.RGBA32,false);
            var normal=Sprite.Create(texture,new Rect(0,0,2,2),Vector2.one*.5f);
            var black=Sprite.Create(texture,new Rect(2,0,2,2),Vector2.one*.5f);
            var costume=Sprite.Create(texture,new Rect(0,2,2,2),Vector2.one*.5f);
            var gold=Sprite.Create(texture,new Rect(2,2,2,2),Vector2.one*.5f);
            var original=ScriptableObject.CreateInstance<CharacterAppearanceData>();
            var source=ScriptableObject.CreateInstance<CharacterAppearanceData>();
            var item=ScriptableObject.CreateInstance<CustomizationItemData>();
            CharacterAppearanceData legacy=null,tint=null,explicitBlack=null;
            try
            {
                original.NormalIcon=normal;original.BlackenedIcon=black;
                source.NormalIcon=costume;source.PrimaryColor=Color.cyan;source.IconScale=1.5f;
                item.Category=CustomizationCategory.Costume;item.Appearance=source;
                legacy=CustomizationAppearance.Compose(item,original);
                Require(legacy.NormalIcon==costume&&legacy.HappyIcon==costume&&legacy.SadIcon==costume&&legacy.CutinPortrait==costume,"通常1枚での差分補完");
                Require(legacy.BlackenedIcon==black&&legacy.PrimaryColor==Color.cyan&&legacy.IconScale==1.5f,"旧黒化互換・外観設定維持");
                item.TintCostumeWhenBlackened=true;
                tint=CustomizationAppearance.Compose(item,original);
                Require(tint.BlackenedIcon==null&&tint.BlackenedCutinPortrait==null&&tint.NormalIcon==costume,"衣装暗色での黒化");
                source.BlackenedIcon=black;
                explicitBlack=CustomizationAppearance.Compose(item,original);
                Require(explicitBlack.BlackenedIcon==black,"明示的な黒化差分を優先");
                Require(original.NormalIcon==normal&&source.HappyIcon==null,"元アセットを変更しない");
                item.GoldTwinIcon=gold;
                Require(CustomizationAppearance.ResolveTwin(item,true,normal)==gold&&CustomizationAppearance.ResolveTwin(item,false,normal)==costume&&
                    CustomizationAppearance.ResolveTwin(null,true,normal)==normal,"金銀専用・衣装通常・既存の順");
                Debug.Log("Costume Logic Check: PASS (No Save)");
            }
            finally
            {
                foreach(var obj in new UnityEngine.Object[]{legacy,tint,explicitBlack,item,source,original,gold,costume,black,normal,texture})
                    if(obj!=null)UnityEngine.Object.DestroyImmediate(obj);
            }
        }
    }
}
#endif
