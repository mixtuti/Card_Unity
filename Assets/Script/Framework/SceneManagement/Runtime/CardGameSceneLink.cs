using UnityEngine;
using UnityEngine.SceneManagement;

namespace Framework.SceneManagement
{
    /// <summary>共通ローダーを利用する画面遷移。単体シーンのデバッグにも対応する。</summary>
    public sealed class CardGameSceneLink : MonoBehaviour
    {
        /// <summary>Inspectorで設定する遷移先。</summary>
        [SerializeField] private SceneField targetScene = new SceneField();

        /// <summary>登録済みのシーンへ移動する。ローダーが存在する場合はその演出を使用する。</summary>
        public void Open()
        {
            if (targetScene == null || !targetScene.IsAssigned)
            { Debug.LogWarning("遷移先が未設定です。", this); return; }
            if (SceneLoader.Instance != null)
            { SceneLoader.Instance.LoadScene(targetScene); return; }
            int index = SceneUtility.GetBuildIndexByScenePath(targetScene.ScenePath);
            if (index >= 0) SceneManager.LoadScene(index);
            else Debug.LogWarning("Build Settingsに遷移先がありません: " + targetScene.ScenePath, this);
        }
    }
}
