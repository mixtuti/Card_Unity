using System;
using System.Collections.Generic;
using Framework.SceneManagement;
using TMPro;
using UnityEngine;
using UnityEngine.Audio;

namespace Framework.Audio
{
    /// <summary>Master配下の音声分類。</summary>
    public enum AudioBus { Bgm, Se, Voice }

    /// <summary>一つの再生IDに対する音源・調整値。</summary>
    [Serializable]
    public sealed class SoundEntry
    {
        /// <summary>コードやInspectorから指定する一意のID。</summary>
        public string Id;
        /// <summary>再生先の分類。</summary>
        public AudioBus Bus = AudioBus.Se;
        /// <summary>登録された音源から一つを選ぶ。空欄は無視する。</summary>
        public AudioClip[] Clips = Array.Empty<AudioClip>();
        /// <summary>音源ごとの基本音量。</summary>
        [Range(0, 1)] public float Volume = 1f;
        /// <summary>再生速度の範囲。BGMは常に等速。</summary>
        public Vector2 Pitch = Vector2.one;
        /// <summary>同じIDの連続再生を抑える秒数。SE・Voice用。</summary>
        [Min(0)] public float Cooldown = .06f;
        /// <summary>BGMを繰り返すか。</summary>
        public bool Loop = true;
    }

    /// <summary>シーン単位のBGM設定。シーン参照を優先し、未指定なら名前で検索する。</summary>
    [Serializable]
    public sealed class SceneMusic
    {
        /// <summary>既存のSceneFieldでシーンを選択する。</summary>
        public SceneField Scene;
        /// <summary>シーン名による補助指定。</summary>
        public string SceneName;
        /// <summary>再生するBGMのID。空欄は停止。</summary>
        public string SoundId;
        /// <summary>装備BGMの用途ID。空欄なら従来通り。</summary>
        public string CustomizationScope;
    }

    /// <summary>音源とシーン別BGMをまとめる共通アセット。</summary>
    [CreateAssetMenu(menuName = "Card Games/Audio/Sound Catalog", fileName = "SoundCatalog")]
    public sealed class SoundCatalog : ScriptableObject
    {
        /// <summary>自動起動時に読み込むResources相対パス。</summary>
        public const string ResourcePath = "Audio/SoundCatalog";

        [Header("音源登録")]
        /// <summary>音源ID一覧。</summary>
        public List<SoundEntry> Sounds = new List<SoundEntry>();
        /// <summary>シーン別BGMの一覧。</summary>
        public List<SceneMusic> Scenes = new List<SceneMusic>();

        [Header("基本設定")]
        /// <summary>曲間のクロスフェード秒数。</summary>
        [Min(0)] public float FadeSeconds = .65f;
        /// <summary>同時発音できるSEの上限。</summary>
        [Range(1, 64)] public int SePoolSize = 12;
        /// <summary>同時発音できるVoiceの上限。</summary>
        [Range(1, 16)] public int VoicePoolSize = 2;
        /// <summary>静的なuGUIボタンにクリック音を自動登録する。</summary>
        public bool AutoButtonSounds = true;
        /// <summary>設定がないシーンへの移動時にBGMを止めるか。</summary>
        public bool StopOnUnmappedScene;
        /// <summary>設定画面に使用するフォント。未指定は呼び出し元のフォント。</summary>
        public TMP_FontAsset SettingsFont;

        [Header("AudioMixer（任意）")]
        /// <summary>BGMの出力先。</summary>
        public AudioMixerGroup BgmOutput;
        /// <summary>SEの出力先。</summary>
        public AudioMixerGroup SeOutput;
        /// <summary>Voiceの出力先。</summary>
        public AudioMixerGroup VoiceOutput;

        /// <summary>IDと分類に対応する登録を検索する。</summary>
        public SoundEntry Find(string id, AudioBus bus)
        {
            if (string.IsNullOrEmpty(id) || Sounds == null) return null;
            return Sounds.Find(s => s != null && s.Id == id && s.Bus == bus);
        }

        /// <summary>シーンのパスまたは名前に対応するBGM設定を検索する。</summary>
        public SceneMusic FindScene(string path, string name)
        {
            if (Scenes == null) return null;
            return Scenes.Find(s => s != null && (s.Scene != null && s.Scene.IsAssigned
                ? s.Scene.ScenePath == path : !string.IsNullOrEmpty(s.SceneName) && s.SceneName == name));
        }

        /// <summary>指定分類のMixer出力を取得する。</summary>
        public AudioMixerGroup Output(AudioBus bus) =>
            bus == AudioBus.Bgm ? BgmOutput : bus == AudioBus.Voice ? VoiceOutput : SeOutput;
    }
}
