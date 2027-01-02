using System;
using System.Linq;
using Framework.Abilities.UI;
using Framework.Customization;
using Game.Characters;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Progression
{
    public sealed partial class ProgressionMenu
    {
        private string costumeCharacterFilter="";
        private bool costumeOwnedOnly;
        private int costumeExpression;

        /// <summary>図鑑のキャラクターから対象衣装一覧へ直接移動。</summary>
        private void OpenCharacterCostumes(string id)
        {
            costumeCharacterFilter=id;costumeOwnedOnly=false;costumeExpression=0;
            customizationCategory=CustomizationCategory.Costume;customizationPage=0;chosenItemId=null;
            Open(Page.Customization);
        }

        private void NextCostumeCharacter(CustomizationItemData[] items)
        {
            var ids=new[]{""}.Concat(catalog.GetOrderedCharacters().Where(c=>items.Any(x=>CustomScope(x)==c.CharacterId))
                .Select(c=>c.CharacterId)).ToArray();
            int index=Array.IndexOf(ids,costumeCharacterFilter);
            costumeCharacterFilter=ids[(index+1)%ids.Length];
            customizationPage=0;chosenItemId=null;costumeExpression=0;Render();
        }

        private void RenderCostumeArt(RectTransform side,CustomizationItemData item)
        {
            string id=CustomScope(item);
            var character=catalog.GetOrderedCharacters().Find(c=>c.CharacterId==id);
            var original=character!=null?character.Appearance:null;
            var equipped=character!=null?character.EquippedAppearance:original;
            var candidate=CustomizationAppearance.Preview(item,original);
            bool twin=id=="kingin";
            string[] names=twin?new[]{"通常","勝利","敗北","カットイン","黒化","金角","银角"}:
                new[]{"通常","勝利","敗北","カットイン","黒化"};
            costumeExpression=Mathf.Clamp(costumeExpression,0,names.Length-1);
            var equippedItem=CustomizationService.Resolve(CustomizationCategory.Costume,id);
            CostumePortrait(side,"Current",equipped,equippedItem,new Vector2(.04f,.70f),new Vector2(.48f,.96f));
            CostumePortrait(side,"Candidate",candidate,item,new Vector2(.52f,.70f),new Vector2(.96f,.96f));
            Label(Rect("CurrentLabel",side,new Vector2(.04f,.65f),new Vector2(.48f,.70f)),"現在",22,Color.white);
            Label(Rect("CandidateLabel",side,new Vector2(.52f,.65f),new Vector2(.96f,.70f)),"試着",22,gold);
            MakeButton(side,"表示： "+names[costumeExpression]+"  ▶",new Vector2(.12f,.57f),new Vector2(.88f,.64f),()=>{
                costumeExpression=(costumeExpression+1)%names.Length;Render();
            });
        }

        /// <summary>試着と試合で同じ円形マスク・色・拡大率を使用。未所持でも表示できるが装備はできない。</summary>
        private void CostumePortrait(Transform parent,string name,CharacterAppearanceData appearance,CustomizationItemData item,Vector2 min,Vector2 max)
        {
            if(appearance==null)return;
            Sprite sprite=appearance.NormalIcon;
            Color frame=appearance.AccentColor;
            Color tint=Color.white;
            switch(costumeExpression)
            {
                case 1:sprite=appearance.HappyIcon??sprite;break;
                case 2:sprite=appearance.SadIcon??sprite;break;
                case 3:sprite=appearance.CutinPortrait??sprite;break;
                case 4:
                    sprite=appearance.BlackenedIcon??sprite;frame=appearance.BlackenedAccentColor;
                    if(appearance.BlackenedIcon==null)tint=appearance.BlackenedFallbackTint;
                    break;
                case 5:sprite=CustomizationAppearance.ResolveTwin(item,true,sprite);break;
                case 6:sprite=CustomizationAppearance.ResolveTwin(item,false,sprite);break;
            }
            if(sprite==null)return;
            var image=Rect(name,parent,min,max).gameObject.AddComponent<Image>();
            image.sprite=sprite;image.raycastTarget=false;
            CircularCutinPortrait.Create(image).Apply(sprite,frame,3f,appearance,tint);
        }
    }
}
