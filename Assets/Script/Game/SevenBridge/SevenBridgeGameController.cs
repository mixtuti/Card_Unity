using Framework.Achievements;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Framework.Audio;
using Framework.Match;
using Framework.Match.UI;
using Framework.SceneManagement;
using Game.Cards;
using Game.Cards.UI;
using Game.Match;
using Game.Table.Design;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.SevenBridge
{
    /// <summary>対戦モデルを共通UI・シーン遷移・コイン報酬へ接続する。</summary>
    public sealed partial class SevenBridgeGameController : MonoBehaviour
    {
        [Header("卓UI")]
        [SerializeField] private SevenBridgeSeatView[] seats;
        [SerializeField] private CardHandView hand, discard;
        [SerializeField] private TMP_Text roundText, phaseText, messageText, stockText, handText;
        [SerializeField] private Button draw, meld, drop, clear, next, back, pause, step, speed, view;
        [SerializeField] private string titleScenePath = "Assets/Scenes/Title.unity";
        [Header("ゲーム調整")]
        [SerializeField, Min(1)] private int winPoints = 1, maxMoves = 250;
        [SerializeField, Min(.05f)] private float cpuThinkSeconds = .55f, resultSeconds = 1.8f;
        [Header("サウンドID（既存カタログ）")]
        [SerializeField] private string backgroundMusicId = "bgm.bridge", fallbackMusicId = "bgm.poker";
        [SerializeField] private string drawSoundId = "se.card.select", playSoundId = "se.card.select", winSoundId = "se.poker.round.end";
        [Header("報酬")]
        [SerializeField] private bool enableCoinRewards = true;
        [SerializeField] private MatchRewardPolicy rewardPolicy;
        [SerializeField] private CoinRewardMotionSettings coinRewardMotion = new CoinRewardMotionSettings();
        private readonly SpectatorPerspective perspective = new SpectatorPerspective(SevenBridgeMatch.SeatCount);
        private readonly MatchPlaybackController playback = new MatchPlaybackController();
        private readonly HashSet<int> selected = new HashSet<int>();
        private SevenBridgeMatch match;
        private MatchSetupData setup;
        private MatchResultPanel result;
        private SceneLoader loader;
        private TableAppearanceController appearance;
        private bool navigating, rewardSettled, busy;
        private string rewardId;
        private Vector2 lastSize;
        private string lastMessage = "";
        private bool Spectator => setup != null && setup.Spectator;
        private bool Human => match != null && !Spectator && !navigating && !busy && !ModalOpen && match.Turn == 0 && !AudioSettingsPanel.IsOpen &&
            (match.Phase == BridgePhase.Draw || match.Phase == BridgePhase.Play);
        private int SeatAt(int slot) => Spectator ? perspective.SeatAt(slot) : slot;
        private string Name(int actor) => setup.Characters[actor].DisplayName;
        public bool IsConfigured => seats != null && seats.Length == SevenBridgeMatch.SeatCount && seats.All(s => s != null && s.IsConfigured) &&
            hand != null && hand.IsConfigured && discard != null && discard.IsConfigured &&
            new[] { roundText, phaseText, messageText, stockText, handText }.All(t => t != null) &&
            new[] { draw, meld, drop, clear, next, back, pause, step, speed, view }.All(b => b != null);

        private IEnumerator Start()
        {
            // オンライン時はソロ用の試合・報酬・入力初期化を行わない。
            if(Game.Online.OnlineTurnTable.TryEnter(this,Framework.Network.Integrations.Mirror.LobbyGameKind.SevenBridge,roundText,null,hand!=null?hand.CardPrefab:null,
                (r,onlineSeats)=>Game.Online.OnlineTurnSession.Create(Framework.Network.Integrations.Mirror.LobbyGameKind.SevenBridge,onlineSeats,
                    new SevenBridgeMatch(r.Rounds,r.Joker,maxMoves,winPoints,characters:Game.Online.OnlineTurnSession.Characters(onlineSeats),abilityRules:abilityRules,
                    abilities:r.Abilities,scaleInterval:matchUseBonusInterval,scaleBonus:matchUseBonus,enableBonds:r.Bonds,bondRules:bondRules)),rewardPolicy,enableCoinRewards,backgroundMusicId,new Game.Online.OnlineTurnSceneView(roundText,phaseText,messageText,seats,hand,discard,stockText,handText,new[]{draw,meld,drop,clear,next,pause,step,speed,view},back,cutinPlayer)))yield break;

            if (!IsConfigured) { Debug.LogError("セブンブリッジのUI参照が不足しています。", this); yield break; }
            appearance = GetComponent<TableAppearanceController>();
            draw.onClick.AddListener(() => { if (Human) Act(() => match.Draw(0), drawSoundId); });
            meld.onClick.AddListener(() => { if (Human) Act(() => match.Meld(0, selected), playSoundId); });
            drop.onClick.AddListener(() => { if (Human && selected.Count == 1) Act(() => match.Drop(0, selected.First()), playSoundId); });
            clear.onClick.AddListener(() => { selected.Clear(); RefreshSelection(); });
            next.onClick.AddListener(Advance);
            back.onClick.AddListener(() => Navigate(false, false));
            pause.onClick.AddListener(() => { if (Spectator && !busy && !navigating) { playback.Paused = !playback.Paused; RefreshControls(); } });
            step.onClick.AddListener(() => { if (Spectator && !busy && playback.Paused) AutoStep(); });
            speed.onClick.AddListener(() => { if (busy || navigating) return; playback.Speed = playback.Speed < 2 ? 2 : playback.Speed < 4 ? 4 : 1; RefreshControls(); });
            view.onClick.AddListener(() => { if (Spectator && !busy && !navigating) { perspective.Next(); Refresh(); if (match.Winner >= 0 && match.Phase == BridgePhase.RoundResult) SeatView(match.Winner).StartWinnerGlow(winnerColor, winnerGlowSeconds); } });
            hand.CardClicked += SelectCard;
            while (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading) yield return null;
            setup = MatchSetupData.Pending;
            if (setup == null || setup.Game != MatchGameKind.SevenBridge || setup.ScenePath != gameObject.scene.path ||
                setup.Characters == null || setup.Characters.Length != SevenBridgeMatch.SeatCount || setup.Characters.Any(c => c == null))
            {
                setup = null; messageText.text = "対戦準備画面から開始してください。";
                foreach (var b in new[] { draw, meld, drop, clear, next, pause, step, speed, view }) b.interactable = false;
                yield break;
            }
            MatchSetupData.Pending = null;
            InitializePresentation(); InitializeAbilityUI();
            StartMatch();
            if(!Spectator)
                Framework.Customization.MatchStampPanel.Create(this,roundText,(RectTransform)seats[0].transform,
                    ()=>!Spectator&&match!=null&&match.Phase!=BridgePhase.Finished&&!navigating&&!rewardSettled,
                    ()=>!busy&&!ModalOpen);
        }
        private void StartMatch()
        {
            if (result != null) result.Hide();
            match = new SevenBridgeMatch(setup.Rounds, setup.Joker, maxMoves, winPoints, characters:setup.Characters.Select(c=>c.CharacterId).ToArray(), abilityRules:abilityRules, abilities:setup.BridgeAbilities, scaleInterval:matchUseBonusInterval, scaleBonus:matchUseBonus, enableBonds:setup.BridgeBonds,bondRules:bondRules);
            BeginStatistics();
            rewardId = Guid.NewGuid().ToString("N"); rewardSettled = false;
            selected.Clear(); perspective.Reset(); playback.Paused = false; playback.Speed = 1;
            var audio = AudioManager.Instance;
            if (audio != null && !audio.PlayEquippedMatchBgm() && !audio.PlayBgm(backgroundMusicId)) audio.PlayBgm(fallbackMusicId);
            lastMessage = match.Message; StartCoroutine(PresentDeal());
        }
        private void Update()
        {
            if (match == null || navigating || busy || ModalOpen) return;
            var rect = (RectTransform)transform;
            if (rect.rect.size != lastSize) FitCards();
            if (AudioSettingsPanel.IsOpen || !playback.Ready(Time.unscaledTime)) return;
            if (Spectator || (match.Phase != BridgePhase.RoundResult && match.Turn != 0)) AutoStep();
        }
        private void Delay() => playback.Delay(Time.unscaledTime, match.Phase == BridgePhase.RoundResult ? resultSeconds : cpuThinkSeconds);
        private void AutoStep()
        {
            if (match == null || navigating || busy || ModalOpen || AudioSettingsPanel.IsOpen || match.Phase == BridgePhase.Finished) return;
            if (match.Phase == BridgePhase.RoundResult) { if (Spectator) Advance(); return; }
            if (!Spectator && match.Turn == 0) return;
            Act(match.StepCpu, match.Phase == BridgePhase.Draw ? drawSoundId : playSoundId);
        }
        private void Act(Func<bool> action, string sound)
        {
            if (busy || navigating || ModalOpen || AudioSettingsPanel.IsOpen || match == null) return;
            StartCoroutine(PresentAction(action, sound));
        }
        private void Advance()
        {
            if (match == null || navigating || busy || ModalOpen || AudioSettingsPanel.IsOpen || !match.Advance()) return;
            selected.Clear();
            if (match.Phase == BridgePhase.Finished) { Refresh(); ShowResult(); return; }
            lastMessage = match.Message; StartCoroutine(PresentDeal());
        }
        private void SelectCard(CardView card)
        {
            if (!Human || match.Phase != BridgePhase.Play || !card.Card.IsValid) return;
            int id = card.Card.Id;
            if (!selected.Add(id)) selected.Remove(id);
            RefreshSelection();
        }
        private void AttachTo(int actor, int index)
        {
            if (!Human || selected.Count != 1 || !match.CanAttach(0, selected.First(), actor, index)) return;
            Act(() => match.Attach(0, selected.First(), actor, index), playSoundId);
        }
        private void Refresh()
        {
            bool settled = match.Phase == BridgePhase.RoundResult || match.Phase == BridgePhase.Finished;
            roundText.text = "セブンブリッジ / 第" + match.Round + "局 / " + match.MaxRounds;
            phaseText.text = settled ? (match.Winner < 0 ? "流局" : Name(match.Winner) + " が上がり！") :
                Name(match.Turn) + " の手番 / " + (match.Phase == BridgePhase.Draw ? "山札を引く" : "公開・付け札・捨て札");
            messageText.text = lastMessage; stockText.text = "山札 " + match.StockCount + "枚";
            int focus = SeatAt(0);
            handText.text = Name(focus) + (Spectator ? "（視点）" : "（あなた）") + " / 手札 " + match.Seats[focus].Hand.Count + "枚";
            for (int slot = 0; slot < seats.Length; slot++)
            {
                int actor = SeatAt(slot);
                seats[slot].Render(setup.Characters[actor], match.Seats[actor], !settled && actor == match.Turn,
                    settled && actor == match.Winner, Spectator && actor == focus, appearance, index => AttachTo(actor, index), match.AbilityStatus(actor),match.IsBlackened(actor));
                seats[slot].PresentLocalTitle(!Spectator && actor==0);
            }
            hand.ShowCards(match.Seats[focus].Hand, true, Human && match.Phase == BridgePhase.Play);
            discard.ShowCards(match.Discard.Count == 0 ? Array.Empty<CardData>() : new[] { match.Discard.Last() }, true, false);
            FitCards(); RefreshSelection();
        }
        private void RefreshSelection()
        {
            for (int i = 0; i < hand.Count; i++)
            {
                var card = hand.GetCardView(i);
                bool active = selected.Contains(card.Card.Id);
                if (card.IsSelected != active) card.SetSelected(active);
            }
            bool can = Human && match.Phase == BridgePhase.Play && selected.Count == 1;
            for (int slot = 0; slot < seats.Length; slot++)
            {
                int actor = SeatAt(slot);
                seats[slot].SetAttachable(index => can && match.CanAttach(0, selected.First(), actor, index));
            }
            RefreshHints();
            RefreshControls();
        }
        private void RefreshControls()
        {
            if (match == null) return;
            bool play = match.Phase == BridgePhase.Play, roundEnd = match.Phase == BridgePhase.RoundResult;
            bool human = Human;
            Set(draw, !Spectator, human && match.Phase == BridgePhase.Draw, "山札を引く");
            Set(meld, !Spectator, human && play && match.CanMeld(0, selected), "組を公開");
            Set(drop, !Spectator, human && play && selected.Count == 1 && match.CanDrop(0,selected.First()), "1枚捨てる");
            Set(clear, !Spectator, human && play && selected.Count > 0, "選択解除");
            Set(next, roundEnd, !navigating && !busy, match.IsLastRound ? "最終結果" : "次の局");
            Set(pause, Spectator, !navigating && !busy, playback.Paused ? "再生" : "一時停止");
            Set(step, Spectator, playback.Paused && !navigating && !busy && match.Phase != BridgePhase.Finished, "1手進める");
            Set(speed, Spectator, !navigating && !busy, "速度 ×" + playback.Speed);
            Set(view, Spectator, !navigating && !busy, "視点変更");
            back.interactable = !navigating && !busy;
            if (settingsButton != null) settingsButton.interactable = !navigating && !busy;
            RefreshAbilityControls();
        }
        private static void Set(Button button, bool visible, bool usable, string caption)
        {
            button.gameObject.SetActive(visible); button.interactable = usable;
            var label = button.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = caption;
        }
        private void Focus()
        {
            if (EventSystem.current == null || AudioSettingsPanel.IsOpen || match.Phase == BridgePhase.Finished) return;
            var b = new[] { next, draw, meld, drop, pause, abilityButton, bondButton }.FirstOrDefault(x => x != null && x.gameObject.activeInHierarchy && x.IsInteractable());
            if (b != null) { EventSystem.current.SetSelectedGameObject(b.gameObject); return; }
            if (Human && match.Phase == BridgePhase.Play && hand.Count > 0)
            {
                var target = hand.GetCardView(0).GetComponentInChildren<Selectable>();
                if (target != null) EventSystem.current.SetSelectedGameObject(target.gameObject);
            }
        }
        private void FitCards()
        {
            Canvas.ForceUpdateCanvases();
            FitHand(hand, 112f); FitHand(discard, 82f); foreach (var seat in seats) seat.FitCards(); lastSize = ((RectTransform)transform).rect.size;
        }
        /// <summary>既存のカード比率を維持して、表示領域に収める。</summary>
        public static void FitHand(CardHandView target, float maxWidth)
        {
            if (target.Count == 0) return;
            var rect = (RectTransform)target.transform;
            var group = target.GetComponent<HorizontalLayoutGroup>();
            float gap = group != null ? group.spacing : 0;
            float w = Mathf.Max(1, Mathf.Min(maxWidth, rect.rect.height * 112f / 156f, (rect.rect.width - gap * (target.Count - 1)) / target.Count));
            for (int i = 0; i < target.Count; i++)
            {
                var card = target.GetCardView(i);
                var e = card.GetComponent<LayoutElement>() ?? card.gameObject.AddComponent<LayoutElement>();
                e.ignoreLayout = false; e.layoutPriority = 100; e.minWidth = e.preferredWidth = w;
                e.minHeight = e.preferredHeight = w * 156f / 112f; e.flexibleWidth = e.flexibleHeight = 0;
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
        }
        private static void Sound(params string[] ids)
        {
            var audio = AudioManager.Instance;
            if (audio == null) return;
            foreach (var id in ids)
                if (!string.IsNullOrEmpty(id) && audio.HasSound(id)) { audio.PlaySe(id); return; }
        }
        /// <summary>順位報酬を1度だけ保存。試合内のおやつ点をコインに直接変換しない。</summary>
        private void ShowResult()
        {
            if (rewardSettled) return;
            rewardSettled = true;
            int[] order = Enumerable.Range(0, SevenBridgeMatch.SeatCount).OrderByDescending(i => match.Seats[i].Points).ThenBy(i=>match.Seats[i].RemainingTotal).ToArray();
            var entries = new MatchResultEntry[order.Length];
            int rank = 1, humanRank = 1;
            for (int i = 0; i < order.Length; i++)
            {
                int actor = order[i];
                if (i > 0 && (match.Seats[actor].Points != match.Seats[order[i - 1]].Points || match.Seats[actor].RemainingTotal != match.Seats[order[i-1]].RemainingTotal)) rank = i + 1;
                if (actor == 0) humanRank = rank;
                var character = setup.Characters[actor];
                var style = character.EquippedAppearance;
                entries[i] = new MatchResultEntry(rank, character.DisplayName+" / 残"+match.Seats[actor].RemainingTotal+"枚", match.Seats[actor].Points,
                    style != null ? style.NormalIcon : null, style, !Spectator && actor == 0);
            }
            var facts=AchievementMatchFacts.Create(match.Round,match.MaxRounds,match.Seats.Select(s=>s.Points).ToArray(),
                setup.Characters.Select(c=>c.CharacterId).ToArray(),!setup.BridgeAbilities&&!setup.BridgeBonds,setup.Joker,
                winners:order.Where((actor,index)=>entries[index].Rank==1).ToArray());
            if(Spectator)AchievementMatchFacts.RecordSpectated(rewardId,AchievementGame.SevenBridge,match.Round,facts.Scores,facts.Characters,facts.Winners);
            int coins = 0; long balance = 0; bool saved = false;
            string message = Spectator ? "観戦実績のみ / 通常報酬なし" : "コイン報酬なし";
            if (!Spectator && enableCoinRewards)
            {
                var policy = rewardPolicy; bool temporary = policy == null;
                if (temporary) policy = ScriptableObject.CreateInstance<MatchRewardPolicy>();
                try
                {
                    coins = policy.Calculate(humanRank, SevenBridgeMatch.SeatCount, match.Round);
                    balance = CoinWallet.Claim(rewardId, coins, setup.Characters[0].CharacterId, humanRank, match.Round, match.Seats[0].Points, AchievementGame.SevenBridge, facts);
                    saved = true;
                }
                catch (Exception e) { coins = 0; message = "報酬保存失敗"; Debug.LogException(e, this); }
                finally { if (temporary) Destroy(policy); }
            }
            if (result == null) result = MatchResultPanel.Create(transform, roundText.font);
            result.ConfigureCoinMotion(coinRewardMotion);
            result.Show(entries, match.Round, match.MaxRounds, coins, balance, saved, message,
                StartMatch, () => Navigate(true, false), () => Navigate(false, true), () => Navigate(false, false));
        }

        private void Navigate(bool title, bool characters)
        {
            if (navigating || busy || ModalOpen || AudioSettingsPanel.IsOpen) return;
            string path = title ? titleScenePath : setup != null ? setup.SetupScenePath : "Assets/Scenes/MatchSetup.unity";
            if (!Application.CanStreamedLevelBeLoaded(path)) { messageText.text = "Scene List未登録：" + path; return; }
            loader = SceneLoader.Instance;
            if (loader != null && loader.IsLoading) return;
            if (!title && setup != null) { MatchSetupData.Returning = setup; MatchSetupData.ReturnToCharacters = characters; }
            navigating = true;
            if (match != null) RefreshControls();
            try
            {
                if (loader != null)
                { loader.LoadingFailed += LoadFailed; if (!loader.LoadScene(path)) LoadFailed(path); }
                else if (SceneManager.LoadSceneAsync(path) == null) LoadFailed(path);
            }
            catch (Exception e) { LoadFailed(path); Debug.LogException(e, this); }
        }

        private void LoadFailed(string path)
        {
            if (loader != null) loader.LoadingFailed -= LoadFailed;
            MatchSetupData.Returning = null; MatchSetupData.ReturnToCharacters = false; navigating = false;
            messageText.text = "遷移失敗：" + path; if (match != null) RefreshControls();
        }

        private void OnDestroy()
        {
            if (loader != null) loader.LoadingFailed -= LoadFailed;
            if (hand != null) hand.CardClicked -= SelectCard;
            DisposePresentation();
        }
    }
}
