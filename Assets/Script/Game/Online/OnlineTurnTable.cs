using System;
using System.Collections.Generic;
using System.Collections;
using Framework.Abilities;
using Framework.SceneManagement;
using System.Linq;
using DG.Tweening;
using Framework.Abilities.UI;
using Framework.Audio;
using Framework.Customization;
using Framework.Match;
using Framework.Match.UI;
using Framework.Network.Integrations.Mirror;
using Game.Cards;
using Game.Cards.UI;
using Game.Cards.Design;
using Game.Table.Design;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Online
{
    /// <summary>オンライン共用卓。表示と入力だけを担当し、勝敗判定や山札の生成はしない。</summary>
    public sealed partial class OnlineTurnTable : MonoBehaviour
    {
        private FriendNetworkManager network;
        private OnlineMatchFlow flow;
        private LobbyGameKind game;
        private CardView prefab;
        private CardFaceDesign face;
        private CardBackDesign back;
        private BoardDesign board;
        private TMP_FontAsset font;
        private RectTransform root,table,hand,actions,banner,info;
        private RectTransform[] panels;
        private TMP_Text heading,status,noticeText,bannerText;
        private Image background,bannerIcon;
        private Color labelColor,panelColor,backgroundColor;
        private static readonly Color Gold=new Color32(224,194,132,255);
        private CharacterAppearanceData[] styles;
        private MatchStampPanel stamps;
        private MatchResultPanel result;
        private int version=-1,step=-1,page,groupPage,lastNotice;
        private float noticeUntil;
        private AbilityStatusPanel detailPanel;
        private int detailActor=-1;
        private OnlinePokerSnapshot snapshot;
        private bool hasSnapshot,wasPending,wasCurrent;
        private string oldError="";
        private int lastRoomRevision=-1;
        /// <summary>既存シーンのソロ初期化を止め、共通卓を自動生成する。</summary>
        internal static bool TryEnter(MonoBehaviour owner,LobbyGameKind game,TMP_Text reference,TMP_FontAsset fallback,
            CardView preferredPrefab,Func<LobbyPokerRules,LobbyMatchSeat[],IOnlinePokerSession> factory,
            MatchRewardPolicy rewardPolicy,bool rewards,string bgm,OnlineTurnSceneView native=null,AbilityCutinPlayer cutin=null,CardFaceDesign initialFace=null,CardBackDesign initialBack=null,BoardDesign initialBoard=null)
        {
            var flow=OnlineMatchFlow.Current;
            if(flow==null||!flow.IsTurnVisit(game,owner.gameObject.scene.path))return false;
            bool ready=false;
            try
            {
                flow.ConfigureTurn(factory,rewardPolicy,rewards);
                var canvas=reference!=null?reference.GetComponentInParent<Canvas>():owner.GetComponentInChildren<Canvas>(true);
                if(canvas==null)canvas=owner.GetComponentInParent<Canvas>();
                if(canvas==null)canvas=UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude,FindObjectsSortMode.None).FirstOrDefault(c=>c.gameObject.scene==owner.gameObject.scene);
                if(canvas==null)throw new InvalidOperationException("オンライン卓 Canvas 未設定");
                var appearance=owner.GetComponent<TableAppearanceController>()??canvas.GetComponentInChildren<TableAppearanceController>(true);
                if(appearance!=null)appearance.RestoreLocalDesigns(flow.Characters);
                if(preferredPrefab==null)preferredPrefab=canvas.GetComponentsInChildren<CardHandView>(true).Select(h=>h.CardPrefab).FirstOrDefault(c=>c!=null);
                var ui=owner.gameObject.AddComponent<OnlineTurnTable>();
                ui.Initialize(flow,game,canvas.rootCanvas,reference!=null?reference.font:fallback,preferredPrefab,appearance,native,cutin,initialFace,initialBack,initialBoard);
                var audio=AudioManager.Instance;if(audio!=null&&!audio.PlayEquippedMatchBgm()&&!audio.PlayBgm(bgm))audio.PlayBgm("bgm.poker");
                ready=true;
            }
            catch(Exception e){Debug.LogException(e,owner);}
            finally{flow.ReportPokerTable(ready);owner.enabled=false;}
            return true;
        }
        private void Initialize(OnlineMatchFlow online,LobbyGameKind kind,Canvas canvas,TMP_FontAsset assigned,CardView cardPrefab,TableAppearanceController appearance,OnlineTurnSceneView scene,AbilityCutinPlayer cutin,CardFaceDesign initialFace,CardBackDesign initialBack,BoardDesign initialBoard)
        {
            flow=online;network=OnlineMatchFlow.Manager;game=kind;prefab=cardPrefab;
            font=assigned!=null?assigned:TMP_Settings.defaultFontAsset;
            face=appearance!=null?appearance.FaceDesign:initialFace;back=appearance!=null?appearance.BackDesign:initialBack;board=appearance!=null?appearance.BoardDesign:initialBoard;
            tableAppearance=appearance;native=scene!=null&&scene.Valid(LobbyRoomPolicy.SeatCount(game))?scene:null;
            if(game!=LobbyGameKind.Snack&&native==null)throw new InvalidOperationException("オンライン卓：ソロ用座席参照が不足しています。");
            cutins=(native!=null?native.Cutin:cutin);if(cutins==null)cutins=canvas.GetComponentInChildren<AbilityCutinPlayer>(true);
            // 外観Controllerがないシーンでも、各端末の所有済み装備を復元する。
            if(appearance==null&&flow.Characters!=null)
            {
                var progress=CoinWallet.ReadProgress();
                foreach(var prize in Game.Progression.GachaService.GetPrizes(flow.Characters))
                {
                    if(!Game.Progression.GachaService.IsOwned(flow.Characters,progress,prize))continue;
                    if(prize.Kind==Game.Progression.PrizeKind.Face&&prize.Id==progress.FaceId)face=prize.Face;
                    if(prize.Kind==Game.Progression.PrizeKind.Back&&prize.Id==progress.BackId)back=prize.Back;
                    if(prize.Kind==Game.Progression.PrizeKind.Board&&prize.Id==progress.BoardId)board=prize.Board;
                }
            }
            backgroundColor=board!=null?board.BackgroundColor:new Color32(24,49,40,255);
            panelColor=board!=null?board.PanelColor:new Color32(49,79,67,255);
            labelColor=board!=null?board.LabelColor:new Color32(248,236,203,255);
            root=Rect(canvas.transform,"OnlineTurnTable",0,0,1,1);
            if(native!=null)
            {
                native.Initialize(this,canvas);
                heading=native.Heading;status=native.Status;noticeText=native.Message;
                panels=native.Seats.Select(v=>(RectTransform)v.transform).ToArray();
                actions=Rect(root,"ActionBar",.02f,.024f,.98f,.085f);
                status.text="全員のロード完了を待っています…";
            }
            else
            {
                background=Paint(root,backgroundColor,board!=null?board.BackgroundSprite:null);
                background.raycastTarget=false;
                if(board!=null)background.preserveAspect=board.BackgroundPreserveAspect;
                heading=Text(root,LobbyRoomPolicy.GameName(game)+" / オンライン",.02f,.935f,.98f,.99f,35);
                status=Text(root,"全員のロード完了を待っています…",.05f,.875f,.95f,.93f,25);
                panels=new RectTransform[LobbyRoomPolicy.SeatCount(game)];
                for(int i=0;i<panels.Length;i++)panels[i]=Rect(root,"Seat"+i,.015f+i*.97f/panels.Length,.36f,.015f+(i+1)*.97f/panels.Length-.005f,.70f);
                table=Rect(root,"PublicTable",.22f,.705f,.78f,.875f);
                noticeText=Text(root,"",.015f,.30f,.985f,.35f,24);
                hand=Rect(root,"OwnHand",.03f,.105f,.97f,.30f);
                actions=Rect(root,"ActionBar",.015f,.025f,.985f,.09f);
            }
            banner=Rect(root,"AbilityCutin",.22f,.45f,.78f,.65f);
            Paint(banner,panelColor);bannerIcon=Paint(Rect(banner,"Portrait",.03f,.08f,.22f,.92f),Color.white);
            bannerIcon.preserveAspect=true;
            bannerText=Text(banner,"",.24f,.06f,.97f,.95f,32);
            banner.gameObject.SetActive(false);
            stamps=MatchStampPanel.Create(this,heading,panels[0],()=>hasSnapshot&&snapshot.Phase!=OnlinePokerPhase.Finished&&result==null,
                ()=>Current&&!AudioSettingsPanel.IsOpen&&info==null&&!DetailsOpen,game==LobbyGameKind.Snack?MatchStampPanel.Layout.Snack:MatchStampPanel.Layout.Common);
            if(stamps!=null)stamps.ConfigureOnline(network.RequestStamp);
            network.StampReceived+=OnStamp;
            network.PokerSnapshotReceived+=ReceiveSnapshot;
            if(network.HasPokerSnapshot)ReceiveSnapshot(network.Poker);
            if(cutins!=null){Transform layer=cutins.transform;while(layer.parent!=null&&layer.parent!=canvas.transform)layer=layer.parent;if(layer.parent==canvas.transform)layer.SetAsLastSibling();cutins.transform.SetAsLastSibling();}
        }
        private void Update()
        {
            if(!MatchIsLive)return;
            ReceiveSnapshot(network.Poker);
            if(!presenting&&incoming.Count>0&&(SceneLoader.Instance==null||!SceneLoader.Instance.IsLoading))
                StartCoroutine(PresentSnapshot());
            if(hasSnapshot&&(wasPending!=network.PokerPending||wasCurrent!=Current))
            {wasPending=network.PokerPending;wasCurrent=Current;RenderActions();}
            if(lastRoomRevision!=network.Room.Revision)
            {
                lastRoomRevision=network.Room.Revision;
                if(network.Room.Seats.Any(s=>s.Substituted)&&!string.IsNullOrEmpty(network.Room.Notice))
                    noticeText.text=network.Room.Notice;
            }
            if(oldError!=network.PokerError){oldError=network.PokerError;if(!string.IsNullOrEmpty(oldError))noticeText.text=oldError;}
            if(!presenting&&hasSnapshot&&incoming.Count==0&&version==snapshot.Version&&snapshot.Phase==OnlinePokerPhase.Finished&&result==null)ShowResult();
        }
        private string Name(int i)=>network.Room.Seats[i].Name+(network.Room.Seats[i].Substituted?" (CPU代打)":network.Room.Seats[i].Cpu?" (CPU)":i==snapshot.Viewer?" (YOU)":"");
        private void Render()
        {
            heading.text=LobbyRoomPolicy.GameName(game)+" / 第"+snapshot.Round+"/"+snapshot.MaxRounds+"局"+(game==LobbyGameKind.Snack?"   配当 "+snapshot.Pot+"点":"");
            status.text=PhaseLabel(snapshot.TableMessage)+"    "+(snapshot.Phase==OnlinePokerPhase.Result?"局終了":snapshot.Phase==OnlinePokerPhase.Finished?"試合終了":snapshot.Turn>=0?Name(snapshot.Turn)+" の手番":snapshot.CanAct?"カードを選択":"他の参加者を待っています");

            if(network.Room.Seats.Any(s=>s.Substituted))status.text+=" / CPU代打あり";
            styles=network.Room.Seats.Select(s=>flow.Appearances.ResolveAppearance(s.Appearance)).ToArray();
            if(native!=null)
            {
                if(tableAppearance!=null&&game==LobbyGameKind.Daifugo)
                {
                    var palette=snapshot.ReverseNumbers?(snapshot.ReverseRoles?native.CombinedPalette:native.RevolutionPalette):(snapshot.ReverseRoles?native.BackPalette:null);
                    if(tableAppearance.TemporaryPalette!=palette)tableAppearance.SetTemporaryPalette(palette,.25f);
                }
                native.Render(this,snapshot);
                noticeText.text=string.IsNullOrEmpty(snapshot.PrivateInfo)?(snapshot.Phase==OnlinePokerPhase.Result?"局終了":""):"本人のみ： "+snapshot.PrivateInfo;
                RenderActions();return;
            }
            // おやつ取り合いはソロ同様、目標札・4席・手札を縦に配置する。
            for(int local=0;local<panels.Length;local++)
            {
                int i=(snapshot.Viewer+local)%panels.Length;var s=snapshot.Seats[i];var p=panels[local];Clear(p);
                var style=styles[i];
                bool collision=s.HandName=="取り合い";
                var img=Paint(Rect(p,"Panel",0,0,1,1),collision?new Color32(105,43,46,255):panelColor,board!=null?board.PanelSprite:null);
                if(s.Won||collision){var outline=img.gameObject.AddComponent<Outline>();outline.effectColor=collision?new Color32(255,125,125,255):Gold;outline.effectDistance=new Vector2(3,-3);}
                var portrait=Rect(p,"Portrait",.36f,.68f,.64f,.98f);
                var icon=Paint(portrait,Color.white);var sprite=Icon(i);
                if(sprite!=null)CircularCutinPortrait.Create(icon).Apply(sprite,style!=null?style.AccentColor:Gold,3f,style);
                var infoBtn=portrait.gameObject.AddComponent<Button>();infoBtn.targetGraphic=icon;int actor=i;infoBtn.onClick.AddListener(()=>ShowInfo(actor));
                var name=Text(p,Name(i)+"  "+s.Points+"点",.02f,.57f,.98f,.70f,23);
                CustomizationSeatTitle.PresentItem(name,flow.Appearances.FindTitle(network.Room.Seats[i].Appearance.TitleId));
                var revealed=Groups(i);
                if(revealed.Length>0){Cards(p,revealed[0].Cards,.24f,.19f,.76f,.57f,false,"snack-reveal:"+i);}
                else if(s.Submitted)Cards(p,new[]{-1},.24f,.19f,.76f,.57f,false,"snack-choice:"+i);
                else Text(p,"選択中…",.10f,.19f,.90f,.57f,23);
                Text(p,s.HandName+" / 残り "+s.CardCount+"枚",.02f,.08f,.98f,.19f,20);
                Text(p,s.AbilityStatus??"",.01f,.0f,.99f,.085f,18);
            }
            Clear(table);
            Text(table,"目標カード",0,.05f,.33f,.95f,24);
            Cards(table,snapshot.Field??Array.Empty<int>(),.33f,.0f,.67f,1,false,"snack-target");
            Text(table,snapshot.Phase==OnlinePokerPhase.Result?"公開完了":"全員選択後に公開",.67f,.05f,1,.95f,24);
            Clear(hand);
            Cards(hand,snapshot.Seats[snapshot.Viewer].Cards??Array.Empty<int>(),.01f,.03f,.99f,.94f,snapshot.CanAct,"snack-hand");
            noticeText.text=string.IsNullOrEmpty(snapshot.PrivateInfo)?"": "本人のみ： "+snapshot.PrivateInfo;
            RenderActions();
        }
        private Sprite Icon(int i)
        {
            var a=styles[i];if(a==null)return null;var s=snapshot.Seats[i];
            return s.Blackened&&a.BlackenedIcon!=null?a.BlackenedIcon:s.Won&&snapshot.Phase==OnlinePokerPhase.Result&&a.HappyIcon!=null?a.HappyIcon:a.NormalIcon;
        }
        private void RenderActions()
        {
            if(!hasSnapshot)return;
            Clear(actions);
            if(snapshot.Phase==OnlinePokerPhase.Result)
            {
                if(network.Hosting){var b=Button(actions,snapshot.Round>=snapshot.MaxRounds?"リザルト":"次の局",.30f,.05f,.70f,.95f,()=>Send(OnlinePokerAction.Advance));b.interactable=Current;}
                else Text(actions,"ホストの進行を待っています",.02f,0,.70f,1f,24);
                if(game==LobbyGameKind.Snack)AddSnackNavigation();
                return;
            }
            if(snapshot.Phase==OnlinePokerPhase.Finished)return;
            var options=snapshot.Options??Array.Empty<string>();
            
            var items=new List<(string Label,Action Click,bool Enabled)>();
            void Group(string caption,Func<string,bool> match,bool useActual=false)
            {
                var ids=Enumerable.Range(0,options.Length).Where(i=>match(options[i])).ToArray();
                items.Add((useActual&&ids.Length==1?options[ids[0]]:caption,()=>{if(ids.Length==1)ChooseOption(ids[0]);else if(ids.Length>1)ShowOptions(caption,ids);},ids.Length>0));
            }
            if(game==LobbyGameKind.Daifugo||game==LobbyGameKind.Seven)
            {
                Group("出す",x=>x=="出す"||x=="並べる"||x.StartsWith("JOKER")||x.Contains("確定")||x=="カード交換",true);
                Group("パス",x=>x=="パス"||x=="見送る",true);
                items.Add(("並び替え",()=>{descending=!descending;RefreshOwnOrder();},true));
                items.Add(("選択解除",()=>Send(OnlinePokerAction.Select,0,Array.Empty<int>()),true));
                Group("能力",x=>x.StartsWith("能力 / "));
            }
            else if(game==LobbyGameKind.Blackjack)
            {
                if(options.Any(x=>x.StartsWith("賭け")))foreach(int index in Enumerable.Range(0,options.Length)){int i=index;items.Add((options[i],()=>ChooseOption(i),true));}
                else if(options.Any(x=>x.StartsWith("保険")))Group("保険",x=>x.StartsWith("保険"));
                else{Group("HIT",x=>x=="HIT");Group("STAND",x=>x=="STAND");Group("DOUBLE",x=>x.StartsWith("DOUBLE"));Group("SPLIT",x=>x=="SPLIT");Group("SURRENDER",x=>x=="SURRENDER");Group("能力",x=>x.StartsWith("能力 / "));}
            }
            else if(game==LobbyGameKind.SevenBridge)
            {
                Group("山札を引く",x=>x=="ドロー");Group("組を公開",x=>x=="公開");Group("1枚捨てる",x=>x=="捨てる");
                items.Add(("選択解除",()=>Send(OnlinePokerAction.Select,0,Array.Empty<int>()),true));Group("付け札",x=>x.StartsWith("付け札 / "));Group("能力",x=>x.StartsWith("能力 / "));Group("連携",x=>x.StartsWith("連携 / "));
            }
            else
            {
                Group("札を確定",x=>x=="札を確定");Group("能力",x=>x.StartsWith("能力 / "));
                items.Add(("設定",()=>AudioSettingsPanel.Open(font),true));items.Add(("ロビーへ戻る",Return,true));
            }
            for(int i=0;i<items.Count;i++){var item=items[i];float w=1f/items.Count;var b=Button(actions,item.Label,i*w+.005f,.04f,(i+1)*w-.005f,.96f,item.Click);b.interactable=item.Enabled&&((item.Label=="設定"||item.Label=="ロビーへ戻る")||Current&&snapshot.CanAct);}
        }
        private void AddSnackNavigation()
        {
            Button(actions,"設定",.72f,.05f,.845f,.95f,()=>AudioSettingsPanel.Open(font));
            Button(actions,"戻る",.855f,.05f,.995f,.95f,Return);
        }
        private bool DetailsOpen=>detailPanel!=null&&detailPanel.gameObject.activeSelf;
        private string DetailText(int i)=>Name(i)+"\n\n"+snapshot.Seats[i].AbilityDescription+"\n\n【現在の状態】\n"+snapshot.Seats[i].AbilityStatus;
        private void ShowInfo(int i)
        {
            if(!hasSnapshot||presenting)return;
            if(info!=null){Destroy(info.gameObject);info=null;}
            if(detailPanel==null)detailPanel=AbilityStatusPanel.Create(root,font,Vector2.zero,Vector2.one,panelColor,labelColor,26);
            detailActor=i;detailPanel.Show(DetailText(i));
        }
        private void Select(int id)
        {
            var list=(snapshot.Selection??Array.Empty<int>()).ToList();
            if(list.Contains(id))list.Remove(id);
            else{if(game==LobbyGameKind.Seven||game==LobbyGameKind.Snack)list.Clear();list.Add(id);}
            Send(OnlinePokerAction.Select,0,list.ToArray());
        }
        private void Send(OnlinePokerAction action,int amount=0,int[] cards=null)
        {
            if(!Current||AudioSettingsPanel.IsOpen||info!=null||DetailsOpen)return;
            if(network.RequestPoker(action,amount,cards))AudioManager.Instance?.PlaySe("se.card.select");
        }
        private void Cards(RectTransform parent,int[] ids,float x,float y,float r,float t,bool selectable,string key="")
        {
            if(ids.Length==0)return;
            // 親の幅を利用して枚数に応じて詰める。横に溢れない。
            float width=key=="snack-hand"?Math.Min((r-x)/ids.Length,.13f):(r-x)/ids.Length;
            if(ids.Length>8)width=(r-x)/ids.Length;
            float start=(x+r-width*ids.Length)/2;
            for(int i=0;i<ids.Length;i++)Card(parent,ids[i],start+i*width+.002f,y,start+(i+1)*width-.002f,t,selectable,selectable&&(snapshot.Selection??Array.Empty<int>()).Contains(ids[i]),key,i);
        }
        private void Card(RectTransform parent,int id,float x,float y,float r,float t,bool selectable,bool selected,string key="",int index=0)
        {
            if(game==LobbyGameKind.Snack&&selectable)selectable=(snapshot.LegalSelection??Array.Empty<int>()).Contains(id);
            var holder=Rect(parent,"Card"+id,x,y,r,t);
            // 内側のカードだけ縦横比を維持する。
            var fit=Rect(holder,"Fit",0,0,1,1);var fitter=fit.gameObject.AddComponent<AspectRatioFitter>();fitter.aspectMode=AspectRatioFitter.AspectMode.FitInParent;fitter.aspectRatio=350f/490f;
            if(prefab!=null)
            {
                var card=Instantiate(prefab,fit,false);var rt=(RectTransform)card.transform;rt.anchorMin=Vector2.zero;rt.anchorMax=Vector2.one;rt.offsetMin=rt.offsetMax=Vector2.zero;rt.localScale=Vector3.one;
                card.ApplyDesigns(face,back);
                if(id<0)card.BindHidden();else card.Bind(CardData.FromId(id),true,selectable);
                card.SetSelected(selected&&selectable,false);if(selectable&&id>=0)card.Clicked+=_=>Select(id);
                QueueSnackCard(card,key,index,id);
            }
            else
            {
                var c=Paint(fit,id<0?(back!=null?back.BackColor:panelColor):(face!=null?face.BackgroundColor:Color.white),id<0?back?.BackSprite:face?.GetFullFace(CardData.FromId(id)));
                if(selected)c.color=Gold;
                if(id>=0&&c.sprite==null)Text(fit,Daifugo.DaifugoMatch.CardLabel(CardData.FromId(id)),0,0,1,1,28).color=CardData.FromId(id).IsRed?Color.red:Color.black;
                if(selectable&&id>=0){var btn=fit.gameObject.AddComponent<Button>();btn.targetGraphic=c;btn.onClick.AddListener(()=>Select(id));}
            }
        }
        private void PresentNotice(OnlinePokerNotice n)
        {
            banner.gameObject.SetActive(true);banner.SetAsLastSibling();
            bannerText.text=(n.Actor>=0?Name(n.Actor)+(n.Partner>=0?" × "+Name(n.Partner):"")+"\n":"")+n.Name+"\n"+n.Detail+" "+n.Usage;
            bannerIcon.sprite=n.Actor>=0?Icon(n.Actor):null;bannerIcon.enabled=bannerIcon.sprite!=null;
            banner.localScale=Vector3.one*.90f;banner.DOScale(Vector3.one,.18f).SetUpdate(true).SetEase(Ease.OutCubic);
            AudioManager.Instance?.PlaySe(n.Partner>=0?"se.cutin.bond":"se.cutin.ability");
            noticeUntil=Time.unscaledTime+.85f;
        }
        private void OnStamp(OnlineStampNotice notice)
        {
            if(!hasSnapshot||stamps==null)return;
            var item=CustomizationService.Catalog?.Find(notice.StampId);
            if(!CustomizationService.Valid(item,CustomizationCategory.Stamp,""))return;
            bool own=notice.Seat==snapshot.Viewer;
            try {if(own)CustomizationService.RecordUse(item.Id);else if(CoinWallet.ReadProgress().Customization.HideStamps)return;}catch(Exception e){Debug.LogWarning(e.Message);}
            int local=(notice.Seat-snapshot.Viewer+panels.Length)%panels.Length;stamps.ShowOnlineStamp(item,panels[local],own);
        }
        private void ShowResult()
        {
            if(info!=null){Destroy(info.gameObject);info=null;}
            if(detailPanel!=null)detailPanel.Hide();
            var order=Enumerable.Range(0,panels.Length).OrderByDescending(i=>snapshot.Seats[i].Points).ToArray();
            var entries=order.Select(i=>new MatchResultEntry(1+snapshot.Seats.Count(x=>x.Points>snapshot.Seats[i].Points),Name(i),snapshot.Seats[i].Points,Icon(i),styles[i],i==snapshot.Viewer)).ToArray();
            var titles=order.Select(i=>flow.Appearances.FindTitle(network.Room.Seats[i].Appearance.TitleId)).ToArray();
            result=MatchResultPanel.Create(root.parent,font);result.ConfigureCoinMotion(new CoinRewardMotionSettings());
            var saved=flow.GetPokerResult(snapshot);AudioManager.Instance?.PlayBgm("bgm.result");
            result.Show(entries,snapshot.Round,snapshot.MaxRounds,saved.Coins,saved.Balance,saved.Saved,saved.Message,Return,null,null,null,network.Hosting?"ロビーへ戻る":"退出",titles);
        }
        private void Return(){if(network.Hosting)network.RequestRoom(LobbyRoomAction.Return);else network.Leave("ルームを退出しました。");}
        private static RectTransform Rect(Transform parent,string name,float x,float y,float r,float t)
        {
            var go=new GameObject(name,typeof(RectTransform));go.layer=parent.gameObject.layer;
            var rt=(RectTransform)go.transform;rt.SetParent(parent,false);rt.anchorMin=new Vector2(x,y);rt.anchorMax=new Vector2(r,t);rt.offsetMin=rt.offsetMax=Vector2.zero;return rt;
        }
        private static Image Paint(RectTransform rt,Color color,Sprite sprite=null)
        {var img=rt.gameObject.AddComponent<Image>();img.color=color;img.sprite=sprite;return img;}
        private TMP_Text Text(Transform parent,string value,float x,float y,float r,float t,int size)
        {
            var text=Rect(parent,"Text",x,y,r,t).gameObject.AddComponent<TextMeshProUGUI>();if(font!=null)text.font=font;
            text.text=value;text.richText=false;text.fontSize=size;text.enableAutoSizing=true;text.fontSizeMin=12;text.fontSizeMax=size;text.alignment=TextAlignmentOptions.Center;text.color=labelColor;text.raycastTarget=false;return text;
        }
        private Button Button(Transform parent,string value,float x,float y,float r,float t,Action click)
        {
            var rt=Rect(parent,"Button",x,y,r,t);
            var source=native?.Controls?.FirstOrDefault(v=>v!=null&&v.targetGraphic is Image);
            var srcImage=source!=null?source.targetGraphic as Image:null;
            var img=Paint(rt,srcImage!=null?srcImage.color:Gold,srcImage!=null?srcImage.sprite:null);
            if(srcImage!=null)img.type=srcImage.type;
            var b=rt.gameObject.AddComponent<Button>();b.targetGraphic=img;
            if(source!=null){b.colors=source.colors;b.transition=source.transition;}
            var caption=Text(rt,value,.025f,.025f,.975f,.975f,23);
            var srcText=source!=null?source.GetComponentInChildren<TMP_Text>(true):null;
            caption.color=srcText!=null?srcText.color:new Color32(34,49,39,255);
            b.onClick.AddListener(()=>click());UIButtonSound.Attach(b);return b;
        }
        private static void Clear(Transform parent){for(int i=parent.childCount-1;i>=0;i--){var child=parent.GetChild(i);child.gameObject.SetActive(false);Destroy(child.gameObject);}}
        private void OnDestroy(){if(cutins!=null)cutins.CancelAll();if(network!=null){network.StampReceived-=OnStamp;network.PokerSnapshotReceived-=ReceiveSnapshot;}if(banner!=null)banner.DOKill();if(stamps!=null)Destroy(stamps.gameObject);}
    }
}
