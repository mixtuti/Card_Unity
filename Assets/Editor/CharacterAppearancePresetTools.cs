using Framework.Abilities.UI;
using UnityEditor;
using UnityEngine;
using System.Collections.Generic;
using System.Linq;

namespace Game.EditorTools
{
    /// <summary>HTML版の配色から外観設定を生成する。</summary>
    public static class CharacterAppearancePresetTools
    {
        private const string Folder = "Assets/Data/Characters/Appearances";
        private static readonly string[][] Entries = {
            new string[] { "tianlu", "#64b8c1" },
            new string[] { "tubaoshu", "#d88b94" },
            new string[] { "zhuangzhuang", "#65a581" },
            new string[] { "bixie", "#dc8067" },
            new string[] { "sibuxiang", "#bc8a51" },
            new string[] { "hetao", "#789bc9" },
            new string[] { "tuye", "#a58bc3" },
            new string[] { "fuzai", "#df967c" },
            new string[] { "meimei", "#dc9a4f" },
            new string[] { "lizhi", "#e4a2b4" },
            new string[] { "kingin", "#d2ab60" },
            new string[] { "xiaoshanque", "#72c7bb" },
            new string[] { "erliang", "#d9b94b" },
            new string[] { "bajin", "#89bd86" },
            new string[] { "maomaolei", "#6ea69e" },
            new string[] { "liuxing", "#b9a365" },
            new string[] { "qiongqi", "#b76149" },
            new string[] { "xiezhi", "#76b5cb" },
            new string[] { "panhu", "#77bca1" },
            new string[] { "bahe", "#8581ad" },
            new string[] { "suanni", "#ba90cb" },
            new string[] { "huajiao", "#d6bd78" },
            new string[] { "diting", "#8189a6" },
            new string[] { "qishiqi", "#88b4bf" },
            new string[] { "linghuzi", "#b890c7" },
            new string[] { "chugou", "#c4a16d" },
            new string[] { "balingjun", "#8dbfbc" },
            new string[] { "yongye", "#c4a4ce" },
            new string[] { "taotao", "#d7817b" },
            new string[] { "taowu", "#b79a50" },
            new string[] { "kuloumao", "#df9eae" },
            new string[] { "xiangtai", "#d89176" },
            new string[] { "dafa", "#aaa5a2" },
            new string[] { "huangsi", "#cd9f67" },
            new string[] { "huangwu", "#dd9855" },
            new string[] { "qiongdachang", "#c86462" },
            new string[] { "xielanlan", "#86b8d3" },
            new string[] { "putao", "#7e9d78" },
            new string[] { "jiazhutao", "#c9bdb0" },
            new string[] { "dijiang", "#d17d69" },
            new string[] { "hundun", "#d99ebd" },
            new string[] { "zhanhu", "#b69a7c" },
            new string[] { "shaguaizao", "#bea45c" },
            new string[] { "mu", "#a87b61" },
            new string[] { "yingzhao", "#d98c50" },
            new string[] { "fenghuang", "#d66f65" },
            new string[] { "bibi", "#75b5ae" },
            new string[] { "sibuxiang-qilin", "#8fbec5" }
        };

        /// <summary>未作成の外観設定を生成し、開いているシーンのカットインに登録する。</summary>
        [MenuItem("Tools/Card Games/Create Character Appearances")]
        public static void Create()
        {
            if (EditorApplication.isPlaying) return;
            System.IO.Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            var assets = new List<CharacterAppearanceData>();
            foreach (string[] entry in Entries)
            {
                string path = Folder + "/" + entry[0] + ".asset";
                var data = AssetDatabase.LoadAssetAtPath<CharacterAppearanceData>(path);
                if (data == null)
                {
                    data = ScriptableObject.CreateInstance<CharacterAppearanceData>();
                    data.CharacterId = entry[0];
                    ColorUtility.TryParseHtmlString(entry[1], out Color color);
                    data.PrimaryColor = color;
                    data.AccentColor = Color.Lerp(color, Color.white, 0.45f);
                    AssetDatabase.CreateAsset(data, path);
                }
                assets.Add(data);
            }
            foreach (var player in Object.FindObjectsByType<AbilityCutinPlayer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var so = new SerializedObject(player);
                var property = so.FindProperty("characterAppearances");
                if (property == null) continue;
                var merged = new List<CharacterAppearanceData>();
                for (int i = 0; i < property.arraySize; i++)
                {
                    var existing = property.GetArrayElementAtIndex(i).objectReferenceValue as CharacterAppearanceData;
                    if (existing != null) merged.Add(existing);
                }
                foreach (var data in assets)
                    if (!merged.Any(x => x.CharacterId == data.CharacterId)) merged.Add(data);
                Undo.RecordObject(player, "Register character appearances");
                property.arraySize = merged.Count;
                for (int i = 0; i < merged.Count; i++)
                    property.GetArrayElementAtIndex(i).objectReferenceValue = merged[i];
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(player);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("外観設定 " + assets.Count + " 件を確認しました。");
        }
    }
}
