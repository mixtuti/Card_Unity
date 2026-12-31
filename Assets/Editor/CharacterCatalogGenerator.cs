using System.Collections.Generic;
using Framework.Abilities.UI;
using Game.Characters;
using Game.Poker.Abilities;
using UnityEditor;
using UnityEngine;
namespace Game.EditorTools
{
    /// <summary>既存の能力と外観アセットをIDで結合する。</summary>
    public static class CharacterCatalogGenerator
    {
        [MenuItem("Tools/Card Games/Create Character Catalog")]
        public static void Generate()
        {
            const string folder = "Assets/Data/Characters/Profiles";
            System.IO.Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            var appearances = new Dictionary<string, CharacterAppearanceData>();
            foreach (string guid in AssetDatabase.FindAssets("t:CharacterAppearanceData"))
            {
                var item = AssetDatabase.LoadAssetAtPath<CharacterAppearanceData>(AssetDatabase.GUIDToAssetPath(guid));
                if (item != null && !string.IsNullOrEmpty(item.CharacterId)) appearances[item.CharacterId] = item;
            }
            var profiles = new List<CharacterData>();
            var ids = new HashSet<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:PokerAbilityDefinition"))
            {
                var ability = AssetDatabase.LoadAssetAtPath<PokerAbilityDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                var data = ability.CreateSnapshot();
                if (string.IsNullOrEmpty(data.CharacterId) || !ids.Add(data.CharacterId)) continue;
                string path = folder + "/" + data.CharacterId + ".asset";
                var profile = AssetDatabase.LoadAssetAtPath<CharacterData>(path);
                if (profile == null)
                {
                    profile = ScriptableObject.CreateInstance<CharacterData>();
                    profile.CharacterId = data.CharacterId; profile.DisplayName = data.DisplayName; profile.PokerAbility = ability;
                    appearances.TryGetValue(data.CharacterId, out profile.Appearance);
                    AssetDatabase.CreateAsset(profile, path);
                }
                profiles.Add(profile);
            }
            profiles.Sort((a,b) => string.CompareOrdinal(a.CharacterId,b.CharacterId));
            string catalogPath = folder + "/CharacterCatalog.asset";
            var catalog = AssetDatabase.LoadAssetAtPath<CharacterCatalog>(catalogPath);
            if (catalog == null) { catalog = ScriptableObject.CreateInstance<CharacterCatalog>(); AssetDatabase.CreateAsset(catalog,catalogPath); }
            catalog.Characters = profiles.ToArray(); EditorUtility.SetDirty(catalog); AssetDatabase.SaveAssets();
            Selection.activeObject = catalog;
            Debug.Log("Character catalog: " + profiles.Count);
        }
    }
}
