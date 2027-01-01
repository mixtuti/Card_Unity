using UnityEngine;

namespace Framework.Audio
{
    /// <summary>他ゲームやUnityEventからInspector指定の音源IDを再生する共通コンポーネント。</summary>
    public sealed class AudioCuePlayer : MonoBehaviour
    {
        /// <summary>音声の分類。</summary>
        [SerializeField] private AudioBus bus = AudioBus.Se;
        /// <summary>Sound Catalogで登録したID。</summary>
        [SerializeField] private string soundId;
        /// <summary>SE・Voiceの直接指定用。空欄ならIDのクリップを使用する。</summary>
        [SerializeField] private AudioClip preferredClip;
        /// <summary>BGMのクロスフェード秒数。-1はカタログ設定。</summary>
        [SerializeField, Min(-1)] private float fadeSeconds = -1f;

        /// <summary>Inspectorに登録した音源を再生する。</summary>
        public void Play()
        {
            var audio = AudioManager.Instance;
            if (audio == null) return;
            switch (bus)
            {
                case AudioBus.Bgm: audio.PlayBgm(soundId, fadeSeconds); break;
                case AudioBus.Voice: audio.PlayVoice(soundId, preferredClip); break;
                default: audio.PlaySe(soundId, preferredClip); break;
            }
        }

        /// <summary>現在のBGMをフェードアウトする。</summary>
        public void StopBgm() => AudioManager.Instance?.StopBgm(fadeSeconds);
    }
}
