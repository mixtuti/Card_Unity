using Framework.Abilities;
using Framework.Abilities.UI;
using Game.Poker;
using Game.Poker.Abilities;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Game.EditorTools
{
    /// <summary>既存のポーカー卓を破壊せず、カットインUIと連携設定を追加する。</summary>
    public static class PokerCutinEditorTools
    {
        /// <summary>連携カタログの既定保存先。</summary>
        private const string CatalogPath = "Assets/Data/Characters/Abilities/Poker/PokerBondCatalog.asset";

        /// <summary>既定の連携カタログを作成する。既存の調整値を上書きしない。</summary>
        [MenuItem("Tools/Poker/Create Bond Presets")]
        public static void CreateBondPresets()
        {
            PokerBondCatalog catalog = GetOrCreateCatalog();
            if (catalog != null) Selection.activeObject = catalog;
        }

        /// <summary>既存Canvasの上に独立したカットインUIを生成し、Controllerに設定する。</summary>
        [MenuItem("Tools/Poker/Setup Ability Cutin")]
        public static void Setup()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("停止中にカットインUIを生成してください。");
                return;
            }
            PokerGameController controller = Selection.activeGameObject != null
                ? Selection.activeGameObject.GetComponentInParent<PokerGameController>() : null;
            if (controller == null) controller = Object.FindObjectOfType<PokerGameController>();
            if (controller == null)
            {
                Debug.LogError("ポーカーのシーンを開き、PokerGameControllerを選択してください。");
                return;
            }
            SerializedObject controllerData = new SerializedObject(controller);
            TMP_Text sourceText = controllerData.FindProperty("statusText").objectReferenceValue as TMP_Text;
            Canvas canvas = sourceText != null ? sourceText.GetComponentInParent<Canvas>() : null;
            if (canvas == null)
            {
                Debug.LogError("ControllerのStatus Textに、卓Canvas内のTMPを設定してください。");
                return;
            }
            Transform parent = canvas.rootCanvas.transform;
            var catalog = controllerData.FindProperty("bondCatalog").objectReferenceValue as PokerBondCatalog;
            if (catalog == null) catalog = GetOrCreateCatalog();
            var player = controllerData.FindProperty("cutinPlayer").objectReferenceValue as AbilityCutinPlayer;
            if (player == null)
            {
                Transform existing = parent.Find("AbilityCutin");
                if (existing != null)
                {
                    player = existing.GetComponent<AbilityCutinPlayer>();
                    if (player == null)
                    {
                        Debug.LogError("既存のAbilityCutinと名前が衝突しています。リネーム後に再実行してください。");
                        return;
                    }
                }
                else player = Build(parent, sourceText);
            }
            Undo.RecordObject(controller, "Assign ability cutin");
            controllerData.FindProperty("cutinPlayer").objectReferenceValue = player;
            controllerData.FindProperty("bondCatalog").objectReferenceValue = catalog;
            controllerData.ApplyModifiedProperties();
            EditorUtility.SetDirty(controller);
            EditorSceneManager.MarkSceneDirty(controller.gameObject.scene);
            Selection.activeGameObject = player.gameObject;
            Debug.Log("Ability Cutin Setup: 完了。既存の盤面・能力設定は変更していません。", controller);
        }

        /// <summary>大富豪卓にも同じ生成器を利用する。既存のシーン・Prefabを再作成しない。</summary>
        [MenuItem("Tools/Card Games/Daifugo/Setup Ability Cutin")]
        public static void SetupDaifugo()
        {
            if (EditorApplication.isPlaying) return;
            var controller = Selection.activeGameObject != null ?
                Selection.activeGameObject.GetComponentInParent<Game.Daifugo.DaifugoGameController>() : null;
            if (controller == null) controller = Object.FindObjectOfType<Game.Daifugo.DaifugoGameController>();
            if (controller == null) { Debug.LogWarning("大富豪シーンを開いてください。"); return; }
            var data = new SerializedObject(controller);
            var source = data.FindProperty("messageText").objectReferenceValue as TMP_Text;
            var canvas = source != null ? source.GetComponentInParent<Canvas>() : null;
            if (canvas == null) { Debug.LogWarning("大富豪のMessage Textを確認してください。"); return; }
            var property = data.FindProperty("cutinPlayer");
            var player = property.objectReferenceValue as AbilityCutinPlayer;
            if (player == null)
            {
                var parent = canvas.rootCanvas.transform;
                var existing = parent.Find("AbilityCutin");
                if (existing != null)
                {
                    player = existing.GetComponent<AbilityCutinPlayer>();
                    if (player == null) { Debug.LogWarning("AbilityCutinの名前が衝突しています。"); return; }
                }
                else player = Build(parent, source);
            }
            Undo.RecordObject(controller, "Assign Daifugo ability cutin");
            property.objectReferenceValue = player;
            data.ApplyModifiedProperties();
            EditorUtility.SetDirty(controller);
            EditorSceneManager.MarkSceneDirty(controller.gameObject.scene);
            Debug.Log("Daifugo Ability Cutin Setup: 完了", controller);
        }

        /// <summary>実行中の共通プレイヤーを、ルール・統計に触れずに2件連続再生する。</summary>
        [MenuItem("Tools/Poker/Preview Ability Cutins")]
        public static void Preview()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("Play中に実行してください。"); return; }
            AbilityCutinPlayer player = Object.FindObjectOfType<AbilityCutinPlayer>();
            if (player == null) { Debug.LogWarning("先にSetup Ability Cutinを実行してください。"); return; }
            player.Enqueue(new AbilityCutinRequest(new AbilityActivation(1, "preview", "固有能力プレビュー", 0, "自身 +2点", usage: new AbilityUsageChange(2, 1)), "サンプルA", null));
            player.Enqueue(new AbilityCutinRequest(new AbilityActivation(1, "preview-bond", "連携能力プレビュー", 0, "双方 +1点", 1, new AbilityUsageChange(1, 0)), "サンプルA", null, "サンプルB", null, "tianlu", "bixie"));
            player.Enqueue(new AbilityCutinRequest(new AbilityActivation(1, "preview-hand", "ロイヤルストレートフラッシュ", 0), "天禄", null, actorId: "tianlu", categoryOverride: "大役成立", highlightOverride: new Color(1f, 0.85f, 0.45f), holdOverride: 1.5f));
        }

        /// <summary>実際の試合を変えず、黒化専用画像・通常画像の代替表示を確認する。</summary>
        [MenuItem("Tools/Poker/Preview Blackened Cutin")]
        public static void PreviewBlackened()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("Play中に実行してください。"); return; }
            AbilityCutinPlayer player = Object.FindObjectOfType<AbilityCutinPlayer>();
            if (player == null) { Debug.LogWarning("先にSetup Ability Cutinを実行してください。"); return; }
            var appearance = player.GetCharacterAppearance("lizhi");
            player.Enqueue(new AbilityCutinRequest(new AbilityActivation(1, "preview-dark", "厄払い", 0, "黒化中・第4局に回復"),
                "荔枝", appearance != null ? appearance.NormalIcon : null, actorId: "lizhi",
                actorBlackened: true, actorAppearance: appearance));
            player.Enqueue(new AbilityCutinRequest(new AbilityActivation(4, "preview-recovery", "通常の外観", 0, "黒化解除"),
                "荔枝", appearance != null ? appearance.NormalIcon : null, actorId: "lizhi", actorAppearance: appearance));
        }

        /// <summary>保存済みカタログを取得し、なければ32組の初期値を登録する。</summary>
        private static PokerBondCatalog GetOrCreateCatalog()
        {
            var existing = AssetDatabase.LoadAssetAtPath<PokerBondCatalog>(CatalogPath);
            if (existing != null) return existing;
            if (AssetDatabase.LoadMainAssetAtPath(CatalogPath) != null)
            {
                Debug.LogError("連携プリセットの保存先に別アセットがあります。");
                return null;
            }
            string[] parts = CatalogPath.Substring(0, CatalogPath.LastIndexOf('/')).Split('/');
            string folder = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = folder + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(folder, parts[i]);
                folder = next;
            }
            var catalog = ScriptableObject.CreateInstance<PokerBondCatalog>();
            catalog.Configure(PokerBondPresets.Create());
            AssetDatabase.CreateAsset(catalog, CatalogPath);
            AssetDatabase.SaveAssets();
            return catalog;
        }

        /// <summary>共通プレイヤーが使うCanvasGroup、帯、文字、画像、スキップを生成する。</summary>
        private static AbilityCutinPlayer Build(Transform parent, TMP_Text source)
        {
            var root = new GameObject("AbilityCutin", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster), typeof(AbilityCutinPlayer));
            Undo.RegisterCreatedObjectUndo(root, "Create ability cutin");
            root.transform.SetParent(parent, false);
            root.transform.SetAsLastSibling();
            RectTransform rootRect = (RectTransform)root.transform;
            Rect(rootRect, Vector2.zero, Vector2.one);
            Canvas canvas = root.GetComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 200;
            var player = root.GetComponent<AbilityCutinPlayer>();

            RectTransform overlay = Node("Overlay", root.transform, Vector2.zero, Vector2.one);
            Image dim = overlay.gameObject.AddComponent<Image>();
            dim.color = new Color(0.045f, 0.07f, 0.06f, 0.73f);
            dim.raycastTarget = true;
            CanvasGroup group = overlay.gameObject.AddComponent<CanvasGroup>();
            RectTransform banner = Node("Banner", overlay, new Vector2(0.04f, 0.31f), new Vector2(0.96f, 0.69f));
            AddImage(banner, new Color(0.09f, 0.17f, 0.15f, 0.98f));
            Image accent = AddImage(Node("Accent", banner, new Vector2(0, 0.88f), Vector2.one), new Color(0.24f, 0.53f, 0.48f));
            AddImage(Node("BottomLine", banner, Vector2.zero, new Vector2(1, 0.025f)), new Color(0.92f, 0.78f, 0.47f));
            Image actor = AddImage(Node("ActorPortrait", banner, new Vector2(0.018f, 0.10f), new Vector2(0.22f, 0.84f)), Color.white);
            RectTransform partnerRoot = Node("Partner", banner, new Vector2(0.78f, 0.10f), new Vector2(0.982f, 0.84f));
            Image partner = AddImage(Node("PartnerPortrait", partnerRoot, Vector2.zero, Vector2.one), Color.white);
            TMP_Text category = AddText("Category", banner, new Vector2(0.22f, 0.88f), new Vector2(0.78f, 1), source, "固有能力 発動", 18, Color.white);
            TMP_Text title = AddText("AbilityName", banner, new Vector2(0.23f, 0.43f), new Vector2(0.77f, 0.87f), source, "能力名", 52, new Color(1f, 0.89f, 0.65f));
            TMP_Text actorLabel = AddText("Actors", banner, new Vector2(0.22f, 0.26f), new Vector2(0.78f, 0.43f), source, "キャラクター名", 28, Color.white);
            TMP_Text detail = AddText("Detail", banner, new Vector2(0.22f, 0.07f), new Vector2(0.78f, 0.26f), source, "効果", 24, new Color(0.91f, 0.93f, 0.83f));

            RectTransform skip = Node("Skip", overlay, new Vector2(0.83f, 0.13f), new Vector2(0.96f, 0.21f));
            Image skipImage = AddImage(skip, new Color(0.16f, 0.25f, 0.22f, 1));
            skipImage.raycastTarget = true;
            Button skipButton = skip.gameObject.AddComponent<Button>();
            skipButton.targetGraphic = skipImage;
            Navigation navigation = skipButton.navigation;
            navigation.mode = Navigation.Mode.None;
            skipButton.navigation = navigation;
            AddText("Label", skip, Vector2.zero, Vector2.one, source, "スキップ", 22, Color.white);
            AudioSource audio = root.AddComponent<AudioSource>();
            audio.playOnAwake = false;

            SerializedObject data = new SerializedObject(player);
            Set(data, "overlay", group); Set(data, "banner", banner); Set(data, "accent", accent);
            Set(data, "categoryText", category); Set(data, "titleText", title);
            Set(data, "actorText", actorLabel); Set(data, "detailText", detail);
            Set(data, "actorImage", actor); Set(data, "partnerImage", partner);
            Set(data, "partnerRoot", partnerRoot.gameObject);
            Set(data, "skipButton", skipButton); Set(data, "audioSource", audio);
            data.ApplyModifiedPropertiesWithoutUndo();
            overlay.gameObject.SetActive(false);
            return player;
        }

        /// <summary>UI要素を指定したアンカー範囲へ作成する。</summary>
        private static RectTransform Node(string name, Transform parent, Vector2 min, Vector2 max)
        {
            var node = new GameObject(name, typeof(RectTransform));
            node.transform.SetParent(parent, false);
            var rect = (RectTransform)node.transform;
            Rect(rect, min, max);
            return rect;
        }

        /// <summary>余白なしで指定のアンカー範囲に配置する。</summary>
        private static void Rect(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = min; rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            rect.localScale = Vector3.one;
        }

        /// <summary>装飾用Imageを作成する。入力は透過する。</summary>
        private static Image AddImage(RectTransform rect, Color color)
        {
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>既存卓と同じTMPフォントを使った自動縮小ラベルを作成する。</summary>
        private static TMP_Text AddText(string name, Transform parent, Vector2 min, Vector2 max, TMP_Text source, string label, float maxSize, Color color)
        {
            RectTransform rect = Node(name, parent, min, max);
            TMP_Text text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (source != null && source.font != null) text.font = source.font;
            text.text = label;
            text.color = color;
            text.fontSize = maxSize;
            text.enableAutoSizing = true;
            text.fontSizeMin = 12;
            text.fontSizeMax = maxSize;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>Inspectorの参照を設定する。</summary>
        private static void Set(SerializedObject target, string field, Object value)
        {
            target.FindProperty(field).objectReferenceValue = value;
        }
    }
}
