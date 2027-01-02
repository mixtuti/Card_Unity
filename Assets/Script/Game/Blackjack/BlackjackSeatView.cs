using System;
using System.Linq;
using Framework.Abilities.UI;
using Framework.Audio;
using Game.Cards;
using Game.Cards.UI;
using Game.Characters;
using Game.Table.Design;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;

namespace Game.Blackjack
{
    /// <summary>既存席の手札領域をスプリット時だけ2分割する。シーン・Prefabの再生成は不要。</summary>
    public sealed partial class BlackjackSeatView : MonoBehaviour
    {

        /// <summary>通信で許可された公開情報だけを既存の座席へ表示する。</summary>
        internal void PresentOnline(Game.Online.OnlineTurnTable table,int actor)
        {
            RestoreStatusGraphics();
            table.PresentSeat(icon,playerName,status,points,turnFrame,ref portrait,actor);
            var groups=table.Groups(actor);
            if(groups.Length>1)status.text=string.Join("\n",groups.Select(g=>g.Label))+" / "+status.text;
            bool split=groups.Length>1;
            var r=(RectTransform)hand.transform;
            r.anchorMin=min;r.anchorMax=split?new Vector2(Mathf.Lerp(min.x,max.x,.49f),max.y):max;r.offsetMin=offsetMin;r.offsetMax=offsetMax;
            if(second!=null)
            {
                var sr=(RectTransform)second.transform;sr.anchorMin=new Vector2(Mathf.Lerp(min.x,max.x,.51f),min.y);sr.anchorMax=max;
                sr.offsetMin=offsetMin;sr.offsetMax=offsetMax;second.gameObject.SetActive(split);
            }
            for(int i=0;i<2;i++)
            {
                var h=HandAt(i);if(h==null)continue;
                var ids=i<groups.Length?groups[i].Cards:Array.Empty<int>();
                table.PresentHand(h,ids,false,table.DealOrigin);
                var label=i<groups.Length?groups[i].Label:"";
                // 結果が公開されたハンドのみ色を変える。伏せ札から状態を推測しない。
                bool visible=ids.Length>0&&ids.All(id=>id>=0);
                var kind=!visible?HandVisual.Normal:label.Contains("BUST")?HandVisual.Bust:
                    label.Contains("Natural")||label.Contains("BLACK JACK")?HandVisual.Natural:
                    label.Contains("SURRENDER")?HandVisual.Surrender:label.Contains("21点")?HandVisual.TwentyOne:HandVisual.Normal;
                var previous=previousVisuals[i];previousVisuals[i]=kind;PositionFrame(i);
                var frame=stateFrames[i];if(frame==null)continue;
                if(pulseTweens[i]!=null){pulseTweens[i].Kill();pulseTweens[i]=null;}
                frame.gameObject.SetActive(kind!=HandVisual.Normal);
                if(kind==HandVisual.Bust){frame.color=bustPanelColor;stateOutlines[i].effectColor=bustFrameColor;for(int j=0;j<h.Count;j++)Gray(h.GetCardView(j).transform);}
                else if(kind!=HandVisual.Normal){frame.color=kind==HandVisual.Natural?naturalPanelColor:new Color(.45f,.65f,.50f,.25f);stateOutlines[i].effectColor=kind==HandVisual.Natural?naturalFrameColor:twentyOneFrameColor;}
                if(kind!=previous&&(kind==HandVisual.Natural||kind==HandVisual.TwentyOne))PulseState(i);
            }
            if(groups.Length>0&&groups.All(g=>g.Label.Contains("BUST"))){Tint(GetComponent<Image>(),bustPanelColor);if(portrait!=null)Gray(portrait.transform);}
            if(infoButton!=null)infoButton.transform.SetAsLastSibling();
        }
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text playerName,status,points;
        [SerializeField] private Outline turnFrame;
        [SerializeField] private CardHandView hand;
        private CircularCutinPortrait portrait;
        private CardHandView second;
        private Button infoButton;
        private Vector2 min,max,offsetMin,offsetMax;
        private int[][] displayed={Array.Empty<int>(),Array.Empty<int>()};
        public CardHandView Hand=>hand;
        public bool IsConfigured=>icon!=null&&playerName!=null&&status!=null&&points!=null&&turnFrame!=null&&hand!=null&&hand.IsConfigured;

