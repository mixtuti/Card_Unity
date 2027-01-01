using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Framework.Achievements.UI
{
    /// <summary>既存タイトルの実績ボタンに付けるだけで一覧を開く。シーン遷移不要。</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(Button))]
    public sealed class AchievementMenuLauncher : MonoBehaviour
    {
        [SerializeField] private TMP_FontAsset fallbackFont;
        private Button button;

        private void OnEnable()
        {
            button = GetComponent<Button>();
            button.onClick.AddListener(Open);
        }
        private void OnDisable() { if (button != null) button.onClick.RemoveListener(Open); }

        /// <summary>既存Canvasの上に実績画面を生成する。</summary>
        public void Open()
        {
            var canvas = GetComponentInParent<Canvas>();
            if (canvas == null) return;
            var text = GetComponentInChildren<TMP_Text>(true);
            AchievementMenu.Open(canvas.rootCanvas, fallbackFont != null ? fallbackFont : text != null ? text.font : null);
        }
    }
}
