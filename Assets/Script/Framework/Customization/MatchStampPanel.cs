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
        private RectTransform root, anchor, overlay, bubble;
        private Button launcher, firstButton;
        private TMP_Text feedback;
        private TMP_FontAsset font;
        private MatchStampSettings settings;
        private bool ownSettings;
        private GameObject previousFocus;
        private Tween motion;
        private float nextSend, hideAt;
        private bool isOpen;
        // 将来オンラインで送信する側の連携点。現段階ではローカル表示のみ。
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
        public void SetAnchor(RectTransform seatAnchor) => anchor=seatAnchor;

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
                if(!show||AudioSettingsPanel.IsOpen||(SceneLoader.Instance!=null&&SceneLoader.Instance.IsLoading))ClearBubble();
            }
            if(bubble!=null)
            {
                if(Time.unscaledTime>=hideAt)ClearBubble();
                else PositionBubble();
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
            try
            {
                // 所有・装備が外れていないことを保存処理で再検証。
                if(!CustomizationService.RecordUse(item.Id)){feedback.text="スタンプを使用できません。";return;}
            }
            catch(Exception e){Debug.LogException(e,this);feedback.text="使用履歴の保存に失敗しました。";return;}
            nextSend=Time.unscaledTime+Mathf.Max(.1f,settings.CooldownSeconds);
            Close(true);
            ClearBubble();
            transform.SetAsLastSibling();
            bubble=Rect(root,"StampBubble",Vector2.zero,Vector2.one);
            var bg=bubble.gameObject.AddComponent<Image>();bg.color=settings.PanelColor;bg.raycastTarget=false;
            var outline=bubble.gameObject.AddComponent<Outline>();outline.effectColor=settings.AccentColor;outline.effectDistance=new Vector2(2,-2);
            var group=bubble.gameObject.AddComponent<CanvasGroup>();group.blocksRaycasts=false;group.interactable=false;
            DrawStamp(bubble,item,false);
            PositionBubble();
            hideAt=Time.unscaledTime+Mathf.Max(.1f,settings.DisplaySeconds);
            if(settings.EnterSeconds>0)
            {
                bubble.localScale=Vector3.one*.74f;group.alpha=0;
                motion=DOTween.Sequence().SetUpdate(true)
                    .Join(bubble.DOScale(1,settings.EnterSeconds).SetEase(Ease.OutBack))
                    .Join(group.DOFade(1,settings.EnterSeconds));
            }
            if(!string.IsNullOrEmpty(settings.SendSoundId)) AudioManager.Instance?.PlaySe(settings.SendSoundId);
            StampSent?.Invoke(item.Id);
        }

        /// <summary>プレイヤー座席の上を優先。画面端にかかる場合は内側に収める。</summary>
        private void PositionBubble()
        {
            if(bubble==null)return;
            var bounds=root.rect;
            if(bounds.width<=1||bounds.height<=1)return;
            Vector2 center=new Vector2(.5f,.68f);
            if(anchor!=null)
            {
                // 座席Rectそのものの四隅を使い、動的な手札や子UIの大きさには影響されない。
                Vector3 world=anchor.TransformPoint(new Vector3(anchor.rect.center.x,anchor.rect.yMax,0));
                Vector3 local=root.InverseTransformPoint(world);
                center=new Vector2((local.x-bounds.xMin)/bounds.width,(local.y-bounds.yMin)/bounds.height+.075f);
                if(center.y>.90f)center.y-=.16f;
            }
            center.x=Mathf.Clamp(center.x,.105f,.895f);center.y=Mathf.Clamp(center.y,.085f,.915f);
            Set(bubble,center-new Vector2(.10f,.075f),center+new Vector2(.10f,.075f));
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

        private void ClearBubble()
        {
            if(motion!=null){motion.Kill();motion=null;}
            if(bubble!=null){bubble.gameObject.SetActive(false);Destroy(bubble.gameObject);bubble=null;}
        }

        private void OnDestroy(){if(motion!=null)motion.Kill();if(ownSettings&&settings!=null)Destroy(settings);}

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
