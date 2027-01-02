using System;
using Framework.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Framework.Abilities.UI
{
    /// <summary>各ゲームの能力説明に共通する配色・モーダル・長文表示。対戦状態には依存しない。</summary>
    public static class AbilityDetailLayout
    {
        public static readonly Color Background = new Color32(30, 53, 43, 255);
        public static readonly Color Surface = new Color32(40, 71, 57, 255);
        public static readonly Color Gold = new Color32(232, 203, 139, 255);
        public static readonly Color Foreground = new Color32(250, 243, 224, 255);

        /// <summary>既存Canvasを覆うモーダルと中央パネルを生成する。呼び出し側が寿命を管理する。</summary>
        public static RectTransform Modal(Transform parent, string name, out RectTransform panel)
        {
            var root = Rect(name, parent, Vector2.zero, Vector2.one);
            root.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .72f);
            root.SetAsLastSibling();
            panel = Rect("Panel", root, new Vector2(.12f, .08f), new Vector2(.88f, .92f));
            panel.gameObject.AddComponent<Image>().color = Background;
            var border = panel.gameObject.AddComponent<Outline>();
            border.effectColor = Gold; border.effectDistance = new Vector2(2, -2);
            return root;
        }

        /// <summary>長文を縮小せずスクロールできる領域。マウスのホイールとドラッグに対応する。</summary>
        public static TMP_Text ScrollText(Transform parent, TMP_FontAsset font, string value, float size,
            Vector2 min, Vector2 max, out ScrollRect scroll)
        {
            var area = Rect("DescriptionScroll", parent, min, max);
            area.gameObject.AddComponent<Image>().color = new Color32(22, 41, 33, 255);
            scroll = area.gameObject.AddComponent<ScrollRect>();
            var viewport = Rect("Viewport", area, new Vector2(.015f, .025f), new Vector2(.955f, .975f));
            viewport.gameObject.AddComponent<Image>().color = new Color(1, 1, 1, .01f);
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Rect("Content", viewport, new Vector2(0, 1), Vector2.one);
            content.pivot = new Vector2(.5f, 1f);
            var label = content.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) label.font = font;
            label.text = value ?? ""; label.color = Foreground; label.fontSize = size;
            label.richText = true; label.enableWordWrapping = true;
            label.alignment = TextAlignmentOptions.TopLeft; label.raycastTarget = false;
            label.margin = new Vector4(15, 10, 15, 10);
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport; scroll.content = content; scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 35;
            var track = Rect("Scrollbar", area, new Vector2(.966f, .025f), new Vector2(.992f, .975f));
            track.gameObject.AddComponent<Image>().color = Surface;
            var bar = track.gameObject.AddComponent<Scrollbar>();
            var handle = Rect("Handle", track, Vector2.zero, Vector2.one);
            bar.targetGraphic = handle.gameObject.AddComponent<Image>(); bar.targetGraphic.color = Gold;
            bar.handleRect = handle; bar.direction = Scrollbar.Direction.BottomToTop;
            scroll.verticalScrollbar = bar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
            return label;
        }

        /// <summary>共通タイトル。既存のTMPフォントを利用する。</summary>
        public static void Heading(Transform parent, TMP_FontAsset font, string value)
        {
            var title = Label(parent, "Title", font, value, 38, new Vector2(.04f,.885f), new Vector2(.96f,.98f), Gold);
            title.fontStyle = FontStyles.Bold;
        }

        /// <summary>共通の操作ボタン。</summary>
        public static Button Button(Transform parent, TMP_FontAsset font, string value, Vector2 min, Vector2 max, Action action, bool attachSound = true)
        {
            var rect = Rect("Button", parent, min, max);
            var image = rect.gameObject.AddComponent<Image>(); image.color = Gold;
            var button = rect.gameObject.AddComponent<Button>(); button.targetGraphic = image;
            Label(rect, "Label", font, value, 29, new Vector2(.025f,.04f), new Vector2(.975f,.96f), Background);
            button.onClick.AddListener(() => action?.Invoke()); if (attachSound) UIButtonSound.Attach(button);
            return button;
        }

        /// <summary>モーダル外のボタンにフォーカスが逃げないよう、内部要素だけでナビゲーションする。</summary>
        public static void Focus(Transform root, Selectable first)
        {
            var controls = Array.FindAll(root.GetComponentsInChildren<Selectable>(false), x => x.IsInteractable());
            for (int i = 0; i < controls.Length; i++)
            {
                var current = controls[i];
                // 座標による移動はモーダル内の同じ選択肢だけを候補にする。
                Selectable Find(Vector3 direction)
                {
                    Selectable best = null; float score = 0f;
                    foreach (var candidate in controls)
                    {
                        if (candidate == current) continue;
                        var delta = candidate.transform.position - current.transform.position;
                        float dot = Vector3.Dot(delta.normalized, direction);
                        if (dot <= .15f || delta.sqrMagnitude < .0001f) continue;
                        float next = dot / delta.magnitude;
                        if (next > score) { score = next; best = candidate; }
                    }
                    return best;
                }
                var navigation = new Navigation { mode = Navigation.Mode.Explicit,
                    selectOnUp = Find(Vector3.up), selectOnDown = Find(Vector3.down),
                    selectOnLeft = Find(Vector3.left), selectOnRight = Find(Vector3.right) };
                current.navigation = navigation;
            }
            if (first != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(first.gameObject);
        }

        public static RectTransform Rect(string name, Transform parent, Vector2 min, Vector2 max)
        {
            var obj = new GameObject(name, typeof(RectTransform)); obj.layer = parent.gameObject.layer;
            var rect = (RectTransform)obj.transform; rect.SetParent(parent, false);
            rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        public static TMP_Text Label(Transform parent, string name, TMP_FontAsset font, string value, float size,
            Vector2 min, Vector2 max, Color color)
        {
            var label = Rect(name, parent, min, max).gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) label.font = font;
            label.text = value; label.fontSize = size; label.enableAutoSizing = true;
            label.fontSizeMin = 16; label.fontSizeMax = size; label.color = color;
            label.alignment = TextAlignmentOptions.Center; label.raycastTarget = false;
            return label;
        }
    }
}
