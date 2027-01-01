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
using Game.SevenBridge;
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
    /// <summary>既存の卓からデザインを取得してセブンブリッジだけを生成。既存ゲームの卓を変更しない。</summary>
    public static class SevenBridgeSceneGenerator
    {
        private const string BridgePath="Assets/Scenes/SevenBridge.unity";
        private const string SelectionPath="Assets/Scenes/GameSelection.unity";
        private static CardView prefab;
        private static TableAppearanceController sourceAppearance;
        private static UIThemeSettings theme;
        private static TMP_FontAsset font;
        private static EventSystem sourceEvent;

        

        [MenuItem("Tools/Card Games/Seven Bridge/Setup All")]
        public static void SetupAll()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            string setupPath=FindScene("MatchSetup"),sourcePath=FindScene("Blackjack")??FindScene("Seven")??FindScene("Daifugo")??FindScene("Poker");
            if(setupPath==null||sourcePath==null||AssetDatabase.LoadAssetAtPath<SceneAsset>(SelectionPath)==null)
            {Debug.LogError("MatchSetup、GameSelection、既存の7並べ、大富豪またはポーカーシーンが必要です。");return;}
            if(!EditorUtility.DisplayDialog("セブンブリッジ Setup All","未作成のセブンブリッジシーンを生成し、既存ゲーム選択へセブンブリッジを追加します。既存卓は変更しません。","実行","キャンセル"))return;
            var previous=SceneManager.GetActiveScene();
            Scene source=SceneManager.GetSceneByPath(sourcePath);bool opened=!source.isLoaded;
            try
            {
                if(opened)source=EditorSceneManager.OpenScene(sourcePath,OpenSceneMode.Additive);
                sourceAppearance=Components<TableAppearanceController>(source).FirstOrDefault();
                sourceEvent=Components<EventSystem>(source).FirstOrDefault();

                prefab=Components<CardHandView>(source).Select(h=>new SerializedObject(h).FindProperty("cardPrefab").objectReferenceValue as CardView).FirstOrDefault(x=>x!=null);
                if(prefab==null)throw new InvalidOperationException("既存卓からCardView Prefabを取得できません。");
                theme=AssetDatabase.LoadAssetAtPath<UIThemeSettings>("Assets/Data/UIThemeSettings.asset");
                if(theme==null)theme=ScriptableObject.CreateInstance<UIThemeSettings>();
                font=theme.DefaultFont??Components<TMP_Text>(source).FirstOrDefault(x=>x.font!=null)?.font;
                if(AssetDatabase.LoadAssetAtPath<SceneAsset>(BridgePath)==null)
                {
                    var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
                    SceneManager.SetActiveScene(scene);
                    try { CreateTable(FindScene("Title"));if(!EditorSceneManager.SaveScene(scene,BridgePath))throw new InvalidOperationException("セブンブリッジシーンの保存に失敗"); }
                    finally { EditorSceneManager.CloseScene(scene,true); }
                }
                else Debug.Log("既存のSevenBridgeシーンを維持します。");
                Edit(setupPath,s=>
                {
                    var controller=Components<MatchSetupController>(s).Single();
                    var so=new SerializedObject(controller);so.FindProperty("sevenBridgeScenePath").stringValue=BridgePath;so.ApplyModifiedPropertiesWithoutUndo();
                });
                Edit(SelectionPath,s=>ConnectSelection(s,setupPath));
                var list=EditorBuildSettings.scenes.ToList();
                foreach(string path in new[]{BridgePath,setupPath,SelectionPath})
                {
                    int i=list.FindIndex(x=>x.path==path);
                    if(i<0) list.Add(new EditorBuildSettingsScene(path,true));else if(!list[i].enabled)list[i]=new EditorBuildSettingsScene(path,true);
                }
                EditorBuildSettings.scenes=list.ToArray();AssetDatabase.SaveAssets();
                Debug.Log("Seven Bridge Setup All: PASS / GameSelection → MatchSetup → SevenBridge");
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
        /// <summary>既存ボタンの外観と接続を維持し、新しいゲームだけを追加する。</summary>
        private static void ConnectSelection(Scene scene,string setup)
        {
            var buttons=Components<Button>(scene).Where(b=>b.gameObject.activeInHierarchy).ToArray();
            bool IsBridge(Button b)=>b.name=="SevenBridge"||b.GetComponentInChildren<TMP_Text>()?.text=="セブンブリッジ";
            var existing=buttons.Where(IsBridge).ToArray();
            if(existing.Length>1)throw new InvalidOperationException("セブンブリッジボタンが複数あります。");
            Button bridge=existing.FirstOrDefault();
            if(bridge==null)
            {
                var games=buttons.Where(b=>b.GetComponent<MatchSetupGameLink>()!=null).ToArray();
                if(games.Length!=4||games.Any(b=>b.transform.parent!=games[0].transform.parent))
                    throw new InvalidOperationException("4ゲームが同じ親に必要です。SevenBridgeボタンを手動追加して再実行することもできます。");
                var parent=(RectTransform)games[0].transform.parent;
                // 実際のRectを親座標で取得し、オフセットや固定アンカーのUIにも対応する。
                Canvas.ForceUpdateCanvases();
                var bounds=games.Select(b=>RectTransformUtility.CalculateRelativeRectTransformBounds(parent,b.transform)).ToArray();
                var total=bounds[0];foreach(var box in bounds.Skip(1))total.Encapsulate(box);
                bool horizontal=bounds.Max(b=>b.center.x)-bounds.Min(b=>b.center.x)>=bounds.Max(b=>b.center.y)-bounds.Min(b=>b.center.y);
                games=horizontal?games.OrderBy(b=>RectTransformUtility.CalculateRelativeRectTransformBounds(parent,b.transform).center.x).ToArray():
                    games.OrderByDescending(b=>RectTransformUtility.CalculateRelativeRectTransformBounds(parent,b.transform).center.y).ToArray();
                bridge=Object.Instantiate(games.Last(),parent,false);bridge.name="SevenBridge";
                Undo.RegisterCreatedObjectUndo(bridge.gameObject,"Add Seven Bridge");
                bridge.onClick=new Button.ButtonClickedEvent();
                bridge.GetComponentInChildren<TMP_Text>().text="セブンブリッジ";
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
            var link=bridge.GetComponent<MatchSetupGameLink>()??Undo.AddComponent<MatchSetupGameLink>(bridge.gameObject);
            var data=new SerializedObject(link);data.FindProperty("game").enumValueIndex=(int)MatchGameKind.SevenBridge;
            data.FindProperty("targetScene").FindPropertyRelative("scenePath").stringValue=setup;data.ApplyModifiedPropertiesWithoutUndo();
            for(int i=bridge.onClick.GetPersistentEventCount()-1;i>=0;i--)
            {
                var target=bridge.onClick.GetPersistentTarget(i);
                if(target is MatchSetupGameLink||target is SceneLoadButton||target is CardGameSceneLink)
                    UnityEventTools.RemovePersistentListener(bridge.onClick,i);
            }
            UnityEventTools.AddPersistentListener(bridge.onClick,link.Open);EditorUtility.SetDirty(bridge);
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
        /// <summary>枠と公開組の横スクロール領域を生成する。</summary>
        private static SevenBridgeSeatView Seat(Transform parent,string name,float l,float b,float r,float t,
            List<Image> panels,List<TMP_Text> labels)
        {
            var img=Panel(parent,name,l,b,r,t,theme.Panel);panels.Add(img);
            var frame=img.gameObject.AddComponent<Outline>();frame.effectDistance=new Vector2(3,-3);frame.enabled=false;
            var icon=Panel(img.transform,"Icon",.015f,.72f,.13f,.98f,Color.white);
            var n=Label(img.transform,"Name","CPU",30,.135f,.75f,.53f,.98f,null,theme.CharacterNameFont);
            var points=Label(img.transform,"Points","0点",26,.81f,.75f,.98f,.98f,null,theme.NumberFont);
            var status=Label(img.transform,"Status","手札7枚",23,.53f,.75f,.81f,.98f);
            labels.Add(n);labels.Add(status);labels.Add(points);
            var viewport=Rect(img.transform,"PublicMelds",.02f,.06f,.98f,.71f);
            var cover=viewport.gameObject.AddComponent<Image>();cover.color=new Color(0,0,0,.08f);
            viewport.gameObject.AddComponent<RectMask2D>();
            var scroll=viewport.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal=true;scroll.vertical=false;scroll.viewport=viewport;
            scroll.movementType=ScrollRect.MovementType.Clamped;
            var content=Rect(viewport,"Content",0,0,0,1);content.pivot=new Vector2(0,.5f);
            var layout=content.gameObject.AddComponent<HorizontalLayoutGroup>();layout.spacing=10;
            layout.childAlignment=TextAnchor.MiddleLeft;layout.childControlWidth=layout.childControlHeight=true;
            layout.childForceExpandWidth=false;layout.childForceExpandHeight=true;
            var fitter=content.gameObject.AddComponent<ContentSizeFitter>();fitter.horizontalFit=ContentSizeFitter.FitMode.PreferredSize;
            scroll.content=content;
            // プレハブではなく非表示のシーンテンプレート。組数に応じて実行時に複製する。
            var template=Panel(img.transform,"MeldTemplate",0,0,0,0,theme.Panel);
            var element=template.gameObject.AddComponent<LayoutElement>();element.preferredWidth=180;
            var button=Btn(template.transform,"Attach","組",0,.72f,1,1,true);
            var cards=Hand(template.transform,"Cards",.02f,.04f,.98f,.69f,3f);
            var meld=template.gameObject.AddComponent<SevenBridgeMeldView>();
            Bind(meld,("cards",cards),("attachButton",button),("label",button.GetComponentInChildren<TMP_Text>()),("layout",element));
            template.gameObject.SetActive(false);
            var v=img.gameObject.AddComponent<SevenBridgeSeatView>();
            Bind(v,("icon",icon),("playerName",n),("status",status),("points",points),("turnFrame",frame),("meldRoot",content),("meldTemplate",meld));
            return v;
        }
        private static void CreateTable(string title)
        {
            var root=new GameObject("Canvas",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));root.layer=5;
            root.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
            var scaler=root.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1920,1080);scaler.matchWidthOrHeight=.5f;
            var ctrl=root.AddComponent<SevenBridgeGameController>();var appearance=root.AddComponent<TableAppearanceController>();
            var bg=Panel(root.transform,"BoardBackground",0,0,1,1,theme.Background);
            var panels=new List<Image>();var labels=new List<TMP_Text>();
            var round=Label(root.transform,"Round","セブンブリッジ",35,.02f,.94f,.72f,.992f,null,theme.TitleFont);
            var settings=Btn(root.transform,"Settings","設定",.75f,.94f,.86f,.99f);settings.gameObject.AddComponent<AudioSettingsLauncher>();
            var back=Btn(root.transform,"Back","戻る",.87f,.94f,.98f,.99f);
            var state=Label(root.transform,"Phase","",29,.02f,.885f,.50f,.935f);
            var message=Label(root.transform,"Message","対戦準備",26,.51f,.885f,.98f,.935f);
            var seats=new SevenBridgeSeatView[SevenBridgeMatch.SeatCount];
            for(int i=0;i<seats.Length;i++)
            {
                int column=i%2,row=i/2;float x=.02f+column*.485f;float top=.875f-row*.235f;
                seats[i]=Seat(root.transform,"Seat"+i,x,top-.225f,x+.475f,top,panels,labels);
            }
            var stock=Label(root.transform,"Stock","山札",30,.02f,.315f,.20f,.39f);
            var discardPanel=Panel(root.transform,"DiscardPanel",.22f,.300f,.42f,.402f,theme.Panel);
            Label(discardPanel.transform,"Label","捨て札",24,0,0,.50f,1);
            var discard=Hand(discardPanel.transform,"Discard",.52f,.04f,.98f,.96f,0);
            var player=Panel(root.transform,"Player",.02f,.095f,.98f,.29f,theme.Panel);panels.Add(player);
            var handText=Label(player.transform,"HandLabel","手札",28,.01f,.78f,.99f,.99f);
            var hand=Hand(player.transform,"Hand",.025f,.09f,.975f,.77f,8);
            Label(root.transform,"Hint","公開後：札を1枚選択して、点灯した組の付け札ボタンを押す",24,.44f,.31f,.98f,.39f);
            var draw=Btn(root.transform,"Draw","山札を引く",.02f,.025f,.20f,.082f,true);
            var meldButton=Btn(root.transform,"Meld","組を公開",.21f,.025f,.39f,.082f,true);
            var drop=Btn(root.transform,"Drop","1枚捨てる",.40f,.025f,.58f,.082f);
            var clear=Btn(root.transform,"Clear","選択解除",.59f,.025f,.75f,.082f);
            var pause=Btn(root.transform,"Pause","一時停止",.02f,.025f,.20f,.082f);
            var step=Btn(root.transform,"Step","1手進める",.21f,.025f,.39f,.082f);
            var speed=Btn(root.transform,"Speed","速度 ×1",.40f,.025f,.58f,.082f);
            var view=Btn(root.transform,"View","視点変更",.59f,.025f,.75f,.082f);
            var next=Btn(root.transform,"Next","次の局",.78f,.025f,.98f,.082f,true);
            foreach(var b in new[]{pause,step,speed,view,next})b.gameObject.SetActive(false);
            EventSystem es=sourceEvent!=null?Object.Instantiate(sourceEvent):new GameObject("EventSystem",typeof(EventSystem),typeof(InControlMenuInput)).GetComponent<EventSystem>();
            if(es.gameObject.scene!=root.scene)SceneManager.MoveGameObjectToScene(es.gameObject,root.scene);
            es.name="EventSystem";es.firstSelectedGameObject=back.gameObject;
            Bind(ctrl,("roundText",round),("phaseText",state),("messageText",message),("stockText",stock),("handText",handText),
                ("hand",hand),("discard",discard),("draw",draw),("meld",meldButton),("drop",drop),("clear",clear),
                ("next",next),("back",back),("pause",pause),("step",step),("speed",speed),("view",view));
            ArrayBind(ctrl,"seats",seats);
            var so=new SerializedObject(ctrl);so.FindProperty("titleScenePath").stringValue=title??"Assets/Scenes/Title.unity";
            if(sourceAppearance!=null)
            {
                var prior=Components<Game.Blackjack.BlackjackGameController>(sourceAppearance.gameObject.scene).FirstOrDefault();
                if(prior!=null)
                {
                    var src=new SerializedObject(prior);
                    so.FindProperty("rewardPolicy").objectReferenceValue=src.FindProperty("rewardPolicy")?.objectReferenceValue;
                    var icon=src.FindProperty("coinRewardMotion")?.FindPropertyRelative("CoinIcon");
                    if(icon!=null)so.FindProperty("coinRewardMotion").FindPropertyRelative("CoinIcon").objectReferenceValue=icon.objectReferenceValue;
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            labels.Add(round);labels.Add(state);labels.Add(message);labels.Add(stock);labels.Add(handText);
            var catalog=sourceAppearance!=null?new SerializedObject(sourceAppearance).FindProperty("progressionCatalog")?.objectReferenceValue:null;
            Bind(appearance,("boardBackground",bg),("faceDesign",sourceAppearance!=null?sourceAppearance.FaceDesign:null),
                ("backDesign",sourceAppearance!=null?sourceAppearance.BackDesign:null),("boardDesign",sourceAppearance!=null?sourceAppearance.BoardDesign:null),
                ("progressionCatalog",catalog));
            ArrayBind(appearance,"hands",new[]{hand,discard});ArrayBind(appearance,"playerPanels",panels);ArrayBind(appearance,"boardLabels",labels);
            foreach(var b in root.GetComponentsInChildren<Button>(true))UIButtonSound.Attach(b);
            if(!ctrl.IsConfigured)throw new InvalidOperationException("セブンブリッジUIの参照登録に失敗しました。");
        }
        private static void Bind(Component c,params (string name,Object value)[] refs)
        {var so=new SerializedObject(c);foreach(var r in refs)so.FindProperty(r.name).objectReferenceValue=r.value;so.ApplyModifiedPropertiesWithoutUndo();}
        private static void ArrayBind<T>(Component c,string name,IList<T> items) where T:Object
        {var so=new SerializedObject(c);var p=so.FindProperty(name);p.arraySize=items.Count;for(int i=0;i<items.Count;i++)p.GetArrayElementAtIndex(i).objectReferenceValue=items[i];so.ApplyModifiedPropertiesWithoutUndo();}
    }
}
#endif
