using Framework.Audio;
using System;
using DG.Tweening;
using Framework.Abilities.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Framework.Match.UI
{
    /// <summary>確定済みの試合結果を表示する。報酬保存やゲームルールには依存しない。</summary>
    public sealed class MatchResultPanel : MonoBehaviour
    {
        [SerializeField, Min(0)] private float enterSeconds = 0.25f;
        [SerializeField, Min(0)] private float countSeconds = 1.2f;
        [SerializeField, Min(0)] private float frameWidth = 4f;
        private TMP_FontAsset font;
        private CanvasGroup group;
        private Tween animation;
        private RectTransform content;
        private GameObject previousFocus;
        private Action finishCount;
        private CoinRewardMotionSettings coinMotionSettings;
        private Action clearCoinMotion;

        /// <summary>既存Canvasの上に共通リザルトを生成する。</summary>
        public static MatchResultPanel Create(Transform parent, TMP_FontAsset font)
        {
            var root = new GameObject("MatchResultPanel", typeof(RectTransform), typeof(CanvasGroup), typeof(Image), typeof(MatchResultPanel));
            root.transform.SetParent(parent, false);
            var view = root.GetComponent<MatchResultPanel>();
            view.font = font;
            view.group = root.GetComponent<CanvasGroup>();
            root.GetComponent<Image>().color = new Color(0.025f, 0.06f, 0.045f, 1f);
            Stretch((RectTransform)root.transform, Vector2.zero, Vector2.one);
            root.SetActive(false);
            return view;
        }

        /// <summary>このリザルトだけにコイン演出を設定する。未指定のゲームは従来の数字演出のまま。</summary>
        public void ConfigureCoinMotion(CoinRewardMotionSettings settings)
        {
            coinMotionSettings = settings;
        }

        /// <summary>確定済みの報酬をアニメーション表示する。再生中に保存は行わない。</summary>
        public void Show(MatchResultEntry[] entries, int rounds, int maxRounds, int coins, long balance, bool saved, string message, Action replay, Action title, Action characters = null, Action rules = null, string replayLabel = "もう一度遊ぶ", Framework.Customization.CustomizationItemData[] receivedTitles = null)
        {
            Hide();
            if (group == null) group = GetComponent<CanvasGroup>();
            if (group == null) group = gameObject.AddComponent<CanvasGroup>();
            previousFocus = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            group.alpha = 0;
            group.blocksRaycasts = true;
            group.interactable = true;
            content = Rect(transform, "Content", new Vector2(0.12f, 0.04f), new Vector2(0.88f, 0.96f));
            Text(content, "Title", "RESULT", 38, new Vector2(0, .88f), Vector2.one, new Color(1f,.86f,.53f));
            Text(content, "Rounds", $"消化局数 {rounds} / {maxRounds}", 23, new Vector2(0,.80f), new Vector2(1,.88f), Color.white);
            for (int i = 0; i < entries.Length; i++)
            {
                MatchResultEntry entry = entries[i];
                float top = .78f - i * .43f / entries.Length;
                float bottom = top - .40f / entries.Length;
                RectTransform row = Rect(content, "Rank" + i, new Vector2(0,bottom), new Vector2(1,top));
                Color theme = entry.Appearance != null ? entry.Appearance.PrimaryColor : new Color(.3f,.5f,.4f);
                Color accent = entry.Appearance != null ? entry.Appearance.AccentColor : new Color(1f,.84f,.5f);
                row.gameObject.AddComponent<Image>().color = Color.Lerp(new Color(.09f,.15f,.12f), theme, .28f);
                Text(row,"Rank",entry.Rank + "位",30,Vector2.zero,new Vector2(.17f,1),accent);
                RectTransform icon = Rect(row,"Icon",new Vector2(.18f,.05f),new Vector2(.32f,.95f));
                Sprite sprite = entry.Icon;
                if (entry.Appearance != null)
                {
                    Sprite expression = entry.Rank == 1 ? entry.Appearance.HappyIcon : entry.Appearance.SadIcon;
                    if (expression != null) sprite = expression;
                    else if (entry.Appearance.NormalIcon != null) sprite = entry.Appearance.NormalIcon;
                }
                CircularCutinPortrait.Create(icon.gameObject.AddComponent<Image>()).Apply(sprite,accent,frameWidth,entry.Appearance);
                var nameLabel = Text(row,"Name",entry.Name + (entry.IsPlayer ? "  (YOU)" : ""),28,new Vector2(.33f,0),new Vector2(.75f,1),Color.white);
                if(receivedTitles!=null && i<receivedTitles.Length) Framework.Customization.CustomizationSeatTitle.PresentItem(nameLabel,receivedTitles[i]);
                else Framework.Customization.CustomizationSeatTitle.Present(nameLabel,entry.IsPlayer);
                Text(row,"Points",entry.Points + "点",30,new Vector2(.76f,0),Vector2.one,accent);
            }
            TMP_Text reward = Text(content,"Reward",saved ? "獲得コイン +0" : message,32,new Vector2(0,.22f),new Vector2(1,.34f),new Color(1f,.83f,.4f));
            long before = balance - coins;
            TMP_Text wallet = Text(content,"Wallet",saved ? "所持コイン " + before.ToString("N0") : "",22,new Vector2(0,.14f),new Vector2(1,.22f),Color.white);
            finishCount = () => { if (saved) { reward.text = "獲得コイン +" + coins.ToString("N0"); wallet.text = "所持コイン " + balance.ToString("N0"); } };
            Button again = MakeButton(content,replayLabel,new Vector2(title==null&&characters==null&&rules==null ? .25f : 0,.065f),new Vector2(title==null&&characters==null&&rules==null ? .75f : .48f,.125f),() => { CompleteAnimation(); replay?.Invoke(); });
            if (characters != null) MakeButton(content,"キャラクター変更",new Vector2(.52f,.065f),new Vector2(1,.125f),() => { CompleteAnimation(); characters(); });
            if (rules != null) MakeButton(content,"ルール変更",new Vector2(0,0),new Vector2(.48f,.055f),() => { CompleteAnimation(); rules(); });
            if (title != null) MakeButton(content,"タイトルへ",new Vector2(.52f,0),new Vector2(1,.055f),() => { CompleteAnimation(); title(); });
            Button skip = MakeButton(content,"演出スキップ",new Vector2(.72f,.15f),new Vector2(1,.21f),CompleteAnimation);
            skip.gameObject.SetActive(saved && coins > 0);
            Action complete = finishCount;
            // コインカウント完了時に一回だけ再生する。スキップとTween完了の二重再生を防ぐ。
            bool countSoundPlayed = false;
            finishCount = () => { complete?.Invoke(); if (saved && coins > 0 && !countSoundPlayed) { countSoundPlayed = true; AudioManager.Instance?.PlaySe("se.reward.complete"); } skip.gameObject.SetActive(false); if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == skip.gameObject) EventSystem.current.SetSelectedGameObject(again.gameObject); };
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(again.gameObject);
            Sequence sequence = DOTween.Sequence().SetUpdate(true);
            sequence.Append(group.DOFade(1,enterSeconds));
            AudioManager.Instance?.PlaySe("se.result.show");
            if (saved && coins > 0)
            {
                sequence.AppendCallback(() => AudioManager.Instance?.PlaySe("se.reward.coins"));
                Action<int> display = value =>
                {
                    reward.text = "獲得コイン +" + value.ToString("N0");
                    wallet.text = "所持コイン " + (before + value).ToString("N0");
                };
                if (coinMotionSettings != null && coinMotionSettings.Enabled)
                {
                    // 描画だけを担当。CoinWalletへのアクセスは行わない。
                    Canvas.ForceUpdateCanvases();
                    sequence.Append(CoinRewardMotion.Build(content, reward.rectTransform, wallet.rectTransform,
                        coins, coinMotionSettings, display, out clearCoinMotion));
                }
                else sequence.Append(DOTween.To(() => 0, value => display(value), coins, countSeconds).SetEase(Ease.OutCubic));
            }
            sequence.OnComplete(() => { ResetCoinMotion(); finishCount?.Invoke(); });
            animation = sequence;
        }

        /// <summary>演出を即座に完了する。残高は変更しない。</summary>
        public void CompleteAnimation()
        {
            animation?.Kill();
            animation = null;
            if (group != null) group.alpha = 1;
            ResetCoinMotion();
            finishCount?.Invoke();
        }

        /// <summary>表示を終了して生成済みのUIを破棄する。</summary>
        public void Hide()
        {
            animation?.Kill();
            animation = null;
            finishCount = null;
            ResetCoinMotion();
            if (content != null) { content.gameObject.SetActive(false); Destroy(content.gameObject); content = null; }
            gameObject.SetActive(false);
            if (EventSystem.current != null && previousFocus != null && previousFocus.activeInHierarchy)
                EventSystem.current.SetSelectedGameObject(previousFocus);
            previousFocus = null;
        }

        /// <summary>スキップ・画面終了・通常完了のいずれでも飛行中の表示を残さない。</summary>
        private void ResetCoinMotion()
        {
            clearCoinMotion?.Invoke();
            clearCoinMotion = null;
        }

        private void OnDestroy()
        {
            animation?.Kill();
            ResetCoinMotion();
        }

        private static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static RectTransform Rect(Transform parent, string name, Vector2 min, Vector2 max)
        {
            var obj = new GameObject(name,typeof(RectTransform));
            obj.transform.SetParent(parent,false);
            var rect = (RectTransform)obj.transform;
            Stretch(rect,min,max);
            return rect;
        }

        private TMP_Text Text(Transform parent, string name, string value, float size, Vector2 min, Vector2 max, Color color)
        {
            var label = Rect(parent,name,min,max).gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) label.font = font;
            label.text = value;
            label.fontSize = size;
            label.enableAutoSizing = true;
            label.fontSizeMin = 10;
            label.fontSizeMax = size;
            label.alignment = TextAlignmentOptions.Center;
            label.color = color;
            label.raycastTarget = false;
            return label;
        }

        private Button MakeButton(Transform parent, string caption, Vector2 min, Vector2 max, Action action)
        {
            RectTransform rect = Rect(parent,caption,min,max);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = new Color(.74f,.62f,.38f);
            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            Text(rect,"Label",caption,24,Vector2.zero,Vector2.one,new Color(.09f,.15f,.12f));
            UIButtonSound.Attach(button);
            button.onClick.AddListener(() => action());
            return button;
        }
    }
}
