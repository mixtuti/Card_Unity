using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Table.UI
{
    /// <summary>卓の各席に勝者枠・一時的な役名バナーを表示する。ゲームルールには依存しない。</summary>
    [DisallowMultipleComponent]
    public sealed class PlayerSeatEffects : MonoBehaviour
    {
        /// <summary>勝者枠の色。</summary>
        [SerializeField]
        private Color winnerColor = new Color32(255, 212, 109, 255);

        /// <summary>総合優勝枠の色。</summary>
        [SerializeField]
        private Color championColor = new Color32(255, 233, 149, 255);

        /// <summary>明滅の片道時間。</summary>
        [SerializeField]
        [Min(0.05f)]
        private float pulseDuration = 0.65f;

        /// <summary>強い役の表示時間（秒）。</summary>
        [SerializeField]
        [Min(0.5f)]
        private float bannerDuration = 1.8f;

        /// <summary>勝利枠用のUI。</summary>
        private CanvasGroup glow;

        /// <summary>バナーのルート。</summary>
        private RectTransform banner;

        /// <summary>バナーの透明度制御。</summary>
        private CanvasGroup bannerGroup;

        /// <summary>バナーの役名。</summary>
        private TMP_Text bannerLabel;

        /// <summary>再生中の勝利枠Tween。</summary>
        private Tween glowTween;

        /// <summary>再生中の役演出。</summary>
        private Sequence bannerTween;

        /// <summary>枠に使う複数の画像。</summary>
        private readonly Image[] lines = new Image[12];

        /// <summary>勝者枠を点灯する。非勝者や次局では解除する。</summary>
        /// <param name="won">勝者ならtrue</param>
        /// <param name="champion">総合優勝ならtrue</param>
        public void SetWinner(bool won, bool champion = false)
        {
            glowTween?.Kill();
            glowTween = null;
            if (!won && !champion)
            {
                if (glow != null) glow.gameObject.SetActive(false);
                return;
            }
            if (!(transform is RectTransform)) return;
            if (glow == null) CreateGlow();
            Color color = champion ? championColor : winnerColor;
            for (int i = 0; i < lines.Length; i++)
            {
                Color layer = color;
                layer.a *= i < 4 ? 0.12f : i < 8 ? 0.30f : 1f;
                lines[i].color = layer;
            }

            glow.gameObject.SetActive(true);
            glow.transform.SetAsLastSibling();
            glow.alpha = 1f;
            glowTween = glow.DOFade(0.55f, pulseDuration)
                .SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true);
        }

        /// <summary>公開された役を短時間だけ強調する。</summary>
        /// <param name="role">表示する役名</param>
        /// <param name="template">フォント参照のラベル</param>
        public void PlayStrongHand(string role, TMP_Text template)
        {
            if (template == null || !(transform is RectTransform)) return;
            HideRole();
            if (banner == null) CreateBanner(template);
            bannerLabel.text = role;
            banner.SetAsLastSibling();
            banner.gameObject.SetActive(true);
            banner.localScale = Vector3.one * 0.82f;
            bannerGroup.alpha = 0f;
            bannerTween = DOTween.Sequence().SetUpdate(true);
            bannerTween.Append(banner.DOScale(1f, 0.24f).SetEase(Ease.OutBack));
            bannerTween.Join(bannerGroup.DOFade(1f, 0.16f));
            bannerTween.AppendInterval(Mathf.Max(0.1f, bannerDuration - 0.48f));
            bannerTween.Append(bannerGroup.DOFade(0f, 0.24f));
            bannerTween.OnComplete(() =>
            {
                if (banner != null) banner.gameObject.SetActive(false);
                bannerTween = null;
            });
        }

        /// <summary>局面が変わった場合に、役名演出を終了する。</summary>
        public void HideRole()
        {
            bannerTween?.Kill();
            bannerTween = null;
            if (banner != null) banner.gameObject.SetActive(false);
        }

        /// <summary>すべての演出を停止し、元の盤面に戻す。</summary>
        public void Clear()
        {
            SetWinner(false);
            HideRole();
        }

        /// <summary>勝者枠を独立した装飾画像として作成する。</summary>
        private void CreateGlow()
        {
            RectTransform root = CreateRect("WinnerGlow", transform, Vector2.zero, Vector2.one);
            glow = root.gameObject.AddComponent<CanvasGroup>();
            glow.blocksRaycasts = false;
            glow.interactable = false;

            // 広い薄色と細い明色を重ね、専用シェーダーなしで発光風の枠を作る。
            for (int layer = 0; layer < 3; layer++)
            {
                float thickness = layer == 0 ? 14f : layer == 1 ? 8f : 3f;
                for (int side = 0; side < 4; side++)
                {
                    RectTransform edge = CreateRect("GlowEdge" + layer + "_" + side, root, Vector2.zero, Vector2.one);
                    switch (side)
                    {
                        case 0: edge.anchorMax = new Vector2(1f, 0f); edge.offsetMin = Vector2.zero; edge.offsetMax = new Vector2(0f, thickness); break;
                        case 1: edge.anchorMin = new Vector2(0f, 1f); edge.offsetMin = new Vector2(0f, -thickness); edge.offsetMax = Vector2.zero; break;
                        case 2: edge.anchorMax = new Vector2(0f, 1f); edge.offsetMin = Vector2.zero; edge.offsetMax = new Vector2(thickness, 0f); break;
                        case 3: edge.anchorMin = new Vector2(1f, 0f); edge.offsetMin = new Vector2(-thickness, 0f); edge.offsetMax = Vector2.zero; break;
                    }
                    Image image = edge.gameObject.AddComponent<Image>();
                    image.raycastTarget = false;
                    lines[layer * 4 + side] = image;
                }
            }
        }

        /// <summary>役名バナーを既存のフォントで作成する。</summary>
        /// <param name="template">フォント参照</param>
        private void CreateBanner(TMP_Text template)
        {
            banner = CreateRect("StrongHandBanner", transform,
                new Vector2(0.06f, 0.72f), new Vector2(0.94f, 0.84f));
            bannerGroup = banner.gameObject.AddComponent<CanvasGroup>();
            bannerGroup.blocksRaycasts = false;
            bannerGroup.interactable = false;
            Image background = banner.gameObject.AddComponent<Image>();
            background.color = new Color32(101, 72, 28, 245);
            background.raycastTarget = false;
            RectTransform labelRect = CreateRect("RoleLabel", banner, Vector2.zero, Vector2.one);
            TextMeshProUGUI label = labelRect.gameObject.AddComponent<TextMeshProUGUI>();
            if (template.font != null) label.font = template.font;
            label.color = new Color32(255, 239, 176, 255);
            label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = true;
            label.fontSizeMin = 12f;
            label.fontSizeMax = 32f;
            label.raycastTarget = false;
            bannerLabel = label;
        }

        /// <summary>指定のアンカーで装飾用UIを作成する。</summary>
        /// <param name="objectName">オブジェクト名</param>
        /// <param name="parent">親</param>
        /// <param name="min">最小アンカー</param>
        /// <param name="max">最大アンカー</param>
        /// <returns>生成したRectTransform</returns>
        private RectTransform CreateRect(string objectName, Transform parent, Vector2 min, Vector2 max)
        {
            GameObject go = new GameObject(objectName, typeof(RectTransform));
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        /// <summary>シーン遷移や無効化でTweenを停止する。</summary>
        private void OnDisable()
        {
            Clear();
        }
    }
}
