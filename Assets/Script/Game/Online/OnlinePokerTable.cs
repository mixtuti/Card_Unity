using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using Framework.Abilities.UI;
using Framework.Abilities;
using Framework.Customization;
using Framework.Match;
using Framework.Audio;
using Framework.Match.UI;
using Framework.SceneManagement;
using Framework.Network.Integrations.Mirror;
using Game.Cards;
using Game.Cards.UI;
using Game.Poker;
using Game.Table.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.Online
{
    /// <summary>既存の卓・カード・演出を通信で確定した状態から表示する。試合判定は一切行わない。</summary>
    [DisallowMultipleComponent]
    public sealed class OnlinePokerTable : MonoBehaviour
    {
        private FriendNetworkManager network;
        private OnlineMatchFlow flow;
        private PlayerSeatView[] views;
        private CharacterAppearanceData[] styles;
        private TMP_Text heading,status,privateText;
        private Button abilityButton,optionButton;
        private AbilityCutinPlayer cutins;
        private float cutinWaitStarted=-1f;
        private bool showCutins,showProgress;
        private float progressHold;
        private Action<bool,bool> reversal;
        private Sprite goldIcon,silverIcon;
        private int lastNotice;
        private string lastNoticeText = "";
        private Button primary,clear,fold,sort,leave;
        private Button[] amounts;
        private Canvas canvas;
        private bool initialized,animating,animateCards,sounds,foldConfirm,returnConfirm;
        private float interval,moveSeconds;
        private Ease ease;
        private RectTransform origin;
        private int matchId,shownVersion=-1,shownStep=-1,shownRound,shownRoomRevision=-1;
        private OnlinePokerSnapshot displayed;
        private int failedRenderVersion=-1;
        private bool renderRetryUsed;
        private readonly HashSet<int> selected=new HashSet<int>();
        private PokerHandSortMode sortMode=PokerHandSortMode.Rank;
        private MatchResultPanel resultPanel;
        private MatchStampPanel stamps;

        /// <summary>通常卓の既存ボタンを使用し、オンライン専用ハンドラへ置き換える。</summary>
        public void Initialize(OnlineMatchFlow online,PlayerSeatView[] seats,TMP_Text title,TMP_Text detail,
            Button advance,TMP_Text primaryLabel,Button[] betButtons,Button clearButton,Button foldButton,
            Button sortButton,Button ability,Button abilityOption,bool animate,float dealInterval,float dealSeconds,
            Ease dealEase,RectTransform dealOrigin,bool playSounds,
            AbilityCutinPlayer cutin,TMP_Text privateLabel,bool enableCutins,bool enableProgress,float resourceHold,
            Action<bool,bool> applyReversal,Sprite gold,Sprite silver)
        {
            flow=online;network=global::Mirror.NetworkManager.singleton as FriendNetworkManager;
            views=seats;styles=new CharacterAppearanceData[views.Length];
            heading=title;status=detail;primary=advance;amounts=betButtons;clear=clearButton;fold=foldButton;sort=sortButton;
            animateCards=animate;interval=Mathf.Max(0,dealInterval);moveSeconds=Mathf.Max(0,dealSeconds);
            ease=dealEase;origin=dealOrigin;sounds=playSounds;
            cutins=cutin;privateText=privateLabel;showCutins=enableCutins;showProgress=enableProgress;
            progressHold=resourceHold;reversal=applyReversal;goldIcon=gold;silverIcon=silver;
            if(privateText!=null)privateText.text="";
            canvas=primary.GetComponentInParent<Canvas>();
            if(canvas!=null)
                foreach(var select in canvas.rootCanvas.GetComponentsInChildren<Selectable>(true))
                    if(select!=null)select.interactable=false;
            abilityButton=ability!=null?ability:CloneControl("OnlineAbility",240);
            optionButton=abilityOption!=null?abilityOption:CloneControl("OnlineOption",210);
            Bind(abilityButton,()=>{if(CanOperate&&displayed.AbilityCanUse)Send(OnlinePokerAction.Ability,0,displayed.AbilityMustChoose?null:selected.ToArray());});
            Bind(optionButton,()=>{if(CanOperate&&!string.IsNullOrEmpty(displayed.AbilityOption))Send(OnlinePokerAction.CycleOption);});
            abilityButton.gameObject.SetActive(false);optionButton.gameObject.SetActive(false);
            if(sort==null)sort=CloneControl("OnlineSort",235);
            leave=CloneControl("OnlineLeave",210);
            for(int i=0;i<amounts.Length;i++)
            {
                int amount=i+1;
                Bind(amounts[i],()=>ChooseAmount(amount));
                amounts[i].gameObject.SetActive(false);
            }
            Bind(primary,Primary);Bind(clear,ClearSelection);Bind(fold,Fold);
            Bind(sort,CycleSort);Bind(leave,Return);
            foreach(var b in new[]{primary,clear,fold,sort})b.gameObject.SetActive(false);
            ShowButton(leave,true,true,network.Hosting?"ロビーへ":"退出");
            foreach(var v in views)v.HandView.Clear();
            views[0].HandView.CardClicked+=ToggleCard;
            heading.text="オンライン / ポーカー";
            status.text="全員のロード完了を待っています…";
            initialized=true;
            stamps=MatchStampPanel.Create(this,heading,(RectTransform)views[0].transform,
                ()=>network!=null&&network.Joined&&network.Room.Phase==LobbyRoomPhase.Playing&&network.HasPokerSnapshot&&
                    network.Poker.Phase!=OnlinePokerPhase.Finished&&resultPanel==null,
                ()=>!animating&&(cutins==null||!cutins.IsPlaying)&&!returnConfirm&&!foldConfirm,
                MatchStampPanel.Layout.Poker);
            if(stamps!=null)stamps.ConfigureOnline(network.RequestStamp);
            network.StampReceived+=OnStampReceived;
        }

        private Button CloneControl(string name,float width)
        {
            var parent=primary.transform.parent;
            var button=Instantiate(primary,parent,false);
            button.name=name;
            var layout=button.GetComponent<LayoutElement>();
            if(layout!=null){layout.minWidth=110;layout.preferredWidth=width;}
            if(parent.GetComponent<HorizontalLayoutGroup>()==null && canvas!=null)
            {
                var r=(RectTransform)button.transform;
                r.SetParent(canvas.rootCanvas.transform,false);
                float start=name=="OnlineLeave" ? .87f : name=="OnlineAbility" ? .02f : name=="OnlineOption" ? .19f : .73f;
                bool skill=name=="OnlineAbility"||name=="OnlineOption";
                r.anchorMin=new Vector2(start,skill ? .015f : .925f);r.anchorMax=new Vector2(start+(skill ? .16f : .125f),skill ? .08f : .985f);
                r.offsetMin=r.offsetMax=Vector2.zero;
            }
            return button;
        }
        private static void Bind(Button b,UnityEngine.Events.UnityAction click)
        {b.onClick=new Button.ButtonClickedEvent();b.onClick.AddListener(click);}
        private static void ShowButton(Button b,bool visible,bool enabled,string text)
        {
            if(b==null)return;
            if(b.gameObject.activeSelf!=visible)b.gameObject.SetActive(visible);
            b.interactable=enabled;
            var label=b.GetComponentInChildren<TMP_Text>(true);
            if(label!=null&&label.text!=text)label.text=text;
        }

        private void Update()
        {
            if(!initialized||network==null)return;
            if(!network.Joined || network.Room.Phase<LobbyRoomPhase.Loading)
            {status.text="ロビーへ戻っています…";LockActions();return;}
            if(network.Room.Phase==LobbyRoomPhase.Loading)
            {status.text="ロード待機 "+network.Room.LoadedCount+" / "+network.Members.Length+"人";return;}
            if(!network.HasPokerSnapshot){status.text="対戦データを受信中…";return;}
            if(animating||(SceneLoader.Instance!=null&&SceneLoader.Instance.IsLoading))return;
            if(cutins!=null&&cutins.IsPlaying)
            {
                if(cutinWaitStarted<0)cutinWaitStarted=Time.realtimeSinceStartup;
                if(Time.realtimeSinceStartup-cutinWaitStarted<30f)return;
                Debug.LogWarning("Online Poker: カットイン終了待ちを解除しました。",this);
                cutins.CancelAll();
            }
            cutinWaitStarted=-1f;
            var snapshot=network.Poker;
            if(matchId!=snapshot.MatchId)
            {
                matchId=snapshot.MatchId;shownVersion=-1;lastNotice=0;lastNoticeText="";failedRenderVersion=-1;renderRetryUsed=false;
                shownRoomRevision=-1;
                AudioManager.Instance?.PlayEquippedMatchBgm();
            }
            if(shownRoomRevision!=network.Room.Revision)
            {BindSeats(snapshot);shownRoomRevision=network.Room.Revision;}
            if(shownVersion!=snapshot.Version)
            {
                if(failedRenderVersion==snapshot.Version&&renderRetryUsed)return;
                StartCoroutine(RenderSafely(snapshot));return;
            }
            RefreshControls();
            if(displayed.Phase==OnlinePokerPhase.Finished)ShowResult(displayed);
        }

        /// <summary>受理された自分のスタンプだけ使用履歴へ記録し、相手の素材は登録IDから表示する。</summary>
        private void OnStampReceived(OnlineStampNotice notice)
        {
            if(!initialized||network==null||!network.HasPokerSnapshot||stamps==null)return;
            var snapshot=network.Poker;
            int local=(notice.Seat-snapshot.Viewer+views.Length)%views.Length;
            var item=CustomizationService.Catalog?.Find(notice.StampId);
            if(!CustomizationService.Valid(item,CustomizationCategory.Stamp,""))return;
            bool own=local==0;
            try
            {
                if(own)CustomizationService.RecordUse(item.Id);
                else if(CoinWallet.ReadProgress().Customization.HideStamps)return;
            }
            catch(Exception e){Debug.LogWarning("スタンプ履歴の確認に失敗: "+e.Message,this);}
            stamps.ShowOnlineStamp(item,(RectTransform)views[local].transform,own);
        }

        private void BindSeats(OnlinePokerSnapshot snapshot)
        {
            for(int i=0;i<views.Length;i++)
            {
                var seat=network.Room.Seats[(snapshot.Viewer+i)%views.Length];
                styles[i]=flow.Appearances.ResolveAppearance(seat.Appearance);
                var character=flow.Appearances.FindCharacter(seat.Appearance.CharacterId);
                string name=seat.Substituted?seat.Name+" (CPU代打)":seat.Cpu?seat.Name+" (CPU)":seat.Name+(i==0?" (YOU)":"");
                if(!seat.Cpu&&character!=null)name+=" / "+character.DisplayName;
                views[i].SetIdentity(name,styles[i]!=null?styles[i].NormalIcon:null);
                views[i].PresentOnlineAppearance(styles[i],flow.Appearances.FindTitle(seat.Appearance.TitleId));
            }
        }

        private void Se(string id)
        {if(sounds)AudioManager.Instance?.PlaySe(id);}
        private void DealSe()
        {var a=AudioManager.Instance;Se(a!=null&&a.HasSound("se.card.deal")?"se.card.deal":"se.card.select");}
        private Vector3 Origin()
        {
            if(origin!=null)return origin.position;
            var rect=canvas!=null?canvas.rootCanvas.transform as RectTransform:null;
            return rect!=null?rect.TransformPoint(rect.rect.center):transform.position;
        }

        /// <summary>更新中は入力を止め、最新状態のレンダリングを順に追う。配札は既存CardViewの滑り込み。</summary>
        private IEnumerator RenderSafely(OnlinePokerSnapshot snapshot)
        {
            bool retry=failedRenderVersion==snapshot.Version;
            var routine=Render(snapshot);
            Exception failure=null;
            while(network!=null&&network.Joined&&network.Room.Phase==LobbyRoomPhase.Playing)
            {
                bool more=false;
                try{more=routine.MoveNext();}catch(Exception e){failure=e;}
                if(!more||failure!=null)break;
                yield return routine.Current;
            }
            (routine as IDisposable)?.Dispose();
            animating=false;
            if(failure==null&&network!=null&&network.Joined&&network.Room.Phase==LobbyRoomPhase.Playing)
            {failedRenderVersion=-1;renderRetryUsed=false;yield break;}
            // 退場中・配札前のカードを画面内に戻し、透明状態を解除する。
            foreach(var view in views)
            {
                if(view==null||view.HandView==null)continue;
                var hand=view.HandView;
                for(int i=0;i<hand.Count;i++)
                {
                    hand.SetDealVisibility(i,true);
                    var card=hand.GetCardView(i);
                    if(card!=null)card.SlideIntoHand(card.transform.position,0,ease);
                }
            }
            if(cutins!=null)cutins.CancelAll();
            if(failure==null)yield break;
            Debug.LogException(failure,this);
            failedRenderVersion=snapshot.Version;renderRetryUsed=retry;shownVersion=-1;
            if(status!=null)status.text="表示更新に失敗しました。再描画します。";
            if(retry&&status!=null)status.text="表示更新に失敗しました。戻るから退出できます。";
            LockActions();
        }

        private IEnumerator Render(OnlinePokerSnapshot snapshot)
        {
            animating=true;LockActions();
            bool newRound=shownRound!=snapshot.Round;
            bool motionAllowed=failedRenderVersion!=snapshot.Version;
            bool dealStart=motionAllowed&&OnlineCardMotionPolicy.IsNewDeal(LobbyGameKind.Poker,shownVersion>=0,shownRound,snapshot.Round,snapshot.Phase);
            if(dealStart)status.text="配札中…";
            bool newStep=shownStep!=snapshot.Step;
            bool result=snapshot.Phase>=OnlinePokerPhase.Result;
            bool revealNow=snapshot.Phase==OnlinePokerPhase.Result&&(newStep||newRound);
            if(newRound||newStep){selected.Clear();foldConfirm=false;returnConfirm=false;lastNoticeText="";}
            var oldOwn=shownVersion>=0?displayed.Seats[displayed.Viewer].Cards:Array.Empty<int>();
            var own=snapshot.Seats[snapshot.Viewer];
            bool exchanged=!result&&!newRound&&oldOwn.Length==5&&own.Cards.Length==5&&!oldOwn.OrderBy(x=>x).SequenceEqual(own.Cards.OrderBy(x=>x));
            if(motionAllowed&&exchanged&&animateCards&&moveSeconds>0)
            {
                status.text="カード交換中…";
                var hand=views[0].HandView;
                for(int i=0;i<hand.Count;i++)
                {
                    var c=hand.GetCardView(i);
                    if(c!=null&&!own.Cards.Contains(c.Card.Id))hand.SlideExchangeOut(i,Origin(),moveSeconds,ease);
                }
                Se("se.card.exchange");
                yield return new WaitForSecondsRealtime(moveSeconds);
            }
            if(network==null||!network.Joined||network.Room.Phase!=LobbyRoomPhase.Playing)
            {animating=false;yield break;}

            var arrivals=new List<(int seat,int card)>();
            heading.text="オンライン / ポーカー  "+snapshot.Round+"/"+snapshot.MaxRounds+"局  | 場 "+snapshot.Pot;
            if(snapshot.ReverseNumbers)heading.text+=" | 数字反転";
            if(snapshot.ReverseRoles)heading.text+=" | 役順反転";
            reversal?.Invoke(snapshot.Phase!=OnlinePokerPhase.Finished&&snapshot.ReverseNumbers,snapshot.Phase!=OnlinePokerPhase.Finished&&snapshot.ReverseRoles);
            for(int i=0;i<views.Length;i++)
            {
                int index=(snapshot.Viewer+i)%views.Length;
                var s=snapshot.Seats[index];
                var previous=shownVersion>=0?displayed.Seats[index]:default;
                var hand=views[i].HandView;
                bool interactive=i==0&&CanSelect(snapshot);
                bool oldInteractive=i==0&&shownVersion>=0&&CanSelect(displayed);
                bool face=s.Cards!=null&&s.Cards.Length>0;
                bool rebuild=newRound||shownVersion<0||previous.CardCount!=s.CardCount||
                    !(previous.Cards??Array.Empty<int>()).SequenceEqual(s.Cards??Array.Empty<int>())||interactive!=oldInteractive;
                if(rebuild)
                {
                    if(s.CardCount==0)hand.Clear();
                    else if(face)hand.ShowCards(PokerHandOrder.Sort(s.Cards.Select(CardData.FromId).ToArray(),sortMode),true,interactive);
                    else hand.ShowHiddenCards(s.CardCount);
                }
                // 同じ局面で他人が操作しただけなら、選択を維持する。
                if(i==0)
                {
                    selected.IntersectWith(s.Cards??Array.Empty<int>());
                    if(snapshot.AbilityMustChoose)selected.Clear();
                    for(int j=0;j<hand.Count;j++){var card=hand.GetCardView(j);if(card!=null)card.SetSelected(interactive&&selected.Contains(card.Card.Id),false);}
                }
                if(motionAllowed&&!result&&animateCards && moveSeconds>0)
                {
                    if(dealStart)
                        for(int j=0;j<hand.Count;j++)arrivals.Add((i,j));
                    else if(i==0&&exchanged)
                        for(int j=0;j<hand.Count;j++)
                        {var card=hand.GetCardView(j);if(card!=null&&!oldOwn.Contains(card.Card.Id))arrivals.Add((i,j));}
                    else if(!face&&s.ExchangeCount>previous.ExchangeCount)
                        for(int j=0;j<Math.Min(hand.Count,s.ExchangeCount);j++)arrivals.Add((i,j));
                }
                string state=!s.Active?"脱落":s.Folded?"フォールド":
                    face?s.HandName:"伏せ札";
                if(!result&&s.Active&&!s.Folded)
                {
                    if(snapshot.Phase==OnlinePokerPhase.Call&&index==snapshot.Raiser)state+=" / レイズ";
                    else state+=(s.Submitted||network.Room.Seats[index].Cpu&&snapshot.Phase==OnlinePokerPhase.Bet)?" / 確定":" / 選択中";
                }
                if(result&&s.Won)state="勝利！ "+(snapshot.FoldWin?"フォールド決着":state);
                var score=s.Points+"点"+(result?" ("+(s.Delta>=0?"+":"")+s.Delta+")":"");
                views[i].Present(score,state);
                var appearance=network.Room.Seats[index].Appearance;
                if(s.Active&&appearance.CharacterId=="kingin"&&network.Room.Rules.Abilities)
                {
                    bool gold=snapshot.Round%2==1;
                    var costume=flow.Appearances.FindCostume(appearance.CostumeId,appearance.CharacterId);
                    Sprite icon=gold?(costume!=null&&costume.GoldTwinIcon!=null?costume.GoldTwinIcon:goldIcon):
                        (costume!=null&&costume.SilverTwinIcon!=null?costume.SilverTwinIcon:silverIcon);
                    views[i].SetStatusAppearance(gold?"（金角）":"（银角）",icon,
                        icon!=null?Color.white:gold?new Color(1f,.88f,.55f):new Color(.8f,.9f,1f));
                }
                else if(s.Blackened)
                {
                    var style=styles[i];var icon=style!=null?style.BlackenedIcon:null;
                    views[i].SetStatusAppearance("（黒化）",icon,icon!=null?Color.white:style!=null?style.BlackenedFallbackTint:CharacterAppearanceData.DefaultBlackenedTint);
                }
                else views[i].ClearStatusAppearance();
                views[i].PresentOnlineAppearance(styles[i],flow.Appearances.FindTitle(appearance.TitleId));
                views[i].PresentAbilityStatus(s.AbilityStatus);
                views[i].PresentWinner(snapshot.Phase==OnlinePokerPhase.Result&&s.Won,
                    snapshot.Phase==OnlinePokerPhase.Finished&&s.Points==snapshot.Seats.Max(x=>x.Points));
                if(newRound)views[i].HideStrongHand();
            }
            if(arrivals.Count>0)
            {
                foreach(var a in arrivals)views[a.seat].HandView.SetDealVisibility(a.card,false);
                Canvas.ForceUpdateCanvases();
                // 局ごとにカード1枚ずつ席を巡回して配る。
                foreach(var a in arrivals.OrderBy(a=>a.card).ThenBy(a=>a.seat))
                {
                    views[a.seat].HandView.SlideDealCard(a.card,Origin(),moveSeconds,ease);DealSe();
                    if(interval>0)yield return new WaitForSecondsRealtime(interval);
                }
                yield return new WaitForSecondsRealtime(moveSeconds);
            }
            else if(dealStart)DealSe();
            if(!newRound&&shownVersion>=0&&displayed.Phase==OnlinePokerPhase.Bet&&snapshot.Phase!=OnlinePokerPhase.Bet)Se("se.poker.bet");
            if(revealNow)
            {
                string id=own.Won?"se.poker.win":"se.poker.lose";
                var a=AudioManager.Instance;Se(a!=null&&a.HasSound(id)?id:"se.poker.reveal");
                if(!snapshot.FoldWin)
                    for(int i=0;i<views.Length;i++)
                    {
                        var s=snapshot.Seats[(snapshot.Viewer+i)%views.Length];
                        if(!s.Folded&&s.Cards.Length==5&&PokerHandEvaluator.Evaluate(s.Cards.Select(CardData.FromId).ToArray()).Rank>=PokerHandRank.Straight)
                            views[i].ShowStrongHand(s.HandName);
                    }
            }
            if(network==null||!network.Joined||network.Room.Phase!=LobbyRoomPhase.Playing)
            {animating=false;yield break;}
            displayed=snapshot;shownVersion=snapshot.Version;shownStep=snapshot.Step;shownRound=snapshot.Round;
            animating=false;
            PublishNotices(snapshot);
            RefreshControls();
            if(snapshot.Phase==OnlinePokerPhase.Finished&&(cutins==null||!cutins.IsPlaying))ShowResult(snapshot);
        }

        private bool Current=>!animating&&(cutins==null||!cutins.IsPlaying)&&network!=null&&network.HasPokerSnapshot&&shownVersion==network.Poker.Version&&
            shownStep==network.Poker.Step&&!network.PokerPending&&network.Room.Phase==LobbyRoomPhase.Playing;
        private bool CanOperate=>Current&&displayed.CanAct&&!AudioSettingsPanel.IsOpen;

        private void LockActions()
        {
            foreach(var b in amounts.Concat(new[]{primary,clear,fold,sort,abilityButton,optionButton}))if(b!=null)b.interactable=false;
        }

        private void RefreshControls()
        {
            if(!network.Joined||shownVersion<0||network.Room.Phase!=LobbyRoomPhase.Playing||network.Room.Seats==null||network.Room.Seats.Length!=views.Length)return;
            var s=displayed;bool act=CanOperate;
            bool bet=s.Phase==OnlinePokerPhase.Bet,exchange=s.Phase==OnlinePokerPhase.Exchange,raise=s.Phase==OnlinePokerPhase.Raise;
            bool after=s.Phase==OnlinePokerPhase.AfterExchange;
            bool call=s.Phase==OnlinePokerPhase.Call,res=s.Phase==OnlinePokerPhase.Result,finished=s.Phase==OnlinePokerPhase.Finished;
            for(int i=0;i<amounts.Length;i++)ShowButton(amounts[i],bet||raise,act&&i<s.Limit,(raise?"+":"")+(i+1)+"点");
            bool next=res&&network.Hosting;
            ShowButton(primary,exchange||after||raise||call||res,
                next&&Current||act&&!s.AbilityMustChoose&&(exchange||after||raise||call),
                exchange?"交換確定 "+selected.Count+"/"+s.SelectionLimit:after?"能力を使わず進む":raise?"追加なし":call?"コール +"+s.RaiseAmount+"点":
                next?(s.Round>=s.MaxRounds||s.Seats.Count(x=>x.Points>0)<=1?"総合結果":"次の局へ"):"ホストの進行待ち");
            ShowButton(clear,exchange||after,act&&!s.AbilityMustChoose&&selected.Count>0,"選択解除");
            ShowButton(fold,exchange||after||raise||call,act&&!s.AbilityMustChoose,foldConfirm?"本当に降りる":"フォールド");
            ShowButton(abilityButton,s.AbilityCanUse,act,s.AbilityMustChoose?"選択確定":s.AbilityName);
            ShowButton(optionButton,!string.IsNullOrEmpty(s.AbilityOption),act,OptionLabel(s.AbilityOption));
            ShowButton(sort,!finished,Current&&s.Seats[s.Viewer].Cards.Length>0,"並び替え");
            ShowButton(leave,!finished||resultPanel==null,network.Joined,returnConfirm?"もう一度押す":network.Hosting?"ロビーへ":"退出");
            string message=bet?"参加料を選択（全員の最低希望額）":exchange?"交換する札を0～"+s.SelectionLimit+"枚選択":after?"任意能力を発動、または次へ":
                raise?"追加参加料の希望額を選択":call?network.Room.Seats[s.Raiser].Name+" が "+s.RaiseAmount+"点レイズ":
                res?"局結果 / 配当 "+s.Prize+"点"+(s.Bonus>0?"（役ボーナス +"+s.Bonus+"）":""):"総合結果";
            if(!res&&!finished&&!s.CanAct)message="他のプレイヤーの操作を待っています…";
            if(network.PokerPending)message="操作を送信中…";
            if(!string.IsNullOrEmpty(network.PokerError))message=network.PokerError;
            if(foldConfirm)message="降りると支払った参加料は戻りません。もう一度押すと確定します。";
            if(returnConfirm)message=network.Hosting?"対戦を中断します。もう一度押すと確定します。":"退出するとCPUが代打します。もう一度押すと確定します。";
            else if(network.Room.Seats.Any(x=>x.Substituted))message+=" / CPU代打あり";
            if(!string.IsNullOrEmpty(s.PrivateInfo)&&privateText==null)message+=" / "+s.PrivateInfo;
            if(privateText!=null)privateText.text=s.PrivateInfo??"";
            if(!string.IsNullOrEmpty(lastNoticeText))message+=" / "+lastNoticeText;
            if(status.text!=message)status.text=message;
            // コントローラー操作で非表示/無効ボタンに焦点が残らないようにする。
            var es=EventSystem.current;
            if(es!=null)
            {
                var button=es.currentSelectedGameObject!=null?es.currentSelectedGameObject.GetComponent<Selectable>():null;
                if(es.currentSelectedGameObject==null || (button!=null&&(!button.interactable||!button.gameObject.activeInHierarchy)))
                {
                    var first=amounts.Concat(new[]{primary,abilityButton,optionButton,sort,leave}).FirstOrDefault(b=>b!=null&&b.gameObject.activeInHierarchy&&b.interactable);
                    if(first!=null)es.SetSelectedGameObject(first.gameObject);
                }
            }
        }

        private void ChooseAmount(int amount)
        {if(CanOperate)Send(displayed.Phase==OnlinePokerPhase.Bet?OnlinePokerAction.Bet:OnlinePokerAction.Raise,amount);}

        private void Primary()
        {
            if(!Current)return;
            if(displayed.Phase==OnlinePokerPhase.Result&&network.Hosting){Send(OnlinePokerAction.Advance);return;}
            if(!CanOperate)return;
            switch(displayed.Phase)
            {
                case OnlinePokerPhase.Exchange:if(!displayed.AbilityMustChoose)Send(OnlinePokerAction.Exchange,0,selected.ToArray());break;
                case OnlinePokerPhase.AfterExchange:Send(OnlinePokerAction.FinishAbilities);break;
                case OnlinePokerPhase.Raise:Send(OnlinePokerAction.Raise);break;
                case OnlinePokerPhase.Call:Send(OnlinePokerAction.Call);break;
            }
        }
        private void Send(OnlinePokerAction action,int amount=0,int[] cards=null)
        {
            if(network.RequestPoker(action,amount,cards)){foldConfirm=false;returnConfirm=false;LockActions();}
        }
        private void ToggleCard(CardView card)
        {
            if(!CanOperate||!CanSelect(displayed)||card==null||!card.Card.IsValid)return;
            int id=card.Card.Id;
            if(selected.Contains(id)){selected.Remove(id);card.SetSelected(false);}
            else if(selected.Count<displayed.SelectionLimit){selected.Add(id);card.SetSelected(true);}
            foldConfirm=false;Se("se.card.select");RefreshControls();
        }
        private void ClearSelection()
        {
            if(!CanOperate)return;
            selected.Clear();foldConfirm=false;
            for(int i=0;i<views[0].HandView.Count;i++)views[0].HandView.GetCardView(i)?.SetSelected(false);
        }
        private void Fold()
        {if(!CanOperate||displayed.AbilityMustChoose)return;if(!foldConfirm){foldConfirm=true;return;}Send(OnlinePokerAction.Fold);Se("se.poker.fold");}
        private void CycleSort()
        {
            if(!Current)return;
            sortMode=(PokerHandSortMode)(((int)sortMode+1)%5);
            for(int i=0;i<views.Length;i++)
            {
                var s=displayed.Seats[(displayed.Viewer+i)%views.Length];
                if(s.Cards.Length>0)views[i].HandView.ReorderCards(PokerHandOrder.Sort(s.Cards.Select(CardData.FromId).ToArray(),sortMode));
            }
        }

        private void Return()
        {
            if(network==null||!network.Joined)return;
            if(network.HasPokerSnapshot&&network.Poker.Phase!=OnlinePokerPhase.Finished&&!returnConfirm)
            {returnConfirm=true;return;}
            if(network.Hosting)network.RequestRoom(LobbyRoomAction.Return);
            else network.Leave("ルームを退出しました。");
        }

        private void ShowResult(OnlinePokerSnapshot snapshot)
        {
            if(resultPanel!=null||canvas==null)return;
            int[] order=Enumerable.Range(0,views.Length).OrderByDescending(i=>snapshot.Seats[(snapshot.Viewer+i)%views.Length].Points).ThenBy(i=>(snapshot.Viewer+i)%views.Length).ToArray();
            var entries=new MatchResultEntry[order.Length];
            var titles=new Framework.Customization.CustomizationItemData[order.Length];
            int rank=1,last=int.MaxValue;
            for(int i=0;i<order.Length;i++)
            {
                int local=order[i],actual=(snapshot.Viewer+local)%views.Length;
                var seat=network.Room.Seats[actual];int points=snapshot.Seats[actual].Points;
                if(points!=last)rank=i+1;last=points;
                var name=seat.Name+(seat.Cpu?" (CPU)":"");
                entries[i]=new MatchResultEntry(rank,name,points,views[local].PlayerIcon,styles[local],local==0);
                titles[i]=flow.Appearances.FindTitle(seat.Appearance.TitleId);
            }
            resultPanel=MatchResultPanel.Create(canvas.rootCanvas.transform,heading.font);
            resultPanel.ConfigureCoinMotion(new CoinRewardMotionSettings());
            if(AudioManager.Instance!=null&&AudioManager.Instance.HasSound("bgm.result"))AudioManager.Instance.PlayBgm("bgm.result");
            var saved=flow.GetPokerResult(snapshot);
            resultPanel.Show(entries,snapshot.Round,snapshot.MaxRounds,saved.Coins,saved.Balance,saved.Saved,saved.Message??"オンライン戦績保存済み",
                Return,null,null,null,network.Hosting?"ロビーへ戻る":"退出",titles);
        }

        /// <summary>ホスト上の絶対席番号を、端末上の参加者名へ変換する。</summary>
        private string OptionLabel(string option)
        {
            const string prefix="対象: 席 ";
            if(!string.IsNullOrEmpty(option)&&option.StartsWith(prefix)&&int.TryParse(option.Substring(prefix.Length),out int seat)
                &&seat>=1&&seat<=views.Length)
                return "対象: "+network.Room.Seats[seat-1].Name;
            return option??"";
        }

        /// <summary>通常交換と追加交換の選択上限をホストの状態から使用する。</summary>
        private static bool CanSelect(OnlinePokerSnapshot s)=>s.CanAct&&!s.AbilityMustChoose&&
            (s.Phase==OnlinePokerPhase.Exchange||s.Phase==OnlinePokerPhase.AfterExchange);

        /// <summary>受信した公開通知を既存の共通カットインで再生する。CPUも人間も同じ処理を通す。</summary>
        private void PublishNotices(OnlinePokerSnapshot snapshot)
        {
            foreach(var n in snapshot.Notices??Array.Empty<OnlinePokerNotice>())
            {
                if(n.Serial<=lastNotice)continue;
                lastNotice=n.Serial;
                if(n.Actor<0||n.Actor>=views.Length)continue;
                var kind=(AbilityNotificationKind)n.Kind;
                if(kind!=AbilityNotificationKind.Activation&&!showProgress)continue;
                int local=(n.Actor-snapshot.Viewer+views.Length)%views.Length;
                int partner=n.Partner>=0&&n.Partner<views.Length?(n.Partner-snapshot.Viewer+views.Length)%views.Length:-1;
                string detail=n.Detail+(string.IsNullOrEmpty(n.Usage)?"":" / "+n.Usage);
                lastNoticeText=views[local].PlayerName+" : "+n.Name;
                if(!showCutins||cutins==null||!cutins.CanPlay)
                {Se(partner>=0?"se.cutin.bond":"se.cutin.ability");continue;}
                var a=new AbilityActivation(n.Round,n.Id,n.Name,local,detail,partner,kind:kind);
                var request=new AbilityCutinRequest(a,views[local].PlayerName,views[local].PlayerIcon,
                    partner>=0?views[partner].PlayerName:"",partner>=0?views[partner].PlayerIcon:null,
                    network.Room.Seats[n.Actor].Appearance.CharacterId,partner>=0?network.Room.Seats[n.Partner].Appearance.CharacterId:"",
                    categoryOverride:kind==AbilityNotificationKind.ResourceGain?"リソース獲得":kind==AbilityNotificationKind.Recovery?"回数回復":null,
                    holdOverride:kind!=AbilityNotificationKind.Activation?(float?)progressHold:null,
                    actorBlackened:snapshot.Seats[n.Actor].Blackened,partnerBlackened:partner>=0&&snapshot.Seats[n.Partner].Blackened,
                    actorAppearance:styles[local],partnerAppearance:partner>=0?styles[partner]:null);
                cutins.Enqueue(request);
            }
        }

        private void OnDestroy()
        {
            if(network!=null)network.StampReceived-=OnStampReceived;
            if(stamps!=null)Destroy(stamps.gameObject);
            if(cutins!=null)cutins.CancelAll();
            if(initialized&&views!=null&&views[0]!=null&&views[0].HandView!=null)views[0].HandView.CardClicked-=ToggleCard;}
    }
}
