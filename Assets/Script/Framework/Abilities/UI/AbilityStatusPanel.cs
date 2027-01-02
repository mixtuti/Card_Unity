using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Framework.Abilities.UI
{
    /// <summary>公開能力情報の共通モーダル。試合のモデルや進行操作には依存しない。</summary>
    public sealed class AbilityStatusPanel : MonoBehaviour
    {
        private TMP_Text body;
        private ScrollRect scroll;
        private Button close;
        private GameObject previousFocus;

        /// <summary>既存の呼び出しとInspector参照を維持し、中央の共通デザインで生成する。</summary>
        public static AbilityStatusPanel Create(Transform parent, TMP_FontAsset font, Vector2 min, Vector2 max,
            Color background, Color foreground, float fontSize, Action showAll = null)
        {
            var root = AbilityDetailLayout.Modal(parent, "AbilityStatusPanel", out var content);
            var panel = root.gameObject.AddComponent<AbilityStatusPanel>();
            AbilityDetailLayout.Heading(content, font, "能力情報");
            panel.body = AbilityDetailLayout.ScrollText(content, font, "", Mathf.Max(26, fontSize),
                new Vector2(.035f,.145f), new Vector2(.965f,.865f), out panel.scroll);
            if (showAll != null)
                AbilityDetailLayout.Button(content, font, "全員の能力", new Vector2(.05f,.025f), new Vector2(.35f,.115f), showAll);
            panel.close = AbilityDetailLayout.Button(content, font, "閉じる", new Vector2(.65f,.025f), new Vector2(.95f,.115f), panel.Hide);
            root.gameObject.SetActive(false);
            return panel;
        }

        /// <summary>開く時だけ元のフォーカスを保存する。全員表示の切替でも先頭に戻る。</summary>
        public void Show(string value)
        {
            if (!gameObject.activeSelf && EventSystem.current != null)
                previousFocus = EventSystem.current.currentSelectedGameObject;
            SetContent(value);
            gameObject.SetActive(true); transform.SetAsLastSibling();
            Canvas.ForceUpdateCanvases();
            scroll.verticalNormalizedPosition = 1f;
            AbilityDetailLayout.Focus(transform, close);
        }

        public void SetContent(string value)
        {
            if (body != null && body.text != value) body.text = value;
        }

        /// <summary>閉じる時に元の操作対象を復元する。</summary>
        public void Hide()
        {
            if (!gameObject.activeSelf) return;
            gameObject.SetActive(false);
            if (previousFocus != null && previousFocus.activeInHierarchy && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(previousFocus);
            previousFocus = null;
        }
    }
}
