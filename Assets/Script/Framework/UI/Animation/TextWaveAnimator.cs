using DG.Tweening;
using TMPro;
using UnityEngine;

namespace Framework.UI.Animation
{
    /// <summary>
    /// TextMeshProの表示文字を一文字ずつ上下に跳ねさせる。
    /// </summary>
    /// <remarks>
    /// 再生中は対象の文字列を固定する。文字列を変更する際は
    /// StopAnimationで停止してから変更し、PlayAnimationで再開する。
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class TextWaveAnimator : MonoBehaviour
    {
        /// <summary>
        /// アニメーションを適用するテキスト。
        /// </summary>
        [Header("対象設定")]
        [SerializeField]
        [Tooltip("対象のTextMeshPro。未指定の場合は同じオブジェクトから取得")]
        private TMP_Text targetText;

        /// <summary>
        /// 有効化と同時に自動再生するか。
        /// </summary>
        [SerializeField]
        [Tooltip("有効化時に自動再生。ローディング用途ではOFFを推奨")]
        private bool playOnEnable;

        /// <summary>
        /// 文字が跳ねる高さ。
        /// </summary>
        [Header("アニメーション設定")]
        [SerializeField]
        [Min(0f)]
        [Tooltip("文字の移動量（TMPのローカル座標）")]
        private float jumpHeight = 18f;

        /// <summary>
        /// 一文字が上昇して元の位置に戻るまでの時間。
        /// </summary>
        [SerializeField]
        [Min(0.01f)]
        [Tooltip("一文字のジャンプ時間（秒）")]
        private float jumpDuration = 0.45f;

        /// <summary>
        /// 隣り合う表示文字の開始時間差。
        /// </summary>
        [SerializeField]
        [Min(0f)]
        [Tooltip("文字ごとの開始間隔（秒）")]
        private float characterDelay = 0.08f;

        /// <summary>
        /// 全文字のアニメーションが終了してから次の再生までの待機時間。
        /// </summary>
        [SerializeField]
        [Min(0f)]
        [Tooltip("繰り返し間隔（秒）")]
        private float loopInterval = 0.4f;

        /// <summary>
        /// 文字単位のアニメーションを管理するDOTween Proのラッパー。
        /// </summary>
        private DOTweenTMPAnimator textAnimator;

        /// <summary>
        /// 文字のジャンプをまとめるシーケンス。
        /// </summary>
        private Sequence waveSequence;

        /// <summary>
        /// 自動再生が有効であればアニメーションを開始する。
        /// </summary>
        private void OnEnable()
        {
            if (playOnEnable)
            {
                PlayAnimation();
            }
        }

        /// <summary>
        /// 非表示時にアニメーションを停止する。
        /// </summary>
        private void OnDisable()
        {
            StopAnimation();
        }

        /// <summary>
        /// 破棄時にアニメーションを解放する。
        /// </summary>
        private void OnDestroy()
        {
            StopAnimation();
        }

        /// <summary>
        /// 文字の波状アニメーションを最初から再生する。
        /// </summary>
        public void PlayAnimation()
        {
            StopAnimation();

            if (!isActiveAndEnabled)
            {
                return;
            }

            if (targetText == null)
            {
                targetText = GetComponent<TMP_Text>();
            }

            if (targetText == null)
            {
                Debug.LogError("TextWaveAnimator: 対象テキストが未設定です。", this);
                return;
            }

            // 初回表示時にも文字情報が取得できるようにメッシュを更新する。
            targetText.ForceMeshUpdate();
            textAnimator = new DOTweenTMPAnimator(targetText);

            waveSequence = DOTween.Sequence();
            waveSequence.Pause();
            waveSequence.SetUpdate(true);
            waveSequence.SetRecyclable(false);

            int visibleIndex = 0;
            float halfDuration = Mathf.Max(0.01f, jumpDuration) * 0.5f;

            for (int i = 0; i < textAnimator.textInfo.characterCount; i++)
            {
                // 空白などの不可視文字はアニメーション対象から除外する。
                if (!textAnimator.textInfo.characterInfo[i].isVisible)
                {
                    continue;
                }

                Vector3 startOffset = textAnimator.GetCharOffset(i);
                Tween jumpTween = textAnimator.DOOffsetChar(
                    i, startOffset + Vector3.up * jumpHeight, halfDuration);

                if (jumpTween == null)
                {
                    continue;
                }

                // 上昇と下降の計2回。Yoyoで必ず元の座標に戻す。
                jumpTween.SetEase(Ease.OutQuad).SetLoops(2, LoopType.Yoyo);
                waveSequence.Insert(visibleIndex * characterDelay, jumpTween);
                visibleIndex++;
            }

            if (visibleIndex == 0)
            {
                StopAnimation();
                return;
            }

            waveSequence.AppendInterval(Mathf.Max(0f, loopInterval));
            waveSequence.SetLoops(-1, LoopType.Restart);
            waveSequence.Play();
        }

        /// <summary>
        /// アニメーションを停止し、文字を元の位置へ戻す。
        /// </summary>
        public void StopAnimation()
        {
            if (waveSequence != null)
            {
                waveSequence.Kill();
                waveSequence = null;
            }

            if (textAnimator != null)
            {
                if (targetText != null)
                {
                    textAnimator.Reset();
                }

                textAnimator.Dispose();
                textAnimator = null;
            }
        }
    }
}
