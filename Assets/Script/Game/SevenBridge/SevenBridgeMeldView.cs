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
        private Color normalLabelColor;
        private ColorBlock normalColors;
        public bool IsConfigured => cards != null && cards.IsConfigured && attachButton != null && label != null && layout != null;

        public void Bind(BridgeMeld meld, TableAppearanceController appearance, Action attach)
        {
            if (appearance != null)
            {
                cards.SetDesigns(appearance.FaceDesign, appearance.BackDesign);
            }
            cards.ShowCards(meld.Cards, true, false);
            caption = meld.Kind == BridgeMeldKind.Seven ? "7単独" : meld.Kind == BridgeMeldKind.Set ? "同数字" : meld.Kind == BridgeMeldKind.Chaos ? "特殊組" : "連番";
            if (meld.WildAs.IsValid) caption += " / ★=" + meld.WildAs;
            layout.preferredWidth = Mathf.Max(88f, meld.Cards.Count * 53f + 10f);

            normalLabelColor = label.color; normalColors = attachButton.colors;
            attachButton.onClick.AddListener(() => attach());
            Framework.Audio.UIButtonSound.Attach(attachButton);
            SetAttachable(false);
        }

        /// <summary>通信の公開組を表示。伏せ札はCardHandViewで安全にマスクする。</summary>
        internal void PresentOnline(Game.Online.OnlineTurnTable table,Framework.Network.Integrations.Mirror.OnlineTableGroup group,int actor,int index)
        {
            table.PresentHand(cards,group.Cards,false,table.ActorOrigin(actor));
            caption=group.Label;layout.preferredWidth=Mathf.Max(88f,cards.Count*53f+10f);
            label.text=caption;
            // 公開組のボタンも既存のオンライン操作候補へ接続する。
            attachButton.onClick.RemoveAllListeners();
            int option=table.AttachOption(actor,index);attachButton.interactable=option>=0;
            if(option>=0){label.text="付け札 / "+caption;attachButton.onClick.AddListener(()=>table.ChooseOption(option));}
        }
        public CardView FindCard(int id)
        {
            for (int i = 0; i < cards.Count; i++)
            {
                var view = cards.GetCardView(i);
                if (view != null && view.Card.Id == id) return view;
            }
            return null;
        }
        public void FitCards() => SevenBridgeGameController.FitHand(cards, 50f);
        public void SetAttachable(bool value)
        {
            attachButton.interactable = value;
            var colors = normalColors;
            if (value)
            {
                colors.normalColor = new Color32(248, 214, 125, 255);
                colors.highlightedColor = new Color32(255, 233, 166, 255);
                colors.selectedColor = colors.highlightedColor;
                label.color = new Color32(34, 58, 42, 255);
            }
            else label.color = normalLabelColor;
            attachButton.colors = colors;
            label.text = value ? "付け札 / " + caption : caption;
        }
    }
}
