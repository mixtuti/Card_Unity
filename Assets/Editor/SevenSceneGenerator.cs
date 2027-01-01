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
using Game.Seven;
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
    /// <summary>既存の卓からデザインを取得して7並べだけを生成。既存ゲームの卓を変更しない。</summary>
    public static class SevenSceneGenerator
    {
        private const string SevenPath="Assets/Scenes/Seven.unity";
        private const string SelectionPath="Assets/Scenes/GameSelection.unity";
        private static CardView prefab;
        private static TableAppearanceController sourceAppearance;
        private static UIThemeSettings theme;
        private static TMP_FontAsset font;
        private static EventSystem sourceEvent;
        private static AbilityCutinPlayer sourceCutin;

        [MenuItem("Tools/Card Games/Seven/Setup All")]
        public static void SetupAll()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            string setupPath=FindScene("MatchSetup"),sourcePath=FindScene("Daifugo")??FindScene("Poker");
            if(setupPath==null||sourcePath==null||AssetDatabase.LoadAssetAtPath<SceneAsset>(SelectionPath)==null)
            {Debug.LogError("MatchSetup、GameSelection、既存の大富豪またはポーカーシーンが必要です。");return;}
            if(!EditorUtility.DisplayDialog("7並べ Setup All","未作成の7並べシーンを生成し、既存ゲーム選択へ7並べを追加します。既存卓は変更しません。","実行","キャンセル"))return;
            var previous=SceneManager.GetActiveScene();
            Scene source=SceneManager.GetSceneByPath(sourcePath);bool opened=!source.isLoaded;
            try
            {
                if(opened)source=EditorSceneManager.OpenScene(sourcePath,OpenSceneMode.Additive);
                sourceAppearance=Components<TableAppearanceController>(source).FirstOrDefault();
                sourceEvent=Components<EventSystem>(source).FirstOrDefault();
                sourceCutin=Components<AbilityCutinPlayer>(source).FirstOrDefault();
                prefab=Components<CardHandView>(source).Select(h=>new SerializedObject(h).FindProperty("cardPrefab").objectReferenceValue as CardView).FirstOrDefault(x=>x!=null);
                if(prefab==null)throw new InvalidOperationException("既存卓からCardView Prefabを取得できません。");
                theme=AssetDatabase.LoadAssetAtPath<UIThemeSettings>("Assets/Data/UIThemeSettings.asset");
                if(theme==null)theme=ScriptableObject.CreateInstance<UIThemeSettings>();
                font=theme.DefaultFont??Components<TMP_Text>(source).FirstOrDefault(x=>x.font!=null)?.font;
                if(AssetDatabase.LoadAssetAtPath<SceneAsset>(SevenPath)==null)
                {
                    var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
                    SceneManager.SetActiveScene(scene);
                    try { CreateTable(FindScene("Title"));if(!EditorSceneManager.SaveScene(scene,SevenPath))throw new InvalidOperationException("7並べシーンの保存に失敗"); }
                    finally { EditorSceneManager.CloseScene(scene,true); }
                }
                else Debug.Log("既存のSevenシーンを維持します。");
                Edit(setupPath,s=>
                {
                    var controller=Components<MatchSetupController>(s).Single();
                    var so=new SerializedObject(controller);so.FindProperty("sevenScenePath").stringValue=SevenPath;so.ApplyModifiedPropertiesWithoutUndo();
                });
                Edit(SelectionPath,s=>ConnectSelection(s,setupPath));
                var list=EditorBuildSettings.scenes.ToList();
                foreach(string path in new[]{SevenPath,setupPath,SelectionPath})
                {
                    int i=list.FindIndex(x=>x.path==path);
                    if(i<0) list.Add(new EditorBuildSettingsScene(path,true));else if(!list[i].enabled)list[i]=new EditorBuildSettingsScene(path,true);
                }
                EditorBuildSettings.scenes=list.ToArray();AssetDatabase.SaveAssets();
                Debug.Log("Seven Setup All: PASS / GameSelection → MatchSetup → Seven");
            }
            catch(Exception e){Debug.LogException(e);}
            finally
            {
                if(previous.IsValid()&&previous.isLoaded)SceneManager.SetActiveScene(previous);
                if(opened&&source.IsValid()&&source.isLoaded)EditorSceneManager.CloseScene(source,true);
                if(theme!=null&&!AssetDatabase.Contains(theme))Object.DestroyImmediate(theme);
            }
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
            var existing=buttons.Where(b=>b.name=="Seven"||b.GetComponentInChildren<TMP_Text>()?.text=="7並べ").ToArray();
            if(existing.Length>1)throw new InvalidOperationException("7並べボタンが複数あります。");
            Button seven=existing.FirstOrDefault();
            if(seven==null)
            {
                var p=buttons.Single(b=>b.name=="Poker");var d=buttons.Single(b=>b.name=="Daifugo");
                if(p.transform.parent!=d.transform.parent)throw new InvalidOperationException("GameSelectionでPoker/Daifugoの親が異なります。Sevenボタンを手動で1つ作成してください。");
                seven=Object.Instantiate(d,d.transform.parent,false);seven.name="Seven";Undo.RegisterCreatedObjectUndo(seven.gameObject,"Add Seven");
                seven.onClick=new Button.ButtonClickedEvent();seven.GetComponentInChildren<TMP_Text>().text="7並べ";
                if(d.transform.parent.GetComponent<LayoutGroup>()==null)
                {
                    // 既存2ゲームを並べた領域だけ3分割する。背景・ボタン画像・フォントは維持。
                    var a=(RectTransform)p.transform;var b=(RectTransform)d.transform;var c=(RectTransform)seven.transform;
                    float left=Mathf.Min(a.anchorMin.x,b.anchorMin.x),right=Mathf.Max(a.anchorMax.x,b.anchorMax.x),width=(right-left)/3f;
                    var bottom=Mathf.Min(a.anchorMin.y,b.anchorMin.y);var top=Mathf.Max(a.anchorMax.y,b.anchorMax.y);
                    var rects=new[]{a,b,c};for(int i=0;i<3;i++){Undo.RecordObject(rects[i],"Fit game buttons");rects[i].anchorMin=new Vector2(left+i*width+.007f,bottom);rects[i].anchorMax=new Vector2(left+(i+1)*width-.007f,top);rects[i].offsetMin=rects[i].offsetMax=Vector2.zero;}
                }
            }
            var link=seven.GetComponent<MatchSetupGameLink>()??Undo.AddComponent<MatchSetupGameLink>(seven.gameObject);
            var data=new SerializedObject(link);data.FindProperty("game").enumValueIndex=(int)MatchGameKind.Seven;
            data.FindProperty("targetScene").FindPropertyRelative("scenePath").stringValue=setup;data.ApplyModifiedPropertiesWithoutUndo();
            for(int i=seven.onClick.GetPersistentEventCount()-1;i>=0;i--)
            {
                var target=seven.onClick.GetPersistentTarget(i);
                if(target is MatchSetupGameLink||target is SceneLoadButton||target is CardGameSceneLink)
                    UnityEventTools.RemovePersistentListener(seven.onClick,i);
            }
            UnityEventTools.AddPersistentListener(seven.onClick,link.Open);EditorUtility.SetDirty(seven);
        }
        private static RectTransform Rect(Transform parent,string name,float l,float b,float r,float t)
        {
            var go=new GameObject(name,typeof(RectTransform));go.layer=parent.gameObject.layer;
            var x=(RectTransform)go.transform;x.SetParent(parent,false);x.anchorMin=new Vector2(l,b);x.anchorMax=new Vector2(r,t);
            x.offsetMin=x.offsetMax=Vector2.zero;return x;
        }
        private static Image Panel(Transform parent,string name,float l,float b,float r,float t,Color color)
        {var img=Rect(parent,name,l,b,r,t).gameObject.AddComponent<Image>();img.color=color;img.raycastTarget=false;return img;}
        private static TMP_Text Label(Transform parent,string name,string value,float size,float l,float b,float r,float t,Color? color=null,TMP_FontAsset specific=null)
        {
            var text=Rect(parent,name,l,b,r,t).gameObject.AddComponent<TextMeshProUGUI>();if(specific!=null||font!=null)text.font=specific??font;
            text.text=value;text.fontSize=size;text.enableAutoSizing=true;text.fontSizeMin=10;text.fontSizeMax=size;text.color=color??theme.Text;text.alignment=TextAlignmentOptions.Center;text.raycastTarget=false;return text;
        }
        private static Button Btn(Transform parent,string name,string label,float l,float b,float r,float t,bool primary=false)
        {
            var img=Panel(parent,name,l,b,r,t,Color.white);img.raycastTarget=true;var button=img.gameObject.AddComponent<Button>();button.targetGraphic=img;
            var colors=button.colors;colors.normalColor=primary?theme.Primary:theme.Panel;colors.highlightedColor=theme.Selected;colors.selectedColor=theme.Selected;colors.pressedColor=theme.Selected;colors.disabledColor=theme.Disabled;button.colors=colors;
            Label(img.transform,"Label",label,26,.02f,.02f,.98f,.98f,primary?theme.ButtonText:theme.Text,theme.ButtonFont);return button;
        }
        private static CardHandView Hand(Transform parent,string name,float l,float b,float r,float t,float gap)
        {
            var rect=Rect(parent,name,l,b,r,t);var group=rect.gameObject.AddComponent<HorizontalLayoutGroup>();
            group.childAlignment=TextAnchor.MiddleCenter;group.spacing=gap;group.childControlWidth=group.childControlHeight=true;group.childForceExpandWidth=group.childForceExpandHeight=false;
            var view=rect.gameObject.AddComponent<CardHandView>();Bind(view,("cardPrefab",prefab),("contentRoot",rect),
                ("faceDesign",sourceAppearance!=null?sourceAppearance.FaceDesign:null),("backDesign",sourceAppearance!=null?sourceAppearance.BackDesign:null));return view;
        }
        private static SevenSeatView Seat(Transform parent,string name,float l,float b,float r,float t,bool main,List<Image> panels,List<TMP_Text> labels,List<CardHandView> hands)
        {
            var img=Panel(parent,name,l,b,r,t,theme.Panel);panels.Add(img);var frame=img.gameObject.AddComponent<Outline>();frame.effectDistance=new Vector2(3,-3);frame.enabled=false;
            var icon=Panel(img.transform,"Icon",.02f,.10f,main ? .075f:.22f,.93f,Color.white);
            var n=Label(img.transform,"Name","CPU",30,main ? .085f:.24f,main ? .08f:.60f,main ? .40f:.98f,.95f,null,theme.CharacterNameFont);
            var status=Label(img.transform,"Status","残り",25,main ? .42f:.24f,main ? .08f:.37f,main ? .80f:.98f,main ? .92f:.60f);
            var points=Label(img.transform,"Points","0点",25,main ? .81f:.72f,.03f,.98f,main ? .92f:.36f,null,theme.NumberFont);
            var hand=main?null:Hand(img.transform,"Preview",.24f,.01f,.70f,.35f,2);
            if(hand!=null)hands.Add(hand);labels.Add(n);labels.Add(status);labels.Add(points);
            var v=img.gameObject.AddComponent<SevenSeatView>();Bind(v,("icon",icon),("playerName",n),("status",status),("points",points),("turnFrame",frame),("preview",hand));return v;
        }
        private static void CreateTable(string title)
        {
            var root=new GameObject("Canvas",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));root.layer=5;
            root.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
            var scaler=root.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1920,1080);scaler.matchWidthOrHeight=.5f;
            var ctrl=root.AddComponent<SevenGameController>();var appearance=root.AddComponent<TableAppearanceController>();
            var bg=Panel(root.transform,"BoardBackground",0,0,1,1,theme.Background);
            var panels=new List<Image>();var labels=new List<TMP_Text>();var allCardHands=new List<CardHandView>();
            TMP_Text round=Label(root.transform,"Round","7並べ",35,.02f,.94f,.72f,.992f,null,theme.TitleFont);
            var settings=Btn(root.transform,"Settings","設定",.75f,.94f,.86f,.99f);settings.gameObject.AddComponent<AudioSettingsLauncher>();
            var back=Btn(root.transform,"Back","戻る",.87f,.94f,.98f,.99f);
            var views=new SevenSeatView[5];
            for(int i=1;i<5;i++){float x=.02f+(i-1)*.242f;views[i]=Seat(root.transform,"CPU"+i,x,.816f,x+.234f,.933f,false,panels,labels,allCardHands);}
            var state=Label(root.transform,"State","",30,.02f,.766f,.98f,.81f);
            var board=Rect(root.transform,"SevenBoard",.02f,.285f,.98f,.76f);
            var slots=new Button[52];var cells=new CardHandView[52];var placeholders=new TMP_Text[52];
            for(int suit=0;suit<4;suit++)
            {
                float top=1-suit*.25f,bot=top-.25f;
                var s=CardData.FromId(suit*13);
                labels.Add(Label(board,"Suit"+suit,s.SuitSymbol,44,0,bot,.046f,top,s.IsRed?(Color)new Color32(242,151,132,255):theme.Text));
                for(int rank=0;rank<13;rank++)
                {
                    int id=suit*13+rank;var card=CardData.FromId(id);float x=.05f+rank*.073f;
                    var img=Panel(board,"Slot"+id,x,bot+.009f,x+.070f,top-.009f,new Color32(48,80,66,255));img.raycastTarget=true;
                    var b=img.gameObject.AddComponent<Button>();b.targetGraphic=img;var cb=b.colors;cb.normalColor=Color.white;cb.disabledColor=Color.white;cb.highlightedColor=new Color32(255,255,205,255);cb.selectedColor=cb.highlightedColor;b.colors=cb;slots[id]=b;
                    placeholders[id]=Label(img.transform,"Empty",card.RankLabel+card.SuitSymbol,30,.01f,.14f,.99f,.94f,new Color32(160,188,170,255));
                    cells[id]=Hand(img.transform,"Card",.02f,.12f,.98f,.99f,0);allCardHands.Add(cells[id]);
                    Label(img.transform,"Coordinate",card.RankLabel+card.SuitSymbol,17,.02f,0,.98f,.15f,theme.Text);
                }
            }
            var message=Label(root.transform,"Message","対戦準備",25,.02f,.245f,.98f,.285f);
            views[0]=Seat(root.transform,"Player",.02f,.188f,.98f,.243f,true,panels,labels,allCardHands);
            var human=Hand(root.transform,"PlayerHand",.025f,.071f,.975f,.185f,3);allCardHands.Add(human);
            var play=Btn(root.transform,"Play","出す",.02f,.009f,.21f,.065f,true);
            var pass=Btn(root.transform,"Pass","パス",.22f,.009f,.38f,.065f);
            var sort=Btn(root.transform,"Sort","並び替え",.39f,.009f,.54f,.065f);
            var hint=Btn(root.transform,"Hint","候補選択",.55f,.009f,.72f,.065f);
            var all=Btn(root.transform,"AllHands","全員手札 OFF",.73f,.009f,.86f,.065f);all.gameObject.SetActive(false);
            var next=Btn(root.transform,"Next","次の局",.87f,.009f,.98f,.065f,true);next.gameObject.SetActive(false);
            AbilityCutinPlayer cutin=null;
            if(sourceCutin!=null)cutin=Object.Instantiate(sourceCutin,root.transform,false);
            EventSystem es=sourceEvent!=null?Object.Instantiate(sourceEvent):new GameObject("EventSystem",typeof(EventSystem),typeof(InControlMenuInput)).GetComponent<EventSystem>();
            if(es.gameObject.scene!=root.scene)SceneManager.MoveGameObjectToScene(es.gameObject,root.scene);es.name="EventSystem";es.firstSelectedGameObject=back.gameObject;
            Bind(ctrl,("humanHand",human),("roundText",round),("stateText",state),("messageText",message),("play",play),("pass",pass),("sort",sort),("hint",hint),("allHands",all),("next",next),("back",back),("cutinPlayer",cutin));
            ArrayBind(ctrl,"seats",views);ArrayBind(ctrl,"boardHands",cells);ArrayBind(ctrl,"boardSlots",slots);ArrayBind(ctrl,"placeholders",placeholders);
            var so=new SerializedObject(ctrl);so.FindProperty("titleScenePath").stringValue=title??"Assets/Scenes/Title.unity";
            if(sourceAppearance!=null)
            {
                // 既存の報酬ポリシーを設定済みなら同じアセットを使う。
                var sourceController=Components<Game.Daifugo.DaifugoGameController>(sourceAppearance.gameObject.scene).FirstOrDefault();
                if(sourceController!=null)so.FindProperty("rewardPolicy").objectReferenceValue=new SerializedObject(sourceController).FindProperty("rewardPolicy")?.objectReferenceValue;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            labels.Add(round);labels.Add(state);labels.Add(message);
            var catalog=sourceAppearance!=null?new SerializedObject(sourceAppearance).FindProperty("progressionCatalog")?.objectReferenceValue:null;
            Bind(appearance,("boardBackground",bg),("faceDesign",sourceAppearance!=null?sourceAppearance.FaceDesign:null),("backDesign",sourceAppearance!=null?sourceAppearance.BackDesign:null),("boardDesign",sourceAppearance!=null?sourceAppearance.BoardDesign:null),("progressionCatalog",catalog));
            ArrayBind(appearance,"hands",allCardHands);ArrayBind(appearance,"playerPanels",panels);ArrayBind(appearance,"boardLabels",labels);
            foreach(var b in root.GetComponentsInChildren<Button>(true))if(!slots.Contains(b))UIButtonSound.Attach(b);
            if(!ctrl.IsConfigured)throw new InvalidOperationException("7並べUIの参照登録に失敗しました。");
        }
        private static void Bind(Component c,params (string name,Object value)[] refs)
        {var so=new SerializedObject(c);foreach(var r in refs)so.FindProperty(r.name).objectReferenceValue=r.value;so.ApplyModifiedPropertiesWithoutUndo();}
        private static void ArrayBind<T>(Component c,string name,IList<T> items) where T:Object
        {var so=new SerializedObject(c);var p=so.FindProperty(name);p.arraySize=items.Count;for(int i=0;i<items.Count;i++)p.GetArrayElementAtIndex(i).objectReferenceValue=items[i];so.ApplyModifiedPropertiesWithoutUndo();}
    }
}
#endif
