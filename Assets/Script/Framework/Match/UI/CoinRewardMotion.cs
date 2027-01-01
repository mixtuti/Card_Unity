using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace Framework.Match.UI
{
    /// <summary>共通リザルトの報酬演出設定。音源・実際のコイン残高には依存しない。</summary>
    [Serializable]
    public sealed class CoinRewardMotionSettings
    {
        [Tooltip("獲得コインを所持コイン欄へ飛ばす演出を有効にする。")]
        public bool Enabled = true;
        [Tooltip("任意のコイン画像。未登録の場合は共通の金色コインを生成する。")]
        public Sprite CoinIcon;
        [Tooltip("一度に表示するコインの最大数。獲得額に応じて減らす。")]
        [Range(1, 24)] public int VisualCount = 12;
        [Tooltip("Canvas基準解像度に対するコインの大きさ。")]
        [Min(8f)] public float CoinSize = 38f;
        [Tooltip("コイン1枚が移動する秒数。")]
        [Min(0.05f)] public float FlightSeconds = .64f;
        [Tooltip("次のコインが飛び始めるまでの間隔（秒）。")]
        [Min(0f)] public float StaggerSeconds = .055f;
        [Tooltip("弧の高さ（リザルト内容領域の高さに対する割合）。")]
        [Range(0f, .2f)] public float ArcHeight = .075f;
        [Tooltip("到着完了時に所持コイン表示を弾ませる秒数。")]
        [Min(0f)] public float ArrivalPunchSeconds = .23f;
        [Tooltip("到着完了時の拡大率。0で拡大しない。")]
        [Range(0f, .5f)] public float ArrivalPunchScale = .13f;
        [Tooltip("コイン画像に乗算する色。")]
        public Color CoinTint = Color.white;
    }

    /// <summary>確定した報酬額を視覚化する。保存・付与・ゲーム進行は一切行わない。</summary>
    internal static class CoinRewardMotion
    {
        private static Sprite defaultIcon;

        /// <summary>
        /// 親のDOTween Sequenceに入れる子Sequenceを生成。
        /// 到着したコインの数に合わせて表示額を更新し、最後は正確な獲得額と一致させる。
        /// </summary>
        public static Sequence Build(RectTransform content, RectTransform reward, RectTransform wallet,
            int coins, CoinRewardMotionSettings settings, Action<int> setDisplayedAmount, out Action cleanup)
        {
            // 設定値を開始時に固定。途中のInspector変更や再表示で挙動を変えない。
            int count = Mathf.Clamp(settings.VisualCount, 1, Mathf.Min(24, coins));
            float duration = Mathf.Max(.05f, settings.FlightSeconds);
            float stagger = Mathf.Max(0f, settings.StaggerSeconds);
            float size = Mathf.Max(8f, settings.CoinSize);
            float arc = Mathf.Clamp(settings.ArcHeight, 0f, .2f);
            Sprite icon = settings.CoinIcon != null ? settings.CoinIcon : GetDefaultIcon();

            // 既存レイアウトとボタンのクリック判定に影響を与えない表示専用レイヤー。
            var layer = new GameObject("CoinRewardMotion", typeof(RectTransform), typeof(CanvasGroup));
            var layerRect = (RectTransform)layer.transform;
            layerRect.SetParent(content, false);
            layerRect.anchorMin = Vector2.zero;
            layerRect.anchorMax = Vector2.one;
            layerRect.offsetMin = layerRect.offsetMax = Vector2.zero;
            layerRect.SetAsLastSibling();
            var group = layer.GetComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;
            var walletScale = wallet.localScale;
            cleanup = () =>
            {
                if (layer != null)
                {
                    layer.SetActive(false);
                    UnityEngine.Object.Destroy(layer);
                }
                if (wallet != null) wallet.localScale = walletScale;
            };

            var motion = DOTween.Sequence();
            int arrived = 0;
            for (int i = 0; i < count; i++)
            {
                var coin = CreateCoin(layerRect, icon, settings.CoinTint, size, i);
                float startTime = i * stagger;
                // 獲得欄の左右から交互に飛ばし、所持コイン表示へ収束させる。
                float direction = i % 2 == 0 ? -1f : 1f;
                float spread = .75f + (i % 4) * .07f;
                float angle = direction * (i % 3 + 1) * 10f;
                motion.Insert(startTime,
                    DOVirtual.Float(0f, 1f, duration, t =>
                    {
                        if (coin == null || layerRect == null || reward == null || wallet == null) return;
                        coin.gameObject.SetActive(true);
                        // RectTransformを毎回参照するため、ウィンドウサイズ変更中もUIに追従する。
                        Vector3 from = layerRect.InverseTransformPoint(reward.TransformPoint(reward.rect.center));
                        Vector3 to = layerRect.InverseTransformPoint(wallet.TransformPoint(wallet.rect.center));
                        from.x += direction * reward.rect.width * .29f * spread;
                        float smooth = t * t * (3f - 2f * t);
                        Vector3 position = Vector3.LerpUnclamped(from, to, smooth);
                        position.y += Mathf.Sin(t * Mathf.PI) * layerRect.rect.height * arc;
                        coin.localPosition = position;
                        coin.localRotation = Quaternion.Euler(0f, 0f, angle * (1f - t));
                        float pop = Mathf.Clamp01(t * 8f);
                        float shrink = Mathf.Lerp(1f, .45f, Mathf.Clamp01((t - .74f) / .26f));
                        float flip = Mathf.Lerp(.30f, 1f, Mathf.Abs(Mathf.Cos(t * Mathf.PI * 2f)));
                        coin.localScale = new Vector3(pop * shrink * flip, pop * shrink, 1f);
                    }).SetEase(Ease.Linear));
                motion.InsertCallback(startTime + duration, () =>
                {
                    if (coin != null) coin.gameObject.SetActive(false);
                    arrived++;
                    setDisplayedAmount?.Invoke(DisplayedAmount(coins, arrived, count));
                });
            }
            if (settings.ArrivalPunchSeconds > 0f && settings.ArrivalPunchScale > 0f)
                motion.Append(wallet.DOPunchScale(walletScale * settings.ArrivalPunchScale,
                    settings.ArrivalPunchSeconds, 5, .45f));
            return motion;
        }

        /// <summary>整数のまま配分し、表示コイン枚数が少なくても報酬全額を反映する。</summary>
        internal static int DisplayedAmount(int amount, int arrived, int visualCount)
        {
            if (amount <= 0 || visualCount <= 0) return 0;
            return (int)((long)amount * Mathf.Clamp(arrived, 0, visualCount) / visualCount);
        }

        /// <summary>レイキャストを取らないコイン用Imageを生成する。</summary>
        private static RectTransform CreateCoin(Transform parent, Sprite icon, Color tint, float size, int index)
        {
            var go = new GameObject("Coin" + index, typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = Vector2.one * size;
            var image = go.GetComponent<Image>();
            image.sprite = icon;
            image.preserveAspect = true;
            image.color = tint;
            image.raycastTarget = false;
            go.SetActive(false);
            return rect;
        }

        /// <summary>外部素材を必要としない金色の円形コイン。1回生成して共有する。</summary>
        private static Sprite GetDefaultIcon()
        {
            if (defaultIcon != null) return defaultIcon;
            const int resolution = 64;
            var texture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false);
            texture.name = "DefaultRewardCoin";
            texture.hideFlags = HideFlags.HideAndDontSave;
            var pixels = new Color32[resolution * resolution];
            float radius = resolution * .5f - 1f;
            for (int y = 0; y < resolution; y++)
                for (int x = 0; x < resolution; x++)
                {
                    float dx = x + .5f - resolution * .5f;
                    float dy = y + .5f - resolution * .5f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / radius;
                    float alpha = Mathf.Clamp01((1f - d) * radius);
                    Color color = Color.Lerp(new Color(.79f,.43f,.08f),
                        new Color(1f,.89f,.39f), Mathf.Clamp01(.54f + (dy - dx) / radius * .28f));
                    if (d > .93f) color *= .66f;
                    else if (d > .77f) color = Color.Lerp(color, new Color(1f,.96f,.65f), .66f);
                    else if (d > .71f) color *= .72f;
                    else if (Mathf.Abs(dx) + Mathf.Abs(dy) < radius * .30f)
                        color = Color.Lerp(color,new Color(1f,.96f,.64f),.72f);
                    color.a = alpha;
                    pixels[y * resolution + x] = color;
                }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            defaultIcon = Sprite.Create(texture, new Rect(0,0,resolution,resolution),
                new Vector2(.5f,.5f),100f,0,SpriteMeshType.FullRect);
            defaultIcon.hideFlags = HideFlags.HideAndDontSave;
            return defaultIcon;
        }
    }
}
