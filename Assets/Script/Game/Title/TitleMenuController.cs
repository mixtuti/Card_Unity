using Framework.Audio;
using Framework.SceneManagement;
using UnityEngine;

namespace Game.Title
{
    /// <summary>
    /// タイトル画面固有のメニュー操作を管理する。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TitleMenuController : MonoBehaviour
    {
        /// <summary>設定画面をシーン遷移せずに開く。既存SettingsボタンのOnClickから利用できる。</summary>
        public void OpenSoundSettings()
        {
            var label = GetComponentInChildren<TMPro.TMP_Text>(true);
            AudioSettingsPanel.Open(label != null ? label.font : null);
        }

        /// <summary>
        /// ゲームを終了する。
        /// </summary>
        /// <remarks>
        /// Unity Editorでは終了せず、動作確認用のログを出力する。
        /// シーン遷移中は終了要求を無視する。
        /// </remarks>
        public void QuitGame()
        {
            if (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading)
            {
                return;
            }

            if (Application.isEditor)
            {
                Debug.Log("TitleMenuController: ゲーム終了が選択されました。", this);
                return;
            }

            Application.Quit();
        }
    }
}
