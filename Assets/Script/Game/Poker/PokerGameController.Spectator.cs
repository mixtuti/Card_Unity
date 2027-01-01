using Framework.Audio;
using Framework.Match;
using TMPro;
using Game.Table.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Poker
{
    public sealed partial class PokerGameController
    {
        [Header("CPU観戦")]
        [SerializeField]
        private bool spectatorMode;
        [SerializeField]
        [Tooltip("ONで開始すると全員の手札を公開。OFFなら選択中のCPUだけ")]
        private bool spectatorStartAllHands;
        private bool spectatorRevealHands;
        private readonly SpectatorPerspective pokerPerspective = new SpectatorPerspective(PokerMatch.SeatCount);
        private PlayerSeatView[] pokerViewSlots;
        private string[] pokerViewNames;
        private Sprite[] pokerViewIcons;
        [SerializeField]
        private bool spectatorAutoReplay;
        [SerializeField]
        private bool spectatorStartPaused;
        [SerializeField]
        [Min(0.1f)]
        private float spectatorStepSeconds = 1f;
        [SerializeField]
        [Min(0.1f)]
        private float spectatorResultSeconds = 2f;
        [SerializeField]
        private string spectatorStatisticsFile = "spectator-statistics.es3";

        private readonly MatchPlaybackController playback = new MatchPlaybackController();
        private bool waitingForCutin;

        /// <summary>最初の実キャラと表示枠を保存。再戦・視点移動によって席順や能力を入れ替えない。</summary>
        private void InitializePokerPerspective()
        {
            if (!spectatorMode || pokerViewSlots != null) return;
            pokerViewSlots = (PlayerSeatView[])seats.Clone();
            pokerViewNames = new string[seats.Length];
            pokerViewIcons = new Sprite[seats.Length];
            for (int i = 0; i < seats.Length; i++)
            {
                pokerViewNames[i] = seats[i].PlayerName;
                pokerViewIcons[i] = seats[i].PlayerIcon;
            }
            pokerPerspective.Reset();
            spectatorRevealHands = spectatorStartAllHands;
        }

        private bool IsPokerSpectatorHandVisible(int seat) =>
            spectatorRevealHands || seat == pokerPerspective.FocusSeat;

        private bool CanChangePokerView => spectatorMode && configured && match != null &&
            !IsCutinPlaying && !resultNavigating && !AudioSettingsPanel.IsOpen &&
            match.Phase != PokerPhase.Finished &&
            (currentStatusPanel == null || !currentStatusPanel.gameObject.activeSelf);

        /// <summary>実際の席と画面の表示枠を対応付け直し、視点のCPUを元の人間席へ描画する。</summary>
        private void CyclePokerPerspective()
        {
            if (!CanChangePokerView || pokerViewSlots == null) return;
            pokerPerspective.Next();
            foreach (var view in pokerViewSlots)
            {
                view.ClearEffects(); view.ClearStatusAppearance();
            }
            for (int seat = 0; seat < seats.Length; seat++)
            {
                seats[seat] = pokerViewSlots[pokerPerspective.SlotOf(seat)];
                seats[seat].SetIdentity(pokerViewNames[seat], pokerViewIcons[seat]);
            }
            RedrawPokerPerspective();
        }

        private void TogglePokerHands()
        {
            if (!CanChangePokerView) return;
            spectatorRevealHands = !spectatorRevealHands;
            RedrawPokerPerspective();
        }

        private void RedrawPokerPerspective()
        {
            // 札を変更したのではないので交換演出を開始しない。
            ClearExchangeSnapshot();
            RefreshImmediate();
            DelaySpectator();
        }

        /// <summary>観戦の自動進行。演出中はゲームを進めない。</summary>
        private void Update()
        {
            // 音量設定を開いている間は観戦・総合結果の自動進行を停止する。
            if (AudioSettingsPanel.IsOpen) return;
            if (configured && match != null && match.Phase == PokerPhase.Finished && !resultShown && !IsCutinPlaying) PresentMatchReward();
            if (!spectatorMode || match == null || !configured) return;
            if (currentStatusPanel != null && currentStatusPanel.gameObject.activeSelf) return;
            if (IsCutinPlaying)
            {
                waitingForCutin = true;
                return;
            }
            if (waitingForCutin)
            {
                waitingForCutin = false;
                DelaySpectator();
            }
            if (playback.Ready(Time.unscaledTime) &&
                (match.Phase != PokerPhase.Finished || spectatorAutoReplay))
                StepSpectatorInternal();
        }

        /// <summary>一時停止と再開を切り替える。</summary>
        private void ToggleSpectatorPause()
        {
            playback.Paused = !playback.Paused;
            DelaySpectator();
            if (!exchangingCards) RefreshSpectatorControls();
        }

        /// <summary>一時停止して一局面進める。</summary>
        private void StepSpectator()
        {
            if (IsCutinPlaying || match == null || (currentStatusPanel != null && currentStatusPanel.gameObject.activeSelf)) return;
            playback.Paused = true;
            StepSpectatorInternal();
        }

        /// <summary>次の局面または再戦へ進む。</summary>
        private void StepSpectatorInternal()
        {
            if (IsCutinPlaying || match == null) return;
            if (match.Phase == PokerPhase.Finished) StartMatch();
            else if (match.StepCpu()) Refresh();
            else
            {
                playback.Paused = true;
                Debug.LogError("CPU観戦の進行に失敗しました。", this);
                RefreshSpectatorControls();
            }
            DelaySpectator();
        }

        /// <summary>局面に応じて次の待機時間を設定する。</summary>
        private void DelaySpectator()
        {
            playback.Delay(Time.unscaledTime,
                match.Phase == PokerPhase.Result || match.Phase == PokerPhase.Finished
                    ? spectatorResultSeconds : spectatorStepSeconds);
        }

        /// <summary>観戦速度を切り替える。カットイン速度は変更しない。</summary>
        private void CycleSpectatorSpeed()
        {
            playback.Speed = playback.Speed < 1f ? 1f :
                playback.Speed < 8f ? playback.Speed * 2f : 0.5f;
            DelaySpectator();
            if (!exchangingCards) RefreshSpectatorControls();
        }

        /// <summary>既存の操作ボタンを観戦用に切り替える。</summary>
        private void RefreshSpectatorControls()
        {
            foreach (Button button in amountButtons) button.gameObject.SetActive(false);
            if (abilityButton != null) abilityButton.gameObject.SetActive(false);
            if (abilityOptionButton != null) abilityOptionButton.gameObject.SetActive(false);
            if (abilityPrivateText != null) abilityPrivateText.text = "";
            primaryButton.gameObject.SetActive(true);
            clearButton.gameObject.SetActive(true);
            foldButton.gameObject.SetActive(true);
            primaryButton.interactable = clearButton.interactable = foldButton.interactable = true;
            primaryLabel.text = playback.Paused ? "再開" : "一時停止";
            SetSpectatorLabel(clearButton, match.Phase == PokerPhase.Finished ? "再戦" : "1段階進む");
            SetSpectatorLabel(foldButton, playback.Speed + "倍速");
            if (sortButton != null)
            {
                sortButton.gameObject.SetActive(true);
                SetSpectatorLabel(sortButton, "視点：" + seats[pokerPerspective.FocusSeat].PlayerName);
            }
            // 並び替えボタンのないカスタム卓でも既存の参加料ボタンで視点を切り替えられる。
            if (sortButton == null)
            {
                amountButtons[0].gameObject.SetActive(true);
                amountButtons[0].interactable = true;
                SetSpectatorLabel(amountButtons[0], "視点切替");
            }
            Button allHands = amountButtons[sortButton == null ? 1 : 0];
            allHands.gameObject.SetActive(true);
            allHands.interactable = true;
            SetSpectatorLabel(allHands, spectatorRevealHands ? "全員手札 ON" : "全員手札 OFF");
            titleText.text = $"CPU観戦 {match.Round}/{match.MaxRounds} | 場 {match.Pot} | 視点：{seats[pokerPerspective.FocusSeat].PlayerName}";
            AppendReversalTitle();
            switch (match.Phase)
            {
                case PokerPhase.Bet: statusText.text = "配札・参加料"; break;
                case PokerPhase.Exchange: statusText.text = "カード交換"; break;
                case PokerPhase.AfterExchange: statusText.text = "追加能力"; break;
                case PokerPhase.Raise: statusText.text = "レイズ・公開"; break;
                case PokerPhase.Result: statusText.text = WinnerNames(false) + " 勝利 / 配当 " + match.LastPrize; break;
                case PokerPhase.Finished: statusText.text = "総合優勝：" + WinnerNames(true); break;
            }
            if (!string.IsNullOrEmpty(match.PublicAbilityInfo))
                statusText.text += "\n" + match.PublicAbilityInfo;
            PresentMatchReward();
        }

        /// <summary>観戦ボタンのラベルを設定する。</summary>
        /// <param name="button">対象ボタン</param>
        /// <param name="value">表示文字列</param>
        private static void SetSpectatorLabel(Button button, string value)
        {
            TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
            if (label == null) return;
            if (!label.enableAutoSizing)
            {
                label.fontSizeMax = label.fontSize;
                label.fontSizeMin = Mathf.Min(12f, label.fontSize);
                label.enableAutoSizing = true;
            }
            label.text = value;
        }
    }
}
