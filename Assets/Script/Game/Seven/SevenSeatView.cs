using System;
using Framework.Abilities.UI;
using Framework.Audio;
using Game.Characters;
using Game.Cards.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Seven
{
    /// <summary>表示だけを担当する席。CPUの実札はControllerから渡された場合だけ表示する。</summary>
    public sealed class SevenSeatView : MonoBehaviour
    {
        /// <summary>実プレイヤーの称号を名前欄に表示する。</summary>
        public void PresentLocalTitle(bool localPlayer) => Framework.Customization.CustomizationSeatTitle.Present(playerName,localPlayer);


        /// <summary>通信で許可された公開情報を、既存の座席レイアウトで描画する。</summary>
        internal void PresentOnline(Game.Online.OnlineTurnTable table,int actor)
        {
            table.PresentSeat(icon,playerName,status,points,turnFrame,ref portrait,actor);
            if(preview!=null) table.PresentPreview(preview,actor);
            if(infoButton!=null)infoButton.transform.SetAsLastSibling();
        }
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text playerName, status, points;
        [SerializeField] private Outline turnFrame;
        [SerializeField] private CardHandView preview;
        private CircularCutinPortrait portrait;
        private Button infoButton;
        public CardHandView Preview => preview;
        /// <summary>円形アイコンの上に透明のクリック領域を作る。</summary>
        public void BindAbilityInfo(Action action)
        {
            if(infoButton!=null)return;
            var obj=new GameObject("AbilityInfo",typeof(RectTransform),typeof(Image),typeof(Button));
            var rect=(RectTransform)obj.transform;rect.SetParent(icon.transform,false);rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
            var img=obj.GetComponent<Image>();img.color=new Color(1f,1f,1f,.001f);img.raycastTarget=true;
            infoButton=obj.GetComponent<Button>();infoButton.targetGraphic=img;infoButton.transition=Selectable.Transition.None;
            infoButton.onClick.AddListener(()=>action?.Invoke());UIButtonSound.Attach(infoButton);
        }
        public void SetAbilityInfoEnabled(bool value){if(infoButton!=null)infoButton.gameObject.SetActive(value);}
        public void Render(CharacterData character, SevenSeat seat, bool turn, int limit, string suffix, string abilityStatus = "", bool blackened = false, Sprite twinIcon = null, string twinSuffix = "")
        {
            var style = character.EquippedAppearance;
            playerName.text = character.DisplayName + twinSuffix + suffix;
            status.text = seat.Eliminated ? seat.Rank + "位・脱落" : seat.Rank > 0 ?
                seat.Rank + "位" + (seat.Cleared ? "・上がり" : "・確定") :
                "残り " + seat.CardCount + "枚 / パス " + Mathf.Max(0, limit - seat.Passes) + "回";
            if(!string.IsNullOrEmpty(abilityStatus)&&seat.Rank==0) status.text += " / "+abilityStatus;
            points.text = seat.Points + "点";
            if (seat.RoundPoints > 0) points.text += " (+" + seat.RoundPoints + ")";
            if (portrait == null) portrait = CircularCutinPortrait.Create(icon);
            Sprite face = style != null ? style.NormalIcon : null;
            if (style != null && seat.Cleared && style.HappyIcon != null) face = style.HappyIcon;
            else if (style != null && seat.Eliminated && style.SadIcon != null) face = style.SadIcon;
            if(twinIcon!=null)face=twinIcon;
            if(blackened&&style!=null&&style.BlackenedIcon!=null)face=style.BlackenedIcon;
            Color color = style != null ? (blackened?style.BlackenedPrimaryColor:style.PrimaryColor) : (Color)new Color32(236, 204, 130, 255);
            if(infoButton!=null)infoButton.transform.SetAsLastSibling();
            portrait.Apply(face, color, 3f, style,blackened&&style!=null&&style.BlackenedIcon==null?(Color?)style.BlackenedFallbackTint:null);
            turnFrame.effectColor = style != null ? (blackened?style.BlackenedAccentColor:style.AccentColor) : color;
            turnFrame.enabled = turn || seat.Rank == 1;
        }
    }
}
