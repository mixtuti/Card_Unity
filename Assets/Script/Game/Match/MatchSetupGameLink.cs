using Framework.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Match
{
    /// <summary>ゲーム選択から共通の対戦準備へ、ゲーム種別だけを渡す。</summary>
    public sealed class MatchSetupGameLink : MonoBehaviour
    {
        /// <summary>開始するゲーム。</summary>
        [SerializeField] private MatchGameKind game;
        public MatchGameKind Game => game;
        /// <summary>共通対戦準備シーンの参照。</summary>
        [SerializeField] private SceneField targetScene = new SceneField();
        private SceneLoader loader;
        private bool loading;

        /// <summary>選択画面を開く。失敗時は予約を破棄する。</summary>
        public void Open()
        {
            if (loading || targetScene == null || !targetScene.IsAssigned) return;
            string path = targetScene.ScenePath;
            if (!Application.CanStreamedLevelBeLoaded(path))
            { Debug.LogWarning("MatchSetupをScene Listに登録してください: " + path, this); return; }
            loader = SceneLoader.Instance;
            if (loader != null && loader.IsLoading) return;
            MatchSetupData.Returning = null;
            MatchSetupData.ReturnToCharacters = false;
            MatchSetupData.Pending = null;
            MatchSetupData.RequestedGame = game;
            MatchSetupData.RequestedSetupPath = path;
            loading = true;
            try
            {
                if (loader != null)
                {
                    loader.LoadingFailed += Failed;
                    if (!loader.LoadScene(path)) Failed(path);
                }
                else if (SceneManager.LoadSceneAsync(path) == null) Failed(path);
            }
            catch (System.Exception e) { Failed(path); Debug.LogException(e, this); }
        }

        private void Failed(string path)
        {
            if (loader != null) loader.LoadingFailed -= Failed;
            MatchSetupData.RequestedGame = null;
            MatchSetupData.RequestedSetupPath = null;
            loading = false;
        }

        private void OnDestroy() { if (loader != null) loader.LoadingFailed -= Failed; }
    }
}
