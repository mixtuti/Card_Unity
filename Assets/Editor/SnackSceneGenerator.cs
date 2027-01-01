#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using Framework.Abilities.UI;
using Framework.Audio;
using Framework.Input;
using Framework.UI;
using Framework.SceneManagement;
using Game.Cards;
using Game.Cards.UI;
using Game.Characters;
using Game.Match;
using Game.Snack;
using Game.Table.Design;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Game.EditorTools
{
    public static class SnackSceneGenerator
    {
        [MenuItem("Tools/Card Games/Snack/Setup All")]
        public static void SetupAll()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            var setup=FindScene("MatchSetup");var selection=FindScene("GameSelection");
            if(setup==null||selection==null){Debug.LogError("MatchSetup / GameSelection が必要です。");return;}
            const string path="Assets/Scenes/Snack.unity";
            var previous=SceneManager.GetActiveScene();
            try{
                if(AssetDatabase.LoadAssetAtPath<SceneAsset>(path)==null){
                    var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);SceneManager.SetActiveScene(scene);
                    try{
                        var root=new GameObject("Snack",typeof(SnackGameController));
                        var canvas=new GameObject("Canvas",typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));canvas.transform.SetParent(root.transform);canvas.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
                        var scaler=canvas.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1280,720);
                        var bg=new GameObject("Background",typeof(RectTransform),typeof(Image));bg.transform.SetParent(canvas.transform,false);var rect=(RectTransform)bg.transform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;bg.GetComponent<Image>().color=new Color(.07f,.13f,.15f);bg.GetComponent<Image>().raycastTarget=false;
                        new GameObject("EventSystem",typeof(EventSystem),typeof(InControlMenuInput));
                        var theme=AssetDatabase.LoadAssetAtPath<UIThemeSettings>("Assets/Data/UIThemeSettings.asset");if(theme!=null){var so=new SerializedObject(root.GetComponent<SnackGameController>());so.FindProperty("font").objectReferenceValue=theme.DefaultFont;so.ApplyModifiedPropertiesWithoutUndo();}
                        if(!EditorSceneManager.SaveScene(scene,path))throw new InvalidOperationException("Snack scene save failed");
                    }finally{EditorSceneManager.CloseScene(scene,true);}
                }
                // 生成済みのシーンも修復し、既存ポーカーのデザインを共有する。
                var poker=FindScene("Poker");
                CardView prefab=null; Object face=null,back=null,board=null,catalog=null;
                if(poker!=null){
                    var ps=SceneManager.GetSceneByPath(poker);bool temp=!ps.isLoaded;
                    if(temp)ps=EditorSceneManager.OpenScene(poker,OpenSceneMode.Additive);
                    try{
                        var table=Components<TableAppearanceController>(ps).FirstOrDefault();
                        if(table!=null){face=table.FaceDesign;back=table.BackDesign;board=table.BoardDesign;catalog=new SerializedObject(table).FindProperty("progressionCatalog").objectReferenceValue;}
                        var hand=Components<CardHandView>(ps).FirstOrDefault();
                        if(hand!=null)prefab=new SerializedObject(hand).FindProperty("cardPrefab").objectReferenceValue as CardView;
                    }finally{if(temp)EditorSceneManager.CloseScene(ps,true);}
                }
                if(prefab==null){var asset=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Game/Cards/CardView.prefab");if(asset!=null)prefab=asset.GetComponent<CardView>();}
                Edit(path,scene=>{
                    foreach(var es in Components<EventSystem>(scene)){
                        foreach(var old in es.GetComponents<StandaloneInputModule>())Object.DestroyImmediate(old);
                        if(es.GetComponent<InControlMenuInput>()==null)es.gameObject.AddComponent<InControlMenuInput>();
                    }
                    foreach(var controller in Components<SnackGameController>(scene)){
                        var so=new SerializedObject(controller);
                        if(prefab!=null&&so.FindProperty("cardPrefab").objectReferenceValue==null)so.FindProperty("cardPrefab").objectReferenceValue=prefab;
                        if(face!=null&&so.FindProperty("faceDesign").objectReferenceValue==null)so.FindProperty("faceDesign").objectReferenceValue=face;
                        if(back!=null&&so.FindProperty("backDesign").objectReferenceValue==null)so.FindProperty("backDesign").objectReferenceValue=back;
                        if(board!=null&&so.FindProperty("boardDesign").objectReferenceValue==null)so.FindProperty("boardDesign").objectReferenceValue=board;
                        var themeAsset=AssetDatabase.LoadAssetAtPath<UIThemeSettings>("Assets/Data/UIThemeSettings.asset");
                        if(themeAsset!=null&&so.FindProperty("theme").objectReferenceValue==null)so.FindProperty("theme").objectReferenceValue=themeAsset;
                        so.ApplyModifiedPropertiesWithoutUndo();
                        // 共通外観管理に保存済みデザインの解決を任せる。
                        var appearance=controller.GetComponent<TableAppearanceController>();
                        if(appearance==null)appearance=controller.gameObject.AddComponent<TableAppearanceController>();
                        var ap=new SerializedObject(appearance);
                        ap.FindProperty("faceDesign").objectReferenceValue=so.FindProperty("faceDesign").objectReferenceValue;
                        ap.FindProperty("backDesign").objectReferenceValue=so.FindProperty("backDesign").objectReferenceValue;
                        ap.FindProperty("boardDesign").objectReferenceValue=so.FindProperty("boardDesign").objectReferenceValue;
                        if(catalog!=null)ap.FindProperty("progressionCatalog").objectReferenceValue=catalog;
                        ap.ApplyModifiedPropertiesWithoutUndo();
                    }
                });
                Edit(setup,s=>{
                    foreach(var controller in Components<MatchSetupController>(s)){
                        var data=new SerializedObject(controller);
                        data.FindProperty("snackScenePath").stringValue=path;
                        data.ApplyModifiedPropertiesWithoutUndo();
                    }
                });
                Edit(selection,s=>ConnectSelection(s,setup));
                var list=EditorBuildSettings.scenes.ToList();foreach(var p in new[]{path,setup,selection}){int i=list.FindIndex(x=>x.path==p);if(i<0)list.Add(new EditorBuildSettingsScene(p,true));else list[i]=new EditorBuildSettingsScene(p,true);}EditorBuildSettings.scenes=list.ToArray();AssetDatabase.SaveAssets();
            }catch(Exception e){Debug.LogException(e);}finally{if(previous.IsValid()&&previous.isLoaded)SceneManager.SetActiveScene(previous);}
        }
        private static string FindScene(string name)
        {
            string p="Assets/Scenes/"+name+".unity";if(AssetDatabase.LoadAssetAtPath<SceneAsset>(p)!=null)return p;
            var items=AssetDatabase.FindAssets("t:Scene "+name).Select(AssetDatabase.GUIDToAssetPath).Where(x=>System.IO.Path.GetFileNameWithoutExtension(x)==name).ToArray();
            return items.Length==1?items[0]:null;
        }
        private static IEnumerable<T> Components<T>(Scene scene) where T:Component =>
            scene.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<T>(true));
        private static void Edit(string path,Action<Scene> change)
        {
            Scene scene=SceneManager.GetSceneByPath(path);bool temp=!scene.isLoaded;
            if(temp)scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
            try
            {
                if(scene.isDirty)throw new InvalidOperationException("先にシーンを保存してください："+path);
                change(scene);EditorSceneManager.MarkSceneDirty(scene);
                if(!EditorSceneManager.SaveScene(scene))throw new InvalidOperationException("シーン保存失敗："+path);
            }
            finally{if(temp)EditorSceneManager.CloseScene(scene,true);}
        }
        private static void ConnectSelection(Scene scene,string setup)
        {
            var buttons=Components<Button>(scene).Where(b=>b.gameObject.activeInHierarchy).ToArray();
            bool IsBridge(Button b)=>b.name=="Snack"||b.GetComponentInChildren<TMP_Text>()?.text=="おやつ取り合い";
            var existing=buttons.Where(IsBridge).ToArray();
            if(existing.Length>1)throw new InvalidOperationException("おやつ取り合いボタンが複数あります。");
            Button bridge=existing.FirstOrDefault();
            if(bridge==null)
            {
                var games=buttons.Where(b=>b.GetComponent<MatchSetupGameLink>()!=null).ToArray();
                if(games.Length<1||games.Any(b=>b.transform.parent!=games[0].transform.parent))
                    throw new InvalidOperationException("既存ゲームボタンが同じ親に必要です。Snackボタンを手動追加して再実行することもできます。");
                var parent=(RectTransform)games[0].transform.parent;
                // 実際のRectを親座標で取得し、オフセットや固定アンカーのUIにも対応する。
                Canvas.ForceUpdateCanvases();
                var bounds=games.Select(b=>RectTransformUtility.CalculateRelativeRectTransformBounds(parent,b.transform)).ToArray();
                var total=bounds[0];foreach(var box in bounds.Skip(1))total.Encapsulate(box);
                bool horizontal=bounds.Max(b=>b.center.x)-bounds.Min(b=>b.center.x)>=bounds.Max(b=>b.center.y)-bounds.Min(b=>b.center.y);
                games=horizontal?games.OrderBy(b=>RectTransformUtility.CalculateRelativeRectTransformBounds(parent,b.transform).center.x).ToArray():
                    games.OrderByDescending(b=>RectTransformUtility.CalculateRelativeRectTransformBounds(parent,b.transform).center.y).ToArray();
                bridge=Object.Instantiate(games.Last(),parent,false);bridge.name="Snack";
                Undo.RegisterCreatedObjectUndo(bridge.gameObject,"Add Snack");
                bridge.onClick=new Button.ButtonClickedEvent();
                bridge.GetComponentInChildren<TMP_Text>().text="おやつ取り合い";
                bridge.transform.SetSiblingIndex(games.Last().transform.GetSiblingIndex()+1);
                if(parent.GetComponent<LayoutGroup>()==null)
                {
                    var all=games.Concat(new[]{bridge}).ToArray();
                    // 同じ領域に5つを収める。背景、他のボタン、既存のシーンには触れない。
                    for(int i=0;i<all.Length;i++)
                    {
                        var rect=(RectTransform)all[i].transform;Undo.RecordObject(rect,"Fit game choices");
                        float w=total.size.x/all.Length,h=total.size.y/all.Length;
                        Vector2 lo=horizontal?new Vector2(total.min.x+i*w+3,total.min.y):new Vector2(total.min.x,total.max.y-(i+1)*h+3);
                        Vector2 hi=horizontal?new Vector2(total.min.x+(i+1)*w-3,total.max.y):new Vector2(total.max.x,total.max.y-i*h-3);
                        rect.anchorMin=rect.anchorMax=parent.pivot;
                        rect.offsetMin=lo;rect.offsetMax=hi;
                    }
                }
            }
            var link=bridge.GetComponent<MatchSetupGameLink>();
            if(link==null)link=Undo.AddComponent<MatchSetupGameLink>(bridge.gameObject);
            var data=new SerializedObject(link);data.FindProperty("game").enumValueIndex=(int)MatchGameKind.Snack;
            data.FindProperty("targetScene").FindPropertyRelative("scenePath").stringValue=setup;data.ApplyModifiedPropertiesWithoutUndo();
            for(int i=bridge.onClick.GetPersistentEventCount()-1;i>=0;i--)
            {
                var target=bridge.onClick.GetPersistentTarget(i);
                if(target is MatchSetupGameLink||target is SceneLoadButton||target is CardGameSceneLink)
                    UnityEventTools.RemovePersistentListener(bridge.onClick,i);
            }
            UnityEventTools.AddPersistentListener(bridge.onClick,link.Open);EditorUtility.SetDirty(bridge);
        }
    }
}
#endif
