using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Framework.Audio
{
    /// <summary>uGUIのクリック/決定とフォーカス移動の音を登録する。入力デバイスは問わない。</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(Button))]
    public sealed class UIButtonSound : MonoBehaviour, ISelectHandler
    {
        /// <summary>決定音ID。空欄にすると決定音なし。</summary>
        [SerializeField] private string clickId = "se.ui.confirm";
        /// <summary>フォーカス音ID。既定では無音（再描画時の連打を防ぐ）。</summary>
        [SerializeField] private string focusId = "";
        /// <summary>対象ボタン。</summary>
        private Button button;

        /// <summary>UI生成時に一度だけ追加する。既存の個別設定を尊重する。</summary>
        public static void Attach(Button target, bool silent = false)
        {
            if (target == null || target.GetComponent<UIButtonSound>() != null) return;
            if (AudioManager.Instance != null && AudioManager.Instance.Catalog != null &&
                !AudioManager.Instance.Catalog.AutoButtonSounds) return;
            var sound = target.gameObject.AddComponent<UIButtonSound>();
            if (silent) sound.clickId = "";
        }

        /// <summary>既存のクリックイベントを変更せず、新しいリスナーを登録する。</summary>
        private void OnEnable()
        {
            button = GetComponent<Button>();
            button.onClick.AddListener(PlayClick);
        }

        /// <summary>再有効化でイベントを重複登録しない。</summary>
        private void OnDisable() { if (button != null) button.onClick.RemoveListener(PlayClick); }
        /// <summary>ボタンの決定音を再生する。</summary>
        private void PlayClick() => AudioManager.Instance?.PlaySe(clickId);
        /// <summary>コントローラーなどでフォーカスされた時に任意の音を再生する。</summary>
        public void OnSelect(BaseEventData eventData)
        {
            if (button != null && button.IsInteractable()) AudioManager.Instance?.PlaySe(focusId);
        }
    }
}
