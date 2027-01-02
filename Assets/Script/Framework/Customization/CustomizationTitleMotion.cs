using TMPro;
using UnityEngine;

namespace Framework.Customization
{
    /// <summary>称号の頂点色だけを更新し、既存の文字・装飾・レイアウトを維持する。</summary>
    [DisallowMultipleComponent]
    public sealed class CustomizationTitleMotion : MonoBehaviour
    {
        private TMP_Text label;
        private CustomizationItemData item;
        private Color32[][] originalColors;
        private float nextUpdate;
        private bool subscribed;
        private float phaseOffset;

        /// <summary>称号の種類に応じて演出を設定する。通常称号には追加しない。</summary>
        /// <param name="text">表示対象。</param>
        /// <param name="data">称号データ。</param>
        public static void Present(TMP_Text text, CustomizationItemData data)
        {
            var motion = text.GetComponent<CustomizationTitleMotion>();
            bool animate = data != null && data.Category == CustomizationCategory.Title &&
                ((int)data.Rarity >= (int)CustomizationRarity.Rare || data.HideTitleUntilOwned || SpecialTitleCodes.IsSpecial(data));
            if (!animate)
            {
                if (motion != null) motion.enabled = false;
                return;
            }
            if (motion == null) motion = text.gameObject.AddComponent<CustomizationTitleMotion>();
            motion.label = text;
            motion.item = data;
            // 表示ごとに位相をずらし、同時に明滅しないようにする。
            motion.phaseOffset = Mathf.Repeat(text.GetInstanceID() * 0.137f, 10f);
            motion.originalColors = null;
            motion.enabled = true;
            motion.Subscribe();
            text.SetVerticesDirty();
        }

        private void OnEnable()
        {
            Subscribe();
        }

        private void Subscribe()
        {
            if (label == null || subscribed) return;
            label.OnPreRenderText += Capture;
            subscribed = true;
            label.SetVerticesDirty();
        }

        private void OnDisable()
        {
            if (label != null && subscribed)
            {
                label.OnPreRenderText -= Capture;
                label.SetVerticesDirty();
            }
            subscribed = false;
            originalColors = null;
        }

        /// <summary>文字の再生成時に元の頂点色を保存する。</summary>
        /// <param name="info">TMPの描画情報。</param>
        private void Capture(TMP_TextInfo info)
        {
            originalColors = new Color32[info.materialCount][];
            for (int i = 0; i < info.materialCount; i++)
            {
                var colors = info.meshInfo[i].colors32;
                if (colors != null) originalColors[i] = (Color32[])colors.Clone();
            }
        }

        private void LateUpdate()
        {
            if (label == null || item == null || originalColors == null || !label.isActiveAndEnabled) return;
            float now = Time.unscaledTime;
            if (now < nextUpdate) return;
            nextUpdate = now + 0.05f;
            var info = label.textInfo;
            if (info.materialCount != originalColors.Length) return;
            bool developer = item.Id == "title.developer.secret";
            bool special = SpecialTitleCodes.IsSpecial(item);
            float phase = now + phaseOffset;
            float pulse = (Mathf.Sin(phase * 2f) + 1f) * 0.5f;
            for (int i = 0; i < info.characterCount; i++)
            {
                var character = info.characterInfo[i];
                if (!character.isVisible) continue;
                int m = character.materialReferenceIndex;
                int v = character.vertexIndex;
                if (m < 0 || m >= originalColors.Length) continue;
                var source = originalColors[m];
                var target = info.meshInfo[m].colors32;
                if (source == null || target == null || v + 3 >= source.Length || v + 3 >= target.Length) continue;
                bool sprite = character.elementType == TMP_TextElementType.Sprite;
                float position = (float)i / Mathf.Max(1, info.characterCount - 1);
                float sweep = Mathf.Clamp01(1f - Mathf.Abs(position - (Mathf.Repeat(phase / 2.5f, 1f) * 2f - 0.5f)) * 3.5f);
                for (int j = 0; j < 4; j++)
                {
                    Color32 original = source[v + j];
                    Color color = original;
                    if (sprite)
                    {
                        // 装飾画像の色は保持し、レア度に応じて透明度を変化させる。
                        color.a *= item.Rarity == CustomizationRarity.Rare && !special && !item.HideTitleUntilOwned
                            ? 0.70f + pulse * 0.30f : 0.40f + pulse * 0.60f;
                    }
                    else if (developer)
                    {
                        Color rainbow = Color.HSVToRGB(Mathf.Repeat(phase * 0.25f + position * 0.65f, 1f), 0.75f, 1f);
                        color = Color.Lerp(color, rainbow, 0.90f);
                    }
                    else
                    {
                        // 明るい元色でも変化が見えるよう、暗い状態から光沢へ変化させる。
                        if (item.Rarity != CustomizationRarity.Rare || special || item.HideTitleUntilOwned)
                        {
                            bool shine = item.Rarity == CustomizationRarity.Legendary || special || item.HideTitleUntilOwned;
                            Color highlight = item.HideTitleUntilOwned && !special
                                ? new Color(0.85f, 0.65f, 1f) : Color.white;
                            color = Color.Lerp(color * (0.65f + pulse * 0.35f), highlight,
                                shine ? Mathf.Clamp01(sweep * 0.85f + pulse * 0.15f) : pulse * 0.50f);
                        }
                    }
                    color.a = sprite ? color.a : original.a / 255f;
                    target[v + j] = color;
                }
            }
            label.UpdateVertexData(TMP_VertexDataUpdateFlags.Colors32);
        }
    }
}
