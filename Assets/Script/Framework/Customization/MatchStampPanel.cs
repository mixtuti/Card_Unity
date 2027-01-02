using System;
using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using Framework.Audio;
using Framework.SceneManagement;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Framework.Customization
{
    /// <summary>対戦中のスタンプ選択・送信演出。ゲームの進行や手札を変更しない。</summary>
    public sealed class MatchStampPanel : MonoBehaviour
    {
        public enum Layout { Common, Poker, Snack }
        private MonoBehaviour owner;
        private Func<bool> visible, available;
        private RectTransform root, anchor, overlay;
        private Button launcher, firstButton;
        private TMP_Text feedback;
        private TMP_FontAsset font;
        private MatchStampSettings settings;
        private bool ownSettings;
        private GameObject previousFocus;
        private sealed class BubbleState
        {
            public RectTransform View, Anchor;
            public Tween Motion;
            public float HideAt;
        }
        private readonly List<BubbleState> bubbles = new List<BubbleState>();
        private float nextSend;
        private Func<string,bool> onlineSend;
        private bool isOpen;
        // 使用完了通知。ソロでは即時、通信ではホストからの受理通知時。
        public event Action<string> StampSent;

        /// <summary>Canvas直下に一度だけ生成。UI素材の事前登録は不要。</summary>
        public static MatchStampPanel Create(MonoBehaviour owner, TMP_Text reference, RectTransform seatAnchor,
            Func<bool> visible, Func<bool> available, Layout layout = Layout.Common)
        {
            if(owner==null || reference==null)return null;
            var canvas=reference.GetComponentInParent<Canvas>();
            if(canvas==null)return null;
            var go=new GameObject("MatchStampUI",typeof(RectTransform),typeof(MatchStampPanel));
            go.layer=canvas.gameObject.layer;
            var rt=(RectTransform)go.transform;
            rt.SetParent(canvas.rootCanvas.transform,false);
            Set(rt,Vector2.zero,Vector2.one);
            var panel=go.GetComponent<MatchStampPanel>();
            panel.owner=owner;panel.visible=visible;panel.available=available;panel.anchor=seatAnchor;
            panel.root=rt;panel.font=reference.font;
            panel.settings=Resources.Load<MatchStampSettings>(MatchStampSettings.ResourcePath);
            if(panel.settings==null){panel.settings=ScriptableObject.CreateInstance<MatchStampSettings>();panel.ownSettings=true;}
            UnityEngine.Rect position=layout==Layout.Poker?panel.settings.PokerLauncher:layout==Layout.Snack?panel.settings.SnackLauncher:panel.settings.CommonLauncher;
            panel.launcher=panel.MakeButton(rt,"StampLauncher","スタンプ",position.min,position.max,panel.Toggle);
            panel.launcher.gameObject.SetActive(false);
            return panel;
        }

        /// <summary>再生成される座席でも演出の起点を最新の表示に合わせる。</summary>
        public void SetAnchor(RectTransform seatAnchor)
        {
            foreach(var b in bubbles)if(b.Anchor==anchor)b.Anchor=seatAnchor;
            anchor=seatAnchor;
        }

        /// <summary>オンラインではホストの受理通知を待って表示する。</summary>
        public void ConfigureOnline(Func<string,bool> send) => onlineSend=send;

        /// <summary>受理済みスタンプを送信者の席に表示する。リモートの所有権やローカル履歴は変更しない。</summary>
        public void ShowOnlineStamp(CustomizationItemData item, RectTransform seatAnchor, bool own)
        {
            if(item==null||!CanShow)return;
            if(own)StampSent?.Invoke(item.Id);
            ShowBubble(item,seatAnchor);
        }

        private bool CanShow => owner!=null && owner.isActiveAndEnabled && visible!=null && visible();
        private bool CanOpen => CanShow && available!=null && available() && !AudioSettingsPanel.IsOpen &&
            (SceneLoader.Instance==null || !SceneLoader.Instance.IsLoading);

        private void LateUpdate()
        {
            if(owner==null){Destroy(gameObject);return;}
            bool show=CanShow;
            launcher.gameObject.SetActive(show);
            launcher.interactable=CanOpen;
            if(!CanOpen)
            {
                if(isOpen)Close(show&&!AudioSettingsPanel.IsOpen);
                if(!show||AudioSettingsPanel.IsOpen||(SceneLoader.Instance!=null&&SceneLoader.Instance.IsLoading))ClearBubbles();
            }
            for(int i=bubbles.Count-1;i>=0;i--)
            {
                var b=bubbles[i];
                if(b.View==null||Time.unscaledTime>=b.HideAt)RemoveBubble(i);
                else PositionBubble(b);
            }
            if(isOpen&&overlay!=null&&EventSystem.current!=null)
            {
                var selected=EventSystem.current.currentSelectedGameObject;
                if((selected==null||!selected.transform.IsChildOf(overlay))&&firstButton!=null)
                    EventSystem.current.SetSelectedGameObject(firstButton.gameObject);
            }
        }

        private void Toggle()
        {
            if(isOpen){Close(true);return;}
            if(!CanOpen)return;
            Open();
        }

        /// <summary>装備順の最大8件を2行で表示。未装備の場合も理由を表示する。</summary>
        private void Open()
        {
            if(!CanOpen||isOpen)return;
            previousFocus=EventSystem.current!=null?EventSystem.current.currentSelectedGameObject:null;
            transform.SetAsLastSibling();
            overlay=Rect(root,"StampOverlay",Vector2.zero,Vector2.one);
            var backdrop=overlay.gameObject.AddComponent<Image>();backdrop.color=new Color(0,0,0,.48f);
            var panel=Rect(overlay,"StampPalette",new Vector2(.18f,.27f),new Vector2(.82f,.73f));
            var bg=panel.gameObject.AddComponent<Image>();bg.color=settings.PanelColor;
            var line=panel.gameObject.AddComponent<Outline>();line.effectColor=settings.AccentColor;line.effectDistance=new Vector2(2,-2);
            Label(panel,"Heading","スタンプ",new Vector2(.04f,.87f),new Vector2(.69f,.98f),32);
            var close=MakeButton(panel,"Close","閉じる",new Vector2(.75f,.87f),new Vector2(.97f,.98f),()=>Close(true));
            var items=CustomizationService.EquippedStamps();
            var buttons=new List<Button>();
            for(int i=0;i<items.Length;i++)
            {
                var item=items[i];int col=i%4,row=i/4;
                var min=new Vector2(.035f+col*.24f,.49f-row*.34f);
                var max=min+new Vector2(.225f,.31f);
                var b=MakeButton(panel,"Stamp_"+i,"",min,max,()=>Send(item));
                DrawStamp((RectTransform)b.transform,item,true);
                buttons.Add(b);
            }
            if(items.Length==0) Label(panel,"Empty","カスタマイズ画面でスタンプを装備してください。",new Vector2(.06f,.19f),new Vector2(.94f,.82f),28);
            feedback=Label(panel,"Status","画像または文字のスタンプを選択",new Vector2(.035f,.02f),new Vector2(.965f,.13f),23);
            buttons.Add(close);
            // パレットの外へコントローラーの選択が抜けないよう、明示ナビゲーションを設定する。
            for(int i=0;i<buttons.Count;i++)
            {
                var nav=new Navigation{mode=Navigation.Mode.Explicit};
                int last=buttons.Count-1;
                nav.selectOnLeft=buttons[(i+buttons.Count-1)%buttons.Count];
                nav.selectOnRight=buttons[(i+1)%buttons.Count];
                nav.selectOnUp=buttons[i==last?Mathf.Max(0,last-1):i>=4?i-4:last];
                nav.selectOnDown=buttons[i==last?0:i+4<last?i+4:last];
                buttons[i].navigation=nav;
            }
            firstButton=buttons[0];isOpen=true;
            if(EventSystem.current!=null)EventSystem.current.SetSelectedGameObject(firstButton.gameObject);
        }

        private void Send(CustomizationItemData item)
        {
            if(!isOpen||!CanOpen||item==null)return;
            if(Time.unscaledTime<nextSend){feedback.text="少し待ってから使用してください。";return;}
            if(onlineSend!=null)
            {
                // 所有は送信側で確認し、サーバーの受理後に使用履歴を保存する。
                if(!CustomizationService.EquippedStamps().Any(x=>x.Id==item.Id)||!onlineSend(item.Id))
                {feedback.text="スタンプを送信できません。";return;}
                nextSend=Time.unscaledTime+Mathf.Max(.1f,settings.CooldownSeconds);
                Close(true);
                return;
            }
            try
            {
                if(!CustomizationService.RecordUse(item.Id)){feedback.text="スタンプを使用できません。";return;}
            }
            catch(Exception e){Debug.LogException(e,this);feedback.text="使用履歴の保存に失敗しました。";return;}
            nextSend=Time.unscaledTime+Mathf.Max(.1f,settings.CooldownSeconds);
            Close(true);
            transform.SetAsLastSibling();
            ShowBubble(item,anchor);
            StampSent?.Invoke(item.Id);
        }

        /// <summary>席ごとに吹き出しを保持する。他の席のスタンプと上書きしない。</summary>
        private void ShowBubble(CustomizationItemData item, RectTransform seatAnchor)
        {
            for(int i=bubbles.Count-1;i>=0;i--)if(bubbles[i].Anchor==seatAnchor)RemoveBubble(i);
            var b=new BubbleState { Anchor=seatAnchor, HideAt=Time.unscaledTime+Mathf.Max(.1f,settings.DisplaySeconds) };
            b.View=Rect(root,"StampBubble",Vector2.zero,Vector2.one);
            var bg=b.View.gameObject.AddComponent<Image>();bg.color=settings.PanelColor;bg.raycastTarget=false;
            var outline=b.View.gameObject.AddComponent<Outline>();outline.effectColor=settings.AccentColor;outline.effectDistance=new Vector2(2,-2);
            var group=b.View.gameObject.AddComponent<CanvasGroup>();group.blocksRaycasts=false;group.interactable=false;
            DrawStamp(b.View,item,false);
            PositionBubble(b);
            // 選択パレットを表示中なら、受信スタンプはその背面へ置く。
            if(overlay!=null)b.View.SetSiblingIndex(overlay.GetSiblingIndex());
            bubbles.Add(b);
            if(settings.EnterSeconds>0)
            {
                b.View.localScale=Vector3.one*.74f;group.alpha=0;
                b.Motion=DOTween.Sequence().SetUpdate(true)
                    .Join(b.View.DOScale(1,settings.EnterSeconds).SetEase(Ease.OutBack))
                    .Join(group.DOFade(1,settings.EnterSeconds));
            }
            if(!string.IsNullOrEmpty(settings.SendSoundId))AudioManager.Instance?.PlaySe(settings.SendSoundId);
        }

        /// <summary>座席上を優先し、画面の内側に収める。</summary>
        private void PositionBubble(BubbleState b)
        {
            if(b.View==null)return;
            var bounds=root.rect;
            if(bounds.width<=1||bounds.height<=1)return;
            Vector2 center=new Vector2(.5f,.68f);
            if(b.Anchor!=null)
            {
                Vector3 world=b.Anchor.TransformPoint(new Vector3(b.Anchor.rect.center.x,b.Anchor.rect.yMax,0));
                Vector3 local=root.InverseTransformPoint(world);
                center=new Vector2((local.x-bounds.xMin)/bounds.width,(local.y-bounds.yMin)/bounds.height+.075f);
                if(center.y>.90f)center.y-=.16f;
            }
            center.x=Mathf.Clamp(center.x,.105f,.895f);center.y=Mathf.Clamp(center.y,.085f,.915f);
            Set(b.View,center-new Vector2(.10f,.075f),center+new Vector2(.10f,.075f));
        }

        private void DrawStamp(RectTransform cell,CustomizationItemData item,bool withName)
        {
            if(item.StampImage!=null)
            {
                var rect=Rect(cell,"Art",new Vector2(.08f,withName ? .25f : .06f),new Vector2(.92f,.94f));
                var img=rect.gameObject.AddComponent<Image>();img.sprite=item.StampImage;img.preserveAspect=true;img.raycastTarget=false;
                if(withName)Label(cell,"Name",item.DisplayName,new Vector2(.03f,.025f),new Vector2(.97f,.24f),21);
            }
            else Label(cell,"Message",item.StampText,new Vector2(.05f,.08f),new Vector2(.95f,.92f),withName?29:36);
        }

        private void Close(bool restoreFocus)
        {
            if(!isOpen)return;
            isOpen=false;
            if(overlay!=null){overlay.gameObject.SetActive(false);Destroy(overlay.gameObject);}
            overlay=null;firstButton=null;feedback=null;
            if(restoreFocus&&EventSystem.current!=null)
            {
                var selectable=previousFocus!=null?previousFocus.GetComponent<Selectable>():null;
                EventSystem.current.SetSelectedGameObject(selectable!=null&&selectable.IsActive()&&selectable.IsInteractable()?previousFocus:launcher.gameObject);
            }
            previousFocus=null;
        }

        private void RemoveBubble(int index)
        {
            var b=bubbles[index];
            b.Motion?.Kill();
            if(b.View!=null){b.View.gameObject.SetActive(false);Destroy(b.View.gameObject);}
            bubbles.RemoveAt(index);
        }

        private void ClearBubbles()
        {
            for(int i=bubbles.Count-1;i>=0;i--)RemoveBubble(i);
        }

        private void OnDestroy()
        {
            foreach(var b in bubbles)b.Motion?.Kill();
            bubbles.Clear();
            if(ownSettings&&settings!=null)Destroy(settings);
        }

        private Button MakeButton(Transform parent,string name,string text,Vector2 min,Vector2 max,UnityEngine.Events.UnityAction action)
        {
            var rt=Rect(parent,name,min,max);
            var img=rt.gameObject.AddComponent<Image>();img.color=settings.ButtonColor;
            var button=rt.gameObject.AddComponent<Button>();button.targetGraphic=img;
            var colors=button.colors;colors.normalColor=Color.white;colors.highlightedColor=settings.AccentColor;colors.selectedColor=settings.AccentColor;colors.disabledColor=new Color(.55f,.55f,.55f);button.colors=colors;
            button.onClick.AddListener(action);UIButtonSound.Attach(button);
            if(!string.IsNullOrEmpty(text))Label(rt,"Label",text,Vector2.zero,Vector2.one,24);
            return button;
        }

        private TMP_Text Label(Transform parent,string name,string value,Vector2 min,Vector2 max,float size)
        {
            var t=Rect(parent,name,min,max).gameObject.AddComponent<TextMeshProUGUI>();
            if(font!=null)t.font=font;t.text=value;t.color=settings.TextColor;t.richText=false;
            t.fontSize=size;t.enableAutoSizing=true;t.fontSizeMin=10;t.fontSizeMax=size;
            t.alignment=TextAlignmentOptions.Center;t.raycastTarget=false;t.overflowMode=TextOverflowModes.Ellipsis;
            return t;
        }

        private static RectTransform Rect(Transform parent,string name,Vector2 min,Vector2 max)
        {
            var go=new GameObject(name,typeof(RectTransform));go.layer=parent.gameObject.layer;
            var rt=(RectTransform)go.transform;rt.SetParent(parent,false);Set(rt,min,max);return rt;
        }

        private static void Set(RectTransform rt,Vector2 min,Vector2 max)
        {rt.anchorMin=min;rt.anchorMax=max;rt.offsetMin=rt.offsetMax=Vector2.zero;}
    }
}
