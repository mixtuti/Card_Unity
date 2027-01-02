using Framework.Achievements;
using System;
using System.Collections;
using System.Linq;
using DG.Tweening;
using Framework.Abilities;
using Framework.Abilities.UI;
using Framework.Audio;
using Framework.Match;
using Framework.Match.UI;
using Framework.SceneManagement;
using Game.Cards;
using Game.Cards.UI;
using Game.Match;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.Seven
{
    /// <summary>7並べのUIと純粋な対戦モデルを接続する。操作中・演出中はCPU自動進行を止める。</summary>
    public sealed partial class SevenGameController : MonoBehaviour
    {
        [Header("卓UI")]
        [SerializeField] private SevenSeatView[] seats;
        [SerializeField] private CardHandView humanHand;
        [SerializeField] private CardHandView[] boardHands;
        [SerializeField] private Button[] boardSlots;
        [SerializeField] private TMP_Text[] placeholders;
        [SerializeField] private TMP_Text roundText, stateText, messageText;
        [SerializeField] private Button play, pass, sort, hint, allHands, next, back;
        [SerializeField] private AbilityCutinPlayer cutinPlayer;
        [SerializeField] private string titleScenePath = "Assets/Scenes/Title.unity";
        [Header("演出")]
        [SerializeField, Min(0f)] private float playSeconds = .18f, dealSeconds = .14f, dealInterval = .025f;
        [SerializeField, Min(0f)] private float cpuThinkSeconds = .6f, roundResultSeconds = 2f, cutinHoldSeconds = .6f;
        [SerializeField] private bool showCutins = true;
        [SerializeField] private Color jokerTargetColor = new Color32(216,183,117,255);
        [Header("報酬")]
        [SerializeField] private bool enableCoinRewards = true;
        [SerializeField] private MatchRewardPolicy rewardPolicy;
        [SerializeField] private CoinRewardMotionSettings coinRewardMotion = new CoinRewardMotionSettings();
        [Header("観戦")]
        [SerializeField] private bool spectatorStartPaused, spectatorStartAllHands;
        private readonly SpectatorPerspective perspective = new SpectatorPerspective(SevenMatch.SeatCount);
        private readonly MatchPlaybackController playback = new MatchPlaybackController();
        private readonly int[] displayed = Enumerable.Repeat(-2,52).ToArray();
        private Color[] slotColors;
        private SevenMatch match;
        private MatchSetupData setup;
        private bool spectator, revealAll, busy, navigating, ready, descending, rewardSettled;
        private int selected = -1;
        private string rewardId;
        private bool resultSaved;
        private int resultCoins;
        private long resultBalance;
        private string rewardMessage;
        private MatchResultPanel result;
        private SceneLoader loader;
        private bool HumanTurn => ready && !spectator && !busy && !navigating && !AbilityMenuOpen && match != null && match.Phase == SevenPhase.Playing && match.Turn == 0 && !AudioSettingsPanel.IsOpen;
        private int Focus => spectator ? perspective.FocusSeat : 0;
        private int SeatAt(int slot) => spectator ? perspective.SeatAt(slot) : slot;
        private SevenSeatView View(int seat) => seats[spectator ? perspective.SlotOf(seat) : seat];
        private string Name(int seat) => setup.Characters[seat].DisplayName;
        public bool IsConfigured => seats != null && seats.Length == 5 && seats.All(x=>x!=null) &&
            humanHand != null && humanHand.IsConfigured && boardHands != null && boardHands.Length == 52 &&
            boardHands.All(x=>x!=null && x.IsConfigured) && boardSlots != null && boardSlots.Length == 52 &&
            boardSlots.All(x=>x!=null) && placeholders != null && placeholders.Length == 52 &&
            placeholders.All(x=>x!=null) && roundText!=null && stateText!=null && messageText!=null &&
            play!=null && pass!=null && sort!=null && hint!=null && allHands!=null && next!=null && back!=null;

        private IEnumerator Start()
        {
            // オンライン時はソロ用の試合・報酬・入力初期化を行わない。
            if(Game.Online.OnlineTurnTable.TryEnter(this,Framework.Network.Integrations.Mirror.LobbyGameKind.Seven,roundText,null,humanHand!=null?humanHand.CardPrefab:null,
                (r,onlineSeats)=>Game.Online.OnlineTurnSession.Create(Framework.Network.Integrations.Mirror.LobbyGameKind.Seven,onlineSeats,
                    new SevenMatch(new SevenRules{Rounds=r.Rounds,PassLimit=r.PassLimit,Joker=r.Joker,Tunnel=r.Tunnel,Abilities=r.Abilities,Bonds=r.Bonds,
                    ScaleEveryRounds=abilityScaleRounds,ScaleBonus=abilityScaleBonus},characterIds:Game.Online.OnlineTurnSession.Characters(onlineSeats),abilityRules:abilityRules,bondRules:bondRules)),rewardPolicy,enableCoinRewards,sevenBgm,new Game.Online.OnlineTurnSceneView(roundText,stateText,messageText,seats,humanHand,boardHands,boardSlots,placeholders,new[]{play,pass,sort,hint,allHands,next},back,cutinPlayer,dealSeconds,dealInterval,playSeconds,ApplyTableLayout)))yield break;

            if (!IsConfigured) { Debug.LogError("7並べのUI参照が不足しています。",this); yield break; }
            ApplyTableLayout();
            slotColors = boardSlots.Select(b=>b.targetGraphic.color).ToArray();
            play.onClick.AddListener(PlayOrPause); pass.onClick.AddListener(PassOrStep);
            sort.onClick.AddListener(SortOrSpeed); hint.onClick.AddListener(HintOrView);
            allHands.onClick.AddListener(()=>{if(spectator)ToggleHands();else OpenAbilityMenu(0);});
            for(int i=0;i<seats.Length;i++){int slot=i;seats[i].BindAbilityInfo(()=>OpenAbilityMenu(SeatAt(slot)));} next.onClick.AddListener(Advance);
            back.onClick.AddListener(()=>Navigate(false,false));
            humanHand.CardClicked += Select;
            for (int i=0;i<52;i++) { int slot=i; boardSlots[i].onClick.AddListener(()=>ChooseJokerSlot(slot)); }
            while (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading) yield return null;
            setup=MatchSetupData.Pending;
            if (setup==null || setup.Game!=MatchGameKind.Seven || setup.ScenePath!=gameObject.scene.path ||
                setup.Characters==null || setup.Characters.Length!=5 || setup.Characters.Any(x=>x==null) ||
                setup.Characters.Select(x=>x.CharacterId).Distinct().Count()!=5)
            { setup=null; messageText.text="対戦準備画面から7並べを開始してください。"; yield break; }
            MatchSetupData.Pending=null;
            spectator=setup.Spectator; ready=true; StartMatch();
            if(!spectator)
                Framework.Customization.MatchStampPanel.Create(this,roundText,(RectTransform)seats[0].transform,
                    ()=>ready&&!spectator&&match!=null&&match.Phase!=SevenPhase.Finished&&!navigating&&!rewardSettled,
                    ()=>!busy&&!AbilityMenuOpen);
        }
        private void StartMatch()
        {
            if (result!=null) result.Hide();
            CloseAbilityMenu(false);
            match=new SevenMatch(new SevenRules { Rounds=setup.Rounds, PassLimit=setup.SevenPassLimit, Joker=setup.Joker, Tunnel=setup.SevenTunnel,
                Abilities=setup.SevenAbilities, Bonds=setup.SevenBonds, ScaleEveryRounds=abilityScaleRounds, ScaleBonus=abilityScaleBonus },
                characterIds:setup.Characters.Select(c=>c.CharacterId).ToArray(), abilityRules:abilityRules, bondRules:bondRules);
            BeginAbilityTracking(); PlaySevenBgm();
            perspective.Reset(); revealAll=spectatorStartAllHands; playback.Paused=spectator && spectatorStartPaused;
            playback.Speed=1f; descending=false; ResetSevenReward();
            StartCoroutine(Deal());
        }
        private void OnDestroy()
        {
            if(humanHand!=null) humanHand.CardClicked-=Select;
            if(loader!=null) loader.LoadingFailed-=LoadFailed;
        }
        private void Update()
        {
            if(!ready || busy || navigating || AbilityMenuOpen || match==null || AudioSettingsPanel.IsOpen) return;
            if(!playback.Ready(Time.unscaledTime)) return;
            if(match.Phase==SevenPhase.RoundResult && spectator) Advance();
            else if(match.Phase==SevenPhase.Playing && (spectator || match.Turn!=0)) StepCpu();
        }
        private void Delay() => playback.Delay(Time.unscaledTime,match.Phase==SevenPhase.RoundResult?roundResultSeconds:cpuThinkSeconds);
        private void StepCpu()
        {
            if(match.Phase!=SevenPhase.Playing || (!spectator && match.Turn==0)) return;
            int actor=match.Turn;
            var ability=match.ChooseCpuAbility(actor);
            if(ability!=null){StartCoroutine(ResolveAbility(actor,ability));return;}
            int id=SevenCpu.Choose(match,actor,out int target);
            StartCoroutine(Resolve(actor,id,target));
        }
        private void Select(CardView view)
        {
            if(!HumanTurn || !match.LegalCards(0).Contains(view.Card.Id)) return;
            selected=selected==view.Card.Id?-1:view.Card.Id;
            for(int i=0;i<humanHand.Count;i++) humanHand.GetCardView(i).SetSelected(humanHand.GetCardView(i).Card.Id==selected);
            Sound("se.card.select"); RefreshButtons();
            if(selected==52)
            {
                messageText.text="ジョーカーを置く黄色のマスを選択してください。";
                var targets=match.JokerTargets();
                if(targets.Length>0&&EventSystem.current!=null) EventSystem.current.SetSelectedGameObject(boardSlots[targets[0]].gameObject);
            }
        }
        private void ChooseJokerSlot(int slot)
        { if(HumanTurn && selected==52 && match.CanPlay(0,52,slot)) StartCoroutine(Resolve(0,52,slot)); }
        private void PlayOrPause()
        {
            if(spectator)
            { if(!busy && !navigating && !AbilityMenuOpen && match!=null && match.Phase!=SevenPhase.Finished){playback.Paused=!playback.Paused;Delay();RefreshButtons();} return; }
            if(HumanTurn && selected==52)
            {
                selected=-1; for(int i=0;i<humanHand.Count;i++) humanHand.GetCardView(i).SetSelected(false);
                messageText.text="手札を選択してください。";RefreshButtons();return;
            }
            if(HumanTurn && selected>=0 && selected!=52 && match.CanPlay(0,selected))
                StartCoroutine(Resolve(0,selected,-1));
        }
        private void PassOrStep()
        {
            if(spectator)
            {
                if(busy||navigating||AbilityMenuOpen||match==null||AudioSettingsPanel.IsOpen) return;
                playback.Paused=true;
                if(match.Phase==SevenPhase.RoundResult) Advance(); else StepCpu();
                RefreshButtons(); return;
            }
            if(HumanTurn) StartCoroutine(Resolve(0,-1,-1));
        }
        private void SortOrSpeed()
        {
            if(busy||match==null||navigating||AbilityMenuOpen) return;
            if(spectator){playback.Speed=playback.Speed>=4?1:playback.Speed*2;Delay();}
            else {descending=!descending; DrawHands();}
            RefreshButtons();
        }
        private void HintOrView()
        {
            if(busy||match==null||navigating||AbilityMenuOpen) return;
            if(spectator){perspective.Next();selected=-1;DrawHands();RefreshLabels();Delay();RefreshButtons();return;}
            if(!HumanTurn) return;
            int id=SevenCpu.Choose(match,0,out _);
            for(int i=0;i<humanHand.Count;i++) if(humanHand.GetCardView(i).Card.Id==id)
            { if(selected!=id) Select(humanHand.GetCardView(i)); EventSystem.current?.SetSelectedGameObject(humanHand.GetCardView(i).gameObject); return; }
            messageText.text="出せるカードがありません。パスしてください。";
        }
        private void ToggleHands()
        { if(spectator&&!busy&&!navigating&&!AbilityMenuOpen&&match!=null){revealAll=!revealAll;DrawHands();RefreshButtons();} }
        private void DrawHands()
        {
            var cards=match.Seats[Focus].CopyHand();
            if(descending) Array.Reverse(cards);
            humanHand.ShowCards(cards,true,HumanTurn);
            for(int i=0;i<humanHand.Count;i++)
            {
                var v=humanHand.GetCardView(i);
                v.SetSelected(v.Card.Id==selected,false);
            }
            for(int slot=1;slot<5;slot++)
            {
                var hand=seats[slot].Preview;
                if(hand==null) continue;
                var seat=match.Seats[SeatAt(slot)];
                if(spectator&&revealAll) hand.ShowCards(seat.CopyHand(),true,false);
                else hand.ShowHiddenCards(Mathf.Min(4,seat.CardCount));
            }
            Canvas.ForceUpdateCanvases(); Fit(humanHand);
            for(int i=1;i<5;i++) Fit(seats[i].Preview);
        }
        private void RefreshBoard()
        {
            for(int i=0;i<52;i++)
            {
                int id=match.Board[i];
                if(displayed[i]==id) continue;
                displayed[i]=id; placeholders[i].gameObject.SetActive(id<0);
                if(id<0) boardHands[i].Clear();
                else boardHands[i].ShowCards(new[]{CardData.FromId(id)},true,false);
                // JOKERの代用位置は下のマス名を常時表示する。
            }
            Canvas.ForceUpdateCanvases();
            for(int i=0;i<52;i++) Fit(boardHands[i], true);
        }
        /// <summary>既存の卓を維持し、カード枠と下部の余白を補正する。</summary>
        private void ApplyTableLayout()
        {
            // 下端に余白を確保し、手札と操作ボタンが重ならないようにする。
            foreach (Button button in new[] { play, pass, sort, hint, allHands, next })
            {
                SetVerticalBounds((RectTransform)button.transform, .025f, .075f);
            }
            SetVerticalBounds((RectTransform)humanHand.transform, .085f, .185f);
            Canvas.ForceUpdateCanvases();

            // 盤面の各マスをカードと同じ112:156の比率にする。
            RectTransform board = boardSlots[0].transform.parent as RectTransform;
            if (board == null || board.rect.width <= 0f || board.rect.height <= 0f) return;
            float width = Mathf.Min(board.rect.width * .070f, board.rect.height * .198f * 112f / 156f);
            float halfWidth = width / board.rect.width * .5f;
            float height = width * 156f / 112f / board.rect.height;
            for (int i = 0; i < boardSlots.Length; i++)
            {
                RectTransform slot = (RectTransform)boardSlots[i].transform;
                float center = .085f + (i % 13) * .073f;
                float top = 1f - (i / 13) * .25f - .009f;
                slot.anchorMin = new Vector2(center - halfWidth, top - height);
                slot.anchorMax = new Vector2(center + halfWidth, top);
                slot.offsetMin = Vector2.zero;
                slot.offsetMax = Vector2.zero;

                RectTransform card = (RectTransform)boardHands[i].transform;
                card.anchorMin = Vector2.zero;
                card.anchorMax = Vector2.one;
                card.offsetMin = Vector2.zero;
                card.offsetMax = Vector2.zero;
                // 代用ジョーカーの位置を判別する座標は枠の下に残す。
                RectTransform coordinate = slot.Find("Coordinate") as RectTransform;
                if (coordinate != null)
                {
                    coordinate.anchorMin = new Vector2(0f, -.18f);
                    coordinate.anchorMax = new Vector2(1f, 0f);
                    coordinate.offsetMin = Vector2.zero;
                    coordinate.offsetMax = Vector2.zero;
                }
            }
            Canvas.ForceUpdateCanvases();
        }

        /// <summary>横方向の設定を保持したまま縦方向の表示範囲を変更する。</summary>
        /// <param name="rect">変更するUIの矩形。</param>
        /// <param name="bottom">下端のアンカー。</param>
        /// <param name="top">上端のアンカー。</param>
        private static void SetVerticalBounds(RectTransform rect, float bottom, float top)
        {
            rect.anchorMin = new Vector2(rect.anchorMin.x, bottom);
            rect.anchorMax = new Vector2(rect.anchorMax.x, top);
            rect.offsetMin = new Vector2(rect.offsetMin.x, 0f);
            rect.offsetMax = new Vector2(rect.offsetMax.x, 0f);
        }

        private static void Fit(CardHandView hand, bool exactSlot = false)
        {
            if(hand==null||hand.Count==0) return;
            var rect=(RectTransform)hand.transform;
            var group=rect.GetComponent<HorizontalLayoutGroup>();
            float gap=group!=null?group.spacing:0;
            float width=Mathf.Max(8,Mathf.Min(rect.rect.height*112f/156f,(rect.rect.width-gap*(hand.Count-1)-(exactSlot ? 0f : 4f))/hand.Count));
            for(int i=0;i<hand.Count;i++)
            {
                var view=hand.GetCardView(i); var e=view.GetComponent<LayoutElement>()??view.gameObject.AddComponent<LayoutElement>();
                e.minWidth=e.preferredWidth=width;e.minHeight=e.preferredHeight=width*156f/112f;
                e.flexibleWidth=e.flexibleHeight=0;
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
        }
        private void RefreshLabels()
        {
            roundText.text="7並べ / "+(spectator?"CPU観戦":"通常対戦")+"  第 "+match.Round+" / "+match.MaxRounds+" 局";
            stateText.text=(match.Phase==SevenPhase.Playing ? Name(match.Turn)+" の手番"+(match.BonusTurn?"（追加）":"") : "局終了")+
                "   配置 "+match.PlacedCount+" / 52   A↔K "+(match.Tunnel?"ON":"OFF")+
                "   パス上限 "+match.PassLimit+"回"+(match.Direction<0?"   逆回り":"");
            for(int i=0;i<5;i++) { int seat=SeatAt(i); seats[i].Render(setup.Characters[seat],match.Seats[seat],match.Phase==SevenPhase.Playing&&match.Turn==seat,match.PassLimit,i==0?(spectator?"（視点）":"（YOU）"):"",match.AbilityRule(seat)!=null?match.AbilityStatus(seat):"",match.Blackened(seat),TwinIcon(seat),TwinSuffix(seat)); seats[i].PresentLocalTitle(!spectator && seat==0); }
        }
        private static void Label(Button b,string text) => b.GetComponentInChildren<TMP_Text>(true).text=text;
        private void RefreshButtons()
        {
            if(match==null) return;
            bool active=!busy&&!navigating&&!AbilityMenuOpen&&match.Phase!=SevenPhase.Finished;
            int[] legal=HumanTurn?match.LegalCards(0):Array.Empty<int>();
            int[] special=HumanTurn?SpecialPlacementCards():Array.Empty<int>();
            for(int i=0;i<humanHand.Count;i++)
            {
                var v=humanHand.GetCardView(i); var b=v.GetComponent<Button>();
                b.interactable=HumanTurn&&legal.Contains(v.Card.Id);
                MarkSpecialCard(v.transform,special.Contains(v.Card.Id));
            }
            int[] jokerTargets=HumanTurn&&selected==52?match.JokerTargets():Array.Empty<int>();
            for(int i=0;i<52;i++)
            {
                bool target=jokerTargets.Contains(i);
                boardSlots[i].interactable=target; boardSlots[i].targetGraphic.color=target?jokerTargetColor:match.IsLocked(match.Turn,i)?lockedSlotColor:slotColors[i];
            }
            allHands.gameObject.SetActive(spectator||setup.SevenAbilities);
            if(spectator)
            {
                Label(play,playback.Paused?"再生":"一時停止"); Label(pass,"1手進む"); Label(sort,"速度 ×"+playback.Speed);
                Label(hint,"視点："+Name(Focus));Label(allHands,"全員手札 "+(revealAll?"ON":"OFF"));
                play.interactable=pass.interactable=sort.interactable=hint.interactable=allHands.interactable=active;
            }
            else
            {
                Label(play,selected==52?"選択取消":"出す");Label(pass,"パス");Label(sort,"並び替え");Label(hint,"候補選択");
                play.interactable=HumanTurn&&selected>=0&&legal.Contains(selected);
                pass.interactable=hint.interactable=HumanTurn;sort.interactable=active;
                Label(allHands,match.AbilityOptions(0).Count>0?"能力 ●":"能力");allHands.interactable=active&&setup.SevenAbilities;
            }
            next.gameObject.SetActive(active&&match.Phase==SevenPhase.RoundResult);
            Label(next,match.Round==match.MaxRounds?"最終結果":"次の局");
            back.interactable=!busy&&!navigating&&!AbilityMenuOpen;
            foreach(var view in seats)view.SetAbilityInfoEnabled(!busy&&!navigating&&!AbilityMenuOpen&&setup.SevenAbilities);
        }
        private IEnumerator Deal()
        {
            busy=true;selected=-1;RefreshBoard();DrawHands();RefreshLabels();RefreshButtons();
            messageText.text="4枚の7を配置しました。";
            var hands=new[]{humanHand,seats[1].Preview,seats[2].Preview,seats[3].Preview,seats[4].Preview};
            foreach(var h in hands) if(h!=null) for(int i=0;i<h.Count;i++) h.SetDealVisibility(i,false);
            for(int i=0;i<hands.Max(h=>h!=null?h.Count:0);i++)
                foreach(var h in hands) if(h!=null&&i<h.Count)
                { h.SlideDealCard(i,boardHands[6].transform.position,dealSeconds,Ease.OutCubic);Sound("se.card.deal");if(dealInterval>0)yield return new WaitForSecondsRealtime(dealInterval); }
            if(dealSeconds>0)yield return new WaitForSecondsRealtime(dealSeconds);
            yield return PresentAbilityNotices();
            messageText.text=Name(match.Turn)+" から開始！";FinishAnimation();
        }
        private IEnumerator Resolve(int actor,int id,int target)
        {
            if(id<0? !match.CanPass(actor):!match.CanPlay(actor,id,target)) yield break;
            busy=true;selected=-1;RefreshButtons();
            int slot=id==52?target:id;
            if(id>=0&&actor==Focus)
            {
                for(int i=0;i<humanHand.Count;i++) if(humanHand.GetCardView(i).Card.Id==id)
                    humanHand.SlideExchangeOut(i,boardHands[slot].transform.position,playSeconds,Ease.InCubic);
                if(playSeconds>0)yield return new WaitForSecondsRealtime(playSeconds);
            }
            if(!(id<0?match.Pass(actor):match.Play(actor,id,target))) {FinishAnimation();yield break;}
            RefreshBoard();DrawHands();RefreshLabels();
            if(id>=0)
            {
                Sound(placeSound,"se.card.play","se.card.select");
                if(actor!=Focus){boardHands[slot].SlideDealCard(0,View(actor).transform.position,playSeconds,Ease.OutCubic);if(playSeconds>0)yield return new WaitForSecondsRealtime(playSeconds);}
                messageText.text=Name(actor)+"："+(id==52?"JOKERを代用":CardData.FromId(slot).RankLabel+CardData.FromId(slot).SuitSymbol+" を配置");
                if(match.LastReplacedJoker) yield return Notice(actor,"ジョーカー回収","実物札で代用マスを置き換えました",false);
                else if(id==52) yield return Notice(actor,"ジョーカー配置","代用位置："+CardData.FromId(slot).RankLabel+CardData.FromId(slot).SuitSymbol,false);
                if(match.LastTunnel) yield return Notice(actor,"A↔Kトンネル","同じマークのAとKを接続",false);
            }
            else {Sound(passSound,"se.card.pass","se.poker.fold","se.card.select");messageText.text=Name(actor)+"：パス";}
            yield return PresentAbilityNotices();
            if(match.LastEliminated)
            {
                // 脱落の直接原因までは断定せず、参加中に他の席が脱落した回数を記録する。
                if (!spectator && enableCoinRewards && actor != 0 && !match.Seats[0].Eliminated && !match.Seats[0].Cleared)
                    AchievementService.Record(rewardId + ":drop:" + match.Round + ":" + actor, AchievementGame.Seven,
                        AchievementEvent.OpponentDropped, setup.Characters[0].CharacterId, "pass");
                yield return Notice(actor,"脱落","パス上限超過・残り札を公開",false);
            }
            if(match.LastCleared) yield return Notice(actor,match.Seats[actor].Rank+"位・上がり！","手札を出し切りました",true);
            CompleteRoundIfNeeded();
            FinishAnimation();
        }
        private IEnumerator Notice(int actor,string title,string detail,bool happy)
        {
            messageText.text=Name(actor)+"："+title+" / "+detail;
            if(!showCutins) yield break;
            var ch=setup.Characters[actor];var style=ch.EquippedAppearance;
            if(cutinPlayer!=null&&cutinPlayer.CanPlay)
            {
                AudioClip clip=ClipFor(happy?finishSound:title=="脱落"?eliminateSound:title=="ジョーカー回収"?jokerReturnSound:title=="ジョーカー配置"?jokerSound:"",happy?"se.poker.win":"se.cutin.ability");
                cutinPlayer.Enqueue(new AbilityCutinRequest(new AbilityActivation(match.Round,"seven:notice",title,actor,detail),Name(actor),
                    Face(actor),actorId:ch.CharacterId,categoryOverride:happy?"上がり":"ルール発動",
                    highlightOverride:happy?(Color)new Color32(255,213,119,255):(Color?)null,soundOverride:clip,holdOverride:cutinHoldSeconds,actorAppearance:style));
                while(cutinPlayer.IsPlaying)yield return null;
            }
            else {Sound(happy?finishSound:title=="脱落"?eliminateSound:"se.cutin.ability",happy?"se.poker.win":"se.cutin.ability");if(cutinHoldSeconds>0)yield return new WaitForSecondsRealtime(cutinHoldSeconds);}
        }
        private void FinishAnimation()
        {
            busy=false;RefreshLabels();RefreshButtons();Delay();
            if(EventSystem.current!=null)
            {
                if(match.Phase==SevenPhase.RoundResult) EventSystem.current.SetSelectedGameObject(next.gameObject);
                else if(HumanTurn)
                { var legal=match.LegalCards(0);var v=Enumerable.Range(0,humanHand.Count).Select(i=>humanHand.GetCardView(i)).FirstOrDefault(x=>legal.Contains(x.Card.Id));EventSystem.current.SetSelectedGameObject(v!=null?v.gameObject:pass.gameObject); }
                else if(spectator) EventSystem.current.SetSelectedGameObject(play.gameObject);
            }
        }
        private static void Sound(params string[] ids)
        {
            var audio=AudioManager.Instance;if(audio==null)return;
            foreach(string id in ids)if(!string.IsNullOrEmpty(id)&&audio.HasSound(id)){audio.PlaySe(id);return;}
        }
        private void Advance()
        {
            if(busy||navigating||AbilityMenuOpen||match==null||!match.Advance())return;
            if(match.Phase==SevenPhase.Finished) ShowResult();else StartCoroutine(Deal());
        }
        private void ShowResult()
        {
            RefreshButtons();int[] order=Enumerable.Range(0,5).OrderByDescending(i=>match.Seats[i].Points).ToArray();
            int rank=1,humanRank=1;
            var entries=new MatchResultEntry[5];
            for(int i=0;i<5;i++)
            {
                int s=order[i];if(i>0&&match.Seats[s].Points!=match.Seats[order[i-1]].Points)rank=i+1;
                if(s==0)humanRank=rank;
                var ch=setup.Characters[s];var style=ch.EquippedAppearance;
                entries[i]=new MatchResultEntry(rank,ch.DisplayName,match.Seats[s].Points,style!=null?style.NormalIcon:null,style,!spectator&&s==0);
            }
            SettleSevenReward(humanRank);
            if(result==null)result=MatchResultPanel.Create(transform,roundText.font);
            result.ConfigureCoinMotion(coinRewardMotion);
            result.Show(entries,match.Round,match.MaxRounds,resultCoins,resultBalance,resultSaved,rewardMessage,
                StartMatch,()=>Navigate(true,false),()=>Navigate(false,true),()=>Navigate(false,false));
        }
        /// <summary>新しい試合にだけ報酬IDを割り当て、表示用の確定結果を初期化する。</summary>
        private void ResetSevenReward()
        {
            rewardId=Guid.NewGuid().ToString("N");
            rewardSettled=resultSaved=false;resultCoins=0;resultBalance=0;rewardMessage="";
        }
        /// <summary>人間の最終報酬を一度だけ保存。アニメーションや再表示では残高を変更しない。</summary>
        private void SettleSevenReward(int humanRank)
        {
            if(rewardSettled||match==null||match.Phase!=SevenPhase.Finished)return;
            rewardSettled=true;
            var facts=AchievementMatchFacts.Create(match.Round,match.MaxRounds,match.Seats.Select(s=>s.Points).ToArray(),
                setup.Characters.Select(c=>c.CharacterId).ToArray(),!setup.SevenAbilities&&!setup.SevenBonds,setup.Joker&&setup.SevenTunnel)
                .Feature("fewPassWin",humanRank==1&&match.PassLimit<=AchievementService.Catalog.SevenFewPassLimit);
            if(spectator)AchievementMatchFacts.RecordSpectated(rewardId,AchievementGame.Seven,match.Round,facts.Scores,facts.Characters,facts.Winners);
            if(spectator||!enableCoinRewards)
            {
                rewardMessage=spectator?"観戦実績のみ / 通常報酬なし":"コイン報酬なし";
                return;
            }
            var policy=rewardPolicy;
            bool temporary=policy==null;
            if(temporary)policy=ScriptableObject.CreateInstance<MatchRewardPolicy>();
            try
            {
                int coins=policy.Calculate(humanRank,SevenMatch.SeatCount,match.Round);
                long balance=CoinWallet.Claim(rewardId,coins,setup.Characters[0].CharacterId,humanRank,match.Round,match.Seats[0].Points, AchievementGame.Seven, facts);
                // Easy Saveが正常終了してからのみ獲得演出に渡す。
                resultCoins=coins;resultBalance=balance;resultSaved=true;rewardMessage="";
            }
            catch(Exception e)
            {
                rewardMessage="報酬保存失敗";Debug.LogException(e,this);
            }
            finally{if(temporary)Destroy(policy);}
        }
        private void Navigate(bool title,bool characters)
        {
            if(busy||navigating||AbilityMenuOpen)return;
            string path=title?titleScenePath:setup!=null?setup.SetupScenePath:"Assets/Scenes/MatchSetup.unity";
            if(!Application.CanStreamedLevelBeLoaded(path)){messageText.text="Scene List未登録："+path;return;}
            loader=SceneLoader.Instance;if(loader!=null&&loader.IsLoading)return;
            if(!title&&setup!=null){MatchSetupData.Returning=setup;MatchSetupData.ReturnToCharacters=characters;}
            navigating=true;try{if(loader!=null){loader.LoadingFailed+=LoadFailed;if(!loader.LoadScene(path))LoadFailed(path);}else if(SceneManager.LoadSceneAsync(path)==null)LoadFailed(path);}
            catch(Exception e){LoadFailed(path);Debug.LogException(e,this);}
        }
        private void LoadFailed(string path)
        {
            if(loader!=null)loader.LoadingFailed-=LoadFailed;
            MatchSetupData.Returning=null;MatchSetupData.ReturnToCharacters=false;navigating=false;
            messageText.text="遷移失敗："+path;RefreshButtons();
        }
    }
}
