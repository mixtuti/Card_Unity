using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Framework.Loading
{
    /// <summary>
    /// ロード進捗をスライダーとパーセント表記へ反映する。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LoadingProgressBar : MonoBehaviour
    {
        /// <summary>
        /// 進捗を表示するスライダー。
        /// </summary>
        [Header("表示設定")]
        [SerializeField]
        [Tooltip("0～1の進捗を表示するSlider")]
        private Slider progressSlider;

        /// <summary>
        /// パーセント表示用のテキスト。
        /// </summary>
        [SerializeField]
        [Tooltip("0～100%を表示するTextMeshPro")]
        private TMP_Text percentageText;

        /// <summary>
        /// 0から1までの補間にかかる最大時間。
        /// </summary>
        [Header("アニメーション設定")]
        [SerializeField]
        [Min(0f)]
        [Tooltip("0から100%までの補間時間（秒）。0で即時反映")]
        private float interpolationDuration = 0.2f;

        /// <summary>
        /// 表示する目標進捗。
        /// </summary>
        private float targetProgress;

        /// <summary>
        /// 現在バーに表示している進捗。
        /// </summary>
        private float displayedProgress;

        /// <summary>
        /// 最後に表示したパーセント値。
        /// </summary>
        private int displayedPercentage = -1;

        /// <summary>
        /// 表示に必要な参照が設定されているかを取得する。
        /// </summary>
        public bool IsConfigured => progressSlider != null && percentageText != null;

        /// <summary>
        /// 表示中の進捗（0～1）を取得する。
        /// </summary>
        public float DisplayedProgress => displayedProgress;

        /// <summary>
        /// 進捗表示を初期化する。
        /// </summary>
        public void ResetProgress()
        {
            SetProgress(0f, true);
        }

        /// <summary>
        /// 目標進捗を更新する。
        /// </summary>
        /// <param name="progress">0～1の正規化された進捗</param>
        /// <param name="immediate">補間を行わず即時に反映するか</param>
        public void SetProgress(float progress, bool immediate = false)
        {
            targetProgress = Mathf.Clamp01(progress);

            if (immediate || interpolationDuration <= 0f || !isActiveAndEnabled)
            {
                displayedProgress = targetProgress;
                RefreshView();
            }
        }

        /// <summary>
        /// ゲームの時間倍率に依存せず、バーを目標値まで補間する。
        /// </summary>
        private void Update()
        {
            if (displayedProgress == targetProgress)
            {
                return;
            }

            displayedProgress = interpolationDuration <= 0f
                ? targetProgress
                : Mathf.MoveTowards(displayedProgress, targetProgress,
                    Time.unscaledDeltaTime / interpolationDuration);

            RefreshView();
        }

        /// <summary>
        /// バーと百分率を更新する。
        /// </summary>
        private void RefreshView()
        {
            if (progressSlider != null)
            {
                progressSlider.SetValueWithoutNotify(
                    Mathf.Lerp(progressSlider.minValue, progressSlider.maxValue, displayedProgress));
            }

            // 負荷による丸めでロード完了前に100%となるのを防ぐ。
            int percentage = displayedProgress >= 1f
                ? 100
                : Mathf.Min(99, Mathf.FloorToInt(displayedProgress * 100f));

            if (percentageText != null && displayedPercentage != percentage)
            {
                percentageText.SetText("{0:0}%", percentage);
                displayedPercentage = percentage;
            }
        }
    }
}
