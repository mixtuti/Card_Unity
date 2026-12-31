using System;
using System.Collections;
using DG.Tweening;
using Framework.Loading;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace Framework.SceneManagement
{
    /// <summary>
    /// シーンの非同期遷移とローディング画面の制御を一元管理する。
    /// </summary>
    /// <remarks>
    /// 最初のシーンのルートオブジェクトに配置する。
    /// DontDestroyOnLoadによって各シーンへ引き継がれるため、
    /// 実行中はオブジェクトを無効化・破棄しないこと。
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class SceneLoader : MonoBehaviour
    {
        /// <summary>
        /// 常駐するローディング画面。
        /// </summary>
        [Header("ローディング設定")]
        [SerializeField]
        [Tooltip("SceneLoaderの子階層にあるLoadingScreen")]
        private LoadingScreen loadingScreen;

        /// <summary>
        /// フェードイン完了後、画面を表示する最低時間。
        /// </summary>
        [SerializeField]
        [Min(0f)]
        [Tooltip("最低表示時間（秒）。フェードと100%の待機時間を除く")]
        private float minimumDisplayDuration = 1.5f;

        /// <summary>
        /// 100%を表示した後、フェードアウトを始めるまでの時間。
        /// </summary>
        [SerializeField]
        [Min(0f)]
        [Tooltip("100%の表示時間（秒）")]
        private float completionDisplayDuration = 0.5f;

        /// <summary>
        /// 起動時に遷移するシーン。未設定の場合は自動遷移しない。
        /// </summary>
        [Header("起動時設定")]
        [SerializeField]
        [Tooltip("Bootstrapから最初にロードするシーン。未設定で自動遷移なし")]
        private SceneField initialScene;

        /// <summary>
        /// 起動時の遷移でもロード画面を表示するか。
        /// </summary>
        [SerializeField]
        [Tooltip("起動時にローディング画面を使用する")]
        private bool useLoadingScreenOnStartup = true;

        /// <summary>
        /// ロード中にナビゲーションを停止したEventSystem。
        /// </summary>
        private EventSystem blockedEventSystem;

        /// <summary>
        /// ナビゲーション遮断前の設定値。
        /// </summary>
        private bool previousNavigationState;

        /// <summary>
        /// 常駐するシーンローダーを取得する。
        /// </summary>
        public static SceneLoader Instance { get; private set; }

        /// <summary>
        /// シーン遷移中かを取得する。フェードや完了待機中もtrueとなる。
        /// </summary>
        public bool IsLoading { get; private set; }

        /// <summary>
        /// 実際のロード進捗を0～1で取得する。表示バーの補間値とは異なる。
        /// </summary>
        public float Progress { get; private set; }

        /// <summary>
        /// シーン遷移開始時に通知する。引数は遷移先シーンのパスまたは名前。
        /// </summary>
        public event Action<string> LoadingStarted;

        /// <summary>
        /// 進捗が更新された際に通知する。引数は0～1の進捗。
        /// </summary>
        public event Action<float> ProgressChanged;

        /// <summary>
        /// シーン遷移と画面演出が完了した際に通知する。
        /// </summary>
        public event Action<string> LoadingCompleted;

        /// <summary>
        /// 受理した遷移要求のロードに失敗した際に通知する。引数はシーンのパスまたは名前。
        /// </summary>
        public event Action<string> LoadingFailed;

        /// <summary>
        /// 常駐インスタンスを初期化する。
        /// </summary>
        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            if (transform.parent != null)
            {
                Debug.LogError("SceneLoader: ルートオブジェクトに配置してください。", this);
                enabled = false;
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += OnSceneLoaded;

            if (loadingScreen != null)
            {
                // ロード画面は常駐ルートの子でなければシーン切替時に消えてしまう。
                if (loadingScreen.gameObject == gameObject
                    || !loadingScreen.transform.IsChildOf(transform))
                {
                    Debug.LogError("SceneLoader: LoadingScreenは子階層に配置してください。", this);
                    loadingScreen = null;
                    return;
                }

                loadingScreen.HideImmediately();
            }
        }

        /// <summary>
        /// 初期シーンが設定されている場合に自動遷移する。
        /// </summary>
        private void Start()
        {
            if (Instance == this && initialScene != null && initialScene.IsAssigned)
            {
                LoadScene(initialScene, useLoadingScreenOnStartup);
            }
        }

        /// <summary>
        /// Inspectorで設定されたシーンへの遷移を要求する。
        /// </summary>
        /// <param name="scene">遷移先のシーン参照</param>
        /// <param name="useLoadingScreen">ローディング画面を使用するか</param>
        /// <returns>遷移要求を受理した場合はtrue。完了を示す値ではない</returns>
        public bool LoadScene(SceneField scene, bool useLoadingScreen = true)
        {
            if (scene == null || !scene.IsAssigned)
            {
                Debug.LogWarning("SceneLoader: 遷移先シーンが未設定です。", this);
                return false;
            }

            return LoadScene(scene.ScenePath, useLoadingScreen);
        }

        /// <summary>
        /// 指定したシーンの非同期遷移を要求する。
        /// </summary>
        /// <param name="scenePath">ビルド対象シーンのパスまたは名前。同名シーンがある場合はフルパスを使用する</param>
        /// <param name="useLoadingScreen">ローディング画面を使用するか</param>
        /// <returns>遷移要求を受理した場合はtrue。完了を示す値ではない</returns>
        public bool LoadScene(string scenePath, bool useLoadingScreen = true)
        {
            if (Instance != this || !isActiveAndEnabled || IsLoading)
            {
                return false;
            }

            if (string.IsNullOrWhiteSpace(scenePath)
                || !Application.CanStreamedLevelBeLoaded(scenePath))
            {
                Debug.LogError("SceneLoader: ビルド対象に存在しないシーンです: " + scenePath, this);
                return false;
            }

            if (useLoadingScreen && (loadingScreen == null || !loadingScreen.IsConfigured))
            {
                Debug.LogError("SceneLoader: LoadingScreenの参照設定を確認してください。", this);
                return false;
            }

            // コルーチン開始前にフラグを立て、同一フレームの多重要求を防ぐ。
            IsLoading = true;
            Progress = 0f;
            StartCoroutine(LoadRoutine(scenePath, useLoadingScreen));
            return true;
        }

        /// <summary>
        /// フェード、ロード、完了待機までを順番に実行する。
        /// </summary>
        /// <param name="scenePath">遷移先シーン</param>
        /// <param name="useLoadingScreen">ローディング画面を使用するか</param>
        /// <returns>シーン遷移を進行するコルーチン</returns>
        private IEnumerator LoadRoutine(string scenePath, bool useLoadingScreen)
        {
            bool completed = false;

            try
            {
                BlockNavigation();
                Notify(LoadingStarted, scenePath);
                Notify(ProgressChanged, Progress);

                if (useLoadingScreen)
                {
                    Tween fadeIn = loadingScreen.Show();

                    while (fadeIn != null && fadeIn.IsActive() && !fadeIn.IsComplete())
                    {
                        BlockNavigation();
                        yield return null;
                    }
                }

                // フェード完了後から最低表示時間を計測する。
                double displayStart = Time.realtimeSinceStartupAsDouble;
                AsyncOperation operation = BeginLoad(scenePath);

                if (operation == null)
                {
                    yield break;
                }

                // 有効化はUnityに任せ、isDoneまでは100%を表示しない。
                // allowSceneActivationを保留しないことで他の非同期処理を妨げない。
                while (!operation.isDone)
                {
                    BlockNavigation();
                    SetProgress(Mathf.Clamp01(operation.progress / 0.9f) * 0.99f,
                        useLoadingScreen);
                    yield return null;
                }

                // 必要な場合だけ最低表示時間を満たす。
                if (useLoadingScreen)
                {
                    SetProgress(0.99f, true);

                    while (Time.realtimeSinceStartupAsDouble - displayStart
                           < minimumDisplayDuration)
                    {
                        BlockNavigation();
                        yield return null;
                    }
                }

                // シーンの有効化が完了してから100%に更新する。
                SetProgress(1f, useLoadingScreen);

                if (useLoadingScreen)
                {
                    // バーが補間を終えて100%になってから待機時間を開始する。
                    while (loadingScreen != null && !loadingScreen.IsProgressComplete)
                    {
                        BlockNavigation();
                        yield return null;
                    }

                    double completionStart = Time.realtimeSinceStartupAsDouble;

                    // 最低1フレームは100%の表示を維持する。
                    do
                    {
                        BlockNavigation();
                        yield return null;
                    }
                    while (Time.realtimeSinceStartupAsDouble - completionStart
                           < completionDisplayDuration);

                    if (loadingScreen != null)
                    {
                        Tween fadeOut = loadingScreen.Hide();

                        while (fadeOut != null && fadeOut.IsActive() && !fadeOut.IsComplete())
                        {
                            BlockNavigation();
                            yield return null;
                        }
                    }
                }

                completed = true;
            }
            finally
            {
                // 成功・失敗のどちらでも画面と入力状態を元に戻す。
                if (useLoadingScreen && loadingScreen != null)
                {
                    loadingScreen.HideImmediately();
                }

                RestoreNavigation();
                IsLoading = false;

                if (completed)
                {
                    Notify(LoadingCompleted, scenePath);
                }
                else
                {
                    Notify(LoadingFailed, scenePath);
                }
            }
        }

        /// <summary>
        /// Unityのシーンロードを開始する。
        /// </summary>
        /// <param name="scenePath">遷移先シーン</param>
        /// <returns>ロード操作。開始に失敗した場合はnull</returns>
        private AsyncOperation BeginLoad(string scenePath)
        {
            try
            {
                return SceneManager.LoadSceneAsync(scenePath, LoadSceneMode.Single);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
                return null;
            }
        }

        /// <summary>
        /// 進捗を更新し、表示とイベント通知へ反映する。
        /// </summary>
        /// <param name="progress">0～1の進捗</param>
        /// <param name="useLoadingScreen">ローディング画面を使用するか</param>
        private void SetProgress(float progress, bool useLoadingScreen)
        {
            // シーン遷移中に表示進捗が逆戻りしないようにする。
            float nextProgress = Mathf.Max(Progress, Mathf.Clamp01(progress));

            if (nextProgress == Progress)
            {
                return;
            }

            Progress = nextProgress;

            if (useLoadingScreen && loadingScreen != null)
            {
                loadingScreen.SetProgress(Progress);
            }

            Notify(ProgressChanged, Progress);
        }

        /// <summary>
        /// 新しいシーンの有効化後もUIナビゲーション遮断を引き継ぐ。
        /// </summary>
        /// <param name="scene">ロードされたシーン</param>
        /// <param name="mode">ロードモード</param>
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (IsLoading)
            {
                BlockNavigation();
            }
        }

        /// <summary>
        /// 現在のEventSystemのキーボード・コントローラーナビゲーションを停止する。
        /// </summary>
        private void BlockNavigation()
        {
            EventSystem current = EventSystem.current;

            if (blockedEventSystem != current)
            {
                RestoreNavigation();

                if (current != null)
                {
                    blockedEventSystem = current;
                    previousNavigationState = current.sendNavigationEvents;
                }
            }

            if (blockedEventSystem != null)
            {
                blockedEventSystem.sendNavigationEvents = false;
            }
        }

        /// <summary>
        /// 遮断前のUIナビゲーション設定を復元する。
        /// </summary>
        private void RestoreNavigation()
        {
            if (blockedEventSystem != null)
            {
                blockedEventSystem.sendNavigationEvents = previousNavigationState;
            }

            blockedEventSystem = null;
        }

        /// <summary>
        /// 購読先の例外が遷移処理を停止しないようにイベントを配信する。
        /// </summary>
        /// <typeparam name="T">通知する値の型</typeparam>
        /// <param name="callback">通知先イベント</param>
        /// <param name="value">通知する値</param>
        private void Notify<T>(Action<T> callback, T value)
        {
            if (callback == null)
            {
                return;
            }

            foreach (Delegate subscriber in callback.GetInvocationList())
            {
                try
                {
                    ((Action<T>)subscriber).Invoke(value);
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception, this);
                }
            }
        }

        /// <summary>
        /// 常駐インスタンス破棄時にイベント登録と入力遮断を解除する。
        /// </summary>
        private void OnDestroy()
        {
            if (Instance != this)
            {
                return;
            }

            SceneManager.sceneLoaded -= OnSceneLoaded;
            RestoreNavigation();
            Instance = null;
        }
    }
}
