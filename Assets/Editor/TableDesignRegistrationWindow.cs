using System;
using System.Linq;
using Game.Cards.Design;
using Game.Characters;
using Game.Table.Design;
using UnityEditor;
using UnityEngine;

/// <summary>画像からデザインを作成し、指定した共通カタログに登録する。</summary>
public sealed class TableDesignRegistrationWindow : EditorWindow
{
    private CharacterCatalog characters;
    private TableDesignCatalog tables;
    private Sprite sprite;
    private int category;
    private string designId = "";
    private string displayName = "";
    private Color panelColor = new Color32(40,71,57,255);
    private Color labelColor = new Color32(248,236,203,255);

    [MenuItem("Tools/Card Games/Customization Setup/9. Register Table Design")]
    private static void Open()
    {
        GetWindow<TableDesignRegistrationWindow>("デザイン登録");
    }

    private void OnEnable()
    {
        characters = FindSingle<CharacterCatalog>();
        tables = FindSingle<TableDesignCatalog>();
        sprite = Selection.activeObject as Sprite;
        if (sprite == null && Selection.activeObject != null)
            sprite = AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(Selection.activeObject)).OfType<Sprite>().FirstOrDefault();
    }

    private static T FindSingle<T>() where T : UnityEngine.Object
    {
        var ids = AssetDatabase.FindAssets("t:" + typeof(T).Name);
        return ids.Length == 1 ? AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(ids[0])) : null;
    }

    private void OnGUI()
    {
        characters = (CharacterCatalog)EditorGUILayout.ObjectField("キャラクターカタログ", characters, typeof(CharacterCatalog), false);
        tables = (TableDesignCatalog)EditorGUILayout.ObjectField("デザインカタログ", tables, typeof(TableDesignCatalog), false);
        category = EditorGUILayout.Popup("種類", category, new[]{"カード裏面", "卓上", "カード表面"});
        sprite = (Sprite)EditorGUILayout.ObjectField("画像", sprite, typeof(Sprite), false);
        designId = EditorGUILayout.TextField("固定ID", designId);
        displayName = EditorGUILayout.TextField("表示名", displayName);
        if (category == 1)
        {
            panelColor = EditorGUILayout.ColorField("パネル色", panelColor);
            labelColor = EditorGUILayout.ColorField("文字色", labelColor);
        }
        EditorGUILayout.HelpBox("既存のIDは上書きしません。作成した素材は両カタログに追加され、通常ガチャの対象になります。", MessageType.Info);
        using (new EditorGUI.DisabledScope(characters == null || tables == null || sprite == null || string.IsNullOrWhiteSpace(designId) || string.IsNullOrWhiteSpace(displayName)))
            if (GUILayout.Button("作成・登録")) Register();
    }

    private void Register()
    {
        string id = designId.Trim();
        if (!System.Text.RegularExpressions.Regex.IsMatch(id, "^[a-zA-Z0-9_-]+$")) { ShowNotification(new GUIContent("IDは英数字・_・-のみ")); return; }
        Type type = category == 0 ? typeof(CardBackDesign) : category == 1 ? typeof(BoardDesign) : typeof(CardFaceDesign);
        string tableField = category == 0 ? "backDesigns" : category == 1 ? "boardDesigns" : "faceDesigns";
        string rewardField = category == 0 ? "BackRewards" : category == 1 ? "BoardRewards" : "FaceRewards";
        foreach (string guid in AssetDatabase.FindAssets("t:" + type.Name))
        {
            var existing = AssetDatabase.LoadAssetAtPath(AssetDatabase.GUIDToAssetPath(guid), type);
            if (existing != null && new SerializedObject(existing).FindProperty("designId").stringValue == id)
            { EditorUtility.DisplayDialog("登録中止", "同じIDが存在します。既存アセットを使用してください。", "OK"); return; }
        }
        string path = EditorUtility.SaveFilePanelInProject("デザイン保存", id, "asset", "保存先を指定してください");
        if (string.IsNullOrEmpty(path)) return;
        if (AssetDatabase.LoadMainAssetAtPath(path) != null) { EditorUtility.DisplayDialog("登録中止", "既存ファイルは上書きしません。", "OK"); return; }
        var asset = ScriptableObject.CreateInstance(type);
        var data = new SerializedObject(asset);
        data.FindProperty("designId").stringValue = id;
        data.FindProperty("displayName").stringValue = displayName.Trim();
        data.FindProperty(category == 0 ? "backSprite" : "backgroundSprite").objectReferenceValue = sprite;
        data.FindProperty(category == 0 ? "imageTint" : "backgroundColor").colorValue = Color.white;
        if (category == 1)
        {
            data.FindProperty("panelColor").colorValue = panelColor;
            data.FindProperty("labelColor").colorValue = labelColor;
        }
        data.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.CreateAsset(asset,path);
        if (characters.Gacha == null) characters.Gacha = new Game.Progression.GachaSettings();
        Append(tables, tableField, asset);
        Append(characters, "Gacha." + rewardField, asset);
        AssetDatabase.SaveAssets();
        Selection.activeObject = asset;
        Debug.Log("デザイン登録完了: " + id, asset);
    }

    private static void Append(UnityEngine.Object target, string field, UnityEngine.Object asset)
    {
        Undo.RecordObject(target,"デザイン登録");
        var data = new SerializedObject(target);
        var array = data.FindProperty(field);
        int index = array.arraySize;
        array.arraySize++;
        array.GetArrayElementAtIndex(index).objectReferenceValue = asset;
        data.ApplyModifiedProperties();
        EditorUtility.SetDirty(target);
    }
}
