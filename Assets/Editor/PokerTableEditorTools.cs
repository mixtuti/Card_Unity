#if UNITY_EDITOR
using System.Collections.Generic;
using Game.Cards.UI;
using Game.Debugging;
using Game.Poker;
using Game.Table.Design;
using Game.Table.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.EditorTools
{
    /// <summary>
    /// 既存の確認用卓を通常ポーカーに移行するEditor専用ツール。
    /// カードPrefab、既存の外観設定、EventSystemを再生成しない。
    /// </summary>
    public static class PokerTableEditorTools
    {
        /// <summary>従来のCardDemoCanvasを実戦用へ変換する。</summary>
        [MenuItem("Tools/Card Games/Upgrade Demo Table to Poker")]
        private static void Upgrade()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("Play Modeを停止してから実行してください。");
                return;
            }

            GameObject root = null;

            foreach (GameObject candidate in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (candidate.name == "CardDemoCanvas")
                {
                    root = candidate;
                    break;
                }
            }

            if (root == null)
            {
                Debug.LogError("PokerシーンにCardDemoCanvasがありません。先に確認用卓を作成してください。");
                return;
            }

            if (root.GetComponent<PokerGameController>() != null || root.transform.Find("PokerControls") != null)
            {
                Selection.activeGameObject = root;
                Debug.LogWarning("実戦用卓、または以前の変換結果が存在します。上書きしません。", root);
                return;
            }

            TMP_Text title = FindComponent<TMP_Text>(root.transform, "Title");
            TMP_Text status = FindComponent<TMP_Text>(root.transform, "Status");
            CardHandView[] hands = new CardHandView[4];
            TMP_Text[] names = new TMP_Text[4];

            for (int i = 0; i < 4; i++)
            {
                string path = "Table/Player" + (i + 1);
                hands[i] = FindComponent<CardHandView>(root.transform, path + "/Hand");
                names[i] = FindComponent<TMP_Text>(root.transform, path + "/PlayerName");
            }

            // 変更を始める前に既存構成を確認する。
            if (title == null || status == null)
            {
                Debug.LogError("TitleまたはStatusのTMP参照が見つかりません。READMEの手動設定を参照してください。", root);
                return;
            }

            for (int i = 0; i < 4; i++)
            {
                if (hands[i] == null || !hands[i].IsConfigured || names[i] == null ||
                    !(hands[i].transform.parent is RectTransform) ||
                    hands[i].transform.parent.GetComponent<PlayerSeatView>() != null ||
                    hands[i].transform.parent.Find("PlayerIcon") != null ||
                    hands[i].transform.parent.Find("PlayerPoints") != null ||
                    hands[i].transform.parent.Find("PlayerDetail") != null)
                {
                    Debug.LogError("Player" + (i + 1) + "の構成が標準と異なるか、変換済みです。手動設定を利用してください。", root);
                    return;
                }
            }

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Upgrade Demo Table to Poker");

            try
            {
                CardTableDemo oldDemo = root.GetComponent<CardTableDemo>();
                if (oldDemo != null)
                {
                    Undo.RecordObject(oldDemo, "Disable card demo");
                    oldDemo.enabled = false;
                }

                HideChild(root.transform, "DealAgainButton");
                HideChild(root.transform, "ClearSelectionButton");

                Undo.RecordObject(title, "Poker title");
                Undo.RecordObject(status, "Poker status");
                title.text = "POKER";
                status.text = "Ready";
                title.enableAutoSizing = true;
                title.fontSizeMin = 18;
                title.fontSizeMax = 40;
                status.enableAutoSizing = true;
                status.fontSizeMin = 16;
                status.fontSizeMax = 29;

                PlayerSeatView[] views = new PlayerSeatView[4];
                List<TMP_Text> extraLabels = new List<TMP_Text>();

                for (int i = 0; i < views.Length; i++)
                {
                    RectTransform panel = (RectTransform)hands[i].transform.parent;
                    TMP_Text label = names[i];
                    string previousName = label.text;
                    string displayName = previousName.StartsWith("PLAYER ") || string.IsNullOrWhiteSpace(previousName)
                        ? (i == 0 ? "Player" : "CPU " + i) : previousName;

                    Undo.RecordObject(label, "Configure player name");
                    label.text = displayName;
                    label.enableAutoSizing = true;
                    label.fontSizeMin = 14;
                    label.fontSizeMax = 28;
                    SetRect(label.rectTransform, new Vector2(0.14f, 0.81f), new Vector2(0.63f, 0.97f));

                    // カードの並びやPrefabは維持し、既存の手札表示領域だけ調整する。
                    SetRect((RectTransform)hands[i].transform, new Vector2(0.025f, 0.12f), new Vector2(0.975f, 0.78f));

                    RectTransform iconRect = CreateRect("PlayerIcon", panel);
                    iconRect.anchorMin = new Vector2(0.025f, 0.89f);
                    iconRect.anchorMax = iconRect.anchorMin;
                    iconRect.pivot = new Vector2(0, 0.5f);
                    iconRect.sizeDelta = new Vector2(56, 56);
                    iconRect.anchoredPosition = Vector2.zero;
                    Image icon = Undo.AddComponent<Image>(iconRect.gameObject);
                    icon.color = Color.white;
                    icon.preserveAspect = true;
                    icon.raycastTarget = false;
                    icon.enabled = false;
                    ApplyCircularIcon(icon, GetIconSprite(false), GetIconSprite(true));

                    TMP_Text points = CreateLabel("PlayerPoints", panel, label, "20", 27, TextAlignmentOptions.Right);
                    SetRect(points.rectTransform, new Vector2(0.64f, 0.81f), new Vector2(0.96f, 0.97f));
                    TMP_Text detail = CreateLabel("PlayerDetail", panel, label, "", 24, TextAlignmentOptions.Center);
                    SetRect(detail.rectTransform, new Vector2(0.025f, 0.01f), new Vector2(0.975f, 0.13f));
                    extraLabels.Add(points);
                    extraLabels.Add(detail);

                    PlayerSeatView view = Undo.AddComponent<PlayerSeatView>(panel.gameObject);
                    SerializedObject data = new SerializedObject(view);
                    data.FindProperty("playerName").stringValue = displayName;
                    Assign(data, "nameLabel", label);
                    Assign(data, "iconImage", icon);
                    Assign(data, "pointsLabel", points);
                    Assign(data, "detailLabel", detail);
                    Assign(data, "handView", hands[i]);
                    data.ApplyModifiedProperties();
                    views[i] = view;
                }

                // 下段に局面で切り替わるボタン群を配置する。
                RectTransform controls = CreateRect("PokerControls", root.transform);
                SetRect(controls, new Vector2(0.04f, 0.025f), new Vector2(0.96f, 0.09f));
                HorizontalLayoutGroup layout = Undo.AddComponent<HorizontalLayoutGroup>(controls.gameObject);
                layout.spacing = 14;
                layout.childAlignment = TextAnchor.MiddleCenter;
                layout.childControlWidth = true;
                layout.childControlHeight = true;
                layout.childForceExpandWidth = false;
                layout.childForceExpandHeight = true;

                Button[] amounts = new Button[3];
                for (int i = 0; i < amounts.Length; i++)
                    amounts[i] = CreateButton("Amount" + (i + 1), controls, title, (i + 1).ToString(), 160);

                Button primary = CreateButton("Primary", controls, title, "Next", 310);
                Button clear = CreateButton("Clear", controls, title, "Clear", 200);
                Button fold = CreateButton("Fold", controls, title, "Fold", 200);

                PokerGameController controller = Undo.AddComponent<PokerGameController>(root);
                SerializedObject controllerData = new SerializedObject(controller);
                SetArray(controllerData, "seats", views);
                SetArray(controllerData, "amountButtons", amounts);
                Assign(controllerData, "titleText", title);
                Assign(controllerData, "statusText", status);
                Assign(controllerData, "primaryButton", primary);
                Assign(controllerData, "primaryLabel", primary.GetComponentInChildren<TMP_Text>(true));
                Assign(controllerData, "clearButton", clear);
                Assign(controllerData, "foldButton", fold);
                controllerData.ApplyModifiedProperties();

                // 盤面の色切替に新しい得点・役名も含める。既存のデザイン参照は保持する。
                TableAppearanceController appearance = root.GetComponent<TableAppearanceController>();
                if (appearance != null)
                {
                    SerializedObject settings = new SerializedObject(appearance);
                    SerializedProperty array = settings.FindProperty("boardLabels");

                    if (array != null && array.isArray)
                    {
                        foreach (TMP_Text label in extraLabels)
                        {
                            int index = array.arraySize;
                            array.arraySize++;
                            array.GetArrayElementAtIndex(index).objectReferenceValue = label;
                        }
                        settings.ApplyModifiedProperties();
                    }
                }

                Undo.CollapseUndoOperations(undoGroup);
                EditorSceneManager.MarkSceneDirty(root.scene);
                Selection.activeGameObject = root;
                Debug.Log("通常ポーカーへ変換しました。Player1〜4のPlayerSeatViewで名前・アイコンを指定し、保存してPlayしてください。", root);
            }
            catch (System.Exception exception)
            {
                // 途中で失敗した場合はこの変換のUndoグループだけを戻す。
                Undo.RevertAllDownToGroup(undoGroup);
                Debug.LogException(exception, root);
            }
        }

        /// <summary>変換済みの卓に円形アイコンとフレームを追加する。</summary>
        [MenuItem("Tools/Card Games/Upgrade Player Icons to Circular")]
        private static void UpgradePlayerIcons()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("Play Modeを停止してから実行してください。");
                return;
            }

            List<Image> icons = new List<Image>();
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                foreach (PlayerSeatView seat in root.GetComponentsInChildren<PlayerSeatView>(true))
                {
                    SerializedProperty property = new SerializedObject(seat).FindProperty("iconImage");
                    Image icon = property != null ? property.objectReferenceValue as Image : null;
                    if (icon != null && !icons.Contains(icon))
                    {
                        icons.Add(icon);
                    }
                }
            }

            if (icons.Count == 0)
            {
                Debug.LogWarning("PlayerSeatViewのアイコン参照が見つかりません。");
                return;
            }

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Upgrade Player Icons to Circular");
            try
            {
                Sprite maskSprite = GetIconSprite(false);
                Sprite frameSprite = GetIconSprite(true);
                foreach (Image icon in icons)
                {
                    ApplyCircularIcon(icon, maskSprite, frameSprite);
                }
                Undo.CollapseUndoOperations(undoGroup);
                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
                Debug.Log("円形アイコンへの更新が完了しました。既存の画像参照は保持されています。");
            }
            catch (System.Exception exception)
            {
                Undo.RevertAllDownToGroup(undoGroup);
                Debug.LogException(exception);
            }
        }

        /// <summary>既存のImageを維持したまま円形マスクと独立した枠を追加する。</summary>
        /// <param name="icon">既存のアイコン画像</param>
        /// <param name="maskSprite">円形マスク素材</param>
        /// <param name="frameSprite">円形フレーム素材</param>
        private static void ApplyCircularIcon(Image icon, Sprite maskSprite, Sprite frameSprite)
        {
            RectTransform original = icon.rectTransform;
            if (original.parent.GetComponent<Mask>() != null)
            {
                // 既にマスクがある場合は既存設定を上書きしない。
                return;
            }

            Transform parent = original.parent;
            int siblingIndex = original.GetSiblingIndex();
            RectTransform root = CreateRect("PlayerIconRoot", parent);
            root.anchorMin = original.anchorMin;
            root.anchorMax = original.anchorMax;
            root.pivot = original.pivot;
            root.sizeDelta = original.sizeDelta;
            root.anchoredPosition3D = original.anchoredPosition3D;
            root.localRotation = original.localRotation;
            root.localScale = original.localScale;
            root.SetSiblingIndex(siblingIndex);

            RectTransform maskRect = CreateRect("IconMask", root);
            SetRect(maskRect, Vector2.zero, Vector2.one);
            Image maskImage = Undo.AddComponent<Image>(maskRect.gameObject);
            maskImage.sprite = maskSprite;
            maskImage.color = Color.white;
            maskImage.raycastTarget = false;
            Mask mask = Undo.AddComponent<Mask>(maskRect.gameObject);
            mask.showMaskGraphic = false;

            Undo.RecordObject(original, "Layout circular icon");
            Undo.SetTransformParent(original, maskRect, "Parent circular icon");
            original.localScale = Vector3.one;
            original.localRotation = Quaternion.identity;
            original.pivot = new Vector2(0.5f, 0.5f);
            SetRect(original, Vector2.zero, Vector2.one);
            original.anchoredPosition3D = Vector3.zero;
            Undo.RecordObject(icon, "Configure circular icon");
            icon.maskable = true;
            icon.preserveAspect = true;
            icon.raycastTarget = false;

            RectTransform frameRect = CreateRect("IconFrame", root);
            SetRect(frameRect, Vector2.zero, Vector2.one);
            Image frame = Undo.AddComponent<Image>(frameRect.gameObject);
            frame.sprite = frameSprite;
            frame.color = new Color32(233, 204, 145, 255);
            frame.raycastTarget = false;
        }

        /// <summary>円形マスクまたはリング素材を生成し、永続的なSpriteとして保存する。</summary>
        /// <param name="isFrame">リング素材を生成する場合はtrue</param>
        /// <returns>生成済みまたは既存のSprite</returns>
        private static Sprite GetIconSprite(bool isFrame)
        {
            const string folder = "Assets/GeneratedPokerIcons";
            if (!AssetDatabase.IsValidFolder(folder))
            {
                AssetDatabase.CreateFolder("Assets", "GeneratedPokerIcons");
            }

            string path = folder + (isFrame ? "/IconFrame.png" : "/IconMask.png");
            Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (existing != null)
            {
                return existing;
            }

            if (System.IO.File.Exists(path))
            {
                throw new System.InvalidOperationException("既存素材がSpriteではありません: " + path);
            }

            const int size = 256;
            const float outerRadius = 126f;
            const float innerRadius = 114f;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            try
            {
                Color32[] pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float distance = new Vector2(x + 0.5f - size / 2f, y + 0.5f - size / 2f).magnitude;
                        float alpha = Mathf.Clamp01(outerRadius + 0.5f - distance);
                        if (isFrame)
                        {
                            alpha *= Mathf.Clamp01(distance - innerRadius + 0.5f);
                        }
                        pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                    }
                }
                texture.SetPixels32(pixels);
                texture.Apply();
                System.IO.File.WriteAllBytes(path, texture.EncodeToPNG());
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                throw new System.InvalidOperationException("素材のインポートに失敗しました: " + path);
            }
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            // 円形マスクとフレームのメッシュを矩形として生成する。
            TextureImporterSettings textureSettings = new TextureImporterSettings();
            importer.ReadTextureSettings(textureSettings);
            textureSettings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(textureSettings);
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
            {
                throw new System.InvalidOperationException("Spriteの取得に失敗しました: " + path);
            }
            return sprite;
        }

        /// <summary>階層内のパスからコンポーネントを探す。</summary>
        /// <typeparam name="T">取得するコンポーネント</typeparam>
        /// <param name="root">起点</param>
        /// <param name="path">子の相対パス</param>
        /// <returns>対象参照。なければnull</returns>
        private static T FindComponent<T>(Transform root, string path) where T : Component
        {
            Transform child = root.Find(path);
            return child != null ? child.GetComponent<T>() : null;
        }

        /// <summary>不要になった旧UIを削除せず非表示にする。</summary>
        /// <param name="root">親Transform</param>
        /// <param name="name">子の名前</param>
        private static void HideChild(Transform root, string name)
        {
            Transform child = root.Find(name);
            if (child == null) return;
            Undo.RecordObject(child.gameObject, "Hide old demo button");
            child.gameObject.SetActive(false);
        }

        /// <summary>Undo可能なUIオブジェクトを生成する。</summary>
        /// <param name="name">作成名</param>
        /// <param name="parent">親Transform</param>
        /// <returns>生成したRectTransform</returns>
        private static RectTransform CreateRect(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(go, "Create poker UI");
            Undo.SetTransformParent(go.transform, parent, "Parent poker UI");
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.localScale = Vector3.one;
            rect.localRotation = Quaternion.identity;
            return rect;
        }

        /// <summary>指定アンカー間にUIを配置する。</summary>
        /// <param name="rect">対象RectTransform</param>
        /// <param name="min">最小アンカー</param>
        /// <param name="max">最大アンカー</param>
        private static void SetRect(RectTransform rect, Vector2 min, Vector2 max)
        {
            Undo.RecordObject(rect, "Layout poker UI");
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        /// <summary>既存のフォントと配色を利用したラベルを作成する。</summary>
        /// <param name="name">作成名</param>
        /// <param name="parent">親Transform</param>
        /// <param name="template">フォント・配色参照</param>
        /// <param name="value">初期文字列</param>
        /// <param name="size">最大文字サイズ</param>
        /// <param name="alignment">揃え方</param>
        /// <returns>新しいラベル</returns>
        private static TMP_Text CreateLabel(string name, Transform parent, TMP_Text template,
            string value, float size, TextAlignmentOptions alignment)
        {
            RectTransform rect = CreateRect(name, parent);
            TextMeshProUGUI label = Undo.AddComponent<TextMeshProUGUI>(rect.gameObject);
            if (template.font != null) label.font = template.font;
            label.color = template.color;
            label.text = value;
            label.fontSize = size;
            label.enableAutoSizing = true;
            label.fontSizeMin = 14;
            label.fontSizeMax = size;
            label.alignment = alignment;
            label.raycastTarget = false;
            return label;
        }

        /// <summary>マウスとEventSystem操作に対応するボタンを作る。</summary>
        /// <param name="name">ボタン名</param>
        /// <param name="parent">親Transform</param>
        /// <param name="template">フォント参照</param>
        /// <param name="value">初期ラベル</param>
        /// <param name="width">推奨幅</param>
        /// <returns>作成したButton</returns>
        private static Button CreateButton(string name, Transform parent, TMP_Text template, string value, float width)
        {
            RectTransform rect = CreateRect(name, parent);
            LayoutElement element = Undo.AddComponent<LayoutElement>(rect.gameObject);
            element.preferredWidth = width;
            element.minWidth = 90;
            Image image = Undo.AddComponent<Image>(rect.gameObject);
            image.color = new Color32(233, 204, 145, 255);
            Button button = Undo.AddComponent<Button>(rect.gameObject);
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color32(255, 240, 200, 255);
            colors.selectedColor = new Color32(177, 245, 223, 255);
            colors.pressedColor = new Color32(191, 167, 116, 255);
            button.colors = colors;
            TMP_Text label = CreateLabel("Label", rect, template, value, 26, TextAlignmentOptions.Center);
            label.color = new Color32(40, 45, 38, 255);
            SetRect(label.rectTransform, Vector2.zero, Vector2.one);
            return button;
        }

        /// <summary>シリアライズされたオブジェクト参照を割り当てる。</summary>
        /// <param name="data">対象SerializedObject</param>
        /// <param name="field">フィールド名</param>
        /// <param name="value">参照</param>
        private static void Assign(SerializedObject data, string field, Object value)
        {
            data.FindProperty(field).objectReferenceValue = value;
        }

        /// <summary>シリアライズ配列に参照を設定する。</summary>
        /// <param name="data">対象SerializedObject</param>
        /// <param name="field">フィールド名</param>
        /// <param name="values">参照配列</param>
        private static void SetArray(SerializedObject data, string field, Object[] values)
        {
            SerializedProperty property = data.FindProperty(field);
            property.arraySize = values.Length;

            for (int i = 0; i < values.Length; i++)
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }
}
#endif
