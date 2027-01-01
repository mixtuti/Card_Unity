using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Framework.Audio
{
    /// <summary>任意の画面から呼び出せる音量設定モーダル。元の画面を作り直さない。</summary>
    public sealed class AudioSettingsPanel : MonoBehaviour
    {
        /// <summary>同時に一つだけ開くための参照。</summary>
        private static AudioSettingsPanel active;
        /// <summary>ゲーム側から自動進行を停止するための表示状態。</summary>
        public static bool IsOpen => active != null;
        /// <summary>設定の管理先と表示用フォント。</summary>
        private AudioManager manager;
        private TMP_FontAsset font;
        /// <summary>各音量のスライダーとパーセント表示。</summary>
        private readonly Slider[] sliders = new Slider[4];
        private readonly TMP_Text[] values = new TMP_Text[4];
        /// <summary>ミュート切替と保存状態表示。</summary>
        private Button mute;
        private TMP_Text muteText, saveText;
        /// <summary>モーダル内の選択順と開く前のフォーカス。</summary>
        private readonly List<Selectable> navigation = new List<Selectable>();
        private GameObject previousFocus;
        /// <summary>表示演出と保存を重複させないための状態。</summary>
        private Tween fade;
        private bool closing;
        /// <summary>保存失敗を確認した状態での二度目の閉じる操作を許可する。</summary>
        private bool closeAfterSaveFailure;

        /// <summary>現在のシーン上に設定パネルを表示する。フォントはカタログの指定を優先する。</summary>
        public static void Open(TMP_FontAsset fallbackFont = null)
        {
            if (IsOpen || AudioManager.Instance == null) return;
            if (Framework.SceneManagement.SceneLoader.Instance != null &&
                Framework.SceneManagement.SceneLoader.Instance.IsLoading) return;
            var root = new GameObject("AudioSettingsPanel", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
                typeof(GraphicRaycaster), typeof(CanvasGroup), typeof(AudioSettingsPanel));
            var view = root.GetComponent<AudioSettingsPanel>();
            active = view;
            view.manager = AudioManager.Instance;
            view.font = view.manager.Catalog != null && view.manager.Catalog.SettingsFont != null ?
                view.manager.Catalog.SettingsFont : fallbackFont;
            view.Build();
        }

        /// <summary>既存Canvasの解像度やレイアウトを変更せず、専用の最前面Canvasを生成する。</summary>
        private void Build()
        {
            Canvas canvas = GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30000;
            var scaler = GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = .5f;
            previousFocus = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            var backdrop = Rect(transform, "Backdrop", Vector2.zero, Vector2.one);
            backdrop.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .77f);
            var panel = Rect(backdrop, "Panel", new Vector2(.24f, .11f), new Vector2(.76f, .89f));
            panel.gameObject.AddComponent<Image>().color = new Color32(35, 57, 48, 255);
            Label(panel, "Title", "サウンド設定", 48, new Vector2(.05f, .85f), new Vector2(.95f, .97f));
            string[] labels = { "Master", "BGM", "SE", "Voice" };
            for (int i = 0; i < labels.Length; i++)
            {
                float top = .83f - i * .14f;
                Label(panel, labels[i], labels[i], 32, new Vector2(.05f, top - .11f), new Vector2(.27f, top));
                var slider = CreateSlider(panel, new Vector2(.29f, top - .105f), new Vector2(.79f, top - .015f));
                sliders[i] = slider;
                values[i] = Label(panel, "Value" + i, "", 30, new Vector2(.80f, top - .11f), new Vector2(.96f, top));
                slider.onValueChanged.AddListener(_ => Changed());
                navigation.Add(slider);
            }
            mute = MakeButton(panel, "ミュート", new Vector2(.06f, .20f), new Vector2(.46f, .29f), ToggleMute, out muteText);
            var reset = MakeButton(panel, "初期値に戻す", new Vector2(.54f, .20f), new Vector2(.94f, .29f), ResetVolumes, out _);
            var close = MakeButton(panel, "閉じる", new Vector2(.28f, .04f), new Vector2(.72f, .13f), Close, out _);
            saveText = Label(panel, "SaveState", "", 21, new Vector2(.04f, .135f), new Vector2(.96f, .195f));
            navigation.Add(mute); navigation.Add(reset); navigation.Add(close);
            // 明示的なナビゲーションで、ゲーム側のボタンへフォーカスが移動しないようにする。
            for (int i = 0; i < navigation.Count; i++)
            {
                Selectable item = navigation[i];
                var nav = new Navigation { mode = Navigation.Mode.Explicit,
                    selectOnUp = navigation[(i + navigation.Count - 1) % navigation.Count],
                    selectOnDown = navigation[(i + 1) % navigation.Count] };
                item.navigation = nav;
            }
            Sync();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(sliders[0].gameObject);
            var group = GetComponent<CanvasGroup>();
            group.alpha = 0f;
            fade = group.DOFade(1f, .18f).SetUpdate(true);
        }

        /// <summary>uGUIスライダーを標準部品のみで組み立てる。</summary>
        private Slider CreateSlider(Transform parent, Vector2 min, Vector2 max)
        {
            var rect = Rect(parent, "Slider", min, max);
            var slider = rect.gameObject.AddComponent<Slider>();
            slider.minValue = 0;
            slider.maxValue = 1;
            slider.direction = Slider.Direction.LeftToRight;
            var background = Rect(rect, "Track", new Vector2(0, .35f), new Vector2(1, .65f));
            background.gameObject.AddComponent<Image>().color = new Color32(20, 32, 28, 255);
            var area = Rect(rect, "FillArea", new Vector2(.02f, .35f), new Vector2(.98f, .65f));
            var fill = Rect(area, "Fill", Vector2.zero, Vector2.one);
            fill.gameObject.AddComponent<Image>().color = new Color32(218, 183, 116, 255);
            slider.fillRect = fill;
            var handleArea = Rect(rect, "HandleArea", new Vector2(.02f, .1f), new Vector2(.98f, .90f));
            var handle = Rect(handleArea, "Handle", new Vector2(0, 0), new Vector2(0, 1));
            handle.sizeDelta = new Vector2(28, 0);
            var image = handle.gameObject.AddComponent<Image>();
            image.color = new Color32(250, 239, 209, 255);
            slider.handleRect = handle;
            slider.targetGraphic = image;
            var colors = slider.colors;
            colors.selectedColor = new Color(1f, .78f, .38f);
            colors.highlightedColor = colors.selectedColor;
            slider.colors = colors;
            return slider;
        }

        /// <summary>現在の設定をイベントを発生させず表示に反映する。</summary>
        private void Sync()
        {
            var s = manager.Settings;
            float[] levels = { s.Master, s.Bgm, s.Se, s.Voice };
            for (int i = 0; i < sliders.Length; i++)
            {
                sliders[i].SetValueWithoutNotify(levels[i]);
                values[i].text = Mathf.RoundToInt(levels[i] * 100) + "%";
            }
            muteText.text = s.Muted ? "ミュート：ON" : "ミュート：OFF";
            UpdateSaveText();
        }

        /// <summary>スライダー変更を直ちに音量に反映する。</summary>
        private void Changed()
        {
            var s = manager.Settings;
            s.Master = sliders[0].value; s.Bgm = sliders[1].value;
            s.Se = sliders[2].value; s.Voice = sliders[3].value;
            manager.SetSettings(s);
            Sync();
        }

        /// <summary>個別音量は維持したままミュートを切り替える。</summary>
        private void ToggleMute()
        {
            var s = manager.Settings;
            s.Muted = !s.Muted;
            manager.SetSettings(s);
            Sync();
        }

        /// <summary>初期設定を復元する。読み込み不能な設定ファイルも明示的に再作成可能になる。</summary>
        private void ResetVolumes() { manager.ResetSettings(); Sync(); }

        /// <summary>保存状態を表示し、他の画面にフォーカスが奪われた場合は戻す。</summary>
        private void LateUpdate()
        {
            if (closing || manager == null) return;
            UpdateSaveText();
            var events = EventSystem.current;
            if (events != null && (events.currentSelectedGameObject == null ||
                !events.currentSelectedGameObject.transform.IsChildOf(transform)))
                events.SetSelectedGameObject(sliders[0].gameObject);
        }

        /// <summary>破損セーブまたは保存失敗時に利用者へ知らせる。</summary>
        private void UpdateSaveText()
        {
            saveText.text = manager.SaveBlocked ? "読み込み失敗：初期値に戻すまで上書きしません" :
                manager.SaveFailed ? (closeAfterSaveFailure ? "保存失敗：もう一度閉じると未保存で戻ります" : "保存に失敗しました") : "音量設定は自動保存されます";
        }

        /// <summary>設定を確定し、元の操作フォーカスへ戻る。</summary>
        public void Close()
        {
            if (closing) return;
            closing = true;
            if (manager != null && !manager.SaveSettings() && !manager.SaveBlocked && !closeAfterSaveFailure)
            {
                closeAfterSaveFailure = true; closing = false; UpdateSaveText(); return;
            }
            RestoreFocus();
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        /// <summary>開く前のUIにフォーカスを戻す。破棄済みのUIには触れない。</summary>
        private void RestoreFocus()
        {
            if (active == this) active = null;
            if (EventSystem.current != null && previousFocus != null && previousFocus.activeInHierarchy)
                EventSystem.current.SetSelectedGameObject(previousFocus);
        }

        /// <summary>外部からシーンを切り替えた場合も設定を保存し演出を破棄する。</summary>
        private void OnDestroy()
        {
            fade?.Kill();
            if (active == this) { if (manager != null) manager.SaveSettings(); RestoreFocus(); }
        }

        /// <summary>正規化アンカーで矩形を配置する。</summary>
        private static RectTransform Rect(Transform parent, string name, Vector2 min, Vector2 max)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = min; rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        /// <summary>選択したフォントで文字を生成する。</summary>
        private TMP_Text Label(Transform parent, string name, string text, float size, Vector2 min, Vector2 max)
        {
            var label = Rect(parent, name, min, max).gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) label.font = font;
            label.text = text;
            label.fontSize = size;
            label.enableAutoSizing = true;
            label.fontSizeMin = 12; label.fontSizeMax = size;
            label.alignment = TextAlignmentOptions.Center;
            label.color = new Color32(248, 235, 201, 255);
            label.raycastTarget = false;
            return label;
        }

        /// <summary>設定用のボタンを生成して処理を割り当てる。</summary>
        private Button MakeButton(Transform parent, string text, Vector2 min, Vector2 max,
            UnityEngine.Events.UnityAction click, out TMP_Text label)
        {
            var rect = Rect(parent, text, min, max);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = new Color32(107, 133, 115, 255);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            label = Label(rect, "Label", text, 30, Vector2.zero, Vector2.one);
            UIButtonSound.Attach(button);
            button.onClick.AddListener(click);
            return button;
        }
    }
}
