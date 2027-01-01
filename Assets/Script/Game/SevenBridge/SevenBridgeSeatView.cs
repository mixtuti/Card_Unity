using System;
using System.Collections.Generic;
using System.Linq;
using Framework.Abilities.UI;
using Game.Characters;
using Game.Table.Design;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.SevenBridge
{
    /// <summary>座席の情報と公開組を表示。手札の実データはここでは扱わない。</summary>
    public sealed class SevenBridgeSeatView : MonoBehaviour
    {
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text playerName, status, points;
        [SerializeField] private Outline turnFrame;
        [SerializeField] private RectTransform meldRoot;
        [SerializeField] private SevenBridgeMeldView meldTemplate;
        private CircularCutinPortrait portrait;
        private readonly List<SevenBridgeMeldView> views = new List<SevenBridgeMeldView>();
        private BridgeMeld[] shown = Array.Empty<BridgeMeld>();
        public bool IsConfigured => icon != null && playerName != null && status != null && points != null &&
            turnFrame != null && meldRoot != null && meldTemplate != null && meldTemplate.IsConfigured;

        public void Render(CharacterData character, BridgeSeat seat, bool turn, bool winner, bool focus,
            TableAppearanceController appearance, Action<int> attach)
        {
            var style = character.Appearance;
            playerName.text = character.DisplayName + (focus ? " (視点)" : "");
            status.text = "手札 " + seat.Hand.Count + "枚 / " + seat.Melds.Count + "組" + (winner ? " / 上がり！" : "");
            points.text = seat.Points + "点";
            if (portrait == null) portrait = CircularCutinPortrait.Create(icon);
            var face = style != null ? style.NormalIcon : null;
            if (winner && style != null && style.HappyIcon != null) face = style.HappyIcon;
            var accent = style != null ? style.AccentColor : (Color)new Color32(232, 203, 139, 255);
            portrait.Apply(face, accent, 3f, style);
            turnFrame.enabled = turn || winner;
            turnFrame.effectColor = winner ? new Color32(255, 213, 112, 255) : new Color32(255, 232, 159, 255);
            if (shown.SequenceEqual(seat.Melds)) return;
            shown = seat.Melds.ToArray();
            // 公開札は組ごとに独立表示し、横スクロールで多数の組にも対応できる。
            for (int i = 0; i < views.Count; i++)
            {
                views[i].gameObject.SetActive(false); Destroy(views[i].gameObject);
            }
            views.Clear();
            for (int i = 0; i < seat.Melds.Count; i++)
            {
                int index = i;
                var view = Instantiate(meldTemplate, meldRoot, false);
                view.name = "Meld" + (i + 1);
                view.gameObject.SetActive(true);
                view.Bind(seat.Melds[i], appearance, () => attach(index));
                views.Add(view);
            }
        }
        public void FitCards() { foreach (var view in views) view.FitCards(); }
        public void SetAttachable(Func<int, bool> allowed)
        {
            for (int i = 0; i < views.Count; i++) views[i].SetAttachable(allowed(i));
        }
    }
}
