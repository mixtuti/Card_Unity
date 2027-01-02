using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using Framework.Audio;
using Framework.SceneManagement;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Framework.Achievements.UI
{
    /// <summary>全シーン共通の解除通知。右下にスライドし、複数解除は順番に再生する。</summary>
    public sealed class AchievementToast : MonoBehaviour
    {
        private struct Item { public AchievementDefinition Definition; public string Reward; }
        private static AchievementToast instance;
        private readonly Queue<Item> queue = new Queue<Item>();
        private RectTransform panel, badge;
        private TMP_Text title, reward, type, condition;
        private CanvasGroup fade;
        private Sequence animation;
        private Coroutine playback;
        private Canvas overlay;
        private bool loadingPaused;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ClearInstance() { instance = null; }

        /// <summary>全ゲームで保存完了のイベントを購読する。シーン側の追加作業は不要。</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Subscribe()
        {
            AchievementService.Unlocked -= OnUnlocked;
            AchievementService.Unlocked += OnUnlocked;
        }

        private static void OnUnlocked(AchievementDefinition definition, AchievementUnlock unlock)
        {
            if (!AchievementService.Catalog.ShowToast) return;
            Enqueue(definition, unlock.RewardText);
        }

        /// <summary>見た目の確認用。本物の解除やセーブ更新は行わない。</summary>
        public static void Preview()
        {
            if (!Application.isPlaying) return;
            Enqueue(new AchievementDefinition { Title = "ストレート成立（テスト）", Description = "ポーカーでストレートを成立させる", Rarity = AchievementRarity.Silver }, "+250 コイン（未付与）");
            Enqueue(new AchievementDefinition { Title = "伝説の役（テスト）", Description = "ポーカーで特別な役を成立させる", Rarity = AchievementRarity.Legend }, "+5000 コイン（未付与）");
        }

        private static void Enqueue(AchievementDefinition definition, string rewardText)
        {
            if (instance == null)
            {
                var go = new GameObject("AchievementToastOverlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(AchievementToast));
                instance = go.GetComponent<AchievementToast>();
                DontDestroyOnLoad(go);
                instance.Build();
            }
            instance.queue.Enqueue(new Item { Definition = definition, Reward = rewardText });
            if (instance.playback == null) instance.playback = instance.StartCoroutine(instance.Play());
        }

        /// <summary>クリックを奪わない独立Canvasを一度だけ生成する。</summary>
        private void Build()
        {
            overlay = GetComponent<Canvas>();
            overlay.renderMode = RenderMode.ScreenSpaceOverlay; overlay.sortingOrder = 20000;
            var scaler = GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920,1080); scaler.matchWidthOrHeight = .5f;
            panel = AchievementUi.Rect(transform, "Toast", new Vector2(1,0), new Vector2(1,0), Vector2.zero, Vector2.zero);
            panel.pivot = new Vector2(1,0); panel.sizeDelta = new Vector2(660,220);
            AchievementUi.Image(panel, AchievementUi.Gold);
            var surface = AchievementUi.Rect(panel, "Surface", Vector2.zero, Vector2.one, new Vector2(3,3), new Vector2(-3,-3));
            AchievementUi.Image(surface, AchievementUi.Background);
            fade = panel.gameObject.AddComponent<CanvasGroup>(); fade.interactable = false; fade.blocksRaycasts = false;
            badge = AchievementUi.Rect(surface, "Badge", new Vector2(0,0), new Vector2(0,1), new Vector2(15,20), new Vector2(119,-20));
            var font = AchievementUi.Font;
            type = AchievementUi.Label(AchievementUi.Rect(surface,"Type",new Vector2(0,1),new Vector2(1,1),new Vector2(136,-38),new Vector2(-12,-10)),
                "実績解除",25,font,AchievementUi.Gold);
            title = AchievementUi.Label(AchievementUi.Rect(surface,"Name",new Vector2(0,0),new Vector2(1,1),new Vector2(136,116),new Vector2(-12,-40)),
                "",32,font,AchievementUi.Text);
            condition = AchievementUi.Label(AchievementUi.Rect(surface,"Condition",new Vector2(0,0),new Vector2(1,0),new Vector2(136,48),new Vector2(-12,115)), "",24,font,AchievementUi.Text);
            reward = AchievementUi.Label(AchievementUi.Rect(surface,"Reward",new Vector2(0,0),new Vector2(1,0),new Vector2(136,10),new Vector2(-12,47)),
                "",23,font,AchievementUi.Gold);
            panel.gameObject.SetActive(false);
        }

        /// <summary>ロード完了後に通知を表示し、DOTweenの非スケール時間で進行する。</summary>
        private IEnumerator Play()
        {
            // StartCoroutineの戻り値代入より先に完了しないよう最初のフレームを譲る。
            yield return null;
            while (queue.Count > 0)
            {
                while (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading) yield return null;
                var item = queue.Dequeue();
                var settings = AchievementService.Catalog;
                if (badge.childCount > 0) { var old = badge.GetChild(0); old.gameObject.SetActive(false); Destroy(old.gameObject); }
                var iconRoot = AchievementUi.Fill(badge,"Current");
                AchievementUi.Badge(iconRoot,item.Definition,true,AchievementUi.Font);
                title.text = item.Definition.Title; reward.text = item.Reward;
                condition.text = item.Definition.Description ?? "";
                reward.gameObject.SetActive(!string.IsNullOrWhiteSpace(item.Reward));
                type.text = "実績解除 / " + AchievementCatalog.RarityName(item.Definition.Rarity);
                var accent = AchievementUi.RarityColor(item.Definition.Rarity);
                panel.GetComponent<Image>().color = accent;
                reward.color = accent; type.color = accent;
                panel.gameObject.SetActive(true);
                Vector2 hidden = new Vector2(panel.sizeDelta.x + 40,28), shown = new Vector2(-28,28);
                panel.anchoredPosition = hidden; fade.alpha = 0;
                PlaySound(settings,item.Definition);
                float enter = Mathf.Max(.05f,settings.EnterSeconds), finish = Mathf.Max(.05f,settings.ExitSeconds);
                animation = DOTween.Sequence().SetUpdate(true);
                animation.Append(panel.DOAnchorPos(shown,enter).SetEase(Ease.OutCubic));
                animation.Join(fade.DOFade(1,enter));
                animation.AppendInterval(Mathf.Max(.1f, settings.HoldSeconds + 1f + (int)item.Definition.Rarity * Mathf.Max(0,settings.RarityHoldBonus)));
                animation.Append(panel.DOAnchorPos(hidden,finish).SetEase(Ease.InCubic));
                animation.Join(fade.DOFade(0,finish));
                yield return animation.WaitForCompletion();
                animation = null; panel.gameObject.SetActive(false);
            }
            playback = null;
        }

        /// <summary>個別SE、レア度別SE、同梱SEの順で解決。既存AudioManagerの音量設定を利用する。</summary>
        private static void PlaySound(AchievementCatalog settings, AchievementDefinition definition)
        {
            var audio = AudioManager.Instance;
            if (audio == null) return;
            bool rare = definition.Rarity >= AchievementRarity.Gold;
            if (definition.SoundClip != null) { audio.PlaySe(string.IsNullOrWhiteSpace(definition.SoundId) ? "se.achievement.custom."+definition.Id : definition.SoundId,definition.SoundClip); return; }
            if (!string.IsNullOrWhiteSpace(definition.SoundId) && audio.HasSound(definition.SoundId))
            { audio.PlaySe(definition.SoundId); return; }
            string id = rare ? settings.RareToastSoundId : settings.ToastSoundId;
            var clip = rare ? settings.RareToastClip : settings.NormalToastClip;
            if (clip != null) { audio.PlaySe(string.IsNullOrWhiteSpace(id) ? (rare ? "se.achievement.rare" : "se.achievement.normal") : id,clip); return; }
            if (!string.IsNullOrWhiteSpace(id) && audio.HasSound(id)) { audio.PlaySe(id); return; }
            // 旧カタログの設定を保持したまま、レア用の新規同梱音を選択できる。
            clip = Resources.Load<AudioClip>(rare ? "Achievements/SE_Rare" : "Achievements/SE_Normal");
            if (clip != null) audio.PlaySe(rare ? "se.achievement.rare" : "se.achievement.normal",clip);
        }

        /// <summary>再生中にシーン遷移が始まった場合は通知の表示時間を消費せずに一時停止する。</summary>
        private void Update()
        {
            bool loading = SceneLoader.Instance != null && SceneLoader.Instance.IsLoading;
            if (loading == loadingPaused) return;
            loadingPaused = loading;
            if (overlay != null) overlay.enabled = !loading;
            if (animation != null && animation.IsActive())
            {
                if (loading) animation.Pause(); else animation.Play();
            }
        }

        private void OnDestroy()
        {
            animation?.Kill();
            if (instance == this) instance = null;
        }
    }
}
