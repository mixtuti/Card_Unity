using UnityEngine;

namespace Framework.SceneManagement
{
    /// <summary>
    /// Inspectorで選択したシーンへの遷移要求を発行する。
    /// </summary>
    /// <remarks>
    /// uGUI ButtonのOn ClickにLoadSceneを登録して使用する。
    /// 独自の入力処理やUnityEventからも呼び出せる。
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class SceneLoadButton : MonoBehaviour
    {
        /// <summary>
        /// ボタンから遷移するシーン。
        /// </summary>
        [Header("遷移先設定")]
        [SerializeField]
        [Tooltip("ビルド対象のシーンから遷移先を選択する")]
        private SceneField targetScene;

        /// <summary>
        /// 遷移時にローディング画面を使用するか。
        /// </summary>
        [SerializeField]
        [Tooltip("ローディング画面を使用する")]
        private bool useLoadingScreen = true;

        /// <summary>
        /// 設定済みのシーンへ遷移する。
        /// </summary>
        public void LoadScene()
        {
            if (SceneLoader.Instance == null)
            {
                Debug.LogError("SceneLoadButton: SceneLoaderが初期化されていません。", this);
                return;
            }

            SceneLoader.Instance.LoadScene(targetScene, useLoadingScreen);
        }
    }
}
