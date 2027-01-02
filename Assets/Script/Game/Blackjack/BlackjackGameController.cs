using Framework.Achievements;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using Framework.Audio;
using Framework.Match;
using Framework.Match.UI;
using Framework.SceneManagement;
using Game.Match;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.Blackjack
{
    /// <summary>通常BJの対戦モデルを既存カード・ローダー・観戦・リザルトと接続する。</summary>
    public sealed partial class BlackjackGameController : MonoBehaviour
    {
        [Header("卓UI")]
        [SerializeField] private BlackjackSeatView[] seats;
        [SerializeField] private TMP_Text roundText, phaseText, messageText;
        [SerializeField] private RectTransform deckOrigin;
        [SerializeField] private Button[] bets;
        [SerializeField] private Button hit, stand, next, back, pause, step, speed, view;
        [SerializeField] private string titleScenePath = "Assets/Scenes/Title.unity";
        [Header("ルール調整")]
        [SerializeField] private int[] betChoices = { 2, 4, 6 };
        [Header("演出")]
        [SerializeField, Min(0f)] private float dealSeconds = .17f;
        [SerializeField, Min(0f)] private float cpuThinkSeconds = .55f;
        [SerializeField, Min(0f)] private float revealSeconds = .28f;
        [SerializeField, Min(0f)] private float roundResultSeconds = 2f;
        [SerializeField] private string backgroundMusicId = "bgm.blackjack", fallbackMusicId = "bgm.poker";
        [SerializeField] private string dealSoundId = "se.blackjack.deal", hitSoundId = "se.blackjack.hit",
            standSoundId = "se.blackjack.stand", betSoundId = "se.blackjack.bet", revealSoundId = "se.blackjack.reveal",
            roundSoundId = "se.blackjack.round.end", naturalSoundId = "se.blackjack.natural", bustSoundId = "se.blackjack.bust";
        [Header("報酬")]
        [SerializeField] private bool enableCoinRewards = true;
        [SerializeField] private MatchRewardPolicy rewardPolicy;
        [SerializeField] private CoinRewardMotionSettings coinRewardMotion = new CoinRewardMotionSettings();
        [Header("観戦")]
        [SerializeField] private bool spectatorStartPaused;
        private readonly SpectatorPerspective perspective = new SpectatorPerspective(BlackjackMatch.SeatCount);
        private readonly MatchPlaybackController playback = new MatchPlaybackController();
        private BlackjackMatch match;
        private MatchSetupData setup;
        private MatchResultPanel result;
        private SceneLoader loader;
        private bool busy, navigating, ready, rewardSettled;
        private bool spectator => setup != null && setup.Spectator;
        private string rewardId;
        private Vector2 lastSize;
        private int[] currentBets = Array.Empty<int>();
        private bool HumanTurn => ready && !spectator && !busy && !navigating && match != null &&
            match.Turn == 0 && !AudioSettingsPanel.IsOpen && !ModalOpen;
        private int SeatAt(int slot) => spectator ? perspective.SeatAt(slot) : slot;
        private BlackjackSeatView View(int actor) => seats[spectator ? perspective.SlotOf(actor) : actor];
        private string Name(int actor) => setup.Characters[actor].DisplayName;

        public bool IsConfigured => seats != null && seats.Length == BlackjackMatch.SeatCount &&
            seats.All(s => s != null && s.IsConfigured) && bets != null && bets.Length == 3 && bets.All(b => b != null) &&
            roundText != null && phaseText != null && messageText != null && deckOrigin != null &&
            new[] { hit, stand, next, back, pause, step, speed, view }.All(b => b != null);

        private IEnumerator Start()
        {
            // オンライン時はソロ用の試合・報酬・入力初期化を行わない。
            if(Game.Online.OnlineTurnTable.TryEnter(this,Framework.Network.Integrations.Mirror.LobbyGameKind.Blackjack,roundText,null,null,
                (r,onlineSeats)=>Game.Online.OnlineTurnSession.Create(Framework.Network.Integrations.Mirror.LobbyGameKind.Blackjack,onlineSeats,
                    new BlackjackMatch(new BlackjackRules{Rounds=r.Rounds,InitialPoints=r.InitialPoints,FirstDealer=4,BetChoices=betChoices,
                    RandomDealerEachRound=r.RandomDealer,Double=r.Double,Split=r.Split,Surrender=r.Surrender,Insurance=r.Insurance,Abilities=r.Abilities},
                    characterIds:Game.Online.OnlineTurnSession.Characters(onlineSeats),customRules:abilityRules,scaleRounds:abilityScaleRounds,scaleBonus:abilityScaleBonus)),rewardPolicy,enableCoinRewards,backgroundMusicId,new Game.Online.OnlineTurnSceneView(roundText,phaseText,messageText,seats,deckOrigin,(bets??Array.Empty<Button>()).Concat(new[]{hit,stand,next,pause,step,speed,view,doubleDown,split,surrender,ability,insurance,insuranceSkip}).ToArray(),back,cutinPlayer,dealSeconds)))yield break;

            if (!IsConfigured) { Debug.LogError("BJのUI参照が不足しています。", this); yield break; }
            InitializeExtraControls();
            for (int i = 0; i < bets.Length; i++)
            {
                int slot = i; bets[i].onClick.AddListener(() =>
                {
                    if (HumanTurn && slot < currentBets.Length) StartCoroutine(Act(() => match.Bet(0, currentBets[slot]), "賭け点を予約", betSoundId));
                });
            }
            hit.onClick.AddListener(() => { if (HumanTurn) StartCoroutine(Act(() => match.Hit(0), "HIT", hitSoundId)); });
            stand.onClick.AddListener(() => { if (HumanTurn) StartCoroutine(Act(() => match.Stand(0), "STAND", standSoundId)); });
            next.onClick.AddListener(Advance);
            back.onClick.AddListener(() => Navigate(false, false));
            pause.onClick.AddListener(() => { if (spectator && !busy && !navigating) { playback.Paused = !playback.Paused; Refresh(); } });
            step.onClick.AddListener(() => { if (spectator && playback.Paused && CanProgress()) AutoStep(); });
            speed.onClick.AddListener(() => { playback.Speed = playback.Speed < 2 ? 2 : playback.Speed < 4 ? 4 : 1; Refresh(); });
            view.onClick.AddListener(() => { if (spectator && !busy && !navigating) { perspective.Next(); Refresh(); } });

            // ロード画面が消えてから配札・SEを開始する。
            while (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading) yield return null;
            setup = MatchSetupData.Pending;
            if (setup == null || setup.Game != MatchGameKind.Blackjack || setup.ScenePath != gameObject.scene.path ||
                setup.Characters == null || setup.Characters.Length != BlackjackMatch.SeatCount ||
                setup.Characters.Any(c => c == null) || setup.Characters.Select(c => c.CharacterId).Distinct().Count() != BlackjackMatch.SeatCount)
            { setup = null; messageText.text = "対戦準備画面からBJを開始してください。"; DisableControls(); yield break; }
            MatchSetupData.Pending = null; ready = true; StartMatch();
            if(!spectator)
                Framework.Customization.MatchStampPanel.Create(this,roundText,(RectTransform)seats[0].transform,
                    ()=>ready&&!spectator&&match!=null&&match.Phase!=BlackjackPhase.Finished&&!navigating&&!rewardSettled,
                    ()=>!busy&&!ModalOpen);
        }

        private void StartMatch()
        {
            if (result != null) result.Hide();
            match = new BlackjackMatch(new BlackjackRules { Rounds = setup.Rounds, InitialPoints = setup.BlackjackInitialPoints,
                FirstDealer = setup.BlackjackFirstDealer, BetChoices = betChoices,
                RandomDealerEachRound = setup.BlackjackRandomDealer, Double = setup.BlackjackDouble, Split = setup.BlackjackSplit,
                Surrender = setup.BlackjackSurrender, Insurance = setup.BlackjackInsurance, Abilities = setup.BlackjackAbilities },
                characterIds:setup.Characters.Select(c=>c.CharacterId).ToArray(),customRules:abilityRules,
                scaleRounds:abilityScaleRounds,scaleBonus:abilityScaleBonus);
            BeginStatistics();
            rewardId = Guid.NewGuid().ToString("N"); rewardSettled = false;
            busy = false; perspective.Reset(); playback.Speed = 1f; playback.Paused = spectator && spectatorStartPaused;
            var audio = AudioManager.Instance;
            if (audio != null && !audio.PlayEquippedMatchBgm() && !audio.PlayBgm(backgroundMusicId)) audio.PlayBgm(fallbackMusicId);
            messageText.text = Name(match.Dealer) + " がディーラーです。";
            Refresh(); Delay(); FocusAction();
        }

        private bool CanProgress() => ready && !busy && !navigating && match != null &&
            match.Phase != BlackjackPhase.Finished && !AudioSettingsPanel.IsOpen && !ModalOpen;

        private void Update()
        {
            if (ready)
            {
                var rect = transform as RectTransform;
                if (rect != null && rect.rect.size != lastSize) FitCards();
            }
            if (!CanProgress() || !playback.Ready(Time.unscaledTime)) return;
            if (match.Phase == BlackjackPhase.Dealing || spectator ||
                match.Phase != BlackjackPhase.RoundResult && match.Turn != 0) AutoStep();
        }

        private void Delay() => playback.Delay(Time.unscaledTime,
            match.Phase == BlackjackPhase.RoundResult ? roundResultSeconds : cpuThinkSeconds);

        private void AutoStep()
        {
            if (!CanProgress()) return;
            if (match.Phase == BlackjackPhase.RoundResult) { if (spectator) Advance(); return; }
            if (match.Phase == BlackjackPhase.Dealing)
            { StartCoroutine(Act(() => match.DealNext(out _), "配札", dealSoundId)); return; }
            if (!spectator && match.Turn == 0) return;
            var phase = match.Phase;
            StartCoroutine(Act(() => match.StepCpu(), phase == BlackjackPhase.Betting ? "賭け点を予約" : phase == BlackjackPhase.Insurance ? "保険を選択" : "CPUの操作",
                phase == BlackjackPhase.Betting ? betSoundId : null));
        }

        /// <summary>モデルを先に確定し、配札/ヒットを1枚ずつ描画。演出中の再入力を防ぐ。</summary>
        private IEnumerator Act(Func<bool> action, string description, string sound)
        {
            if (!CanProgress()) yield break;
            busy = true;
            int actor = match.Phase == BlackjackPhase.Dealing ? match.NextDealSeat : match.Turn;
            bool wasRevealed = match.DealerRevealed;
            var previousNatural=VisibleStateHands(wasRevealed,h=>h.Natural);
            var previousBust=VisibleStateHands(wasRevealed,h=>h.State==BlackjackHandState.Bust);
            var before=new HashSet<int>(match.Seats.SelectMany(s=>s.Hands).SelectMany(h=>h.Hand).Select(c=>c.Id));
            var oldPositions=CapturePublicCardPositions(wasRevealed);
            bool accepted=action();
            if(!accepted){busy=false;Refresh();Delay();yield break;}
            var newlyDrawn=new List<(int seat,int hand,int card)>();
            for(int i=0;i<match.Seats.Count;i++)for(int j=0;j<match.Seats[i].Hands.Count;j++)
                for(int k=0;k<match.Seats[i].Hands[j].Hand.Count;k++)
                    if(!before.Contains(match.Seats[i].Hands[j].Hand[k].Id))newlyDrawn.Add((i,j,k));
            var moved=FindMovedCards(oldPositions,wasRevealed);
            bool drew=newlyDrawn.Count>0;
            bool revealNow=!wasRevealed&&match.DealerRevealed;
            messageText.text=actor>=0?Name(actor)+" / "+(description=="CPUの操作"?drew?"カード操作":"対戦操作":description):description;
            if(!string.IsNullOrEmpty(sound))Sound(sound,drew?"se.card.select":null);
            else if(drew)Sound(hitSoundId,"se.card.select");
            Refresh(revealNow, true);
            foreach(var item in newlyDrawn)View(item.seat).HandAt(item.hand)?.SetDealVisibility(item.card,false);
            Canvas.ForceUpdateCanvases();
            if(moved.Count>0)
            {
                float moveDuration=transferSeconds/Mathf.Max(.1f,playback.Speed);
                if(!drew)Sound("se.card.select");
                foreach(var item in moved)
                    View(item.seat).HandAt(item.hand)?.SlideDealCard(item.card,item.origin,moveDuration,Ease.OutCubic);
                if(moveDuration>0f)yield return new WaitForSecondsRealtime(moveDuration);
            }
            foreach(var item in newlyDrawn)
            {
                var hand=View(item.seat).HandAt(item.hand);
                if(hand==null)continue;
                float duration=dealSeconds/Mathf.Max(.1f,playback.Speed);
                hand.SlideDealCard(item.card,deckOrigin.position,duration,Ease.OutCubic);
                if(duration>0f)yield return new WaitForSecondsRealtime(duration);
            }
            if (revealNow)
            {
                // 最後の配札/ヒットが収まってからディーラーの伏せ札を公開する。
                Refresh();
                Sound(revealSoundId, "se.card.select");
                messageText.text = Name(match.Dealer) + " の伏せ札公開";
                if (revealSeconds > 0f) yield return new WaitForSecondsRealtime(revealSeconds / Mathf.Max(.1f, playback.Speed));
            }
            // 配札・交換と伏せ札公開が完了してから、共通能力カットインと状態演出を再生。
            Refresh();
            yield return PresentAbilityNotices();
            yield return PresentHandStates(previousNatural,previousBust);
            if(match.Phase==BlackjackPhase.RoundResult)
            {
                // 配札途中・スプリット後の21ではなく、確定したナチュラルBJを記録する。
                if (!spectator && enableCoinRewards && match.Seats[0].Hands.Any(h => h.Natural))
                    AchievementService.Record(rewardId + ":natural:" + match.Round, AchievementGame.Blackjack,
                        AchievementEvent.BlackjackNatural, setup.Characters[0].CharacterId);
                Sound(roundSoundId);RecordRound();
            }
            busy=false;Refresh();Delay();FocusAction();
            if(!spectator&&actor==0&&!string.IsNullOrEmpty(match.PrivateReport(0)))OpenAbility(0);
        }

        private void Advance()
        {
            if (!CanProgress() || match.Phase != BlackjackPhase.RoundResult || !match.Advance()) return;
            if (match.Phase == BlackjackPhase.Finished) ShowResult();
            else
            {
                messageText.text = Name(match.Dealer) + " がディーラーです。";
                Refresh(); Delay(); FocusAction();
            }
        }

        private void Refresh(bool concealDealer = false, bool deferPresentation = false)
        {
            if (match == null) return;
            roundText.text = "BLACK JACK  /  第" + match.Round + "局 / " + match.MaxRounds;
            phaseText.text = match.Phase == BlackjackPhase.Betting ? "賭け点を選択" :
                match.Phase == BlackjackPhase.Dealing ? "配札中" :
                match.Phase == BlackjackPhase.Insurance ? "保険の選択" :
                match.Phase == BlackjackPhase.Player ? "プレイヤーの手番" :
                match.Phase == BlackjackPhase.Dealer ? "ディーラーの手番（17以上でSTAND）" : "局結果";
            if (match.Turn >= 0) phaseText.text += "  /  " + Name(match.Turn);
            for (int slot = 0; slot < seats.Length; slot++)
            {
                int actor = SeatAt(slot);
                seats[slot].Render(setup.Characters[actor], match.Seats[actor], actor == match.Dealer,
                    match.Turn == actor, actor != match.Dealer || match.DealerRevealed && !concealDealer,
                    match.IsRoundComplete, !spectator && actor == 0, spectator && slot == 0,
                    match.AbilitiesEnabled ? match.AbilityStatus(actor) : "",TwinIcon(actor),TwinSuffix(actor),deferPresentation);
            }
            FitCards();
            currentBets = match.Phase == BlackjackPhase.Betting && HumanTurn ? match.LegalBets() : Array.Empty<int>();
            for (int i = 0; i < bets.Length; i++)
            {
                Set(bets[i], !spectator && match.Phase == BlackjackPhase.Betting, i < currentBets.Length,
                    i < currentBets.Length ? "賭け " + currentBets[i] : "―");
            }
            bool playing = match.Phase == BlackjackPhase.Player || match.Phase == BlackjackPhase.Dealer;
            Set(hit, !spectator && playing, HumanTurn && match.CanHit(0), "HIT");
            Set(stand, !spectator && playing, HumanTurn && match.CanStand(0), "STAND");
            RefreshExtraControls(playing);
            Set(next, match.Phase == BlackjackPhase.RoundResult, !busy && !navigating && !ModalOpen,
                match.IsRoundComplete && match.IsLastRound ? "最終結果" : "次の局");
            Set(pause, spectator, !busy && !navigating && !ModalOpen, playback.Paused ? "再生" : "一時停止");
            Set(step, spectator, playback.Paused && !busy && !navigating && !ModalOpen, "1手進める");
            Set(speed, spectator, !busy && !navigating && !ModalOpen, "速度 ×" + playback.Speed);
            Set(view, spectator, !busy && !navigating && !ModalOpen, "視点変更");
            back.interactable = !busy && !navigating && !ModalOpen;
        }

        private void FitCards()
        {
            Canvas.ForceUpdateCanvases();
            foreach (var seat in seats) seat.FitCards();
            var rect = transform as RectTransform;
            if (rect != null) lastSize = rect.rect.size;
        }

        private static void Set(Button button, bool visible, bool usable, string caption)
        {
            button.gameObject.SetActive(visible); button.interactable = usable;
            var label = button.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = caption;
        }

        private void DisableControls()
        {
            foreach (var b in bets.Concat(new[] { hit, stand, next, pause, step, speed, view }).Concat(ExtraButtons())) b.interactable = false;
        }

        private void FocusAction()
        {
            if (EventSystem.current == null || AudioSettingsPanel.IsOpen || ModalOpen) return;
            var selected = EventSystem.current.currentSelectedGameObject;
            var selectedButton = selected != null ? selected.GetComponent<Button>() : null;
            var actions = bets.Concat(new[] { hit, stand, next, pause, step, speed, view }).Concat(ExtraButtons()).ToArray();
            // 新しい手番で操作が可能になったときは、戻るボタンではなく対戦操作へフォーカスする。
            if (selectedButton != null && actions.Contains(selectedButton) &&
                selected.activeInHierarchy && selectedButton.IsInteractable()) return;
            var target = actions.Concat(new[] { back })
                .FirstOrDefault(b => b.gameObject.activeInHierarchy && b.IsInteractable());
            if (target != null) EventSystem.current.SetSelectedGameObject(target.gameObject);
        }

        private static void Sound(params string[] ids)
        {
            var audio = AudioManager.Instance;
            if (audio == null) return;
            foreach (string id in ids)
                if (!string.IsNullOrEmpty(id) && audio.HasSound(id)) { audio.PlaySe(id); return; }
        }

        /// <summary>順位報酬を1度だけ保存。試合内のおやつ点をコインに直接変換しない。</summary>
        private void ShowResult()
        {
            if (rewardSettled) return;
            rewardSettled = true;
            int[] order = Enumerable.Range(0, BlackjackMatch.SeatCount).OrderByDescending(i => match.Seats[i].Points).ToArray();
            var entries = new MatchResultEntry[order.Length];
            int rank = 1, humanRank = 1;
            for (int i = 0; i < order.Length; i++)
            {
                int actor = order[i];
                if (i > 0 && match.Seats[actor].Points != match.Seats[order[i - 1]].Points) rank = i + 1;
                if (actor == 0) humanRank = rank;
                var character = setup.Characters[actor];
                var style = character.EquippedAppearance;
                entries[i] = new MatchResultEntry(rank, character.DisplayName, match.Seats[actor].Points,
                    style != null ? style.NormalIcon : null, style, !spectator && actor == 0);
            }
            var facts=AchievementMatchFacts.Create(match.Round,match.MaxRounds,match.Seats.Select(s=>s.Points).ToArray(),
                setup.Characters.Select(c=>c.CharacterId).ToArray(),!match.AbilitiesEnabled,
                match.DoubleEnabled&&match.SplitEnabled&&match.SurrenderEnabled&&match.InsuranceEnabled,setup.BlackjackInitialPoints);
            if(spectator)AchievementMatchFacts.RecordSpectated(rewardId,AchievementGame.Blackjack,match.Round,facts.Scores,facts.Characters,facts.Winners);
            int coins = 0; long balance = 0; bool saved = false;
            string message = spectator ? "観戦実績のみ / 通常報酬なし" : "コイン報酬なし";
            if (!spectator && enableCoinRewards)
            {
                var policy = rewardPolicy; bool temporary = policy == null;
                if (temporary) policy = ScriptableObject.CreateInstance<MatchRewardPolicy>();
                try
                {
                    coins = policy.Calculate(humanRank, BlackjackMatch.SeatCount, match.Round);
                    balance = CoinWallet.Claim(rewardId, coins, setup.Characters[0].CharacterId, humanRank, match.Round, match.Seats[0].Points, AchievementGame.Blackjack, facts);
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
            if (busy || navigating || ModalOpen) return;
            string path = title ? titleScenePath : setup != null ? setup.SetupScenePath : "Assets/Scenes/MatchSetup.unity";
            if (!Application.CanStreamedLevelBeLoaded(path)) { messageText.text = "Scene List未登録：" + path; return; }
            loader = SceneLoader.Instance;
            if (loader != null && loader.IsLoading) return;
            if (!title && setup != null) { MatchSetupData.Returning = setup; MatchSetupData.ReturnToCharacters = characters; }
            navigating = true;
            if (match != null) Refresh();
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
            messageText.text = "遷移失敗：" + path; Refresh();
        }

        private void OnDestroy()
        {
            if (loader != null) loader.LoadingFailed -= LoadFailed;
        }
    }
}
