using System.Collections.Generic;
using System.Text;
using Framework.Abilities;
using Game.Poker.Abilities;
using Framework.Abilities.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Poker
{
    public sealed partial class PokerGameController
    {
        /// <summary>盤面に能力の残量を表示する。能力無効ルールでは自動で隠す。</summary>
        [Header("能力残量UI")]
        [SerializeField] private bool showAbilityStatus = true;
        /// <summary>追加の詳細ボタン（任意）。既存のボタンやコントローラー操作にも割り当て可能。</summary>
        [SerializeField] private Button abilityStatusButton;
        /// <summary>詳細UIの生成先（任意）。未指定なら操作ボタンのCanvas。</summary>
        [SerializeField] private RectTransform abilityStatusHost;
        /// <summary>旧版の個別表示領域。共通モーダルでは中央固定。互換性のため保持。</summary>
        [SerializeField, HideInInspector] private Vector2 abilityStatusAnchorMin = new Vector2(.68f, .12f);
        [SerializeField, HideInInspector] private Vector2 abilityStatusAnchorMax = new Vector2(.985f, .89f);
        /// <summary>詳細テキスト用フォント。未指定なら既存の進行ボタンと同じフォント。</summary>
        [SerializeField] private TMP_FontAsset abilityStatusFont;
        /// <summary>詳細UIの文字サイズと配色。</summary>
        [SerializeField, Min(12)] private float abilityStatusFontSize = 24f;
        [SerializeField, HideInInspector] private Color abilityStatusBackground = new Color(.10f, .19f, .16f, .98f);
        [SerializeField, HideInInspector] private Color abilityStatusForeground = new Color(.98f, .95f, .86f, 1f);
        /// <summary>生成済み詳細画面と、表示中の席（-1なら全員）。</summary>
        private AbilityStatusPanel currentStatusPanel;
        /// <summary>開いている詳細の対象席。-1なら全員。</summary>
        private int statusDetailSeat = -1;

        /// <summary>通常操作以外のボタンを任意設定で接続する。</summary>
        private void BindAbilityStatus()
        {
            if (abilityStatusButton != null)
                abilityStatusButton.onClick.AddListener(OpenAllAbilityStatus);
        }

        /// <summary>コントローラー無効時に追加UIの入力と表示を解除する。</summary>
        private void UnbindAbilityStatus()
        {
            if (abilityStatusButton != null)
            {
                abilityStatusButton.onClick.RemoveListener(OpenAllAbilityStatus);
                abilityStatusButton.gameObject.SetActive(false);
            }
            if (currentStatusPanel != null) currentStatusPanel.Hide();
            foreach (var seat in seats)
                if (seat != null) seat.PresentAbilityStatus("");
        }

        /// <summary>別Canvasに生成した詳細UIもコントローラー破棄時に片付ける。</summary>
        private void OnDestroy()
        {
            if (currentStatusPanel != null) Destroy(currentStatusPanel.gameObject);
        }

        /// <summary>実際の試合状態から盤面の簡易表示と開いている詳細UIを更新する。</summary>
        private void RefreshAbilityStatus()
        {
            bool enabled = showAbilityStatus && enableAbilities && match != null;
            if (abilityStatusButton != null) abilityStatusButton.gameObject.SetActive(enabled && match.Phase != PokerPhase.Finished);
            if (!enabled)
            {
                if (currentStatusPanel != null) currentStatusPanel.Hide();
                foreach (var seat in seats) seat.PresentAbilityStatus("");
                return;
            }

            bool settled = match.Phase == PokerPhase.Result || match.Phase == PokerPhase.Finished;
            var bonds = match.Bonds.GetStatuses(match.Seats, match.Round, settled);
            for (int i = 0; i < seats.Length; i++)
            {
                int seatIndex = i;
                var labels = new List<string>();
                if (match.Seats[i].Active)
                {
                    foreach (var item in match.Abilities.GetStatuses(i, match.Round, settled, match.Seats))
                        labels.Add(item.Name + " " + CompactStatus(item, i, settled));
                    // 同じ連携を両方の席に表示するが、残量自体はペア共通。
                    var related = new List<AbilityStatusSnapshot>();
                    foreach (var bond in bonds)
                        if ((bond.Seat == i || bond.PartnerSeat == i) &&
                            match.Seats[bond.Seat].Active && match.Seats[bond.PartnerSeat].Active)
                            related.Add(bond);
                    if (related.Count == 1) labels.Add("連携 " + CompactStatus(related[0], i, settled));
                    else if (related.Count > 1) labels.Add("連携 " + related.Count + "件");
                }
                if (labels.Count == 0)
                    seats[i].PresentAbilityStatus("");
                else seats[i].PresentAbilityStatus(string.Join(" / ", labels), () => OpenAbilityStatus(seatIndex));
            }

            if (currentStatusPanel != null && currentStatusPanel.gameObject.activeSelf)
            {
                if (match.Phase == PokerPhase.Finished) currentStatusPanel.Hide();
                else currentStatusPanel.SetContent(BuildAbilityStatusText(statusDetailSeat));
            }
        }

        /// <summary>席の簡易表示。未公開のCPU手札・条件成立状況は表示しない。</summary>
        private string CompactStatus(AbilityStatusSnapshot item, int seat, bool settled)
        {
            // 文字数を抑えつつ、蓄積がある能力でも無制限の意味を明示する。
            string value = item.Describe(false);
            if (item.PartnerSeat < 0 && seat == PokerMatch.HumanSeat && !spectatorMode &&
                !settled && !confirmingFold && item.Id == match.HumanAbilityId)
            {
                if (match.MustChooseAbility) value += " · 選択中";
                else if (match.CanPreviewHumanAbility) value += " · 発動可能";
            }
            return value;
        }

        /// <summary>割り当てたUIボタンやUnityEventから全員の能力を開く。</summary>
        public void OpenAllAbilityStatus() => OpenAbilityStatus(-1);

        /// <summary>アイコン・能力表示から詳細を開く。進行中のカットインや終局結果には重ねない。</summary>
        private void OpenAbilityStatus(int seat)
        {
            if (!isActiveAndEnabled || match == null || !enableAbilities || !showAbilityStatus ||
                IsCutinPlaying || match.Phase == PokerPhase.Finished) return;
            if (currentStatusPanel == null)
            {
                Transform host = abilityStatusHost != null ? abilityStatusHost.GetComponentInParent<Canvas>(true)?.transform : null;
                if (host == null)
                {
                    Canvas canvas = primaryButton.GetComponentInParent<Canvas>(true);
                    if (canvas == null) return;
                    host = canvas.transform;
                }
                currentStatusPanel = AbilityStatusPanel.Create(host, abilityStatusFont != null ? abilityStatusFont : primaryLabel.font,
                    abilityStatusAnchorMin, abilityStatusAnchorMax, abilityStatusBackground,
                    abilityStatusForeground, abilityStatusFontSize, OpenAllAbilityStatus);
            }
            statusDetailSeat = seat;
            currentStatusPanel.Show(BuildAbilityStatusText(seat));
        }

        /// <summary>選択した席の詳細と連携、または全席の能力を組み立てる。</summary>
        private string BuildAbilityStatusText(int focusSeat)
        {
            var builder = new StringBuilder();
            bool settled = match.Phase == PokerPhase.Result || match.Phase == PokerPhase.Finished;
            builder.Append("第 ").Append(match.Round).Append(" / ").Append(match.MaxRounds).Append(" 局\n\n");
            for (int i = 0; i < seats.Length; i++)
            {
                if (focusSeat >= 0 && focusSeat != i) continue;
                builder.Append("<b>").Append(seats[i].PlayerName).Append("</b>");
                if (!match.Seats[i].Active) builder.Append("（脱落）");
                builder.AppendLine();
                builder.AppendLine("<color=#E8CB8B><b>【固有能力】</b></color>");
                var items = match.Abilities.GetStatuses(i, match.Round, settled, match.Seats);
                if (items.Count == 0) builder.AppendLine("能力なし");
                foreach (var item in items)
                {
                    builder.Append("<b>").Append(item.Name).Append("</b>  [").Append(item.Mode).Append("]\n");
                    builder.AppendLine(CompactStatus(item, i, settled));
                    builder.AppendLine(PokerAbilityDescription.Describe(match.Abilities.DisplayRule(i,item.Id)));
                    builder.AppendLine();
                }
                builder.AppendLine();
            }
            builder.AppendLine("<color=#E8CB8B><b>【連携能力】（共有残量）</b></color>");
            bool any = false;
            foreach (var bond in match.Bonds.GetStatuses(match.Seats, match.Round, settled))
            {
                if (focusSeat >= 0 && bond.Seat != focusSeat && bond.PartnerSeat != focusSeat) continue;
                any = true;
                builder.Append("<b>").Append(bond.Name).Append("</b>\n");
                builder.Append(seats[bond.Seat].PlayerName).Append(" × ").Append(seats[bond.PartnerSeat].PlayerName).AppendLine();
                builder.AppendLine(bond.Describe());
                builder.AppendLine(PokerAbilityDescription.Describe(match.Bonds.DisplayRule(bond.Id))).AppendLine();
            }
            if (!any) builder.AppendLine("成立中のペアなし");
            return builder.ToString();
        }
    }
}
