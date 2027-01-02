using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Framework.Customization
{
    /// <summary>既存の名前欄の内部に称号を表示する。座席やカードの配置には干渉しない。</summary>
    [DisallowMultipleComponent]
    public sealed class CustomizationSeatTitle : MonoBehaviour
    {
        [Header("称号表示設定")]
        [SerializeField, Range(.25f,.65f)] private float titleWidth = .48f;
        [SerializeField, Range(.25f,.55f)] private float titleHeight = .43f;
        [SerializeField, Min(0)] private float stackMinHeight = 52f;
        [SerializeField, Min(0)] private float gap = 4f;
        [SerializeField, Min(10)] private float maxFontSize = 26f;
        [SerializeField, Min(30)] private float maxBadgeWidth = 260f;
        [SerializeField, Min(10)] private float maxBadgeHeight = 34f;
        [SerializeField, Min(0)] private float badgePadding = 20f;
        [SerializeField] private Color defaultBackground = new Color32(27,47,38,235);
        [SerializeField] private Color defaultBorder = new Color32(201,169,102,190);

        private TMP_Text playerName, titleText;
        private RectTransform badge;
        private Image frame, decoration;
        private Outline outline;
        private Vector4 originalMargin;
        private bool originalAutoSizing;
        private float originalMinSize, originalMaxSize, originalSize;
        private CustomizationItemData current;
        private bool initialized, activeLayout, layoutUpdating;
        private Vector2 lastSize;
        private string lastName;

        /// <summary>実プレイヤーだけに装備称号を表示。CPU席と未装備では称号を表示しない。</summary>
        public static void Present(TMP_Text nameLabel, bool localPlayer)
        {
            PresentItem(nameLabel,localPlayer ? CustomizationService.Resolve(CustomizationCategory.Title) : null);
        }

        /// <summary>受信した公開称号を表示。相手の席にはローカル装備を使用しない。</summary>
        public static void PresentItem(TMP_Text nameLabel, CustomizationItemData item)
        {
            if (nameLabel == null) return;
            var view = nameLabel.GetComponent<CustomizationSeatTitle>();
            if (view == null)
            {
                if (item == null) return;
                view = nameLabel.gameObject.AddComponent<CustomizationSeatTitle>();
            }
            view.Bind(nameLabel, item);
        }

        /// <summary>初回だけ元の名前設定を保持し、装備の変更時に素材を更新する。</summary>
        private void Bind(TMP_Text label, CustomizationItemData item)
        {
            if (!initialized)
            {
                playerName = label;
                originalMargin = label.margin;
                originalAutoSizing = label.enableAutoSizing;
                originalMinSize = label.fontSizeMin;
                originalMaxSize = label.fontSizeMax;
                originalSize = label.fontSize;
                initialized = true;
            }
            if (item == null || string.IsNullOrWhiteSpace(item.DisplayName))
            {
                current = null;
                RestoreName();
                return;
            }
            if (badge == null) Build();
            if (current != item || !badge.gameObject.activeSelf)
            {
                current = item;
                badge.gameObject.SetActive(true);
                titleText.font = label.font;
                CustomizationTitleView.ApplyText(titleText, item);
                frame.sprite = item.TitleFrame;
                frame.color = item.TitleFrame != null ? Color.white : defaultBackground;
                frame.type = item.TitleFrame != null && item.TitleFrame.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
                outline.enabled = item.TitleFrame == null;
                decoration.sprite = item.TitleDecoration;
                decoration.enabled = item.TitleDecoration != null;
                UpdateLayout(true);
            }
            else UpdateLayout(false);
        }

        /// <summary>称号表示用の枠・装飾・文字を自動生成。すべてRaycastを無効にする。</summary>
        private void Build()
        {
            badge = Child(playerName.transform, "EquippedTitleBadge");
            badge.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            frame = badge.gameObject.AddComponent<Image>();
            frame.raycastTarget = false;
            outline = badge.gameObject.AddComponent<Outline>();
            outline.effectColor = defaultBorder;
            outline.effectDistance = new Vector2(1,-1);
            outline.useGraphicAlpha = false;
            decoration = Child(badge, "Decoration").gameObject.AddComponent<Image>();
            decoration.preserveAspect = true;
            decoration.raycastTarget = false;
            titleText = Child(badge, "Title").gameObject.AddComponent<TextMeshProUGUI>();
            titleText.font = playerName.font;
            titleText.richText = false;
            titleText.raycastTarget = false;
            titleText.alignment = TextAlignmentOptions.Center;
            titleText.enableAutoSizing = true;
            titleText.fontSizeMin = 8;
            titleText.fontSizeMax = maxFontSize;
            titleText.fontSize = maxFontSize;
            titleText.overflowMode = TextOverflowModes.Ellipsis;
        }

        /// <summary>高さに余裕があれば上に、低い名前欄なら右側に称号を配置する。</summary>
        private void UpdateLayout(bool force)
        {
            if (layoutUpdating || !initialized || current == null || badge == null || !badge.gameObject.activeSelf) return;
            var size = playerName.rectTransform.rect.size;
            if (!force && activeLayout && (lastSize-size).sqrMagnitude < .01f && lastName==playerName.text) return;
            if (size.x <= 2 || size.y <= 3) return;
            layoutUpdating = true;
            try
            {
                lastSize = size;
                lastName = playerName.text;
                float h = Mathf.Max(1,Mathf.Min(maxBadgeHeight,size.y >= stackMinHeight ? size.y*titleHeight : size.y-2));
                float wanted = titleText.GetPreferredValues(titleText.text, Mathf.Infinity, Mathf.Infinity).x + badgePadding + (decoration.enabled?h:0);
                bool stack = size.y >= stackMinHeight;
                float w = Mathf.Max(1,Mathf.Min(maxBadgeWidth,Mathf.Min(wanted,size.x*(stack ? .82f : titleWidth))));
                // 文字の幅からコンパクトな枠を計算し、名前との間隔を保つ。
                int align = (int)playerName.alignment & 0xff;
                bool left = align == 1, right = align == 4;
                if (stack)
                {
                    float x = left ? originalMargin.x : right ? size.x-w-originalMargin.z : (size.x-w)*.5f;
                    x=Mathf.Clamp(x,0,Mathf.Max(0,size.x-w));
                    SetRect(badge,new Vector2(x/size.x,1-h/size.y),new Vector2((x+w)/size.x,1),Vector2.zero,new Vector2(0,-1));
                    playerName.margin = originalMargin + new Vector4(0,h+gap,0,0);
                }
                else
                {
                    playerName.margin=originalMargin;
                    float capacity = Mathf.Max(1,size.x-w-gap-originalMargin.x-originalMargin.z);
                    float nameW = Mathf.Min(capacity,Mathf.Max(12,playerName.GetPreferredValues(playerName.text,Mathf.Infinity,Mathf.Infinity).x));
                    float group = nameW+gap+w;
                    float start = left ? originalMargin.x : right ? size.x-originalMargin.z-group : (size.x-group)*.5f;
                    start=Mathf.Clamp(start,0,Mathf.Max(0,size.x-group));
                    float x=start+nameW+gap;
                    SetRect(badge,new Vector2(x/size.x,.5f-h/(2*size.y)),new Vector2((x+w)/size.x,.5f+h/(2*size.y)),Vector2.zero,Vector2.zero);
                    playerName.margin = new Vector4(start,originalMargin.y,Mathf.Max(0,size.x-start-nameW),originalMargin.w);
                }
                playerName.enableAutoSizing = true;
                playerName.fontSizeMax = originalAutoSizing ? originalMaxSize : Mathf.Max(10,originalSize);
                playerName.fontSizeMin = Mathf.Max(8,Mathf.Min(originalMinSize,12f));
                SetRect(decoration.rectTransform,new Vector2(.02f,.10f),new Vector2(.20f,.90f),Vector2.zero,Vector2.zero);
                SetRect(titleText.rectTransform,new Vector2(decoration.enabled ? .21f : .025f,.05f),new Vector2(.975f,.95f),Vector2.zero,Vector2.zero);
                activeLayout = true;
            }
            finally { layoutUpdating = false; }
        }

        /// <summary>称号の解除時は元の名前欄を復元する。</summary>
        private void RestoreName()
        {
            if (badge != null) badge.gameObject.SetActive(false);
            if (!activeLayout || playerName == null) return;
            playerName.margin = originalMargin;
            playerName.enableAutoSizing = originalAutoSizing;
            playerName.fontSizeMin = originalMinSize;
            playerName.fontSizeMax = originalMaxSize;
            if (!originalAutoSizing) playerName.fontSize = originalSize;
            activeLayout = false;
        }

        private void OnRectTransformDimensionsChange() => UpdateLayout(false);

        private static RectTransform Child(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent,false);
            return rect;
        }

        private static void SetRect(RectTransform rect,Vector2 min,Vector2 max,Vector2 offsetMin,Vector2 offsetMax)
        {
            rect.anchorMin=min;rect.anchorMax=max;rect.offsetMin=offsetMin;rect.offsetMax=offsetMax;
        }
    }
}
