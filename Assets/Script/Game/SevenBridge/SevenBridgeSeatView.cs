using System;
using System.Collections.Generic;
using System.Linq;
using Framework.Abilities.UI;
using DG.Tweening;
using Game.Cards.UI;
using Game.Characters;
using Game.Table.Design;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.SevenBridge
{
    /// <summary>座席の情報と公開組を表示。手札の実データはここでは扱わない。</summary>
    public sealed class SevenBridgeSeatView : MonoBehaviour
    {
        /// <summary>実プレイヤーの称号を名前欄に表示する。</summary>
        public void PresentLocalTitle(bool localPlayer) => Framework.Customization.CustomizationSeatTitle.Present(playerName,localPlayer);


        /// <summary>公開済みの組をソロ版のMeldViewで描画する。伏せ札のIDは受け取らない。</summary>
        internal void PresentOnline(Game.Online.OnlineTurnTable table,int actor)
        {
            table.PresentSeat(icon,playerName,status,points,turnFrame,ref portrait,actor);
            var groups=table.Groups(actor);
            while(views.Count>groups.Length){var last=views[views.Count-1];views.RemoveAt(views.Count-1);last.gameObject.SetActive(false);Destroy(last.gameObject);}
            for(int i=0;i<groups.Length;i++)
            {
                if(i>=views.Count){var view=Instantiate(meldTemplate,meldRoot,false);view.gameObject.SetActive(true);views.Add(view);}
                views[i].PresentOnline(table,groups[i],actor,i);
            }
            if(infoButton!=null)infoButton.transform.SetAsLastSibling();
        }
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text playerName, status, points;
        [SerializeField] private Outline turnFrame;
        [SerializeField] private RectTransform meldRoot;
        [SerializeField] private SevenBridgeMeldView meldTemplate;
        private CircularCutinPortrait portrait;
        private Button infoButton;
        private readonly List<SevenBridgeMeldView> views = new List<SevenBridgeMeldView>();
        private Tween pulse, glow;
        private Vector3 statusScale = Vector3.one;
        private bool winning;
        private BridgeMeld[] shown = Array.Empty<BridgeMeld>();
        public bool IsConfigured => icon != null && playerName != null && status != null && points != null &&
            turnFrame != null && meldRoot != null && meldTemplate != null && meldTemplate.IsConfigured;

        public void Render(CharacterData character, BridgeSeat seat, bool turn, bool winner, bool focus,
            TableAppearanceController appearance, Action<int> attach,string abilityStatus="",bool blackened=false)
        {
            var style = character.EquippedAppearance;
            playerName.text = character.DisplayName + (focus ? " (視点)" : "");
            status.text = "手札 " + seat.Hand.Count + "枚 / " + seat.Melds.Count + "組" + (winner ? " / 上がり！" : "") + (string.IsNullOrEmpty(abilityStatus)?"":"\n"+abilityStatus);
            points.text = seat.Points + "点";
            if (portrait == null) portrait = CircularCutinPortrait.Create(icon);
            var face = style != null ? style.NormalIcon : null;
            if (winner && style != null && style.HappyIcon != null) face = style.HappyIcon;
            var accent = style != null ? style.AccentColor : (Color)new Color32(232, 203, 139, 255);
            bool hasDark=blackened&&style!=null&&style.BlackenedIcon!=null;
            if(hasDark)face=style.BlackenedIcon;
            portrait.Apply(face, accent, 3f, style, blackened&&!hasDark?(Color?)new Color(.45f,.45f,.45f,1):null);
            if (!winner && winning) StopWinnerGlow();
            winning = winner;
            turnFrame.enabled = turn || winner;
            if (glow == null || !glow.IsActive())
                turnFrame.effectColor = winner ? new Color32(255, 213, 112, 255) : new Color32(255, 232, 159, 255);
            if (shown.SequenceEqual(seat.Melds)) return;
            shown = seat.Melds.ToArray();
            // 公開札は組ごとに独立表示し、横スクロールで多数の組にも対応できる。
            for (int i = 0; i < views.Count; i++)
            {
                views[i].gameObject.SetActive(false); Destroy(views[i].gameObject);
            }
            views.Clear();
            for (int i = 0; i < seat.Melds.Count; i++)
            {
                int index = i;
                var view = Instantiate(meldTemplate, meldRoot, false);
                view.name = "Meld" + (i + 1);
                view.gameObject.SetActive(true);
                view.Bind(seat.Melds[i], appearance, () => attach(index));
                views.Add(view);
            }
        }
        /// <summary>既存のアイコン上に透明ボタンを設け、配置済みのアイコンを維持する。</summary>
        public void BindAbilityInfo(Action action)
        {
            if(infoButton!=null)return;
            var obj=new GameObject("AbilityInfo",typeof(RectTransform),typeof(Image),typeof(Button));
            var rt=(RectTransform)obj.transform;rt.SetParent(icon.transform,false);rt.anchorMin=Vector2.zero;rt.anchorMax=Vector2.one;rt.offsetMin=rt.offsetMax=Vector2.zero;
            var image=obj.GetComponent<Image>();image.color=new Color(1,1,1,0);
            infoButton=obj.GetComponent<Button>();infoButton.targetGraphic=image;infoButton.transition=Selectable.Transition.None;
            infoButton.onClick.AddListener(()=>action());Framework.Audio.UIButtonSound.Attach(infoButton);
        }
        public void SetAbilityInfoEnabled(bool enabled)
        {
            if(infoButton==null)return;
            infoButton.gameObject.SetActive(enabled);
            if(enabled)infoButton.transform.SetAsLastSibling();
        }
        /// <summary>非公開カードの移動先。実際の手札IDを表示に使わない。</summary>
        public Vector3 CardOrigin => icon.rectTransform.position;
        public void SetDealCount(int count) => status.text = "手札 " + count + "枚 / 0組";

        /// <summary>公開されているカードを検索する。</summary>
        public CardView FindPublicCard(int id)
        {
            foreach (var group in views)
            {
                var card = group.FindCard(id);
                if (card != null) return card;
            }
            return null;
        }

        /// <summary>横スクロールで見切れている付け札先を表示する。</summary>
        public void RevealCard(CardView card)
        {
            if (card == null) return;
            var scroll = meldRoot.GetComponentInParent<ScrollRect>();
            if (scroll == null || scroll.viewport == null) return;
            Canvas.ForceUpdateCanvases();
            var viewport = scroll.viewport;
            var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(viewport, card.transform);
            float overflow = meldRoot.rect.width - viewport.rect.width;
            if (overflow <= 0) return;
            float delta = bounds.max.x > viewport.rect.xMax ? bounds.max.x - viewport.rect.xMax :
                bounds.min.x < viewport.rect.xMin ? bounds.min.x - viewport.rect.xMin : 0f;
            if (Mathf.Abs(delta) < .1f) return;
            scroll.StopMovement();
            scroll.horizontalNormalizedPosition = Mathf.Clamp01(scroll.horizontalNormalizedPosition + delta / overflow);
            Canvas.ForceUpdateCanvases();
        }
        public void PulseStatus(float seconds, float scale)
        {
            if (pulse != null && pulse.IsActive()) { pulse.Kill(); status.rectTransform.localScale = statusScale; }
            statusScale = status.rectTransform.localScale;
            if (seconds <= 0 || scale <= 1) return;
            pulse = status.rectTransform.DOScale(statusScale * scale, seconds / 2f).SetLoops(2, LoopType.Yoyo)
                .SetEase(Ease.OutQuad).SetUpdate(true).OnComplete(() => status.rectTransform.localScale = statusScale);
        }
        /// <summary>局が終わるまで勝者枠を金色のまま緩やかに明滅させる。</summary>
        public void StartWinnerGlow(Color color, float seconds)
        {
            StopWinnerGlow();
            turnFrame.enabled = true; turnFrame.effectColor = color;
            if (seconds <= 0) return;
            glow = DOTween.To(() => turnFrame.effectColor, v => turnFrame.effectColor = v,
                new Color(color.r, color.g, color.b, .45f), seconds).SetLoops(-1, LoopType.Yoyo).SetUpdate(true);
        }
        private void StopWinnerGlow() { glow?.Kill(); glow = null; }
        private void OnDestroy() { pulse?.Kill(); StopWinnerGlow(); }
        public void FitCards() { foreach (var view in views) view.FitCards(); }
        public void SetAttachable(Func<int, bool> allowed)
        {
            for (int i = 0; i < views.Count; i++) views[i].SetAttachable(allowed(i));
        }
    }
}
