using Framework.Abilities.UI;
using Game.Characters;
using Game.Cards.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Daifugo
{
    /// <summary>各席の名前・アイコン・順位・残り枚数を表示する。手札の実データは受け取らない。</summary>
    public sealed class DaifugoSeatView : MonoBehaviour
    {
        [Header("表示参照")]
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text playerName;
        [SerializeField] private TMP_Text status;
        [SerializeField] private TMP_Text points;
        [SerializeField] private Outline turnFrame;
        [SerializeField] private CardHandView preview;
        [Header("表示設定")]
        [SerializeField] private Color defaultAccent = new Color32(242, 206, 118, 255);
        [SerializeField, Min(0)] private float iconFrameWidth = 3f;
        private CircularCutinPortrait portrait;
        private CharacterAppearanceData style;
        public CardHandView Preview => preview;
        /// <summary>必須表示参照の有無。</summary>
        public bool IsConfigured => icon != null && playerName != null && status != null && points != null && turnFrame != null &&
            (preview == null || preview.IsConfigured);

        /// <summary>選択されたキャラの共通外観を席に適用する。</summary>
        public void SetIdentity(string name, CharacterData character)
        {
            playerName.text = name;
            style = character != null ? character.Appearance : null;
            if (portrait == null && icon != null) portrait = CircularCutinPortrait.Create(icon);
            if (portrait != null) portrait.Apply(style != null ? style.NormalIcon : null,
                style != null ? style.PrimaryColor : defaultAccent, iconFrameWidth, style);
            if (turnFrame != null) turnFrame.effectColor = style != null ? style.AccentColor : defaultAccent;
        }

        /// <summary>公開情報を描画する。伏せ札の実カードは表示しない。</summary>
        public void Render(DaifugoSeat seat, bool active, bool passed, int? remainingUses = null, bool hasAbility = false)
        {
            string rank = seat.PreviousRank > 0 ? DaifugoMatch.RankName(seat.PreviousRank) + " / " : "";
            status.text = seat.Fallen ? "大貧民・都落ち" : seat.Rank > 0 ? DaifugoMatch.RankName(seat.Rank) :
                rank + (active ? "手番 / " : passed ? "パス / " : "") + "残り " + seat.CardCount + " 枚";
            if (seat.Rank == 0 && hasAbility) status.text += remainingUses.HasValue ? " / 能力 " + remainingUses + "回" : " / 能力 ∞";
            points.text = seat.Points + " 点";
            if (turnFrame != null) turnFrame.enabled = active || seat.Rank == 1;
            if (portrait != null && style != null)
            {
                Sprite face = seat.Rank == 1 && style.HappyIcon != null ? style.HappyIcon :
                    seat.Rank == DaifugoMatch.SeatCount && style.SadIcon != null ? style.SadIcon : style.NormalIcon;
                portrait.Apply(face, style.PrimaryColor, iconFrameWidth, style);
            }
        }
    }
}
