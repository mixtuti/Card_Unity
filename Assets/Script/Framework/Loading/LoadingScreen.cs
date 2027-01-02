using DG.Tweening;
using System;
using System.Collections.Generic;
using TMPro;
using Framework.UI.Animation;
using UnityEngine;

namespace Framework.Loading
{
    /// <summary>
    /// ローディング画面の表示、進捗、フェード演出を管理する。
    /// </summary>
    /// <remarks>
    /// SceneLoaderの子階層に配置する。自分自身はロード中のみ有効化する。
    /// </remarks>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class LoadingScreen : MonoBehaviour
    {
        /// <summary>
        /// ローディングパネル全体の透明度とRaycastを制御する。
        /// </summary>
        [Header("参照設定")]
        [SerializeField]
        [Tooltip("パネルと同じオブジェクトのCanvasGroup")]
        private CanvasGroup canvasGroup;

        /// <summary>
        /// 進捗表示コンポーネント。
        /// </summary>
        [SerializeField]
        [Tooltip("進捗バーと百分率の表示コンポーネント")]
        private LoadingProgressBar progressBar;

        /// <summary>
        /// ローディング文字のアニメーション（任意）。
        /// </summary>
        [SerializeField]
        [Tooltip("Now Loadingの文字アニメーション。未指定でも動作する")]
        private TextWaveAnimator textWaveAnimator;

        /// <summary>
        /// フェードインの再生時間。
        /// </summary>
        [Header("アニメーション設定")]
        [SerializeField]
        [Min(0f)]
        [Tooltip("フェードイン時間（秒）")]
        private float fadeInDuration = 0.35f;

        /// <summary>
        /// フェードアウトの再生時間。
        /// </summary>
        [SerializeField]
        [Min(0f)]
        [Tooltip("フェードアウト時間（秒）")]
        private float fadeOutDuration = 0.5f;

        [Header("Tips（任意）")]
        [SerializeField] private TMP_Text tipsLabel;
        [SerializeField, TextArea(2, 4)] private string[] tips = Array.Empty<string>();
        // ゲーム側から標準Tipsを登録できる。Inspectorのリストが優先される。
        public static string[] DefaultTips { get; set; } = Array.Empty<string>();
        private readonly List<string> tipBag = new List<string>();
        private string lastTip;

        /// <summary>重複しない順序でTipsを表示し、一周したら再抽選する。</summary>
        private void RefreshTip()
        {
            if (tipsLabel == null)
                foreach (var label in GetComponentsInChildren<TMP_Text>(true))
                    if (label.name == "Tip" || label.name == "Tips") { tipsLabel = label; break; }
            if (tipsLabel == null) return;
            if (tipBag.Count == 0)
            {
                var source = tips != null && Array.Exists(tips, t => !string.IsNullOrWhiteSpace(t)) ? tips : DefaultTips;
                foreach (string tip in source ?? Array.Empty<string>())
                    if (!string.IsNullOrWhiteSpace(tip) && !tipBag.Contains(tip)) tipBag.Add(tip);
            }
            if (tipBag.Count == 0) return;
            int index = UnityEngine.Random.Range(0, tipBag.Count);
            if (tipBag.Count > 1 && tipBag[index] == lastTip) index = (index + 1) % tipBag.Count;
            lastTip = tipBag[index]; tipBag.RemoveAt(index);
            tipsLabel.text = "TIP　" + lastTip;
            tipsLabel.enableWordWrapping = true;
            if (!tipsLabel.enableAutoSizing)
            {
                tipsLabel.fontSizeMax = Mathf.Max(12f, tipsLabel.fontSize);
                tipsLabel.fontSizeMin = Mathf.Min(18f, tipsLabel.fontSizeMax);
                tipsLabel.enableAutoSizing = true;
            }
        }

        /// <summary>
        /// 現在のフェードアニメーション。
        /// </summary>
        private Tween fadeTween;

        /// <summary>
        /// 必須の参照が設定されているかを取得する。
        /// </summary>
        public bool IsConfigured => canvasGroup != null
            && progressBar != null && progressBar.IsConfigured;

        /// <summary>
        /// 表示上の進捗が100%に達したかを取得する。
        /// </summary>
        public bool IsProgressComplete => progressBar == null
            || !progressBar.isActiveAndEnabled || progressBar.DisplayedProgress >= 1f;

        /// <summary>
        /// ローディング画面を表示してフェードインを開始する。
        /// </summary>
        /// <returns>フェードのTween。即時表示の場合はnull</returns>
        public Tween Show()
        {
            StopFade();

            if (!IsConfigured)
            {
                Debug.LogError("LoadingScreen: 必須の参照が未設定です。", this);
                return null;
            }

            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = true;
            progressBar.ResetProgress();

            gameObject.SetActive(true);
            RefreshTip();

            if (textWaveAnimator != null)
            {
                textWaveAnimator.PlayAnimation();
            }

            return FadeTo(1f, fadeInDuration);
        }

        /// <summary>
        /// 目標進捗を更新する。
        /// </summary>
        /// <param name="progress">0～1の進捗</param>
        public void SetProgress(float progress)
        {
            if (progressBar != null)
            {
                progressBar.SetProgress(progress);
            }
        }

        /// <summary>
        /// フェードアウトを開始する。
        /// </summary>
        /// <returns>フェードのTween。即時非表示の場合はnull</returns>
        public Tween Hide()
        {
            if (canvasGroup == null)
            {
                return null;
            }

            // フェード中も画面全体でポインター入力を遮断する。
            return FadeTo(0f, fadeOutDuration);
        }

        /// <summary>
        /// 演出を停止し、ローディングパネルを即時に非表示にする。
        /// </summary>
        public void HideImmediately()
        {
            StopFade();

            if (textWaveAnimator != null)
            {
                textWaveAnimator.StopAnimation();
            }

            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
                canvasGroup.interactable = false;
                canvasGroup.blocksRaycasts = false;
            }

            gameObject.SetActive(false);
        }

        /// <summary>
        /// 指定した透明度へフェードする。
        /// </summary>
        /// <param name="alpha">目標の透明度</param>
        /// <param name="duration">再生時間（秒）</param>
        /// <returns>実行中のTween。即時反映の場合はnull</returns>
        private Tween FadeTo(float alpha, float duration)
        {
            StopFade();

            if (duration <= 0f)
            {
                canvasGroup.alpha = alpha;
                return null;
            }

            fadeTween = canvasGroup.DOFade(alpha, duration)
                .SetEase(Ease.InOutSine)
                .SetUpdate(true)
                .SetRecyclable(false);

            return fadeTween;
        }

        /// <summary>
        /// 既存のフェードを停止する。
        /// </summary>
        private void StopFade()
        {
            if (fadeTween != null)
            {
                fadeTween.Kill();
                fadeTween = null;
            }
        }

        /// <summary>
        /// 非表示時にフェードを解放する。
        /// </summary>
        private void OnDisable()
        {
            StopFade();
        }

        /// <summary>
        /// 破棄時にフェードを解放する。
        /// </summary>
        private void OnDestroy()
        {
            StopFade();
        }
    }
}
