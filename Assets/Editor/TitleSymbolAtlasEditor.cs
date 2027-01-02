#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore;
using Framework.Customization;

namespace Game.EditorTools
{
    /// <summary>共通称号装飾アトラスを生成する。既存称号やセーブは変更しない。</summary>
    public static class TitleSymbolAtlasEditor
    {
        private const string Root = "Assets/Resources/Customization/";
        private static readonly string[] Names = { "crown", "royal", "sparkle", "snow", "heart", "moon", "cross", "star", "star2", "diamond", "heart2", "spade", "club", "paw", "sparkle2", "plus" };

        [MenuItem("Tools/Card Games/Customization Setup/13. Create Title Symbol Atlas")]
        public static void Generate()
        {
            string path = Root + "TitleSymbolAtlas.asset";
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "TitleSymbols.png");
            var shader = Shader.Find("TextMeshPro/Sprite");
            if (texture == null || shader == null) { Debug.LogError("称号装飾画像またはTMP Sprite Shaderがありません。"); return; }
            var atlas = AssetDatabase.LoadAssetAtPath<TMP_SpriteAsset>(path);
            if (atlas == null)
            {
                atlas = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
                AssetDatabase.CreateAsset(atlas, path);
            }
            // 新規アセットや前回の生成失敗で残ったアセットを現行形式に初期化する。
            // テーブルの getter は旧形式の自動変換を呼ぶため、先にバージョンを設定する。
            var serializedAtlas = new SerializedObject(atlas);
            var version = serializedAtlas.FindProperty("m_Version");
            var glyphTable = serializedAtlas.FindProperty("m_GlyphTable")
                ?? serializedAtlas.FindProperty("m_SpriteGlyphTable");
            var characterTable = serializedAtlas.FindProperty("m_SpriteCharacterTable");
            if (version == null || glyphTable == null || characterTable == null)
            {
                Debug.LogError("TMP Sprite Asset の内部形式が未対応です。生成を中止しました。");
                return;
            }
            version.stringValue = "1.1.0";
            glyphTable.arraySize = 0;
            characterTable.arraySize = 0;
            serializedAtlas.ApplyModifiedPropertiesWithoutUndo();
            atlas.spriteSheet = texture;
            var glyphs = new List<TMP_SpriteGlyph>();
            var characters = new List<TMP_SpriteCharacter>();
            for (int i = 0; i < Names.Length; i++)
            {
                var glyph = new TMP_SpriteGlyph { index = (uint)i, metrics = new GlyphMetrics(64, 64, 0, 52, 64), glyphRect = new GlyphRect(i % 8 * 64, 64 - i / 8 * 64, 64, 64), scale = 1, atlasIndex = 0 };
                glyphs.Add(glyph);
                characters.Add(new TMP_SpriteCharacter(0xE000u + (uint)i, glyph) { name = Names[i], scale = 1 });
            }
            // キャラクターテーブルを先に取得し、空の状態で参照辞書を初期化する。
            var targetCharacters = atlas.spriteCharacterTable;
            var targetGlyphs = atlas.spriteGlyphTable;
            targetGlyphs.Clear();
            targetGlyphs.AddRange(glyphs);
            targetCharacters.Clear();
            targetCharacters.AddRange(characters);
            if (atlas.material == null)
            {
                atlas.material = new Material(shader) { name = "Title Symbol Material" };
                AssetDatabase.AddObjectToAsset(atlas.material, atlas);
            }
            atlas.material.SetTexture("_MainTex", texture);
            atlas.UpdateLookupTables();
            EditorUtility.SetDirty(atlas.material);
            EditorUtility.SetDirty(atlas);
            AssetDatabase.SaveAssets();
            if (atlas.spriteCharacterTable.Count != Names.Length || atlas.spriteGlyphTable.Count != Names.Length)
            {
                Debug.LogError("称号装飾テーブルの件数が一致しません。");
                return;
            }
            Debug.Log("共通称号装飾を生成しました: " + Names.Length + " 種類");
        }
    }
}
#endif
