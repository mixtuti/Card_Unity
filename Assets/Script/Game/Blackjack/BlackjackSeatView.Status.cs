using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using Game.Cards.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Blackjack
{
    public sealed partial class BlackjackSeatView
    {
        [Header("BJ 状態色")]
        [SerializeField] private Color bustPanelColor=new Color32(74,80,80,255);
        [SerializeField] private Color bustFrameColor=new Color32(150,158,155,255);
        [SerializeField] private Color naturalFrameColor=new Color32(255,216,126,255);
        [SerializeField] private Color naturalPanelColor=new Color32(102,88,49,255);
        [SerializeField] private Color twentyOneFrameColor=new Color32(145,200,174,255);
        [SerializeField,Min(0f)] private float framePadding=3f;
        [SerializeField,Min(0f)] private float naturalPulseSeconds=.30f;
        private readonly Image[] stateFrames=new Image[2];
        private readonly Outline[] stateOutlines=new Outline[2];
        private readonly Tween[] pulseTweens=new Tween[2];
        private readonly HandVisual[] previousVisuals=new HandVisual[2];
        private Material grayMaterial;
        private enum HandVisual { Normal, Natural, Bust, TwentyOne, Surrender }

        private struct OriginalGraphic
        {
            public Color Color;
            public Material Material;
            public bool WasImage;
        }
        // 元のマテリアルと色を記録して戻す。カードや他ゲームのデザインアセットには一切書き込まない。
        private readonly Dictionary<Graphic,OriginalGraphic> savedGraphics=new Dictionary<Graphic,OriginalGraphic>();

        private void InitializeStatusFrames()
        {
            for(int i=0;i<stateFrames.Length;i++)
            {
                var target=HandAt(i);if(target==null)continue;
                var node=new GameObject("BJ_HandStatus"+(i+1),typeof(RectTransform),typeof(Image),typeof(Outline),typeof(LayoutElement));
                node.layer=target.gameObject.layer;node.transform.SetParent(target.transform.parent,false);
                node.GetComponent<LayoutElement>().ignoreLayout=true;
                node.transform.SetSiblingIndex(target.transform.GetSiblingIndex());
                var image=node.GetComponent<Image>();image.raycastTarget=false;
                var outline=node.GetComponent<Outline>();outline.effectDistance=new Vector2(2f,-2f);
                stateFrames[i]=image;stateOutlines[i]=outline;node.SetActive(false);
            }
            var shader=Resources.Load<Shader>("BlackjackGrayscale");
            if(shader==null)shader=Shader.Find("Game/Blackjack/UIGrayscale");
            if(shader!=null)grayMaterial=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
        }

        private void RestoreStatusGraphics()
        {
            foreach(var pair in savedGraphics)
            {
                if(pair.Key==null)continue;
                pair.Key.color=pair.Value.Color;
                if(pair.Value.WasImage)pair.Key.material=pair.Value.Material;
            }
            savedGraphics.Clear();
        }

        private void Tint(Graphic g,Color color,bool gray=false)
        {
            if(g==null)return;
            if(!savedGraphics.ContainsKey(g))
                savedGraphics.Add(g,new OriginalGraphic{Color=g.color,Material=g is Image?g.material:null,WasImage=g is Image});
            g.color=color;
            if(gray&&g is Image&&grayMaterial!=null)g.material=grayMaterial;
        }

        /// <summary>TMPのSDFマテリアルは変更せず、画像は専用シェーダーで実際に彩度を落とす。</summary>
        private void Gray(Transform root)
        {
            if(root==null)return;
            foreach(var g in root.GetComponentsInChildren<Graphic>(true))
            {
                Color c=g.color;float lum=.299f*c.r+.587f*c.g+.114f*c.b;
                Tint(g,new Color(lum,lum,lum,c.a),true);
            }
        }

        private static HandVisual Identify(BlackjackHand h,bool reveal)
        {
            if(!reveal||h.Hand.Count==0)return HandVisual.Normal;
            if(h.State==BlackjackHandState.Bust)return HandVisual.Bust;
            if(h.Natural)return HandVisual.Natural;
            if(h.State==BlackjackHandState.Surrender)return HandVisual.Surrender;
            if(h.Total==21)return HandVisual.TwentyOne;
            return HandVisual.Normal;
        }

        private void PositionFrame(int index)
        {
            if(stateFrames[index]==null||HandAt(index)==null)return;
            var source=(RectTransform)HandAt(index).transform;var frame=stateFrames[index].rectTransform;
            frame.anchorMin=source.anchorMin;frame.anchorMax=source.anchorMax;
            frame.offsetMin=source.offsetMin-Vector2.one*framePadding;
            frame.offsetMax=source.offsetMax+Vector2.one*framePadding;
        }

        /// <summary>スプリットは別々に色付け。伏せ札には状態色を付けない。</summary>
        private void ApplyHandPresentation(BlackjackSeat seat,bool reveal,bool defer)
        {
            for(int i=0;i<stateFrames.Length;i++)
            {
                if(stateFrames[i]==null)continue;
                bool present=i<seat.Hands.Count;
                HandVisual kind=present&&reveal?(defer&&seat.Hands[i].Hand.Count>0?previousVisuals[i]:Identify(seat.Hands[i],true)):HandVisual.Normal;
                previousVisuals[i]=kind;
                PositionFrame(i);
                var frame=stateFrames[i];
                if(pulseTweens[i]!=null){pulseTweens[i].Kill();pulseTweens[i]=null;}
                frame.gameObject.SetActive(kind!=HandVisual.Normal&&present);
                switch(kind)
                {
                    case HandVisual.Bust:
                        frame.color=bustPanelColor;stateOutlines[i].effectColor=bustFrameColor;
                        var cards=HandAt(i);
                        if(cards!=null)for(int k=0;k<cards.Count;k++)if(cards.GetCardView(k)!=null)Gray(cards.GetCardView(k).transform);
                        break;
                    case HandVisual.Natural:
                        frame.color=new Color(naturalPanelColor.r,naturalPanelColor.g,naturalPanelColor.b,.9f);
                        stateOutlines[i].effectColor=naturalFrameColor;break;
                    case HandVisual.TwentyOne:
                        frame.color=new Color(twentyOneFrameColor.r,twentyOneFrameColor.g,twentyOneFrameColor.b,.22f);
                        stateOutlines[i].effectColor=twentyOneFrameColor;break;
                    case HandVisual.Surrender:
                        frame.color=new Color(.47f,.43f,.34f,.65f);stateOutlines[i].effectColor=new Color(.82f,.76f,.62f);break;
                }
            }
            bool allBust=reveal&&seat.Hands.Count>0&&Enumerable.Range(0,seat.Hands.Count).All(i=>previousVisuals[i]==HandVisual.Bust);
            bool anyNatural=reveal&&Enumerable.Range(0,seat.Hands.Count).Any(i=>previousVisuals[i]==HandVisual.Natural);
            if(allBust)
            {
                Tint(GetComponent<Image>(),bustPanelColor);Tint(status,new Color32(240,240,237,255));
                if(portrait!=null)Gray(portrait.transform);
                turnFrame.enabled=true;turnFrame.effectColor=bustFrameColor;
            }
            else if(anyNatural)
            {
                var background=GetComponent<Image>();
                if(background!=null)Tint(background,Color.Lerp(background.color,naturalPanelColor,.55f));
                Tint(status,naturalFrameColor);
                turnFrame.enabled=true;turnFrame.effectColor=naturalFrameColor;
            }
        }

        /// <summary>レイアウトを動かさず、ハンド枠だけを短く発光させる。</summary>
        public void PulseState(int index)
        {
            if(index<0||index>=stateFrames.Length||stateFrames[index]==null||naturalPulseSeconds<=0f)return;
            var frame=stateFrames[index];
            pulseTweens[index]?.Kill();
            bool active=frame.gameObject.activeSelf;frame.gameObject.SetActive(true);
            Color rest=frame.color;
            if(!active)rest=new Color(twentyOneFrameColor.r,twentyOneFrameColor.g,twentyOneFrameColor.b,0f);
            frame.color=rest;
            Color flash=previousVisuals[index]==HandVisual.Natural?naturalFrameColor:twentyOneFrameColor;
            pulseTweens[index]=DOTween.Sequence().SetUpdate(true)
                .Append(frame.DOColor(flash,naturalPulseSeconds*.45f))
                .Append(frame.DOColor(rest,naturalPulseSeconds*.55f))
                .OnComplete(()=>{if(frame!=null&&!active)frame.gameObject.SetActive(false);});
        }

        private void OnDestroy()
        {
            foreach(var tween in pulseTweens)tween?.Kill();
            RestoreStatusGraphics();
            if(grayMaterial!=null)Destroy(grayMaterial);
        }
    }
}
