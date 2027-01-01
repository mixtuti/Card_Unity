#if UNITY_EDITOR
using System.Collections.Generic;
using Framework.Audio;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>既存カタログの登録済み音源を消さず、BJ専用IDだけ追加する。</summary>
    public static class BlackjackAudioTools
    {
        [MenuItem("Tools/Card Games/Blackjack/Add Sound IDs")]
        public static void Add()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<SoundCatalog>("Assets/Resources/Audio/SoundCatalog.asset");
            if (catalog == null) { Debug.LogWarning("先に Audio/Create or Update Sound Catalog を実行してください。"); return; }
            Undo.RecordObject(catalog, "Add Blackjack Sound IDs");
            if (catalog.Sounds == null) catalog.Sounds = new List<SoundEntry>();
            if (catalog.Scenes == null) catalog.Scenes = new List<SceneMusic>();
            AddSound(catalog, "bgm.blackjack", AudioBus.Bgm);
            foreach (var id in new[] { "se.blackjack.deal", "se.blackjack.hit", "se.blackjack.stand", "se.blackjack.bet",
                "se.blackjack.reveal", "se.blackjack.natural", "se.blackjack.bust", "se.blackjack.round.end" })
                AddSound(catalog, id, AudioBus.Se);
            if (!catalog.Scenes.Exists(s => s != null && (s.SceneName == "Blackjack" ||
                s.Scene != null && s.Scene.IsAssigned && System.IO.Path.GetFileNameWithoutExtension(s.Scene.ScenePath) == "Blackjack")))
                catalog.Scenes.Add(new SceneMusic { SceneName = "Blackjack", SoundId = "bgm.blackjack" });
            EditorUtility.SetDirty(catalog); AssetDatabase.SaveAssets();
            Selection.activeObject = catalog; EditorGUIUtility.PingObject(catalog);
            Debug.Log("Blackjack Sound IDs: PASS / Clipsへ音源を設定してください。", catalog);
        }

        private static void AddSound(SoundCatalog catalog, string id, AudioBus bus)
        {
            if (catalog.Sounds.Exists(s => s != null && s.Id == id)) return;
            catalog.Sounds.Add(new SoundEntry { Id = id, Bus = bus, Volume = 1f,
                Cooldown = bus == AudioBus.Se ? .08f : 0f, Loop = bus == AudioBus.Bgm });
        }
    }
}
#endif
