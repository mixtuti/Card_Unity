#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Framework.Audio;
using Framework.Input;
using Framework.SceneManagement;
using Framework.UI;
using Game.Cards.UI;
using Game.Characters;
using Game.Daifugo;
using Game.Match;
using Game.Table.Design;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.EditorTools
{
    /// <summary>既存Pokerシーンを維持し、新しいシーンとUIの参照を一括生成する。</summary>
    public static class DaifugoSceneGenerator
    {
        private const string SelectionPath = "Assets/Scenes/GameSelection.unity";
        private const string DaifugoPath = "Assets/Scenes/Daifugo.unity";
        private static UIThemeSettings theme;
        private static CharacterCatalog catalog;
        private static CardView cardPrefab;
        private static UnityEngine.Object faceDesign, backDesign, boardDesign;
        private static TMP_FontAsset fallbackFont;

        /// <summary>新規シーンを生成し、シーンリストと既存タイトルのソロ導線を登録する。</summary>
        [MenuItem("Tools/Card Games/Daifugo/Setup All")]
        public static void SetupAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            string title = FindScene("Title");
            string pokerSetup = FindScene("MatchSetup");
            string poker = FindScene("Poker");
            if (string.IsNullOrEmpty(pokerSetup))
            {
                Debug.LogError("MatchSetupシーンが見つかりません。既存のポーカー準備シーンを確認してください。"); return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!EditorUtility.DisplayDialog("大富豪 Setup All",
                "未作成シーンを生成し、既存ゲーム選択から共通MatchSetupに接続します。既存のPoker・MatchSetupのUIは作り直しません。大富豪の旧簡易準備は非表示にします。",
                "実行", "キャンセル")) return;

            try
            {
                EnsureFolder("Assets/Scenes");
                theme = FindAsset<UIThemeSettings>("Assets/Data/UIThemeSettings.asset");
                if (theme == null)
                {
                    EnsureFolder("Assets/Data");
                    theme = ScriptableObject.CreateInstance<UIThemeSettings>();
                    AssetDatabase.CreateAsset(theme, "Assets/Data/UIThemeSettings.asset");
                }
                catalog = FindAsset<CharacterCatalog>("Assets/Data/Characters/Profiles/CharacterCatalog.asset");
                ReadPokerAssets(poker);
                if (cardPrefab == null)
                {
                    EditorApplication.ExecuteMenuItem("Tools/Card Games/Create Card Prefab");
                    FindCardPrefab();
                }
                if (cardPrefab == null) { Debug.LogError("CardView Prefabを取得できません。"); return; }
                if (catalog == null) Debug.LogWarning("CharacterCatalogが未登録です。汎用PLAYER/CPUで動作します。");
                CreateIfMissing(SelectionPath, () => CreateSelection(title, pokerSetup));
                CreateIfMissing(DaifugoPath, () => CreateDaifugo(title, pokerSetup));
                RegisterScenes(title, pokerSetup, poker, SelectionPath, DaifugoPath);
                ConnectSelection(pokerSetup);
                ConnectMatchSetup(pokerSetup);
                ConnectDaifugo(pokerSetup);
                LinkTitle(title, pokerSetup);
                AssetDatabase.SaveAssets();
                Debug.Log("Daifugo Shared MatchSetup: PASS / GameSelection → MatchSetup → Daifugo");
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        /// <summary>既存シーンアセットを優先し、同名が複数の場合は曖昧な対象を変更しない。</summary>
        private static string FindScene(string name)
        {
            string canonical = "Assets/Scenes/" + name + ".unity";
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(canonical) != null) return canonical;
            var found = AssetDatabase.FindAssets("t:Scene").Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => Path.GetFileNameWithoutExtension(p) == name).Distinct().ToArray();
            if (found.Length == 1) return found[0];
            if (found.Length > 1) Debug.LogWarning("同名シーンが複数存在します: " + name);
            return null;
        }

        private static T FindAsset<T>(string preferred) where T : UnityEngine.Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(preferred);
            if (asset != null) return asset;
            foreach (string guid in AssetDatabase.FindAssets("t:" + typeof(T).Name))
            {
                asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset != null) return asset;
            }
            return null;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        /// <summary>ポーカーで実際に使われているPrefabと表・裏・盤面デザインを参照する。</summary>
        private static void ReadPokerAssets(string path)
        {
            cardPrefab = null; faceDesign = backDesign = boardDesign = null; fallbackFont = null;
            if (!string.IsNullOrEmpty(path))
            {
                Scene opened = SceneManager.GetSceneByPath(path);
                bool temporary = !opened.isLoaded;
                if (temporary) opened = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                try
                {
                    var table = Components<TableAppearanceController>(opened).FirstOrDefault();
                    if (table != null) { faceDesign = table.FaceDesign; backDesign = table.BackDesign; boardDesign = table.BoardDesign; }
                    foreach (var hand in Components<CardHandView>(opened))
                    {
                        cardPrefab = new SerializedObject(hand).FindProperty("cardPrefab").objectReferenceValue as CardView;
                        if (cardPrefab != null) break;
                    }
                    fallbackFont = Components<TMP_Text>(opened).FirstOrDefault(t => t.font != null)?.font;
                }
                finally { if (temporary) EditorSceneManager.CloseScene(opened, true); }
            }
            if (cardPrefab == null) FindCardPrefab();
        }

        private static void FindCardPrefab()
        {
            var preferred = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Game/Cards/CardView.prefab");
            if (preferred != null) cardPrefab = preferred.GetComponent<CardView>();
            if (cardPrefab != null) return;
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab"))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                if (prefab != null && prefab.TryGetComponent<CardView>(out cardPrefab)) return;
            }
        }

        private static IEnumerable<T> Components<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true));

        /// <summary>生成済みシーンは保持する。編集中の別シーンも閉じない。</summary>
        private static void CreateIfMissing(string path, Action create)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null) { Debug.Log("既存シーンを維持: " + path); return; }
            Scene previous = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            try
            {
                create();
                if (!EditorSceneManager.SaveScene(scene, path)) throw new InvalidOperationException("シーン保存に失敗: " + path);
            }
            finally
            {
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static void RegisterScenes(params string[] paths)
        {
            var list = EditorBuildSettings.scenes.ToList();
            foreach (var path in paths)
            {
                if (string.IsNullOrEmpty(path)) continue;
                int i = list.FindIndex(s => s.path == path);
                if (i < 0) list.Add(new EditorBuildSettingsScene(path, true));
                else if (!list[i].enabled) list[i] = new EditorBuildSettingsScene(path, true);
            }
            EditorBuildSettings.scenes = list.ToArray();
        }

        /// <summary>生成済みタイトルのSoloPlayのみ遷移先を更新する。クリックイベントは維持。</summary>
        private static void LinkTitle(string path, string previousTarget)
        {
            if (string.IsNullOrEmpty(path)) { Debug.LogWarning("Title未検出。SoloPlayのTarget SceneをGameSelectionに設定してください。"); return; }
            Scene scene = SceneManager.GetSceneByPath(path);
            bool temporary = !scene.isLoaded;
            if (temporary) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                if (scene.isDirty) { Debug.LogWarning("Titleに未保存変更があります。保存してからSetup Allを再実行してください。"); return; }
                var matches = Components<SceneLoadButton>(scene).Where(x => x.gameObject.activeInHierarchy &&
                    x.gameObject.name == "SoloPlay").ToArray();
                if (matches.Length == 0)
                    matches = Components<SceneLoadButton>(scene).Where(x => x.gameObject.activeInHierarchy &&
                        new SerializedObject(x).FindProperty("targetScene").FindPropertyRelative("scenePath").stringValue == previousTarget).ToArray();
                if (matches.Length != 1) { Debug.LogWarning("SoloPlayの遷移先を手動でGameSelectionに設定してください。候補数: " + matches.Length); return; }
                Undo.RecordObject(matches[0], "Link game selection");
                SetScene(matches[0], SelectionPath);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            finally { if (temporary) EditorSceneManager.CloseScene(scene, true); }
        }

        /// <summary>生成済みシーンをそのまま使い、必要な参照だけ更新する。</summary>
        private static void EditScene(string path, Action<Scene> change)
        {
            var scene = SceneManager.GetSceneByPath(path);
            bool temporary = !scene.isLoaded;
            if (temporary) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                if (scene.isDirty) throw new InvalidOperationException("先にシーンを保存してください: " + path);
                change(scene);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("保存に失敗: " + path);
            }
            finally { if (temporary) EditorSceneManager.CloseScene(scene, true); }
        }

        /// <summary>古い直接遷移イベントのみ差し替え、デザインや他のイベントは維持する。</summary>
        private static void ConnectGameButton(Button button, MatchGameKind game, string path)
        {
            var link = button.GetComponent<MatchSetupGameLink>();
            if (link == null) link = Undo.AddComponent<MatchSetupGameLink>(button.gameObject);
            var serialized = new SerializedObject(link);
            serialized.FindProperty("game").enumValueIndex = (int)game;
            serialized.FindProperty("targetScene").FindPropertyRelative("scenePath").stringValue = path;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Undo.RecordObject(button, "Connect shared match setup");
            for (int i = button.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
            {
                var target = button.onClick.GetPersistentTarget(i);
                string method = button.onClick.GetPersistentMethodName(i);
                if ((target is CardGameSceneLink && method == nameof(CardGameSceneLink.Open)) ||
                    (target is SceneLoadButton && method == nameof(SceneLoadButton.LoadScene)) ||
                    (target is MatchSetupGameLink && method == nameof(MatchSetupGameLink.Open)))
                    UnityEventTools.RemovePersistentListener(button.onClick, i);
            }
            UnityEventTools.AddPersistentListener(button.onClick, link.Open);
            EditorUtility.SetDirty(button);
        }

        private static void ConnectSelection(string path)
        {
            EditScene(SelectionPath, scene =>
            {
                var buttons = Components<Button>(scene).ToArray();
                var poker = buttons.Where(b => b.name == "Poker" && b.gameObject.activeInHierarchy).ToArray();
                var daifugo = buttons.Where(b => b.name == "Daifugo" && b.gameObject.activeInHierarchy).ToArray();
                if (poker.Length != 1 || daifugo.Length != 1)
                    throw new InvalidOperationException("GameSelectionのPoker/Daifugoボタンを各1つ確認してください。");
                ConnectGameButton(poker[0], MatchGameKind.Poker, path);
                ConnectGameButton(daifugo[0], MatchGameKind.Daifugo, path);
            });
        }

        private static void ConnectMatchSetup(string path)
        {
            EditScene(path, scene =>
            {
                var controllers = Components<MatchSetupController>(scene).ToArray();
                if (controllers.Length != 1) throw new InvalidOperationException("MatchSetupControllerを1つ確認してください。");
                var so = new SerializedObject(controllers[0]);
                so.FindProperty("daifugoScenePath").stringValue = DaifugoPath;
                so.FindProperty("gameSelectionScenePath").stringValue = SelectionPath;
                so.ApplyModifiedPropertiesWithoutUndo();
            });
        }

        private static void ConnectDaifugo(string setupPath)
        {
            EditScene(DaifugoPath, scene =>
            {
                var controllers = Components<DaifugoGameController>(scene).ToArray();
                if (controllers.Length != 1) throw new InvalidOperationException("DaifugoGameControllerを1つ確認してください。");
                var so = new SerializedObject(controllers[0]);
                so.FindProperty("setupScenePath").stringValue = setupPath;
                var old = so.FindProperty("setupPanel").objectReferenceValue as GameObject;
                if (old != null)
                {
                    Undo.RecordObject(old, "Hide legacy setup");
                    old.SetActive(false);
                }
                var link = so.FindProperty("returnLink").objectReferenceValue as CardGameSceneLink;
                if (link != null) SetScene(link, setupPath);
                so.ApplyModifiedPropertiesWithoutUndo();
                var back = Components<Button>(scene).FirstOrDefault(b => b.name == "Back" && b.gameObject.activeInHierarchy);
                if (back != null)
                    foreach (var es in Components<EventSystem>(scene)) es.firstSelectedGameObject = back.gameObject;
            });
        }

        private static void SetScene(Component component, string path)
        {
            var serialized = new SerializedObject(component);
            serialized.FindProperty("targetScene").FindPropertyRelative("scenePath").stringValue = path ?? "";
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static RectTransform CreateCanvas()
        {
            var go = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.layer = 5;
            go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = .5f;
            var eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(InControlMenuInput));
            return (RectTransform)go.transform;
        }

        private static RectTransform Rect(Transform parent, string name, float left, float bottom, float right, float top)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(left, bottom); rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static Image Panel(Transform parent, string name, float l, float b, float r, float t, Color color, bool blocks = false)
        {
            var image = Rect(parent, name, l, b, r, t).gameObject.AddComponent<Image>();
            image.color = color; image.raycastTarget = blocks;
            return image;
        }

        private static TMP_Text Label(Transform parent, string name, string value, float size, float l, float b, float r, float t,
            TMP_FontAsset font = null, Color? color = null)
        {
            var label = Rect(parent, name, l, b, r, t).gameObject.AddComponent<TextMeshProUGUI>();
            TMP_FontAsset chosen = font != null ? font : theme.DefaultFont != null ? theme.DefaultFont : fallbackFont;
            if (chosen != null) label.font = chosen;
            label.text = value; label.color = color ?? theme.Text;
            label.alignment = TextAlignmentOptions.Center; label.fontSize = size;
            label.enableAutoSizing = true; label.fontSizeMin = 10; label.fontSizeMax = size;
            label.raycastTarget = false;
            return label;
        }

        private static Button Button(Transform parent, string name, string value, float l, float b, float r, float t,
            UnityAction callback = null, bool primary = false, float fontSize = 32)
        {
            var image = Panel(parent, name, l, b, r, t, Color.white, true);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = primary ? theme.Primary : theme.Panel;
            colors.highlightedColor = primary ? theme.Selected : Color.Lerp(theme.Panel, theme.Selected, .35f);
            colors.selectedColor = colors.highlightedColor; colors.pressedColor = theme.Selected; colors.disabledColor = theme.Disabled;
            button.colors = colors;
            Label(button.transform, "Label", value, fontSize, .035f, .03f, .965f, .97f, theme.ButtonFont, primary ? theme.ButtonText : theme.Text);
            if (callback != null) UnityEventTools.AddPersistentListener(button.onClick, callback);
            return button;
        }

        private static CardGameSceneLink Link(GameObject go, string path)
        {
            var link = go.AddComponent<CardGameSceneLink>(); SetScene(link, path); return link;
        }

        private static void LinkButton(Button button, string path)
        {
            var link = Link(button.gameObject, path);
            UnityEventTools.AddPersistentListener(button.onClick, link.Open);
            if (string.IsNullOrEmpty(path)) button.interactable = false;
        }

        private static void CreateSelection(string title, string poker)
        {
            var canvas = CreateCanvas();
            Panel(canvas, "Background", 0, 0, 1, 1, theme.Background);
            Label(canvas, "Title", "ゲームを選ぶ", 72, .12f, .75f, .88f, .92f, theme.TitleFont);
            var p = Button(canvas, "Poker", "ポーカー", .10f, .33f, .48f, .69f, null, true, 54);
            var d = Button(canvas, "Daifugo", "大富豪", .52f, .33f, .90f, .69f, null, true, 54);
            ConnectGameButton(p, MatchGameKind.Poker, poker); ConnectGameButton(d, MatchGameKind.Daifugo, poker);
            LinkButton(Button(canvas, "Back", "タイトルへ", .35f, .10f, .65f, .20f), title);
            Components<EventSystem>(canvas.gameObject.scene).First().firstSelectedGameObject = d.gameObject;
        }

        private static CardHandView Hand(Transform parent, string name, float l, float b, float r, float t, float spacing)
        {
            var rect = Rect(parent, name, l, b, r, t);
            var group = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
            group.childAlignment = TextAnchor.MiddleCenter; group.spacing = spacing;
            group.childControlWidth = group.childControlHeight = true;
            group.childForceExpandWidth = group.childForceExpandHeight = false;
            var hand = rect.gameObject.AddComponent<CardHandView>();
            Bind(hand, ("cardPrefab", cardPrefab), ("contentRoot", rect), ("faceDesign", faceDesign), ("backDesign", backDesign));
            return hand;
        }

        private static DaifugoSeatView Seat(Transform parent, string name, float l, float b, float r, float t, bool player,
            List<Image> panels, List<TMP_Text> labels, List<CardHandView> hands)
        {
            Image panel = Panel(parent, name, l, b, r, t, theme.Panel);
            panels.Add(panel);
            var outline = panel.gameObject.AddComponent<Outline>();
            outline.effectColor = theme.Selected; outline.effectDistance = new Vector2(4, -4); outline.enabled = false;
            var view = panel.gameObject.AddComponent<DaifugoSeatView>();
            Transform root = panel.transform;
            var icon = Panel(root, "Icon", .02f, player ? .08f : .49f, player ? .10f : .24f, player ? .92f : .97f, Color.white);
            var label = Label(root, "Name", player ? "PLAYER" : "CPU", player ? 31 : 30,
                player ? .11f : .25f, player ? .08f : .66f, player ? .43f : .98f, player ? .92f : .98f, theme.CharacterNameFont);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            var status = Label(root, "Status", "残り 0 枚", 25, player ? .45f : .25f, player ? .08f : .49f,
                player ? .78f : .98f, player ? .92f : .68f);
            var points = Label(root, "Points", "0 点", 25, player ? .80f : .71f, player ? .08f : .14f,
                .98f, player ? .92f : .44f, theme.NumberFont);
            var hand = player ? null : Hand(root, "HiddenHand", .04f, .04f, .70f, .45f, 3);
            if (hand != null) hands.Add(hand);
            labels.Add(label); labels.Add(status); labels.Add(points);
            Bind(view, ("icon", icon), ("playerName", label), ("status", status), ("points", points), ("turnFrame", outline), ("preview", hand));
            return view;
        }

        /// <summary>5席・場札・操作を一括生成して全参照を登録する。</summary>
        private static void CreateDaifugo(string title, string setupPath)
        {
            var canvas = CreateCanvas();
            var controller = canvas.gameObject.AddComponent<DaifugoGameController>();
            var appearance = canvas.gameObject.AddComponent<TableAppearanceController>();
            var bg = Panel(canvas, "Board", 0, 0, 1, 1, theme.Background);
            var panels = new List<Image>();
            var labels = new List<TMP_Text>();
            var hands = new List<CardHandView>();
            var views = new DaifugoSeatView[DaifugoMatch.SeatCount];

            var round = Label(canvas, "Round", "大富豪", 34, .02f, .925f, .72f, .99f, theme.TitleFont);
            var settingsButton = Button(canvas, "Settings", "設定", .75f, .935f, .86f, .99f, null, false, 26);
            settingsButton.gameObject.AddComponent<AudioSettingsLauncher>();
            var back = Button(canvas, "Back", "戻る", .87f, .935f, .98f, .99f, controller.ReturnToSelection, false, 26);
            var returnLink = Link(back.gameObject, setupPath);
            var titleLink = string.IsNullOrEmpty(title) ? null : Link(canvas.gameObject, title);
            labels.Add(round);
            for (int i = 1; i < views.Length; i++)
            {
                float x = .02f + (i - 1) * .242f;
                views[i] = Seat(canvas, "CPU" + i, x, .708f, x + .234f, .918f, false, panels, labels, hands);
            }
            var rules = Label(canvas, "Rules", "", 27, .02f, .648f, .98f, .704f);
            var fieldPanel = Panel(canvas, "Field", .22f, .365f, .78f, .641f, theme.Panel);
            panels.Add(fieldPanel);
            var fieldText = Label(fieldPanel.transform, "FieldName", "場札なし", 27, .02f, .76f, .98f, .98f);
            var field = Hand(fieldPanel.transform, "Cards", .06f, .03f, .94f, .74f, 10);
            var message = Label(canvas, "Message", "対戦準備", 30, .03f, .311f, .97f, .359f);
            views[0] = Seat(canvas, "Player", .02f, .244f, .98f, .306f, true, panels, labels, hands);
            var human = Hand(canvas, "PlayerHand", .025f, .086f, .975f, .237f, 6);
            hands.Add(field); hands.Add(human);
            labels.Add(rules); labels.Add(fieldText); labels.Add(message);
            var play = Button(canvas, "Play", "出す", .04f, .019f, .28f, .078f, controller.PlaySelected, true);
            var pass = Button(canvas, "Pass", "パス", .30f, .019f, .51f, .078f, controller.Pass);
            var sort = Button(canvas, "Sort", "並び替え", .53f, .019f, .72f, .078f, controller.SortHand);
            var hint = Button(canvas, "Hint", "候補選択", .74f, .019f, .96f, .078f, controller.Hint);
            var next = Button(canvas, "Next", "次の局", .79f, .45f, .98f, .53f, controller.Advance, true);
            next.gameObject.SetActive(false);

            // 準備画面は既存MatchSetupを共用する。卓には生成しない。
            Bind(controller, ("appearance", appearance), ("returnLink", returnLink), ("titleLink", titleLink),
                ("humanHand", human), ("fieldHand", field), ("roundText", round), ("rulesText", rules), ("fieldText", fieldText),
                ("messageText", message), ("playButton", play), ("passButton", pass), ("sortButton", sort), ("hintButton", hint),
                ("nextButton", next), ("dealOrigin", fieldPanel.rectTransform));
            var controllerData = new SerializedObject(controller);
            controllerData.FindProperty("setupScenePath").stringValue = setupPath;
            controllerData.ApplyModifiedPropertiesWithoutUndo();
            SetArray(controller, "seats", views);
            Bind(appearance, ("faceDesign", faceDesign), ("backDesign", backDesign), ("boardDesign", boardDesign),
                ("progressionCatalog", catalog), ("boardBackground", bg));
            SetArray(appearance, "hands", hands);
            SetArray(appearance, "playerPanels", panels);
            SetArray(appearance, "boardLabels", labels);
            Components<EventSystem>(canvas.gameObject.scene).First().firstSelectedGameObject = back.gameObject;
            if (!controller.IsConfigured) throw new InvalidOperationException("大富豪UIの自動参照登録に失敗しました。");
        }

        /// <summary>Inspectorで編集可能な参照をシリアライズする。</summary>
        private static void Bind(Component target, params (string name, UnityEngine.Object value)[] references)
        {
            var so = new SerializedObject(target);
            foreach (var reference in references)
            {
                var property = so.FindProperty(reference.name);
                if (property == null) throw new InvalidOperationException("参照が見つかりません: " + reference.name);
                property.objectReferenceValue = reference.value;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetArray<T>(Component target, string name, IList<T> values) where T : UnityEngine.Object
        {
            var so = new SerializedObject(target);
            var property = so.FindProperty(name);
            property.arraySize = values.Count;
            for (int i = 0; i < values.Count; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
#endif
