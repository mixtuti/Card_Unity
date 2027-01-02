using Framework.Abilities.UI;
using UnityEngine;
using System.Collections.Generic;

namespace Framework.Customization
{
    /// <summary>衣装の不足画像を補完する。装備状態・プレビューとも同じ外観解決を使い、元アセットは変更しない。</summary>
    public static class CustomizationAppearance
    {
        private static readonly Dictionary<string, CharacterAppearanceData> cache = new Dictionary<string, CharacterAppearanceData>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            foreach(var style in cache.Values)
                if(style!=null) Object.Destroy(style);
            cache.Clear();
        }

        public static CharacterAppearanceData Resolve(string id, CharacterAppearanceData original)
        {
            if(string.IsNullOrEmpty(id))return original;
            return Preview(CustomizationService.Resolve(CustomizationCategory.Costume,id),original);
        }

        /// <summary>未所持衣装も試着プレビューできる。所有権・装備には一切書き込まない。</summary>
        public static CharacterAppearanceData Preview(CustomizationItemData item, CharacterAppearanceData original)
        {
            if(item==null||item.Category!=CustomizationCategory.Costume||item.Appearance==null)return original;
            var source=item.Appearance;
            string key=item.GetInstanceID()+":"+source.GetInstanceID()+":"+(original!=null?original.GetInstanceID():0);
            if(cache.TryGetValue(key,out var result)&&result!=null)return result;
            result=Compose(item,original);
            cache[key]=result;
            return result;
        }

        /// <summary>不足画像を補った新しい一時外観を生成。呼び出し元が破棄を担当する。</summary>
        internal static CharacterAppearanceData Compose(CustomizationItemData item,CharacterAppearanceData original)
        {
            var source=item.Appearance;
            var result=Object.Instantiate(source);
            result.hideFlags=HideFlags.HideAndDontSave;
            result.NormalIcon=source.NormalIcon!=null?source.NormalIcon:original!=null?original.NormalIcon:null;
            result.HappyIcon=source.HappyIcon!=null?source.HappyIcon:result.NormalIcon;
            result.SadIcon=source.SadIcon!=null?source.SadIcon:result.NormalIcon;
            result.CutinPortrait=source.CutinPortrait!=null?source.CutinPortrait:result.NormalIcon;
            result.CutinSound=source.CutinSound!=null?source.CutinSound:original!=null?original.CutinSound:null;
            result.BlackenedIcon=source.BlackenedIcon!=null?source.BlackenedIcon:
                !item.TintCostumeWhenBlackened&&original!=null?original.BlackenedIcon:null;
            result.BlackenedCutinPortrait=source.BlackenedCutinPortrait!=null?source.BlackenedCutinPortrait:
                !item.TintCostumeWhenBlackened&&original!=null?original.BlackenedCutinPortrait:null;
            return result;
        }

        /// <summary>衣装装備時は金銀の個別画像（なければ衣装通常画像）を優先し、未装備なら既存Inspector設定を維持。</summary>
        public static Sprite TwinIcon(string id,bool gold,Sprite original)
            => ResolveTwin(CustomizationService.Resolve(CustomizationCategory.Costume,id),gold,original);

        internal static Sprite ResolveTwin(CustomizationItemData item,bool gold,Sprite original)
        {
            if(item==null||item.Category!=CustomizationCategory.Costume||item.Appearance==null)return original;
            var individual=gold?item.GoldTwinIcon:item.SilverTwinIcon;
            return individual!=null?individual:item.Appearance.NormalIcon!=null?item.Appearance.NormalIcon:original;
        }
    }
}
