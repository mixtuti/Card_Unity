using System;
using Framework.Match;
using Framework.Audio;
using Game.Cards.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Daifugo
{
    public sealed partial class DaifugoGameController
    {
        [Header("CPU観戦")]
        [SerializeField] private bool spectatorStartPaused;
        [Tooltip("ONなら視点のCPU以外の手札も公開して開始する")]
        [SerializeField] private bool spectatorStartAllHands;
        [SerializeField, Min(0)] private float spectatorRoundResultSeconds = 2f;
        [SerializeField] private float[] spectatorSpeeds = { 1f, 2f, 4f };
        private bool spectatorMode, revealHands;
        private readonly SpectatorPerspective perspective = new SpectatorPerspective(DaifugoMatch.SeatCount);
        private Button allHandsButton;
        private int speedIndex;
        private readonly MatchPlaybackController playback = new MatchPlaybackController();

        /// <summary>観戦時には席0を含め全席がCPU。通常時の席0だけが人間。</summary>
        private bool IsHumanSeat(int seat) => !spectatorMode && seat == 0;
        private int FocusSeat => spectatorMode ? perspective.FocusSeat : 0;
        private bool IsFocusSeat(int seat) => seat == FocusSeat;
        private int SlotOf(int seat) => spectatorMode ? perspective.SlotOf(seat) : seat;
        private int SeatAt(int slot) => spectatorMode ? perspective.SeatAt(slot) : slot;
        private bool IsHandRevealed(int seat) => IsFocusSeat(seat) || spectatorMode && revealHands;
        private DaifugoSeatView SeatView(int seat) => seats[SlotOf(seat)];
        private CardHandView HandView(int seat) => IsFocusSeat(seat) ? humanHand : SeatView(seat).Preview;

        /// <summary>実際の席番号は固定したまま、視点のキャラをプレイヤー表示枠へ配置。</summary>
        private void ApplyPerspectiveIdentities()
        {
            for (int seat = 0; seat < seats.Length; seat++)
            {
                SeatView(seat).SetIdentity(Name(seat) + (IsHumanSeat(seat) ? "  (YOU)" :
                    spectatorMode && IsFocusSeat(seat) ? "  (視点)" : ""), identities[seat]);
                SeatView(seat).PresentLocalTitle(IsHumanSeat(seat));
            }
            if (!spectatorMode || allHandsButton != null) return;
            var canvas = messageText.GetComponentInParent<Canvas>();
            if (canvas != null)
                allHandsButton = NewAbilityButton(canvas.transform, "SpectatorAllHands", "全員手札：OFF",
                    abilityButtonMin, abilityButtonMax, ToggleHands);
        }

        private void CyclePerspective()
        {
            if (!CanStep || match.Phase == DaifugoPhase.Finished) return;
            perspective.Next();
            selected.Clear(); descending = false;
            ApplyPerspectiveIdentities(); DrawHands(); UpdateLabels(); UpdateButtons();
            playback.Delay(Time.unscaledTime, match.Phase == DaifugoPhase.RoundResult ? spectatorRoundResultSeconds : cpuThinkSeconds);
        }

        private void InitializePlayback()
        {
            revealHands = spectatorStartAllHands;
            perspective.Reset();
            speedIndex = 0;
            playback.Speed = PlaybackSpeed(0);
            playback.Paused = spectatorMode && spectatorStartPaused;
            playback.ResetClock(Time.unscaledTime);
        }

        private float PlaybackSpeed(int index) => spectatorSpeeds == null || spectatorSpeeds.Length == 0
            ? 1f : Mathf.Clamp(spectatorSpeeds[index], .1f, 20f);

        private bool CanStep => ready && !busy && !navigating && match != null &&
            !AbilityMenuOpen && !StatusPanelOpen && !AudioSettingsPanel.IsOpen &&
            (Framework.SceneManagement.SceneLoader.Instance == null || !Framework.SceneManagement.SceneLoader.Instance.IsLoading);

        /// <summary>人間の入力と同じ確定処理に、CPUの選択だけを渡す。</summary>
        private void StepCpu()
        {
            if (match.Phase == DaifugoPhase.RoundResult) { if (spectatorMode) Advance(); return; }
            if (!IsInteractivePhase || IsHumanSeat(match.Turn)) return;
            int actor = match.Turn;
            if (match.Phase == DaifugoPhase.Exchanging) StartCoroutine(ResolveRankExchange(actor, match.ChooseExchange(actor)));
            else if (match.Phase == DaifugoPhase.Choosing) StartCoroutine(ResolveExtra(actor, DaifugoCpu.ChooseExtra(match, actor)));
            else if (match.Phase == DaifugoPhase.Reaction) StartCoroutine(ResolveReaction(actor, DaifugoCpu.ChooseReaction(match, actor)));
            else if (DaifugoCpu.TryChooseAbility(match, actor, out var abilityIds, out var option))
                StartCoroutine(ResolveSkill(actor, abilityIds, option));
            else StartCoroutine(ResolveAction(actor, DaifugoCpu.Choose(match, actor)));
        }

        /// <summary>既存の操作ボタンを観戦中だけ再利用する。元のOnClick接続は変更不要。</summary>
        private bool UpdateSpectatorButtons()
        {
            if (!spectatorMode) return false;
            bool available = ready && !navigating && match != null && match.Phase != DaifugoPhase.Finished;
            playButton.interactable = available;
            passButton.interactable = available && !busy;
            sortButton.interactable = available;
            hintButton.interactable = available && !busy;
            SetLabel(playButton, playback.Paused ? "再生" : "一時停止");
            SetLabel(passButton, "1手進む");
            SetLabel(sortButton, "速度 ×" + playback.Speed.ToString("0.#"));
            SetLabel(hintButton, "視点：" + Name(FocusSeat));
            if (allHandsButton != null)
            {
                allHandsButton.gameObject.SetActive(available);
                allHandsButton.interactable = available && !busy;
                SetLabel(allHandsButton, revealHands ? "全員手札：ON" : "全員手札：OFF");
            }
            nextButton.gameObject.SetActive(available && !busy && match.Phase == DaifugoPhase.RoundResult);
            SetLabel(nextButton, match != null && match.Round == match.MaxRounds ? "最終結果" : "次の局");
            RefreshAbilityButton(false);
            return true;
        }

        private static void SetLabel(Button button, string value)
        {
            var label = button.GetComponentInChildren<TMP_Text>(true);
            if (label == null) return;
            if (!label.enableAutoSizing)
            {
                label.fontSizeMax = label.fontSize;
                label.fontSizeMin = Mathf.Min(12f, label.fontSize);
                label.enableAutoSizing = true;
            }
            label.text = value;
        }

        private void TogglePlayback()
        {
            if (match == null || navigating || match.Phase == DaifugoPhase.Finished) return;
            playback.Paused = !playback.Paused;
            if (!playback.Paused && !busy) playback.ResetClock(Time.unscaledTime);
            UpdateButtons();
        }

        private void StepPlayback()
        {
            if (!CanStep) return;
            playback.Paused = true;
            StepCpu();
            UpdateButtons();
        }

        private void CycleSpeed()
        {
            if (match == null || navigating) return;
            speedIndex = (speedIndex + 1) % Mathf.Max(1, spectatorSpeeds == null ? 0 : spectatorSpeeds.Length);
            playback.Speed = PlaybackSpeed(speedIndex);
            if (!busy) playback.Delay(Time.unscaledTime, match.Phase == DaifugoPhase.RoundResult ? spectatorRoundResultSeconds : cpuThinkSeconds);
            UpdateButtons();
        }

        private void ToggleHands()
        {
            if (!CanStep || match.Phase == DaifugoPhase.Finished) return;
            revealHands = !revealHands;
            DrawHands(); UpdateButtons();
        }

        private void ScheduleCpu()
        {
            nextCpuAt = Time.unscaledTime + cpuThinkSeconds;
            playback.Delay(Time.unscaledTime, match.Phase == DaifugoPhase.RoundResult ? spectatorRoundResultSeconds : cpuThinkSeconds);
        }
    }
}
