using Framework.Abilities.UI;
using Game.Table.Design;
using UnityEngine;

namespace Game.Poker
{
    public sealed partial class PokerGameController
    {
        /// <summary>盤面状態の色を有効にする。実際の反転ルールには影響しない。</summary>
        [Header("反転時の盤面")]
        [SerializeField] private bool showReversalColors = true;
        /// <summary>現在の卓デザインを管理するコンポーネント。未設定なら同じ卓から検索する。</summary>
        [SerializeField] private TableAppearanceController tableAppearance;
        /// <summary>数字反転・役順反転・同時反転それぞれの一時配色。</summary>
        [SerializeField] private TableColorPalette numberReversalPalette =
            new TableColorPalette(new Color32(24, 48, 77, 255), new Color32(40, 70, 105, 255));
        [SerializeField] private TableColorPalette roleReversalPalette =
            new TableColorPalette(new Color32(78, 35, 56, 255), new Color32(111, 53, 76, 255));
        [SerializeField] private TableColorPalette doubleReversalPalette =
            new TableColorPalette(new Color32(73, 46, 22, 255), new Color32(106, 74, 40, 255));
        /// <summary>切替と解除に使う秒数。時間停止中にも実行する。</summary>
        [SerializeField, Min(0)] private float reversalColorSeconds = .35f;
        /// <summary>最後に反映した状態。状態変化時のみTweenを開始する。</summary>
        private ReversalVisualState? lastReversalState;
        /// <summary>盤面コンポーネントの参照不足を一度だけ通知するためのフラグ。</summary>
        private bool warnedMissingTable;
        /// <summary>実際に選択したキャラクターの外観設定。未選択のデバッグ試合ではカットイン設定から取得する。</summary>
        private readonly CharacterAppearanceData[] selectedAppearances = new CharacterAppearanceData[PokerMatch.SeatCount];

        /// <summary>区別する4種類の表示状態。ゲームルールとは独立。</summary>
        private enum ReversalVisualState { Normal, Numbers, Roles, Both }

        /// <summary>選択された外観設定を取得する。手動テストでは登録済みカットインの外観で補完する。</summary>
        private CharacterAppearanceData GetSeatAppearance(int index)
        {
            if (index < 0 || index >= selectedAppearances.Length) return null;
            return selectedAppearances[index] != null ? selectedAppearances[index] :
                cutinPlayer != null ? cutinPlayer.GetCharacterAppearance(matchCharacterIds[index]) : null;
        }

        /// <summary>表示用の黒化状態を試合の実データから取得する。</summary>
        private bool IsSeatBlackened(int index) =>
            match != null && index >= 0 && index < match.Seats.Count &&
            match.Seats[index].Active && match.Abilities.GetBlackenedUntilRound(index, match.Round) > 0;

        /// <summary>黒化用画像への変更、または元のアイコンへの復帰を反映する。</summary>
        [Header("金角・银角の個別アイコン")]
        [SerializeField] private Sprite goldTwinIcon;
        [SerializeField] private Sprite silverTwinIcon;

        /// <summary>個別アイコンにも識別色を重ねるか。未登録時は常に識別色を使用する。</summary>
        [SerializeField]
        private bool useTwinIconTint = false;

        /// <summary>金角の識別色。</summary>
        [SerializeField]
        private Color goldTwinTint = new Color(1f, .88f, .55f);

        /// <summary>银角の識別色。</summary>
        [SerializeField]
        private Color silverTwinTint = new Color(.8f, .9f, 1f);

        /// <summary>席の状態に応じてアイコンと識別色を更新する。</summary>
        /// <param name="index">席番号</param>
        private void PresentSeatStatusAppearance(int index)
        {
            // 既存能力のRoundParity条件と同じ奇数・偶数で表示を切り替える。
            if (matchCharacterIds[index] == "kingin" && match.Seats[index].Active)
            {
                bool gold = match.Round % 2 == 1;
                Sprite twinIcon = Framework.Customization.CustomizationAppearance.TwinIcon("kingin", gold, gold ? goldTwinIcon : silverTwinIcon);
                Color twinTint = useTwinIconTint || twinIcon == null
                    ? (gold ? goldTwinTint : silverTwinTint) : Color.white;
                seats[index].SetStatusAppearance(gold ? "（金角）" : "（银角）", twinIcon, twinTint);
                return;
            }
            if (!IsSeatBlackened(index))
            {
                seats[index].ClearStatusAppearance();
                return;
            }
            CharacterAppearanceData appearance = GetSeatAppearance(index);
            Sprite icon = appearance != null ? appearance.BlackenedIcon : null;
            Color tint = icon != null ? Color.white : appearance != null ? appearance.BlackenedFallbackTint :
                CharacterAppearanceData.DefaultBlackenedTint;
            seats[index].SetStatusAppearance("（黒化）", icon, tint);
        }

