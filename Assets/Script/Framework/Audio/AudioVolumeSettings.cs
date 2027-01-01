using System;
using UnityEngine;

namespace Framework.Audio
{
    /// <summary>Easy Saveへ保存する音量設定。ゲーム進行データとは独立する。</summary>
    [Serializable]
    public sealed class AudioVolumeSettings
    {
        /// <summary>全体の音量。</summary>
        [Range(0, 1)] public float Master = 1f;
        /// <summary>BGMの音量。</summary>
        [Range(0, 1)] public float Bgm = .7f;
        /// <summary>効果音の音量。</summary>
        [Range(0, 1)] public float Se = .85f;
        /// <summary>ボイスの音量。</summary>
        [Range(0, 1)] public float Voice = 1f;
        /// <summary>全体をミュートするか。</summary>
        public bool Muted;

        /// <summary>セーブデータや入力値を安全な音量へ補正する。</summary>
        public void Normalize()
        {
            Master = Safe(Master); Bgm = Safe(Bgm); Se = Safe(Se); Voice = Safe(Voice);
        }

        /// <summary>分類ごとの実効音量を返す。</summary>
        public float Gain(AudioBus bus) => Muted ? 0f : Master *
            (bus == AudioBus.Bgm ? Bgm : bus == AudioBus.Voice ? Voice : Se);

        /// <summary>NaNおよび範囲外入力を補正する。</summary>
        private static float Safe(float value) => float.IsNaN(value) ? 0f : Mathf.Clamp01(value);

        /// <summary>外部から直接変更されないよう独立したコピーを返す。</summary>
        public AudioVolumeSettings Copy() => (AudioVolumeSettings)MemberwiseClone();
    }
}
