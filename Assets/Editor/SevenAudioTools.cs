#if UNITY_EDITOR
using System.Collections.Generic;
using Framework.Audio;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>既存の共通音源カタログを維持し、7並べ専用IDだけを追加する。</summary>
    public static class SevenAudioTools
    {
        [MenuItem("Tools/Card Games/Seven/Add Sound IDs")]
        public static void Add()
        {
            var catalog=AssetDatabase.LoadAssetAtPath<SoundCatalog>("Assets/Resources/Audio/SoundCatalog.asset");
            if(catalog==null){Debug.LogWarning("先に Audio/Create or Update Sound Catalog を実行してください。");return;}
            Undo.RecordObject(catalog,"Add Seven Sound IDs");
            if(catalog.Sounds==null)catalog.Sounds=new List<SoundEntry>();
            if(catalog.Scenes==null)catalog.Scenes=new List<SceneMusic>();
            AddSound(catalog,"bgm.seven",AudioBus.Bgm);
            foreach(var id in new[]{"se.seven.place","se.seven.pass","se.seven.joker","se.seven.joker.return",
                "se.seven.pass.recover","se.seven.finish","se.seven.eliminate","se.seven.round.end"})
                AddSound(catalog,id,AudioBus.Se);
            if(!catalog.Scenes.Exists(s=>s!=null&&(s.SceneName=="Seven"||s.Scene!=null&&s.Scene.IsAssigned&&System.IO.Path.GetFileNameWithoutExtension(s.Scene.ScenePath)=="Seven")))
                catalog.Scenes.Add(new SceneMusic{SceneName="Seven",SoundId="bgm.seven"});
            EditorUtility.SetDirty(catalog);AssetDatabase.SaveAssets();Selection.activeObject=catalog;EditorGUIUtility.PingObject(catalog);
            Debug.Log("Seven Sound IDs: PASS / Clipsへ音源を設定してください。",catalog);
        }
        private static void AddSound(SoundCatalog catalog,string id,AudioBus bus)
        {
            if(catalog.Sounds.Exists(s=>s!=null&&s.Id==id))return;
            catalog.Sounds.Add(new SoundEntry{Id=id,Bus=bus,Volume=1f,Cooldown=bus==AudioBus.Se ? .08f : 0f,Loop=bus==AudioBus.Bgm});
        }
    }
}
#endif