        public CardHandView HandAt(int index)=>index==0?hand:second;
        public void Initialize(Action onInfo)
        {
            if(second!=null)return;
            var rect=(RectTransform)hand.transform;
            min=rect.anchorMin;max=rect.anchorMax;offsetMin=rect.offsetMin;offsetMax=rect.offsetMax;
            // 配札前の空コンテナを複製。CardHandViewのPrefab・contentRootも保持される。
            second=Instantiate(hand,hand.transform.parent,false);second.name="SplitHand";second.gameObject.SetActive(false);
            InitializeStatusFrames();
            var obj=new GameObject("AbilityInfo",typeof(RectTransform),typeof(Image),typeof(Button));
            var r=(RectTransform)obj.transform;r.SetParent(icon.transform,false);r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;
            var img=obj.GetComponent<Image>();img.color=new Color(1,1,1,.001f);img.raycastTarget=true;
            infoButton=obj.GetComponent<Button>();infoButton.targetGraphic=img;infoButton.transition=Selectable.Transition.None;
            infoButton.onClick.AddListener(()=>onInfo?.Invoke());UIButtonSound.Attach(infoButton);
        }

        public void Render(CharacterData character,BlackjackSeat seat,bool dealer,bool turn,bool reveal,bool settled,bool human,bool focus,
            string abilityStatus="",Sprite twinIcon=null,string twinSuffix="",bool deferPresentation=false)
        {
            RestoreStatusGraphics();
            var style=character.EquippedAppearance;
            playerName.text=character.DisplayName+twinSuffix+(human?" (YOU)":focus?" (視点)":"")+(dealer?" / DEALER":"");
            Framework.Customization.CustomizationSeatTitle.Present(playerName,human);
            points.text=seat.Points+"点"+(settled?" ("+Signed(seat.Delta)+")":"")+(seat.Insurance>0?" / 保険 "+seat.Insurance:"");
            if(settled&&seat.Insurance>0)points.text+=" ("+Signed(seat.InsuranceDelta)+")";
            if(seat.State==BlackjackHandState.Out)status.text="今局は休み";
            else if(seat.Hands.All(h=>h.Hand.Count==0&&h.State!=BlackjackHandState.Failed))status.text=dealer?"ディーラー":seat.Bet>0?"賭け "+seat.Bet+"点":"賭け点を選択";
            else status.text=string.Join(seat.Hands.Count==1?"":"\n",seat.Hands.Select((h,i)=>
                (seat.Hands.Count>1?(turn&&seat.HandIndex==i?"▶":"")+"H"+(i+1)+" ":"")+HandStatus(h,reveal,settled)));
            if(!string.IsNullOrEmpty(abilityStatus))status.text+=" / "+abilityStatus;
            if(portrait==null)portrait=CircularCutinPortrait.Create(icon);
            Sprite face=style!=null?style.NormalIcon:null;
            if(style!=null&&settled)
            {
                if(seat.Outcome==BlackjackOutcome.Win&&style.HappyIcon!=null)face=style.HappyIcon;
                if(seat.Outcome==BlackjackOutcome.Lose&&style.SadIcon!=null)face=style.SadIcon;
            }
            if(twinIcon!=null)face=twinIcon;
            Color accent=style!=null?style.AccentColor:(Color)new Color32(232,203,139,255);
            portrait.Apply(face,accent,3f,style);
            if(infoButton!=null)infoButton.transform.SetAsLastSibling();
            turnFrame.enabled=turn||settled&&seat.Outcome==BlackjackOutcome.Win||dealer;
            turnFrame.effectColor=turn?(Color)new Color32(255,232,159,255):dealer?accent:(Color)new Color32(144,213,169,255);
            bool split=seat.Hands.Count>1&&second!=null;
            var r=(RectTransform)hand.transform;
            r.anchorMin=min;r.anchorMax=split?new Vector2(Mathf.Lerp(min.x,max.x,.49f),max.y):max;r.offsetMin=offsetMin;r.offsetMax=offsetMax;
            if(second!=null)
            {
                var s=(RectTransform)second.transform;s.anchorMin=new Vector2(Mathf.Lerp(min.x,max.x,.51f),min.y);s.anchorMax=max;s.offsetMin=offsetMin;s.offsetMax=offsetMax;
                if(second.gameObject.activeSelf!=split)second.gameObject.SetActive(split);
                if(split)
                {
                    var appearance=GetComponentInParent<TableAppearanceController>();
                    if(appearance!=null)second.SetDesigns(appearance.FaceDesign,appearance.BackDesign);
                }
                else if(displayed[1].Length>0){second.Clear();displayed[1]=Array.Empty<int>();}
            }
            for(int i=0;i<seat.Hands.Count;i++)
            {
                var target=HandAt(i);if(target==null)continue;
                int[] ids=seat.Hands[i].Hand.Select((c,j)=>reveal||j==0?c.Id:-1).ToArray();
                if(displayed[i].SequenceEqual(ids))continue;
                displayed[i]=ids;target.ShowCards(ids.Select(id=>CardData.FromId(id<0?0:id)).ToArray(),true,false);
                for(int j=0;j<ids.Length;j++)if(ids[j]<0)target.GetCardView(j).BindHidden();
            }
            ApplyHandPresentation(seat,reveal,deferPresentation);
        }
        private static string HandStatus(BlackjackHand h,bool reveal,bool settled)
        {
            if(h.State==BlackjackHandState.Failed)return "契約失敗 / 賭け "+h.Bet+(settled?" / "+Signed(h.Delta):"");
            if(h.Hand.Count==0)return "―";
            string total=reveal?h.Total+"点":BlackjackValue.Evaluate(new[]{h.Hand[0]}).Total+" + ?";
            string tag=!reveal?"":h.Natural?"BLACK JACK":h.State==BlackjackHandState.Failed?"契約失敗":
                h.State==BlackjackHandState.Surrender?"サレンダー":h.Total>21?"BUST":h.State==BlackjackHandState.Stand?"STAND":"";
            if(settled)tag+=" "+(h.Outcome==BlackjackOutcome.Win?"WIN":h.Outcome==BlackjackOutcome.Lose?"LOSE":"PUSH")+" "+Signed(h.Delta);
            return total+(reveal&&h.Bonus>0?" (補正+"+h.Bonus+")":"")+(h.Bet>0?" / 賭け "+h.Bet:"")+
                (h.Multiplier>1?" ×"+h.Multiplier:"")+(h.Doubled?" DOUBLE":"")+(tag.Length>0?" / "+tag:"")+
                (reveal&&!string.IsNullOrEmpty(h.Interference)?" / "+h.Interference:"");
        }
        public void FitCards(){Fit(hand);if(second!=null&&second.gameObject.activeSelf)Fit(second);}
        private static void Fit(CardHandView view)
        {
            if(view.Count==0)return;
            var rect=(RectTransform)view.transform;var layout=view.GetComponent<HorizontalLayoutGroup>();
            float spacing=layout!=null?layout.spacing:0f;
            float width=Mathf.Max(1f,Mathf.Min(rect.rect.height*112f/156f,(rect.rect.width-spacing*(view.Count-1))/view.Count));
            for(int i=0;i<view.Count;i++)
            {
                var card=view.GetCardView(i);var element=card.GetComponent<LayoutElement>()??card.gameObject.AddComponent<LayoutElement>();
                element.ignoreLayout=false;element.layoutPriority=100;element.minWidth=element.preferredWidth=width;
                element.minHeight=element.preferredHeight=width*156f/112f;element.flexibleWidth=element.flexibleHeight=0f;
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
        }
        private static string Signed(int value)=>value>0?"+"+value:value.ToString();
    }
}
