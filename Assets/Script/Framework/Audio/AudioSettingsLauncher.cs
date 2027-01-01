using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Framework.Audio
{
    /// <summary>既存の設定ボタンに付けるだけで音量画面を開く。シーン遷移を必要としない。</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(Button))]
    public sealed class AudioSettingsLauncher : MonoBehaviour
    {
        /// <summary>音量画面の予備フォント。未指定時はボタンの文字から取得する。</summary>
        [SerializeField] private TMP_FontAsset fallbackFont;
        /// <summary>イベント登録先。</summary>
        private Button button;

        /// <summary>クリック・キーボード・コントローラーの決定イベントを購読する。</summary>
        private void OnEnable()
        {
            button = GetComponent<Button>();
            button.onClick.AddListener(Open);
        }
        /// <summary>シーン切替や非表示時に購読を解除する。</summary>
        private void OnDisable() { if (button != null) button.onClick.RemoveListener(Open); }

        /// <summary>共通の音量設定を開く。</summary>
        public void Open()
        {
            TMP_Text text = GetComponentInChildren<TMP_Text>(true);
            AudioSettingsPanel.Open(fallbackFont != null ? fallbackFont : text != null ? text.font : null);
        }
    }
}
