using System;
using Game.Cards.UI;
using Game.Table.Design;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.SevenBridge
{
    /// <summary>1組のカードを表示し、上部のボタンを付け札の対象にする。</summary>
    public sealed class SevenBridgeMeldView : MonoBehaviour
    {
        [SerializeField] private CardHandView cards;
        [SerializeField] private Button attachButton;
        [SerializeField] private TMP_Text label;
        [SerializeField] private LayoutElement layout;
        private string caption;
        public bool IsConfigured => cards != null && cards.IsConfigured && attachButton != null && label != null && layout != null;

        public void Bind(BridgeMeld meld, TableAppearanceController appearance, Action attach)
        {
            if (appearance != null)
            {
                cards.SetDesigns(appearance.FaceDesign, appearance.BackDesign);
            }
            cards.ShowCards(meld.Cards, true, false);
            caption = meld.Kind == BridgeMeldKind.Seven ? "7単独" : meld.Kind == BridgeMeldKind.Set ? "同数字" : "連番";
            if (meld.WildAs.IsValid) caption += " / ★=" + meld.WildAs;
            layout.preferredWidth = Mathf.Max(88f, meld.Cards.Count * 53f + 10f);

            attachButton.onClick.AddListener(() => attach());
            Framework.Audio.UIButtonSound.Attach(attachButton);
            SetAttachable(false);
        }
        public void FitCards() => SevenBridgeGameController.FitHand(cards, 50f);
        public void SetAttachable(bool value)
        {
            attachButton.interactable = value;
            label.text = value ? "付け札 / " + caption : caption;
        }
    }
}
