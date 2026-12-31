using Game.Cards.UI;
using Game.Debugging;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Cards.UI.Editor
{
    /// <summary>
    /// 仮カードPrefabと動作確認用の卓をUnity Editorで生成する。
    /// </summary>
    /// <remarks>
    /// 外部画像を必要とせず、uGUIとTMPの標準コンポーネントを使用する。
    /// 生成後は通常のPrefabとして自由に編集できる。
    /// </remarks>
    public static class CardViewEditorTools
    {
        /// <summary>
        /// カードPrefabの標準保存先。
        /// </summary>
        private const string DefaultPrefabPath = "Assets/Prefab/Game/Cards/CardView.prefab";

        /// <summary>
        /// カードの標準幅。
        /// </summary>
        private const float CardWidth = 112f;

        /// <summary>
        /// カードの標準高さ。
        /// </summary>
        private const float CardHeight = 156f;

        /// <summary>
        /// 仮のトランプPrefabを生成する。
        /// </summary>
        [MenuItem("Tools/Card Games/Create Card Prefab")]
        private static void CreateCardPrefab()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("Play Modeを終了してから実行してください。");
                return;
            }

            GameObject root = null;

            try
            {
                EnsureFolder("Assets/Prefab/Game/Cards");
                string path = AssetDatabase.GenerateUniqueAssetPath(DefaultPrefabPath);

                root = CreateRect("CardView", null).gameObject;
                RectTransform cardRect = root.GetComponent<RectTransform>();
                cardRect.sizeDelta = new Vector2(CardWidth, CardHeight);

                LayoutElement layout = root.AddComponent<LayoutElement>();
                layout.preferredWidth = CardWidth;
                layout.preferredHeight = CardHeight;

                Button button = root.AddComponent<Button>();

                RectTransform visual = CreateRect("VisualRoot", cardRect);
                SetRect(visual, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

                Image frame = CreateImage("SelectionFrame", visual, new Color32(231, 183, 81, 255), false);
                SetRect(frame.rectTransform, Vector2.zero, Vector2.one, new Vector2(-3, -3), new Vector2(3, 3));
                frame.gameObject.SetActive(false);

                Image background = CreateImage("Base", visual, new Color32(255, 249, 230, 255), true);
                SetRect(background.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                button.targetGraphic = background;
                ConfigureButtonColors(button);

                RectTransform front = CreateRect("Front", visual);
                SetRect(front, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

                Color black = new Color32(38, 48, 39, 255);

                TextMeshProUGUI cornerRank = CreateLabel("CornerRank", front, "A", 20f, black, TextAlignmentOptions.Center);
                SetRect(cornerRank.rectTransform, new Vector2(0.04f, 0.79f), new Vector2(0.29f, 0.98f), Vector2.zero, Vector2.zero);

                TextMeshProUGUI cornerSuit = CreateLabel("CornerSuit", front, "♠", 17f, black, TextAlignmentOptions.Center);
                SetRect(cornerSuit.rectTransform, new Vector2(0.04f, 0.65f), new Vector2(0.29f, 0.82f), Vector2.zero, Vector2.zero);

                TextMeshProUGUI centerRank = CreateLabel("CenterRank", front, "A", 42f, black, TextAlignmentOptions.Center);
                SetRect(centerRank.rectTransform, new Vector2(0.08f, 0.42f), new Vector2(0.92f, 0.73f), Vector2.zero, Vector2.zero);
                centerRank.enableAutoSizing = true;
                centerRank.fontSizeMin = 15f;
                centerRank.fontSizeMax = 42f;

                TextMeshProUGUI centerSuit = CreateLabel("CenterSuit", front, "♠", 34f, black, TextAlignmentOptions.Center);
                SetRect(centerSuit.rectTransform, new Vector2(0.08f, 0.17f), new Vector2(0.92f, 0.46f), Vector2.zero, Vector2.zero);

                Image faceArt = CreateImage("FaceArt", front, Color.white, false);
                SetRect(faceArt.rectTransform, new Vector2(0.10f, 0.10f), new Vector2(0.90f, 0.69f), Vector2.zero, Vector2.zero);
                faceArt.preserveAspect = true;
                faceArt.gameObject.SetActive(false);

                Image back = CreateImage("Back", visual, new Color32(44, 83, 69, 255), true);
                SetRect(back.rectTransform, Vector2.zero, Vector2.one, new Vector2(5, 5), new Vector2(-5, -5));

                Image backBorder = CreateImage("Border", back.rectTransform, new Color32(207, 178, 119, 255), false);
                SetRect(backBorder.rectTransform, Vector2.zero, Vector2.one, new Vector2(6, 6), new Vector2(-6, -6));

                Image backInner = CreateImage("Inner", backBorder.rectTransform, new Color32(53, 94, 77, 255), false);
                SetRect(backInner.rectTransform, Vector2.zero, Vector2.one, new Vector2(2, 2), new Vector2(-2, -2));

                Image motif = CreateImage("Motif", backInner.rectTransform, new Color32(237, 218, 173, 255), false);
                SetRect(motif.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(-13, -13), new Vector2(13, 13));
                motif.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                back.gameObject.SetActive(false);

                CardView cardView = root.AddComponent<CardView>();
                SerializedObject data = new SerializedObject(cardView);
                Assign(data, "cardButton", button);
                Assign(data, "visualRoot", visual);
                Assign(data, "frontRoot", front.gameObject);
                Assign(data, "backRoot", back.gameObject);
                Assign(data, "selectionFrame", frame.gameObject);
                Assign(data, "cornerRank", cornerRank);
                Assign(data, "cornerSuit", cornerSuit);
                Assign(data, "centerRank", centerRank);
                Assign(data, "centerSuit", centerSuit);
                Assign(data, "faceArt", faceArt);
                data.ApplyModifiedPropertiesWithoutUndo();

                GameObject asset = PrefabUtility.SaveAsPrefabAsset(root, path);

                if (asset == null)
                {
                    Debug.LogError("CardView Prefabの生成に失敗しました。");
                    return;
                }

                Selection.activeObject = asset;
                EditorGUIUtility.PingObject(asset);
                Debug.Log("CardView Prefabを生成しました: " + path, asset);
            }
            finally
            {
                if (root != null)
                {
                    Object.DestroyImmediate(root);
                }
            }
        }

        /// <summary>
        /// アクティブなシーンに4人分の動作確認用Canvasを生成する。
        /// </summary>
        [MenuItem("Tools/Card Games/Create Card Demo Table")]
        private static void CreateCardDemoTable()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("Play Modeを終了してから実行してください。");
                return;
            }

            CardView prefab = FindCardPrefab();

            if (prefab == null)
            {
                Debug.LogError("先にCreate Card Prefabを実行するか、CardView PrefabをProjectで選択してください。");
                return;
            }

            foreach (GameObject existing in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (existing.name == "CardDemoCanvas")
                {
                    Selection.activeGameObject = existing;
                    Debug.LogWarning("CardDemoCanvasはすでに存在します。既存のオブジェクトを選択しました。", existing);
                    return;
                }
            }

            GameObject root = new GameObject("CardDemoCanvas",
                typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Undo.RegisterCreatedObjectUndo(root, "Create Card Demo Table");

            Canvas canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            RectTransform canvasRect = root.GetComponent<RectTransform>();
            Color cream = new Color32(248, 236, 203, 255);
            Image background = CreateImage("Background", canvasRect, new Color32(34, 63, 52, 255), false);
            SetRect(background.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            TextMeshProUGUI heading = CreateLabel("Title", canvasRect, "CARD TABLE TEST", 40f, cream, TextAlignmentOptions.Left);
            SetRect(heading.rectTransform, new Vector2(0.045f, 0.91f), new Vector2(0.51f, 0.985f), Vector2.zero, Vector2.zero);

            TextMeshProUGUI status = CreateLabel("Status", canvasRect, "Deck: --    Selected: 0/3", 29f, cream, TextAlignmentOptions.Right);
            SetRect(status.rectTransform, new Vector2(0.49f, 0.91f), new Vector2(0.955f, 0.985f), Vector2.zero, Vector2.zero);

            RectTransform table = CreateRect("Table", canvasRect);
            SetRect(table, new Vector2(0.04f, 0.105f), new Vector2(0.96f, 0.90f), Vector2.zero, Vector2.zero);

            CardHandView[] hands = new CardHandView[4];

            for (int i = 0; i < hands.Length; i++)
            {
                float left = (i % 2) * 0.5f;
                float bottom = (i / 2) * 0.5f;

                Image panel = CreateImage("Player" + (i + 1), table, new Color32(47, 86, 70, 255), false);
                SetRect(panel.rectTransform, new Vector2(left, bottom), new Vector2(left + 0.5f, bottom + 0.5f),
                    new Vector2(8, 8), new Vector2(-8, -8));

                string playerName = i == 0 ? "PLAYER 1  /  YOU" : "PLAYER " + (i + 1) + "  /  CPU";
                TextMeshProUGUI label = CreateLabel("PlayerName", panel.rectTransform, playerName, 27f, cream, TextAlignmentOptions.Left);
                SetRect(label.rectTransform, new Vector2(0.04f, 0.80f), new Vector2(0.96f, 0.96f), Vector2.zero, Vector2.zero);

                RectTransform handRect = CreateRect("Hand", panel.rectTransform);
                SetRect(handRect, new Vector2(0.025f, 0.06f), new Vector2(0.975f, 0.78f), Vector2.zero, Vector2.zero);

                HorizontalLayoutGroup group = handRect.gameObject.AddComponent<HorizontalLayoutGroup>();
                group.spacing = 12f;
                group.childAlignment = TextAnchor.MiddleCenter;
                group.childControlWidth = false;
                group.childControlHeight = false;
                group.childForceExpandWidth = false;
                group.childForceExpandHeight = false;

                CardHandView hand = handRect.gameObject.AddComponent<CardHandView>();
                SerializedObject handData = new SerializedObject(hand);
                Assign(handData, "contentRoot", handRect);
                Assign(handData, "cardPrefab", prefab);
                handData.ApplyModifiedPropertiesWithoutUndo();
                hands[i] = hand;
            }

            Button redealButton = CreateMenuButton("DealAgainButton", canvasRect, "Deal Again",
                new Vector2(0.30f, 0.025f), new Vector2(0.49f, 0.085f));
            Button clearButton = CreateMenuButton("ClearSelectionButton", canvasRect, "Clear Selection",
                new Vector2(0.51f, 0.025f), new Vector2(0.70f, 0.085f));

            CardTableDemo demo = root.AddComponent<CardTableDemo>();
            SerializedObject demoData = new SerializedObject(demo);
            SerializedProperty array = demoData.FindProperty("hands");
            array.arraySize = hands.Length;

            for (int i = 0; i < hands.Length; i++)
            {
                array.GetArrayElementAtIndex(i).objectReferenceValue = hands[i];
            }

            Assign(demoData, "statusText", status);
            demoData.ApplyModifiedPropertiesWithoutUndo();

            UnityEventTools.AddPersistentListener(redealButton.onClick, demo.DealNewHands);
            UnityEventTools.AddPersistentListener(clearButton.onClick, demo.ClearSelection);

            EditorSceneManager.MarkSceneDirty(root.scene);
            Selection.activeGameObject = root;
            Debug.Log("CardDemoCanvasを生成しました。シーンを保存してPlayしてください。既存のEventSystemを使用します。", root);
        }

        /// <summary>
        /// 選択されたカードPrefab、または標準保存先のものを取得する。
        /// </summary>
        /// <returns>利用するCardView。不明の場合はnull</returns>
        private static CardView FindCardPrefab()
        {
            GameObject selected = Selection.activeObject as GameObject;

            if (selected != null && EditorUtility.IsPersistent(selected))
            {
                CardView selectedView = selected.GetComponent<CardView>();

                if (selectedView != null && PrefabUtility.IsPartOfPrefabAsset(selected))
                {
                    return selectedView;
                }
            }

            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(DefaultPrefabPath);
            return asset != null ? asset.GetComponent<CardView>() : null;
        }

        /// <summary>
        /// フォルダを親から順番に生成する。
        /// </summary>
        /// <param name="path">AssetDatabase上のフォルダパス</param>
        private static void EnsureFolder(string path)
        {
            string[] parts = path.Split('/');
            string current = parts[0];

            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];

                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }

                current = next;
            }
        }

        /// <summary>
        /// RectTransformを持つUIオブジェクトを作成する。
        /// </summary>
        /// <param name="name">オブジェクト名</param>
        /// <param name="parent">親Transform</param>
        /// <returns>作成したRectTransform</returns>
        private static RectTransform CreateRect(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rect = go.GetComponent<RectTransform>();

            if (parent != null)
            {
                rect.SetParent(parent, false);
            }

            return rect;
        }

        /// <summary>
        /// RectTransformのアンカーと余白を指定する。
        /// </summary>
        /// <param name="rect">設定対象</param>
        /// <param name="anchorMin">アンカー最小値</param>
        /// <param name="anchorMax">アンカー最大値</param>
        /// <param name="offsetMin">左下側の余白</param>
        /// <param name="offsetMax">右上側の余白</param>
        private static void SetRect(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 offsetMin, Vector2 offsetMax)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }

        /// <summary>
        /// 単色のUI画像を作成する。
        /// </summary>
        /// <param name="name">オブジェクト名</param>
        /// <param name="parent">親Transform</param>
        /// <param name="color">画像の色</param>
        /// <param name="raycast">入力を受けるか</param>
        /// <returns>生成したImage</returns>
        private static Image CreateImage(string name, Transform parent, Color color, bool raycast)
        {
            Image image = CreateRect(name, parent).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = raycast;
            return image;
        }

        /// <summary>
        /// TMPラベルを作成する。
        /// </summary>
        /// <param name="name">オブジェクト名</param>
        /// <param name="parent">親Transform</param>
        /// <param name="value">表示文字列</param>
        /// <param name="fontSize">文字サイズ</param>
        /// <param name="color">文字色</param>
        /// <param name="alignment">文字の揃え方</param>
        /// <returns>作成したラベル</returns>
        private static TextMeshProUGUI CreateLabel(string name, Transform parent, string value,
            float fontSize, Color color, TextAlignmentOptions alignment)
        {
            TextMeshProUGUI label = CreateRect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
            label.text = value;
            label.fontSize = fontSize;
            label.fontStyle = FontStyles.Bold;
            label.color = color;
            label.alignment = alignment;
            label.raycastTarget = false;
            return label;
        }

        /// <summary>
        /// 確認画面用のメニューボタンを作成する。
        /// </summary>
        /// <param name="name">オブジェクト名</param>
        /// <param name="parent">親Transform</param>
        /// <param name="label">ボタンの文字列</param>
        /// <param name="anchorMin">アンカー最小値</param>
        /// <param name="anchorMax">アンカー最大値</param>
        /// <returns>作成したボタン</returns>
        private static Button CreateMenuButton(string name, Transform parent, string label,
            Vector2 anchorMin, Vector2 anchorMax)
        {
            Image image = CreateImage(name, parent, new Color32(240, 220, 164, 255), true);
            SetRect(image.rectTransform, anchorMin, anchorMax, Vector2.zero, Vector2.zero);

            Button button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            ConfigureButtonColors(button);

            TextMeshProUGUI text = CreateLabel("Label", image.rectTransform, label, 28f,
                new Color32(41, 57, 43, 255), TextAlignmentOptions.Center);
            SetRect(text.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            return button;
        }

        /// <summary>
        /// マウス・コントローラーのフォーカスが分かる配色を設定する。
        /// </summary>
        /// <param name="button">対象ボタン</param>
        private static void ConfigureButtonColors(Button button)
        {
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color32(232, 221, 187, 255);
            colors.selectedColor = new Color32(255, 214, 125, 255);
            colors.pressedColor = new Color32(218, 191, 125, 255);
            colors.disabledColor = Color.white;
            colors.fadeDuration = 0.10f;
            button.colors = colors;
            button.transition = Selectable.Transition.ColorTint;
        }

        /// <summary>
        /// シリアライズ済みフィールドへUnityオブジェクトを割り当てる。
        /// </summary>
        /// <param name="data">対象コンポーネントのSerializedObject</param>
        /// <param name="name">対象フィールド名</param>
        /// <param name="value">割り当てるオブジェクト</param>
        private static void Assign(SerializedObject data, string name, Object value)
        {
            data.FindProperty(name).objectReferenceValue = value;
        }
    }
}
