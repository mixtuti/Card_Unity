using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Framework.Audio
{
    /// <summary>全シーンで共通のBGM・SE・Voice・音量設定を管理する。ゲーム固有コードには依存しない。</summary>
    [DisallowMultipleComponent]
    public sealed class AudioManager : MonoBehaviour
    {
        /// <summary>音量設定専用のES3ファイル。既存コイン・統計セーブには触れない。</summary>
        public const string SettingsFile = "audio-settings.es3";
        /// <summary>変更に備えた保存キー。</summary>
        public const string SettingsKey = "audio-volume-v1";
        /// <summary>連続したスライダー操作を一度に保存する待機時間。</summary>
        private const float SaveDelay = .5f;
        /// <summary>永続化された唯一の管理インスタンス。</summary>
        public static AudioManager Instance { get; private set; }
        /// <summary>音源アセット（未登録でも設定・直接音源の再生は利用可能）。</summary>
        public SoundCatalog Catalog { get; private set; }
        /// <summary>設定のスナップショット。</summary>
        public AudioVolumeSettings Settings => settings.Copy();
        /// <summary>現在のBGMの再生ID。停止中は空文字。</summary>
        public string CurrentBgm { get; private set; } = "";

        /// <summary>一つのAudioSourceの元音量とフェード係数。</summary>
        private sealed class Channel
        {
            public AudioSource Source;
            public AudioBus Bus;
            public float Volume = 1f;
            public float Fade = 1f;
            public float Started;
        }

        /// <summary>現在の音量設定。</summary>
        private AudioVolumeSettings settings = new AudioVolumeSettings();
        /// <summary>クロスフェード用の2系統。</summary>
        private Channel[] music;
        /// <summary>同時発音用の音源プール。</summary>
        private Channel[] effects, voices;
        /// <summary>各IDを最後に鳴らした時刻。</summary>
        private readonly Dictionary<string, float> lastPlayed = new Dictionary<string, float>();
        /// <summary>ゲームの乱数に影響を与えない音声専用乱数。</summary>
        private readonly System.Random random = new System.Random();
        /// <summary>現在フェードインするチャンネル番号。停止時は-1。</summary>
        private int target = -1;
        /// <summary>フェード開始時の各係数。</summary>
        private readonly float[] from = new float[2];
        /// <summary>フェードの経過と総時間。</summary>
        private float fadeElapsed, fadeDuration;
        /// <summary>保存予定時刻と未保存フラグ。</summary>
        private float saveAt;
        private bool dirty;
        /// <summary>読み込み失敗時はユーザーによる明示リセットまで上書きしない。</summary>
        public bool SaveBlocked { get; private set; }
        /// <summary>最後の保存に失敗したか。</summary>
        public bool SaveFailed { get; private set; }

        /// <summary>Domain Reloadを無効にしたEditorでも静的参照を初期化する。</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() => Instance = null;

        /// <summary>どのシーンを起点に再生しても自動で管理オブジェクトを用意する。</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            new GameObject("AudioManager").AddComponent<AudioManager>();
        }

        /// <summary>音源・音量設定とシーンイベントを初期化する。</summary>
        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            Catalog = Resources.Load<SoundCatalog>(SoundCatalog.ResourcePath);
            LoadSettings();
            music = new[] { CreateChannel("BGM A", AudioBus.Bgm), CreateChannel("BGM B", AudioBus.Bgm) };
            foreach (var channel in music) channel.Fade = 0f;
            effects = CreatePool("SE", AudioBus.Se, Catalog != null ? Mathf.Clamp(Catalog.SePoolSize, 1, 64) : 12);
            voices = CreatePool("Voice", AudioBus.Voice, Catalog != null ? Mathf.Clamp(Catalog.VoicePoolSize, 1, 16) : 2);
            SceneManager.sceneLoaded += SceneLoaded;
            ApplyVolumes();
        }

        /// <summary>音声分類に応じた2D AudioSourceを生成する。</summary>
        private Channel CreateChannel(string label, AudioBus bus)
        {
            var child = new GameObject(label);
            child.transform.SetParent(transform, false);
            var source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            if (Catalog != null) source.outputAudioMixerGroup = Catalog.Output(bus);
            return new Channel { Source = source, Bus = bus };
        }

        /// <summary>同時発音プールを生成する。</summary>
        private Channel[] CreatePool(string name, AudioBus bus, int count)
        {
            var pool = new Channel[count];
            for (int i = 0; i < count; i++) pool[i] = CreateChannel(name + " " + (i + 1), bus);
            return pool;
        }

        /// <summary>登録音源からnullを除き、一つをランダムに選択する。</summary>
        private AudioClip Pick(SoundEntry entry)
        {
            if (entry == null || entry.Clips == null) return null;
            AudioClip result = null;
            int count = 0;
            foreach (AudioClip clip in entry.Clips)
                if (clip != null && random.Next(++count) == 0) result = clip;
            return result;
        }

        /// <summary>指定BGMへ切り替える。同じ曲は再スタートしない。未登録なら現在の曲を維持する。</summary>
        /// <returns>再生可能な曲を指定できたか。</returns>
        public bool PlayBgm(string id, float seconds = -1f)
        {
            if (music == null || string.IsNullOrEmpty(id)) return false;
            if (CurrentBgm == id && target >= 0 && music[target].Source.isPlaying) return true;
            var entry = Catalog != null ? Catalog.Find(id, AudioBus.Bgm) : null;
            AudioClip clip = Pick(entry);
            if (clip == null) return false;
            // 急な連続切替では、より静かな系統を新曲に使う。
            int next = music[0].Fade <= music[1].Fade ? 0 : 1;
            if (!music[0].Source.isPlaying) next = 0;
            else if (!music[1].Source.isPlaying) next = 1;
            Channel channel = music[next];
            channel.Source.Stop();
            channel.Source.clip = clip;
            channel.Source.loop = entry.Loop;
            channel.Source.pitch = 1f;
            channel.Volume = Mathf.Clamp01(entry.Volume);
            channel.Fade = 0f;
            Apply(channel);
            channel.Source.Play();
            CurrentBgm = id;
            BeginFade(next, seconds);
            return true;
        }

        /// <summary>BGMを停止する。指定なしの場合はカタログのフェード時間を使う。</summary>
        public void StopBgm(float seconds = -1f)
        {
            if (music == null || (target < 0 && !music[0].Source.isPlaying && !music[1].Source.isPlaying)) return;
            CurrentBgm = "";
            BeginFade(-1, seconds);
        }

        /// <summary>現在の音量から新しいフェードを開始する。</summary>
        private void BeginFade(int next, float seconds)
        {
            target = next;
            for (int i = 0; i < music.Length; i++) from[i] = music[i].Fade;
            fadeElapsed = 0;
            fadeDuration = Mathf.Max(0, seconds < 0 ? (Catalog != null ? Catalog.FadeSeconds : .65f) : seconds);
            if (fadeDuration <= 0) FinishFade();
        }

        /// <summary>フェード外の曲を停止し、不要な音源参照を解除する。</summary>
        private void FinishFade()
        {
            for (int i = 0; i < music.Length; i++)
            {
                music[i].Fade = i == target ? 1f : 0f;
                if (i != target) { music[i].Source.Stop(); music[i].Source.clip = null; }
                Apply(music[i]);
            }
            fadeDuration = 0;
        }

        /// <summary>効果音を再生する。専用クリップを指定すると登録IDの音源より優先する。</summary>
        public bool PlaySe(string id, AudioClip preferredClip = null) => PlayEffect(id, AudioBus.Se, preferredClip);

        /// <summary>ボイスを再生する。専用クリップ指定にも対応する。</summary>
        public bool PlayVoice(string id, AudioClip preferredClip = null) => PlayEffect(id, AudioBus.Voice, preferredClip);

        /// <summary>効果音IDに音源が登録済みかを調べる。フォールバックの判定に用いる。</summary>
        public bool HasSound(string id, AudioBus bus = AudioBus.Se)
        {
            var entry = Catalog != null ? Catalog.Find(id, bus) : null;
            return entry != null && entry.Clips != null && Array.Exists(entry.Clips, clip => clip != null);
        }

        /// <summary>空きチャンネルを優先し、不足時は最古の発音を入れ替える。</summary>
        private bool PlayEffect(string id, AudioBus bus, AudioClip preferred)
        {
            var pool = bus == AudioBus.Voice ? voices : effects;
            if (pool == null || string.IsNullOrEmpty(id)) return false;
            var entry = Catalog != null ? Catalog.Find(id, bus) : null;
            var clip = preferred != null ? preferred : Pick(entry);
            if (clip == null) return false;
            float now = Time.unscaledTime;
            float cooldown = entry != null ? Mathf.Max(0, entry.Cooldown) : .06f;
            string key = bus + ":" + id;
            if (lastPlayed.TryGetValue(key, out float previous) && now - previous < cooldown) return false;
            lastPlayed[key] = now;
            Channel channel = pool[0];
            foreach (var candidate in pool)
            {
                if (!candidate.Source.isPlaying) { channel = candidate; break; }
                if (candidate.Started < channel.Started) channel = candidate;
            }
            channel.Source.Stop();
            channel.Source.clip = clip;
            channel.Source.loop = false;
            Vector2 pitch = entry != null ? entry.Pitch : Vector2.one;
            float min = Mathf.Clamp(Mathf.Min(pitch.x, pitch.y), .1f, 3f);
            float max = Mathf.Clamp(Mathf.Max(pitch.x, pitch.y), .1f, 3f);
            channel.Source.pitch = Mathf.Lerp(min, max, (float)random.NextDouble());
            channel.Volume = entry != null ? Mathf.Clamp01(entry.Volume) : 1f;
            channel.Started = now;
            Apply(channel);
            channel.Source.Play();
            return true;
        }

        /// <summary>音量を即時反映し、連続編集をまとめて保存する。</summary>
        public void SetSettings(AudioVolumeSettings value)
        {
            if (value == null) return;
            settings = value.Copy();
            settings.Normalize();
            ApplyVolumes();
            if (!SaveBlocked) { dirty = true; saveAt = Time.unscaledTime + SaveDelay; }
        }

        /// <summary>初期値へ戻す。破損設定の上書きも明示的に許可する。</summary>
        public void ResetSettings()
        {
            SaveBlocked = false;
            SetSettings(new AudioVolumeSettings());
        }

        /// <summary>保存された音量設定を読み込む。失敗時は既存ファイルを保持する。</summary>
        private void LoadSettings()
        {
            try
            {
                if (ES3.KeyExists(SettingsKey, SettingsFile))
                {
                    var loaded = JsonUtility.FromJson<AudioVolumeSettings>(ES3.Load<string>(SettingsKey, SettingsFile));
                    if (loaded == null) throw new InvalidOperationException("音量設定が不正です。");
                    loaded.Normalize();
                    settings = loaded;
                }
            }
            catch (Exception ex) { SaveBlocked = true; Debug.LogWarning("音量設定を読み込めません: " + ex.Message, this); }
        }

        /// <summary>未保存の設定を同期保存する。失敗はConsoleへ通知し、再編集・終了時の再試行を可能にする。</summary>
        public bool SaveSettings()
        {
            if (SaveBlocked) return false;
            if (!dirty && !SaveFailed) return true;
            dirty = false;
            try
            {
                ES3.Save(SettingsKey, JsonUtility.ToJson(settings), SettingsFile);
                SaveFailed = false;
                return true;
            }
            catch (Exception ex) { SaveFailed = true; Debug.LogWarning("音量設定の保存失敗: " + ex.Message, this); return false; }
        }

        /// <summary>個別音量・全体音量・フェードを一つのゲインに合成する。</summary>
        private void Apply(Channel c) => c.Source.volume = Mathf.Clamp01(c.Volume * c.Fade * settings.Gain(c.Bus));

        /// <summary>鳴っている音源にも音量変更を即時適用する。</summary>
        private void ApplyVolumes()
        {
            if (music == null) return;
            foreach (var c in music) Apply(c);
            foreach (var c in effects) Apply(c);
            foreach (var c in voices) Apply(c);
        }

        /// <summary>時間停止時もBGMフェードと設定保存を進める。</summary>
        private void Update()
        {
            if (fadeDuration > 0f)
            {
                fadeElapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(fadeElapsed / fadeDuration);
                for (int i = 0; i < music.Length; i++)
                {
                    music[i].Fade = Mathf.Lerp(from[i], i == target ? 1f : 0f, t);
                    Apply(music[i]);
                }
                if (t >= 1) FinishFade();
            }
            if (dirty && Time.unscaledTime >= saveAt) SaveSettings();
        }

        /// <summary>装備中の対戦BGMが有効なら再生。未登録時は呼び出し側の既定曲を維持する。</summary>
        public bool PlayEquippedMatchBgm()
        {
            var item=Framework.Customization.CustomizationService.Resolve(Framework.Customization.CustomizationCategory.Bgm,"match");
            return item!=null&&PlayBgm(item.SoundId);
        }

        /// <summary>シーンに対応するBGMを再生する。未登録の設定曲では前のシーンの曲を止める。</summary>
        public void PlaySceneMusic(Scene scene)
        {
            if (Catalog == null || !scene.IsValid()) return;
            SceneMusic rule = Catalog.FindScene(scene.path, scene.name);
            if (rule == null) { if (Catalog.StopOnUnmappedScene) StopBgm(); return; }
            if (!string.IsNullOrWhiteSpace(rule.CustomizationScope))
            {
                var equipped = Framework.Customization.CustomizationService.Resolve(Framework.Customization.CustomizationCategory.Bgm, rule.CustomizationScope);
                if (equipped != null && PlayBgm(equipped.SoundId)) return;
            }
            if (!PlayBgm(rule.SoundId)) StopBgm();
        }

        /// <summary>単独シーンが読み込まれたらBGMを切り替え、ボタンを自動登録する。</summary>
        private void SceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single) PlaySceneMusic(scene);
            if (Catalog == null || Catalog.AutoButtonSounds) StartCoroutine(BindButtons(scene));
        }

        /// <summary>Awake/Startで生成されたボタンまで対象とする。動的UIは生成時に個別登録する。</summary>
        private IEnumerator BindButtons(Scene scene)
        {
            yield return null;
            if (!scene.IsValid() || !scene.isLoaded) yield break;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var button in root.GetComponentsInChildren<Button>(true))
                    UIButtonSound.Attach(button);
        }

        /// <summary>アプリの一時停止時も音量を確定する。</summary>
        private void OnApplicationPause(bool paused) { if (paused) SaveSettings(); }
        /// <summary>終了時に未保存設定を確定する。</summary>
        private void OnApplicationQuit() => SaveSettings();
        /// <summary>シーンイベントの重複登録を防ぐ。</summary>
        private void OnDestroy()
        {
            if (Instance != this) return;
            SceneManager.sceneLoaded -= SceneLoaded;
            SaveSettings();
            Instance = null;
        }
    }
}