        /// <summary>反転フラグに対応する盤面色を更新する。結果表示まで継続する。</summary>
        private void RefreshReversalAppearance()
        {
            ReversalVisualState state = ReversalVisualState.Normal;
            if (showReversalColors && match != null && match.Phase != PokerPhase.Finished)
                state = match.ReverseNumbers
                    ? (match.ReverseRoles ? ReversalVisualState.Both : ReversalVisualState.Numbers)
                    : (match.ReverseRoles ? ReversalVisualState.Roles : ReversalVisualState.Normal);
            ApplyReversalPalette(state);
        }

        /// <summary>既存の盤面デザイン管理コンポーネントを取得する。</summary>
        private TableAppearanceController FindTableAppearance()
        {
            if (tableAppearance == null) tableAppearance = GetComponentInParent<TableAppearanceController>(true);
            if (tableAppearance == null) tableAppearance = GetComponentInChildren<TableAppearanceController>(true);
            if (tableAppearance == null && primaryButton != null)
            {
                var canvas = primaryButton.GetComponentInParent<Canvas>(true);
                if (canvas != null) tableAppearance = canvas.rootCanvas.GetComponentInChildren<TableAppearanceController>(true);
            }
            return tableAppearance;
        }

        /// <summary>状態に合う一時配色を選ぶ。既存のデザインアセットやセーブは変更しない。</summary>
        private void ApplyReversalPalette(ReversalVisualState state, bool immediate = false)
        {
            if (!immediate && lastReversalState == state) return;
            var appearance = FindTableAppearance();
            if (appearance == null)
            {
                if (state != ReversalVisualState.Normal && !warnedMissingTable)
                {
                    warnedMissingTable = true;
                    Debug.LogWarning("反転色を適用するにはTableAppearanceControllerを設定してください。", this);
                }
                return;
            }

            TableColorPalette palette = null;
            switch (state)
            {
                case ReversalVisualState.Numbers: palette = numberReversalPalette; break;
                case ReversalVisualState.Roles: palette = roleReversalPalette; break;
                case ReversalVisualState.Both: palette = doubleReversalPalette; break;
            }
            appearance.SetTemporaryPalette(palette, immediate ? 0f : reversalColorSeconds);
            lastReversalState = state;
        }

        /// <summary>色だけに頼らず現在の反転状態をタイトルに明示する。</summary>
        private void AppendReversalTitle()
        {
            if (match == null || match.Phase == PokerPhase.Finished) return;
            if (match.ReverseNumbers && match.ReverseRoles) titleText.text += T(" | 数字・役順ダブル反転中", " | Double reversal");
            else if (match.ReverseNumbers) titleText.text += T(" | 数字反転中", " | Number reversal");
            else if (match.ReverseRoles) titleText.text += T(" | 役順反転中", " | Role reversal");
        }

        /// <summary>コントローラー無効化時に元の状態へ戻す。セーブや試合ロジックは変更しない。</summary>
        private void ResetStatusVisuals()
        {
            if (tableAppearance != null) tableAppearance.SetTemporaryPalette(null);
            lastReversalState = null;
            foreach (var seat in seats)
                if (seat != null) seat.ClearStatusAppearance();
        }

        /// <summary>外観だけを確認する。実際の比較ルールには影響しない。</summary>
        [ContextMenu("反転色プレビュー/数字反転")]
        private void PreviewNumberReversal()
        {
            if (Application.isPlaying) ApplyReversalPalette(ReversalVisualState.Numbers, true);
        }

        /// <summary>役順反転状態の外観だけを確認する。</summary>
        [ContextMenu("反転色プレビュー/役順反転")]
        private void PreviewRoleReversal()
        {
            if (Application.isPlaying) ApplyReversalPalette(ReversalVisualState.Roles, true);
        }

        /// <summary>両方の反転時の外観だけを確認する。</summary>
        [ContextMenu("反転色プレビュー/ダブル反転")]
        private void PreviewDoubleReversal()
        {
            if (Application.isPlaying) ApplyReversalPalette(ReversalVisualState.Both, true);
        }

        /// <summary>プレビューを解除して現在の実際の反転状態に戻す。</summary>
        [ContextMenu("反転色プレビュー/実際の状態へ戻す")]
        private void PreviewActualReversal()
        {
            if (!Application.isPlaying) return;
            lastReversalState = null;
            RefreshReversalAppearance();
        }
    }
}
