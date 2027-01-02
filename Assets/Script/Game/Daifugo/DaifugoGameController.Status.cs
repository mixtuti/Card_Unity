using System;
using System.Text;
using Framework.Abilities.UI;
using UnityEngine;

namespace Game.Daifugo
{
    public sealed partial class DaifugoGameController
    {
        [Header("能力詳細（自動生成）")]
        [SerializeField, HideInInspector] private Vector2 statusPanelMin = new Vector2(.66f, .20f);
        [SerializeField, HideInInspector] private Vector2 statusPanelMax = new Vector2(.99f, .90f);
        [SerializeField, Min(12f)] private float statusFontSize = 25f;
        [SerializeField, HideInInspector] private Color statusBackground = new Color32(27, 49, 40, 250);
        [SerializeField, HideInInspector] private Color statusForeground = new Color32(252, 241, 213, 255);
        private AbilityStatusPanel statusPanel;
        private int statusSeat = -1;
        private bool StatusPanelOpen => statusPanel != null && statusPanel.gameObject.activeSelf;

        /// <summary>既存の円形アイコンに操作を付与し、ポーカーと同じスクロール詳細を生成。</summary>
        private void BuildStatusInterface()
        {
            for (int i = 0; i < seats.Length; i++)
            {
                int slot = i;
                seats[i].BindAbilityDetails(() => OpenStatus(SeatAt(slot)));
            }
            if (statusPanel != null) { statusPanel.Hide(); return; }
            var canvas = messageText.GetComponentInParent<Canvas>();
            if (canvas != null)
                statusPanel = AbilityStatusPanel.Create(canvas.transform, messageText.font, statusPanelMin, statusPanelMax,
                    statusBackground, statusForeground, statusFontSize, () => OpenStatus(-1));
        }

        private void OpenStatus(int seat)
        {
            if (busy || navigating || match == null || statusPanel == null || AbilityMenuOpen ||
                Framework.Audio.AudioSettingsPanel.IsOpen || match.Phase == DaifugoPhase.Finished) return;
            statusSeat = seat;
            statusPanel.Show(StatusText());
        }

        private string StatusText()
        {
            var text = new StringBuilder();
            for (int i = 0; i < seats.Length; i++)
            {
                if (statusSeat >= 0 && statusSeat != i) continue;
                text.Append("<color=#F4D68B><b>").Append(Name(i)).Append("</b></color>\n");
                text.AppendLine("<b>【固有能力】</b>");
                var rule = match.AbilityRule(i);
                if (rule == null) text.AppendLine(settings.Abilities ? "固有能力なし" : "固有能力 OFF");
                else
                {
                    text.Append("<b>").Append(rule.DisplayName).Append("</b>\n")
                        .AppendLine(match.AbilityStatus(i)).AppendLine(rule.Description);
                    text.Append("今局の発動：").Append(match.AbilityActivationCount(i)).AppendLine("回");
                }
                text.AppendLine();
                text.AppendLine("<b>【連携能力】</b>");
                var bonds = match.BondStatus(i);
                if (!settings.Bonds) text.AppendLine("連携能力 OFF");
                else if (bonds.Count == 0) text.AppendLine("成立した連携なし");
                foreach (var bond in bonds)
                {
                    text.Append("<color=#F4D68B><b>").Append(bond.DisplayName).Append("</b></color>\n")
                        .Append("相手：").AppendLine(Name(bond.PartnerSeat))
                        .Append(bond.Shared ? "共有" : "個別").Append("残り ").Append(bond.Remaining).Append("/")
                        .Append(bond.Maximum).AppendLine("回（試合中）")
                        .AppendLine(bond.Description)
                        .Append("効果量：").Append(bond.Amount).Append(" / 今局発動 ").Append(bond.Activations).AppendLine("回").AppendLine();
                }
                text.AppendLine();
            }
            return text.ToString();
        }

        private void RefreshStatus() { if (StatusPanelOpen) statusPanel.SetContent(StatusText()); }
        private void HideStatus() { if (statusPanel != null) statusPanel.Hide(); }
    }
}
