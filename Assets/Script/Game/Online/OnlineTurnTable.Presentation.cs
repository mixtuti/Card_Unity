using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using Framework.Abilities;
using Framework.Abilities.UI;
using Framework.Audio;
using Framework.Customization;
using Framework.Network.Integrations.Mirror;
using Game.Cards;
using Game.Cards.UI;
using Game.Table.Design;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Online
{
    public sealed partial class OnlineTurnTable
    {
        private OnlineTurnSceneView native;
        private TableAppearanceController tableAppearance;
        private AbilityCutinPlayer cutins;
        private readonly Queue<OnlinePokerSnapshot> incoming=new Queue<OnlinePokerSnapshot>();
        private readonly Dictionary<CardHandView,int[]> displayed=new Dictionary<CardHandView,int[]>();
        private readonly Dictionary<CardHandView,bool> selectableHands=new Dictionary<CardHandView,bool>();
        private readonly Dictionary<string,List<int>> snackDisplayed=new Dictionary<string,List<int>>();
        private readonly Dictionary<string,List<int>> snackNext=new Dictionary<string,List<int>>();
        private readonly List<Flight> flights=new List<Flight>();
        private readonly Dictionary<int,Vector3> previousOwnPositions=new Dictionary<int,Vector3>();
        private int receivedVersion=-1;
        private bool presenting,dealStart,allowMotion,descending;
        private int failedPresentationVersion=-1;
        private readonly HashSet<int> previousBjCards=new HashSet<int>();
        private OnlinePokerSnapshot previous;
        private bool hadPrevious;
        private sealed class Flight { public CardView Card; public Vector3 Origin; public int Index; public bool Ghost; }

        /// <summary>同じVersionの再送は無視し、同一フレームの複数受信も保持する。</summary>
        private void ReceiveSnapshot(OnlinePokerSnapshot value)
        {
            if(value.Game!=game||value.Version<=receivedVersion)return;
            receivedVersion=value.Version;incoming.Enqueue(value);
        }

        // 表示がホストの最新の段階に追いついてから、現在の操作候補だけを送信する。
        private bool MatchIsLive=>network!=null&&network.Joined&&network.Room.Phase==LobbyRoomPhase.Playing&&network.HasPokerSnapshot&&network.Poker.Game==game;
        private bool Current=>hasSnapshot&&!presenting&&incoming.Count==0&&MatchIsLive&&
            version==network.Poker.Version&&!network.PokerPending&&(cutins==null||!cutins.IsPlaying)&&!banner.gameObject.activeSelf;
        internal int PreviousActor=>hadPrevious?previous.Turn:-1;
        internal Vector3 DealOrigin=>native!=null&&native.Origin!=null?native.Origin.position:root.TransformPoint(root.rect.center);
        internal Vector3 ActorOrigin(int actor)
        {return actor>=0&&actor<panels.Length?panels[(actor-snapshot.Viewer+panels.Length)%panels.Length].position:DealOrigin;}
        internal string SeatName(int actor)=>Name(actor);
        internal void ReturnToRoom()=>Return();
        internal void ShowSeatInfo(int slot){if(hasSnapshot&&!presenting)ShowInfo((snapshot.Viewer+slot)%panels.Length);}
        internal void ChooseOption(int index)=>Send(OnlinePokerAction.GameAction,index);
        internal OnlineTableGroup[] Groups(int actor)=>(snapshot.Groups??Array.Empty<OnlineTableGroup>()).Where(g=>g.Seat==actor).ToArray();
        internal int AttachOption(int actor,int group)
        {
            if(!hasSnapshot||!snapshot.CanAct)return -1;
            return Array.IndexOf(snapshot.Options??Array.Empty<string>(),"付け札 / "+network.Room.Seats[actor].Name+" "+(group+1));
        }
        internal int JokerOption(int slot)=>Array.IndexOf(snapshot.Options??Array.Empty<string>(),"JOKER → "+Game.Daifugo.DaifugoMatch.CardLabel(CardData.FromId(slot)));
        internal void ChooseJoker(int slot){int index=JokerOption(slot);if(index>=0)ChooseOption(index);}

        private static string PhaseLabel(string value)
        {
            switch(value)
            {
                case "Betting":return "賭け点を選択";
                case "Dealing":return "配札中";
                case "Insurance":return "保険の選択";
                case "Player":return "プレイヤーの手番";
                case "Dealer":return "ディーラーの手番";
                default:return (value??"").Replace("Draw /","山札を引く /").Replace("Play /","公開・付け札・捨て札 /");
            }
        }

        /// <summary>座席の名前、円形アイコン、称号、状態枠を既存の表示部品へ設定する。</summary>
        internal void PresentSeat(Image icon,TMP_Text name,TMP_Text state,TMP_Text points,Outline frame,ref CircularCutinPortrait portrait,int actor)
        {
            var s=snapshot.Seats[actor];var style=styles[actor];
            name.text=Name(actor)+(snapshot.Dealer==actor?" / DEALER":"");
            CustomizationSeatTitle.PresentItem(name,flow.Appearances.FindTitle(network.Room.Seats[actor].Appearance.TitleId));
            string count=game==LobbyGameKind.Blackjack?"":"残り "+s.CardCount+"枚";
            state.text=string.Join(" / ",new[]{s.HandName,count,s.AbilityStatus}.Where(x=>!string.IsNullOrEmpty(x)));
            points.text=s.Points+"点"+(snapshot.Phase==OnlinePokerPhase.Result&&s.Delta!=0?" ("+(s.Delta>0?"+":"")+s.Delta+")":"");
            if(portrait==null&&icon!=null)portrait=CircularCutinPortrait.Create(icon);
            var sprite=Icon(actor);
            if(!s.Active&&s.HandName=="脱落"&&style!=null&&style.SadIcon!=null)sprite=style.SadIcon;
            if(portrait!=null)portrait.Apply(sprite,style!=null?(s.Blackened?style.BlackenedAccentColor:style.AccentColor):Gold,3f,style,
                s.Blackened&&style!=null&&style.BlackenedIcon==null?(Color?)style.BlackenedFallbackTint:null);
            if(frame!=null){frame.enabled=snapshot.Turn==actor||s.Won||snapshot.Dealer==actor;
                frame.effectColor=s.Won?Gold:style!=null?style.AccentColor:Gold;}
        }

        internal void PresentPreview(CardHandView view,int actor)
        {
            PresentHand(view,Enumerable.Repeat(-1,Math.Min(4,snapshot.Seats[actor].CardCount)).ToArray(),false,DealOrigin);
        }

        /// <summary>表示データの差分だけを更新する。カードのIDがない場合は裏面のみ描画する。</summary>
        internal void PresentHand(CardHandView view,int[] ids,bool selectable,Vector3 origin)
        {
            if(view==null||!view.IsConfigured)return;
            ids=ids??Array.Empty<int>();
            if(native!=null&&view==native.Hand&&descending)ids=ids.Reverse().ToArray();
            bool existed=displayed.TryGetValue(view,out var old);old=old??Array.Empty<int>();
            bool changed=dealStart||failedPresentationVersion==snapshot.Version||!existed||!old.SequenceEqual(ids);
            if(!existed)
            {
                view.SetDesigns(face,back);
                view.CardClicked+=OnNativeClick;
            }
            if(changed||!selectableHands.TryGetValue(view,out bool oldSelect)||oldSelect!=selectable)
            {
                view.ShowCards(ids.Select(id=>CardData.FromId(id<0?0:id)).ToArray(),true,selectable);
                for(int i=0;i<ids.Length;i++)if(ids[i]<0)view.GetCardView(i).BindHidden();
                displayed[view]=ids.ToArray();selectableHands[view]=selectable;
                if(changed&&allowMotion)
                {
                    for(int i=0;i<ids.Length;i++)
                    {
                        // 同じ手札を並べ替えただけなら配札し直さない。
                        bool bj=game==LobbyGameKind.Blackjack;
                        bool added=OnlineCardMotionPolicy.IsArrival(old,ids[i],i,dealStart,bj);
                        // スプリットなど、既に公開されている札は新規配札ではない。
                        if(bj&&!dealStart&&ids[i]>=0&&previousBjCards.Contains(ids[i]))added=false;
                        if(added)
                        {
                            Vector3 from=origin;
                            if(!dealStart&&view!=native?.Hand&&ids[i]>=0&&previousOwnPositions.TryGetValue(ids[i],out var position))from=position;
                            flights.Add(new Flight{Card=view.GetCardView(i),Origin=from,Index=i});
                        }
                    }
                }
            }
            var selection=snapshot.Selection??Array.Empty<int>();
            for(int i=0;i<ids.Length;i++)view.GetCardView(i).SetSelected(selectable&&selection.Contains(ids[i]),false);
        }
        private void OnNativeClick(CardView card){if(card!=null&&card.IsFaceUp&&snapshot.CanAct)Select(card.Card.Id);}
        private void RefreshOwnOrder()
        {
            if(!Current||native==null||native.Hand==null||DetailsOpen)return;
            var ids=snapshot.Seats[snapshot.Viewer].Cards??Array.Empty<int>();
            if(descending)ids=ids.Reverse().ToArray();
            if(native.Hand.ReorderCards(ids.Select(CardData.FromId).ToArray()))displayed[native.Hand]=ids;
        }

        private void QueueSnackCard(CardView card,string key,int index,int id)
        {
            if(string.IsNullOrEmpty(key))return;
            if(!snackNext.TryGetValue(key,out var ids)){ids=new List<int>();snackNext.Add(key,ids);}
            ids.Add(id);
            snackDisplayed.TryGetValue(key,out var old);
            // 公開は裏面から表面への変更だけ。局更新では残り手札の再配札をしない。
            if(!allowMotion||key.StartsWith("snack-reveal:"))return;
            if(OnlineCardMotionPolicy.IsArrival(old?.ToArray(),id,index,dealStart,false))
            {
                Vector3 from=DealOrigin;
                if(key.StartsWith("snack-choice:")&&int.TryParse(key.Substring("snack-choice:".Length),out int actor))from=ActorOrigin(actor);
                flights.Add(new Flight{Card=card,Origin=from,Index=index});
            }
        }
        private static void FitHand(CardHandView view)
        {
            if(view==null||view.Count==0)return;
            var rect=(RectTransform)view.transform;
            var layout=view.GetComponent<HorizontalLayoutGroup>();
            if(layout==null){LayoutRebuilder.ForceRebuildLayoutImmediate(rect);return;}
            float gap=layout.spacing;
            float width=Mathf.Max(5,Mathf.Min(rect.rect.height*112f/156f,(rect.rect.width-gap*(view.Count-1)-2f)/view.Count));
            for(int i=0;i<view.Count;i++)
            {
                var card=view.GetCardView(i);var e=card.GetComponent<LayoutElement>();
                if(e==null)e=card.gameObject.AddComponent<LayoutElement>();
                e.layoutPriority=100;e.minWidth=e.preferredWidth=width;e.minHeight=e.preferredHeight=width*156f/112f;e.flexibleWidth=e.flexibleHeight=0;
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
        }

        /// <summary>非公開の手札への移動は実カードを使わず、裏面だけの一時カードで表現する。</summary>
        private void QueueHiddenFlight(int actor,int index)
        {
            var ghost=Instantiate(prefab,root,false);
            ghost.name="OnlineHiddenDeal";
            var rect=(RectTransform)ghost.transform;rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);
            rect.sizeDelta=new Vector2(68,95);rect.localScale=Vector3.one;rect.position=ActorOrigin(actor);
            ghost.ApplyDesigns(face,back);ghost.BindHidden();
            flights.Add(new Flight{Card=ghost,Origin=DealOrigin,Index=index,Ghost=true});
        }

        /// <summary>受信順で表示・配札・カットインを実行し、終了時だけ操作を有効化する。</summary>
        private IEnumerator PresentSnapshot()
        {
            if(incoming.Count==0)yield break;
            int attempted=incoming.Peek().Version;
            var routine=PresentSnapshotCore();
            Exception failure=null;
            while(MatchIsLive)
            {
                bool more=false;
                try { more=routine.MoveNext(); }
                catch(Exception e){failure=e;}
                if(!more||failure!=null)break;
                yield return routine.Current;
            }
            (routine as IDisposable)?.Dispose();
            if(failure==null&&MatchIsLive){failedPresentationVersion=-1;presenting=false;yield break;}
            // 演出途中の切断や例外で透明なカードを残さない。
            foreach(var f in flights)
            {
                if(f.Card==null)continue;
                if(f.Ghost){Destroy(f.Card.gameObject);continue;}
                var group=f.Card.GetComponent<CanvasGroup>();
                if(group!=null){group.alpha=1;group.blocksRaycasts=true;}
                f.Card.SlideIntoHand(f.Card.transform.position,0,Ease.OutCubic);
            }
            flights.Clear();presenting=false;
            if(cutins!=null)cutins.CancelAll();
            if(banner!=null)banner.gameObject.SetActive(false);
            if(failure==null)yield break;
            Debug.LogException(failure,this);
            version=-1;
            if(MatchIsLive&&failedPresentationVersion!=attempted)
            {
                // 最新の正本を一度だけ演出なしで再描画する。
                incoming.Clear();failedPresentationVersion=network.Poker.Version;
                incoming.Enqueue(network.Poker);
            }
            else if(status!=null)status.text="表示更新に失敗しました。戻るから退出できます。";
        }

        private IEnumerator PresentSnapshotCore()
        {
            presenting=true;
            previous=snapshot;hadPrevious=hasSnapshot;
            snapshot=incoming.Dequeue();hasSnapshot=true;
            allowMotion=failedPresentationVersion!=snapshot.Version&&OnlineCardMotionPolicy.CanAnimate(snapshot.Phase);
            dealStart=allowMotion&&OnlineCardMotionPolicy.IsNewDeal(game,hadPrevious,previous.Round,snapshot.Round,snapshot.Phase);
            previousBjCards.Clear();
            if(game==LobbyGameKind.Blackjack&&hadPrevious&&!dealStart)
                foreach(var group in previous.Groups??Array.Empty<OnlineTableGroup>())
                    foreach(int id in group.Cards??Array.Empty<int>())if(id>=0)previousBjCards.Add(id);
            bool newStep=!hadPrevious||previous.Step!=snapshot.Step;
            step=snapshot.Step;version=snapshot.Version;page=0;
            if(info!=null){Destroy(info.gameObject);info=null;}
            flights.Clear();snackNext.Clear();previousOwnPositions.Clear();
            if(native!=null&&native.Hand!=null)
                for(int i=0;i<native.Hand.Count;i++){var c=native.Hand.GetCardView(i);if(c!=null&&c.IsFaceUp)previousOwnPositions[c.Card.Id]=c.VisualWorldPosition;}
            Render();
            if(DetailsOpen&&detailActor>=0)detailPanel.SetContent(DetailText(detailActor));
            Canvas.ForceUpdateCanvases();
            if(native!=null)
            {
                foreach(var key in displayed.Keys.Where(k=>k!=null&&k.gameObject.activeInHierarchy))FitHand(key);
                foreach(var seat in native.Seats)
                {
                    if(seat is Game.Blackjack.BlackjackSeatView b)b.FitCards();
                    if(seat is Game.SevenBridge.SevenBridgeSeatView m)m.FitCards();
                }
            }
            Canvas.ForceUpdateCanvases();
            snackDisplayed.Clear();foreach(var pair in snackNext)snackDisplayed[pair.Key]=pair.Value;
            // 手札プレビューを持たないゲームでも、他席への配札／ドローを裏面だけで表現する。
            if(allowMotion&&prefab!=null&&(game==LobbyGameKind.SevenBridge||game==LobbyGameKind.Snack))
                for(int actor=0;actor<panels.Length;actor++)
                {
                    if(actor==snapshot.Viewer)continue;
                    int count=snapshot.Seats[actor].CardCount;
                    int added=dealStart?Math.Min(4,count):hadPrevious?Math.Max(0,count-previous.Seats[actor].CardCount):0;
                    for(int i=0;i<Math.Min(4,added);i++)QueueHiddenFlight(actor,i);
                }
            // 公開札・本人札・伏せ札を、ソロと同じくスライドで一枚ずつ表示する。
            var queue=flights.Where(f=>f.Card!=null).OrderBy(f=>f.Index).ToArray();
            float duration=native!=null?(dealStart||game==LobbyGameKind.Blackjack?native.DealSeconds:native.PlaySeconds):.16f;
            float interval=native!=null?native.DealInterval:.035f;
            if(incoming.Count>3){duration=Mathf.Min(duration,.09f);interval=Mathf.Min(interval,.012f);}
            if(queue.Length>0&&duration>0)
            {
                foreach(var f in queue)
                {
                    var group=f.Card.GetComponent<CanvasGroup>();if(group==null)group=f.Card.gameObject.AddComponent<CanvasGroup>();
                    group.alpha=0;group.blocksRaycasts=false;
                }
                foreach(var f in queue)
                {
                    if(f.Card==null)continue;
                    f.Card.SlideIntoHand(dealStart?DealOrigin:f.Origin,duration,Ease.OutCubic);
                    var group=f.Card.GetComponent<CanvasGroup>();if(group!=null){group.alpha=1;group.blocksRaycasts=true;}
                    AudioManager.Instance?.PlaySe("se.card.select");
                    if(interval>0)yield return new WaitForSecondsRealtime(interval);
                }
                yield return new WaitForSecondsRealtime(duration);
                foreach(var f in queue)if(f.Ghost&&f.Card!=null)Destroy(f.Card.gameObject);
            }
            else
            {
                foreach(var f in queue)if(f.Ghost&&f.Card!=null)Destroy(f.Card.gameObject);
                if(newStep&&hadPrevious&&snapshot.Phase!=OnlinePokerPhase.Result&&previous.Turn>=0&&(snapshot.Seats[previous.Turn].HandName=="パス"||
                    (game==LobbyGameKind.Seven&&snapshot.Seats[previous.Turn].HandName.StartsWith("パス ")&&snapshot.Seats[previous.Turn].HandName!=previous.Seats[previous.Turn].HandName)))
                    AudioManager.Instance?.PlaySe("se.card.pass");
            }
            if(newStep&&snapshot.Phase==OnlinePokerPhase.Result&&(!hadPrevious||previous.Phase!=OnlinePokerPhase.Result))
                AudioManager.Instance?.PlaySe("se.poker.round.end");
            foreach(var n in snapshot.Notices??Array.Empty<OnlinePokerNotice>())
            {
                if(n.Serial<=lastNotice)continue;
                lastNotice=n.Serial;
                if(n.Actor<0||n.Actor>=panels.Length)continue;
                if(cutins!=null&&cutins.CanPlay)
                {
                    int partner=n.Partner>=0&&n.Partner<panels.Length?n.Partner:-1;
                    var kind=n.Kind==3?AbilityNotificationKind.Activation:(AbilityNotificationKind)n.Kind;
                    string category=n.Kind==3?(n.Id!=null&&n.Id.Contains("finish")?"上がり":"ルール発動"):
                        kind==AbilityNotificationKind.ResourceGain?"リソース獲得":kind==AbilityNotificationKind.Recovery?"回数回復":null;
                    var activation=new AbilityActivation(n.Round,n.Id,n.Name,n.Actor,n.Detail+(string.IsNullOrEmpty(n.Usage)?"":" / "+n.Usage),partner,kind:kind);
                    cutins.Enqueue(new AbilityCutinRequest(activation,Name(n.Actor),Icon(n.Actor),
                        partner>=0?Name(partner):"",partner>=0?Icon(partner):null,
                        network.Room.Seats[n.Actor].Appearance.CharacterId,partner>=0?network.Room.Seats[partner].Appearance.CharacterId:"",
                        categoryOverride:category,holdOverride:kind!=AbilityNotificationKind.Activation?(float?).6f:null,
                        actorBlackened:snapshot.Seats[n.Actor].Blackened,partnerBlackened:partner>=0&&snapshot.Seats[partner].Blackened,
                        actorAppearance:styles[n.Actor],partnerAppearance:partner>=0?styles[partner]:null));
                    float deadline=Time.realtimeSinceStartup+15f;
                    while(cutins!=null&&cutins.IsPlaying&&Time.realtimeSinceStartup<deadline)yield return null;
                    if(cutins!=null&&cutins.IsPlaying)
                    {Debug.LogWarning("Online: カットイン終了待ちを解除しました。",this);cutins.CancelAll();}
                }
                else
                {
                    PresentNotice(n);while(Time.unscaledTime<noticeUntil)yield return null;banner.gameObject.SetActive(false);
                }
            }
            presenting=false;RenderActions();
        }

        /// <summary>複数の選択候補は能力メニューにまとめ、卓のアクションバーを圧迫しない。</summary>
        private void ShowOptions(string title,int[] options)
        {
            if(!Current||DetailsOpen)return;
            if(info!=null)Destroy(info.gameObject);
            info=Rect(root,"ActionChoices",0,0,1,1);Paint(info,new Color(0,0,0,.72f));
            var win=Rect(info,"Window",.19f,.15f,.81f,.85f);Paint(win,panelColor);
            Text(win,title,.03f,.87f,.76f,.98f,32);
            Button(win,"閉じる",.79f,.88f,.98f,.98f,CloseInfo);
            int menuPage=0;
            var body=Rect(win,"Choices",.04f,.05f,.96f,.85f);
            void Build()
            {
                Clear(body);int pages=Math.Max(1,(options.Length+5)/6);
                for(int i=0;i<Math.Min(6,options.Length-menuPage*6);i++)
                {
                    int option=options[menuPage*6+i];float y=.86f-i*.141f;
                    Button(body,snapshot.Options[option],.02f,y,.98f,y+.122f,()=>{CloseInfo();ChooseOption(option);});
                }
                if(pages>1)Button(body,"次ページ "+(menuPage+1)+"/"+pages,.28f,0,.72f,.13f,()=>{menuPage=(menuPage+1)%pages;Build();});
            }
            Build();
        }
        private void CloseInfo(){if(info!=null){Destroy(info.gameObject);info=null;}}
    }
}
