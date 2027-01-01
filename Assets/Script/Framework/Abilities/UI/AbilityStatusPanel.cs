using Framework.Audio;
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Framework.Abilities.UI
{
    /// <summary>公開能力情報のスクロール表示。対戦のロジックや進行操作には依存しない。</summary>
    public sealed class AbilityStatusPanel : MonoBehaviour
    {
        /// <summary>再利用する詳細テキスト。</summary>
        private TMP_Text body;
        /// <summary>縦スクロール領域。</summary>
        private ScrollRect scroll;

        /// <summary>既存のCanvasに、指定のアンカーとフォントで詳細UIを生成する。</summary>
        public static AbilityStatusPanel Create(Transform parent, TMP_FontAsset font, Vector2 min, Vector2 max,
            Color background, Color foreground, float fontSize, Action showAll = null)
        {
            RectTransform root = Node("AbilityStatusPanel", parent, min, max);
            Image backdrop = root.gameObject.AddComponent<Image>();
            backdrop.color = background;
            var panel = root.gameObject.AddComponent<AbilityStatusPanel>();

            TMP_Text heading = Label("Title", root, font, "能力状況", fontSize * 1.2f, foreground,
                new Vector2(.04f, .89f), new Vector2(showAll != null ? .46f : .70f, .99f));
            heading.alignment = TextAlignmentOptions.MidlineLeft;
            heading.enableAutoSizing = true;
            heading.fontSizeMin = 10;
            heading.fontSizeMax = fontSize * 1.2f;

            if (showAll != null)
                MakeButton(root, "All", "全員", font, fontSize, new Vector2(.48f, .90f), new Vector2(.70f, .98f), showAll);
            MakeButton(root, "Close", "閉じる", font, fontSize,
                new Vector2(.72f, .90f), new Vector2(.97f, .98f), panel.Hide);

            RectTransform viewport = Node("Viewport", root, new Vector2(.045f, .035f), new Vector2(.955f, .875f));
            var viewportImage = viewport.gameObject.AddComponent<Image>();
            viewportImage.color = new Color(1, 1, 1, .01f);
            viewport.gameObject.AddComponent<RectMask2D>();
            RectTransform content = Node("Content", viewport, new Vector2(0, 1), Vector2.one);
            content.pivot = new Vector2(.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(4, 8, 4, 8);
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            panel.body = Label("Status", content, font, "", fontSize, foreground, Vector2.zero, Vector2.one);
            panel.body.alignment = TextAlignmentOptions.TopLeft;
            panel.body.enableAutoSizing = false;
            panel.body.richText = true;
            panel.body.enableWordWrapping = true;
            panel.scroll = root.gameObject.AddComponent<ScrollRect>();
            panel.scroll.viewport = viewport;
            panel.scroll.content = content;
            panel.scroll.horizontal = false;
            panel.scroll.vertical = true;
            panel.scroll.movementType = ScrollRect.MovementType.Clamped;
            panel.scroll.scrollSensitivity = 24f;
            panel.Hide();
            return panel;
        }

        /// <summary>表示を開いて先頭に移動する。</summary>
        public void Show(string value)
        {
            SetContent(value);
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            Canvas.ForceUpdateCanvases();
            scroll.verticalNormalizedPosition = 1f;
        }

        /// <summary>試合進行に合わせて内容だけを更新する。スクロール位置は維持する。</summary>
        public void SetContent(string value)
        {
            if (body != null && body.text != value) body.text = value;
        }

        /// <summary>詳細を閉じる。ゲームは停止しない。</summary>
        public void Hide() => gameObject.SetActive(false);

        /// <summary>詳細パネルの操作ボタンを生成する。</summary>
        private static void MakeButton(Transform parent, string name, string value, TMP_FontAsset font,
            float size, Vector2 min, Vector2 max, Action action)
        {
            RectTransform rect = Node(name, parent, min, max);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = new Color(.30f, .43f, .38f, 1);
            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            UIButtonSound.Attach(button);
            button.onClick.AddListener(() => action?.Invoke());
            var label = Label("Label", rect, font, value, size, Color.white, Vector2.zero, Vector2.one);
            label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = true;
            label.fontSizeMin = 10;
            label.fontSizeMax = size;
        }

        /// <summary>指定のアンカーにUI用RectTransformを配置する。</summary>
        private static RectTransform Node(string name, Transform parent, Vector2 min, Vector2 max)
        {
            var obj = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)obj.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        /// <summary>既存フォントを流用してラベルを生成する。</summary>
        private static TMP_Text Label(string name, Transform parent, TMP_FontAsset font, string value,
            float size, Color color, Vector2 min, Vector2 max)
        {
            var label = Node(name, parent, min, max).gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) label.font = font;
            label.text = value;
            label.fontSize = size;
            label.color = color;
            label.raycastTarget = false;
            return label;
        }
    }
}
