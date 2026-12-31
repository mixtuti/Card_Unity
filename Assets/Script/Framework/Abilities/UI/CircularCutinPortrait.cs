using UnityEngine;
using UnityEngine.UI;

namespace Framework.Abilities.UI
{
    /// <summary>既存の画像領域に円形マスクとフレームを生成する。</summary>
    public sealed class CircularCutinPortrait : MonoBehaviour
    {
        private static Sprite circle;
        private Image frame;
        private Image portrait;
        private RectTransform maskRect;
        private RectTransform square;
        private RectTransform area;
        private float frameWidth;
        private float zoom = 1f;
        private Vector2 offset;

        /// <summary>既存Imageの参照を維持し、子に円形表示を作成する。</summary>
        public static CircularCutinPortrait Create(Image original)
        {
            if (original == null) return null;
            original.enabled = false;
            var root = new GameObject("CircularPortrait", typeof(RectTransform), typeof(CircularCutinPortrait));
            root.transform.SetParent(original.transform, false);
            var view = root.GetComponent<CircularCutinPortrait>();
            view.area = original.rectTransform;
            view.square = (RectTransform)root.transform;
            view.square.anchorMin = view.square.anchorMax = new Vector2(0.5f, 0.5f);
            view.frame = root.AddComponent<Image>();
            view.frame.sprite = Circle();
            view.frame.raycastTarget = false;
            Image mask = ChildImage(root.transform, "Mask");
            mask.sprite = Circle();
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            view.maskRect = mask.rectTransform;
            view.portrait = ChildImage(mask.transform, "Portrait");
            return view;
        }

        /// <summary>画像・色・拡大率を更新する。</summary>
        public void Apply(Sprite sprite, Color color, float width, CharacterAppearanceData style, Color? tint = null)
        {
            portrait.sprite = sprite;
            portrait.color = tint ?? Color.white;
            frame.color = color;
            frameWidth = Mathf.Max(0, width);
            zoom = style != null ? Mathf.Max(1, style.IconScale) : 1f;
            offset = style != null ? style.IconOffset : Vector2.zero;
            gameObject.SetActive(sprite != null);
            Refresh();
        }

        /// <summary>画面サイズ変更にも追従する。</summary>
        private void LateUpdate() => Refresh();

        private void Refresh()
        {
            if (area == null || portrait == null || portrait.sprite == null) return;
            float size = Mathf.Max(0, Mathf.Min(area.rect.width, area.rect.height));
            square.sizeDelta = Vector2.one * size;
            float inner = Mathf.Max(0, size - 2 * frameWidth);
            maskRect.offsetMin = Vector2.one * Mathf.Min(frameWidth, size / 2);
            maskRect.offsetMax = -maskRect.offsetMin;
            RectTransform rect = portrait.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            float aspect = portrait.sprite.rect.width / Mathf.Max(1, portrait.sprite.rect.height);
            rect.sizeDelta = new Vector2(Mathf.Max(1, aspect), Mathf.Max(1, 1 / aspect)) * inner * zoom;
            rect.anchoredPosition = offset * inner;
        }

        private static Image ChildImage(Transform parent, string name)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(parent, false);
            var image = obj.GetComponent<Image>();
            image.rectTransform.anchorMin = Vector2.zero;
            image.rectTransform.anchorMax = Vector2.one;
            image.rectTransform.offsetMin = image.rectTransform.offsetMax = Vector2.zero;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>外部素材を必要としない円形スプライトを共有する。</summary>
        private static Sprite Circle()
        {
            if (circle != null) return circle;
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.hideFlags = HideFlags.HideAndDontSave;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), Vector2.one * (size / 2f));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255 * Mathf.Clamp01(size / 2f - distance)));
                }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            circle = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect);
            circle.hideFlags = HideFlags.HideAndDontSave;
            return circle;
        }
    }
}
