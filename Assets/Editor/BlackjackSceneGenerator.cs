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
using Game.Blackjack;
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
    /// <summary>既存の卓からデザインを取得してブラックジャックだけを生成。既存ゲームの卓を変更しない。</summary>
    public static class BlackjackSceneGenerator
    {
        private const string BlackjackPath="Assets/Scenes/Blackjack.unity";
        private const string SelectionPath="Assets/Scenes/GameSelection.unity";
        private static CardView prefab;
        private static TableAppearanceController sourceAppearance;
        private static UIThemeSettings theme;
        private static TMP_FontAsset font;
        private static EventSystem sourceEvent;
        private static AbilityCutinPlayer sourceCutin;
        

        [MenuItem("Tools/Card Games/Blackjack/Setup All")]
        public static void SetupAll()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            string setupPath=FindScene("MatchSetup"),sourcePath=FindScene("Seven")??FindScene("Daifugo")??FindScene("Poker");
            if(setupPath==null||sourcePath==null||AssetDatabase.LoadAssetAtPath<SceneAsset>(SelectionPath)==null)
            {Debug.LogError("MatchSetup、GameSelection、既存の7並べ、大富豪またはポーカーシーンが必要です。");return;}
            if(!EditorUtility.DisplayDialog("ブラックジャック Setup All","未作成のブラックジャックシーンを生成し、既存ゲーム選択へブラックジャックを追加します。既存卓は変更しません。","実行","キャンセル"))return;
            var previous=SceneManager.GetActiveScene();
            Scene source=SceneManager.GetSceneByPath(sourcePath);bool opened=!source.isLoaded;
            try
            {
                if(opened)source=EditorSceneManager.OpenScene(sourcePath,OpenSceneMode.Additive);
                sourceAppearance=Components<TableAppearanceController>(source).FirstOrDefault();
                sourceEvent=Components<EventSystem>(source).FirstOrDefault();
                sourceCutin=Components<AbilityCutinPlayer>(source).FirstOrDefault(ValidCutin);
                prefab=Components<CardHandView>(source).Select(h=>new SerializedObject(h).FindProperty("cardPrefab").objectReferenceValue as CardView).FirstOrDefault(x=>x!=null);
                if(prefab==null)throw new InvalidOperationException("既存卓からCardView Prefabを取得できません。");
                theme=AssetDatabase.LoadAssetAtPath<UIThemeSettings>("Assets/Data/UIThemeSettings.asset");
                if(theme==null)theme=ScriptableObject.CreateInstance<UIThemeSettings>();
                font=theme.DefaultFont??Components<TMP_Text>(source).FirstOrDefault(x=>x.font!=null)?.font;
                if(AssetDatabase.LoadAssetAtPath<SceneAsset>(BlackjackPath)==null)
                {
                    var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
                    SceneManager.SetActiveScene(scene);
                    try { CreateTable(FindScene("Title"));if(!EditorSceneManager.SaveScene(scene,BlackjackPath))throw new InvalidOperationException("ブラックジャックシーンの保存に失敗"); }
                    finally { EditorSceneManager.CloseScene(scene,true); }
                }
                else Debug.Log("既存のBlackjackシーンを維持します。");
                Edit(setupPath,s=>
                {
                    var controller=Components<MatchSetupController>(s).Single();
                    var so=new SerializedObject(controller);so.FindProperty("blackjackScenePath").stringValue=BlackjackPath;so.ApplyModifiedPropertiesWithoutUndo();
                });
                Edit(SelectionPath,s=>ConnectSelection(s,setupPath));
                var list=EditorBuildSettings.scenes.ToList();
                foreach(string path in new[]{BlackjackPath,setupPath,SelectionPath})
                {
                    int i=list.FindIndex(x=>x.path==path);
                    if(i<0) list.Add(new EditorBuildSettingsScene(path,true));else if(!list[i].enabled)list[i]=new EditorBuildSettingsScene(path,true);
                }
                EditorBuildSettings.scenes=list.ToArray();AssetDatabase.SaveAssets();
                Debug.Log("Blackjack Setup All: PASS / GameSelection → MatchSetup → Blackjack");
            }
            catch(Exception e){Debug.LogException(e);}
            finally
            {
                if(previous.IsValid()&&previous.isLoaded)SceneManager.SetActiveScene(previous);
                if(opened&&source.IsValid()&&source.isLoaded)EditorSceneManager.CloseScene(source,true);
                if(theme!=null&&!AssetDatabase.Contains(theme))Object.DestroyImmediate(theme);
            }
        }
        /// <summary>既存卓を再生成せず、共通の能力カットインをBJのCanvasに追加する。</summary>
        [MenuItem("Tools/Card Games/Blackjack/Attach Existing Cutin")]
        public static void AttachExistingCutin()=>ApplyPresentationUpgrade();

        /// <summary>ポーカー優先で実際に使われている共通カットインをコピーする。BJ卓の再生成はしない。</summary>
        [MenuItem("Tools/Card Games/Blackjack/Apply Presentation Upgrade")]
        public static void ApplyPresentationUpgrade()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            string path=FindScene("Blackjack");
            if(path==null){Debug.LogWarning("Blackjackシーンを先に作成してください。");return;}
            bool configured=false;
            try
            {
                Edit(path,scene=>
                {
                    var controller=Components<BlackjackGameController>(scene).Single();
                    var data=new SerializedObject(controller);var prop=data.FindProperty("cutinPlayer");
                    var existing=prop.objectReferenceValue as AbilityCutinPlayer;
                    if(!ValidCutin(existing))existing=Components<AbilityCutinPlayer>(scene).FirstOrDefault(ValidCutin);
                    if(existing!=null)
                    {
                        Undo.RecordObject(existing.gameObject,"Enable BJ Cutin");
                        existing.gameObject.SetActive(true);existing.enabled=true;
                        prop.objectReferenceValue=existing;data.ApplyModifiedProperties();configured=true;return;
                    }
                    foreach(string sourcePath in new[]{"Poker","Daifugo","Seven"}.Select(FindScene).Where(x=>x!=null&&x!=path))
                    {
                        Scene src=SceneManager.GetSceneByPath(sourcePath);bool opened=!src.isLoaded;
                        try
                        {
                            if(opened)src=EditorSceneManager.OpenScene(sourcePath,OpenSceneMode.Additive);
                            var source=Components<AbilityCutinPlayer>(src).FirstOrDefault(ValidCutin);
                            if(source==null)continue;
                            // 内部参照はInstantiateで複製先に再マップされ、既存アイコン・フォント・色設定を維持。
                            var clone=Object.Instantiate(source,controller.transform,false);
                            clone.name="AbilityCutin";clone.gameObject.SetActive(true);clone.enabled=true;
                            clone.transform.SetAsLastSibling();
                            Undo.RegisterCreatedObjectUndo(clone.gameObject,"Attach Blackjack Cutin");
                            if(!ValidCutin(clone)){Object.DestroyImmediate(clone.gameObject);continue;}
                            prop.objectReferenceValue=clone;data.ApplyModifiedProperties();configured=true;
                            Debug.Log("BJ: 共通カットインを "+sourcePath+" から複製しました。",controller);break;
                        }
                        finally{if(opened&&src.IsValid()&&src.isLoaded)EditorSceneManager.CloseScene(src,true);}
                    }
                });
                if(configured)Debug.Log("Blackjack Presentation Upgrade: PASS / 現在の卓を維持");
                else Debug.LogError("既存卓に有効なAbilityCutinPlayerがありません。ポーカーのSetup Ability Cutin後に再実行してください。");
            }
            catch(Exception e){Debug.LogException(e);}
        }

        private static bool ValidCutin(AbilityCutinPlayer player)
        {
            if(player==null)return false;
            var data=new SerializedObject(player);
            var overlay=data.FindProperty("overlay")?.objectReferenceValue as CanvasGroup;
            var banner=data.FindProperty("banner")?.objectReferenceValue as RectTransform;
            var title=data.FindProperty("titleText")?.objectReferenceValue as TMP_Text;
            return overlay!=null&&overlay.gameObject!=player.gameObject&&overlay.transform.IsChildOf(player.transform)&&
                banner!=null&&banner.IsChildOf(player.transform)&&title!=null&&title.transform.IsChildOf(player.transform);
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
        /// <summary>既存の3ゲームのボタンを保持し、BJ用リンクを1件だけ追加する。</summary>
        private static void ConnectSelection(Scene scene,string setup)
        {
            var buttons=Components<Button>(scene).Where(b=>b.gameObject.activeInHierarchy).ToArray();
            var existing=buttons.Where(b=>string.Equals(b.name,"Blackjack",StringComparison.OrdinalIgnoreCase)||b.name=="BJ"||
                b.GetComponentInChildren<TMP_Text>()?.text=="ブラックジャック").ToArray();
            if(existing.Length>1)throw new InvalidOperationException("BJボタンが複数あります。");
            Button bj=existing.FirstOrDefault();
            if(bj==null)
            {
                var names=new[]{"Poker","Daifugo","Seven"};
                var captions=new[]{"ポーカー","大富豪","7並べ"};
                var games=Enumerable.Range(0,3).Select(i=>buttons.Single(b=>b.name==names[i]||
                    b.GetComponentInChildren<TMP_Text>()?.text==captions[i])).ToArray();
                var parent=games[0].transform.parent;
                if(games.Any(b=>b.transform.parent!=parent))
                    throw new InvalidOperationException("3ゲームの親が異なります。Blackjackボタンを手動で作成してから再実行してください。");
                bj=Object.Instantiate(games[2],parent,false);bj.name="Blackjack";
                Undo.RegisterCreatedObjectUndo(bj.gameObject,"Add Blackjack");
                bj.onClick=new Button.ButtonClickedEvent();
                bj.GetComponentInChildren<TMP_Text>().text="ブラックジャック";
                bj.transform.SetSiblingIndex(games[2].transform.GetSiblingIndex()+1);
                if(parent.GetComponent<LayoutGroup>()==null)
                {
                    // 既存3ゲームを並べた領域の中だけ4分割する。背景・フォント・画像は維持。
                    var original=games.Select(b=>(RectTransform)b.transform).ToArray();
                    float left=original.Min(r=>r.anchorMin.x),right=original.Max(r=>r.anchorMax.x);
                    float bottom=original.Min(r=>r.anchorMin.y),top=original.Max(r=>r.anchorMax.y);
                    bool horizontal=original.Max(r=>r.anchoredPosition.x)-original.Min(r=>r.anchoredPosition.x)>0.01f ||
                        original.Max(r=>r.anchorMin.x)-original.Min(r=>r.anchorMin.x)>0.01f;
                    var rects=original.Concat(new[]{(RectTransform)bj.transform}).ToArray();
                    for(int i=0;i<rects.Length;i++)
                    {
                        var r=rects[i];Undo.RecordObject(r,"Fit game buttons");
                        if(horizontal)
                        {
                            float w=(right-left)/4f;
                            r.anchorMin=new Vector2(left+i*w+.004f,bottom);r.anchorMax=new Vector2(left+(i+1)*w-.004f,top);
                        }
                        else
                        {
                            float h=(top-bottom)/4f;
                            r.anchorMin=new Vector2(left,top-(i+1)*h+.004f);r.anchorMax=new Vector2(right,top-i*h-.004f);
                        }
                        r.offsetMin=r.offsetMax=Vector2.zero;
                    }
                }
            }
            var link=bj.GetComponent<MatchSetupGameLink>()??Undo.AddComponent<MatchSetupGameLink>(bj.gameObject);
            var data=new SerializedObject(link);data.FindProperty("game").enumValueIndex=(int)MatchGameKind.Blackjack;
            data.FindProperty("targetScene").FindPropertyRelative("scenePath").stringValue=setup;data.ApplyModifiedPropertiesWithoutUndo();
            for(int i=bj.onClick.GetPersistentEventCount()-1;i>=0;i--)
            {
                var target=bj.onClick.GetPersistentTarget(i);
                if(target is MatchSetupGameLink||target is SceneLoadButton||target is CardGameSceneLink)
                    UnityEventTools.RemovePersistentListener(bj.onClick,i);
            }
            UnityEventTools.AddPersistentListener(bj.onClick,link.Open);EditorUtility.SetDirty(bj);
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
        /// <summary>席の枠・アイコン・得点・カードを既存デザインで生成する。</summary>
        private static BlackjackSeatView Seat(Transform parent,string name,float l,float b,float r,float t,bool main,
            List<Image> panels,List<TMP_Text> labels,List<CardHandView> hands)
        {
            var img=Panel(parent,name,l,b,r,t,theme.Panel);panels.Add(img);
            var frame=img.gameObject.AddComponent<Outline>();frame.effectDistance=new Vector2(3,-3);frame.enabled=false;
            var icon=Panel(img.transform,"Icon",.015f,main ? .28f : .75f,main ? .08f : .13f,.98f,Color.white);
            var n=Label(img.transform,"Name","CPU",30,main ? .085f : .14f,main ? .60f : .76f,main ? .26f : .73f,.98f,null,theme.CharacterNameFont);
            var points=Label(img.transform,"Points","60点",26,main ? .085f : .74f,main ? .35f : .76f,main ? .26f : .99f,main ? .59f : .98f,null,theme.NumberFont);
            var status=Label(img.transform,"Status","",29,.02f,.025f,main ? .27f : .98f,main ? .30f : .16f);
            var hand=Hand(img.transform,"Hand",main ? .285f : .025f,main ? .05f : .17f,.975f,main ? .95f : .74f,5f);
            hands.Add(hand);labels.Add(n);labels.Add(status);labels.Add(points);
            var v=img.gameObject.AddComponent<BlackjackSeatView>();
            Bind(v,("icon",icon),("playerName",n),("status",status),("points",points),("turnFrame",frame),("hand",hand));return v;
        }
        private static void CreateTable(string title)
        {
            var root=new GameObject("Canvas",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));root.layer=5;
            root.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
            var scaler=root.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1920,1080);scaler.matchWidthOrHeight=.5f;
            var ctrl=root.AddComponent<BlackjackGameController>();var appearance=root.AddComponent<TableAppearanceController>();
            var bg=Panel(root.transform,"BoardBackground",0,0,1,1,theme.Background);
            var panels=new List<Image>();var labels=new List<TMP_Text>();var hands=new List<CardHandView>();
            var round=Label(root.transform,"Round","BLACK JACK",35,.02f,.94f,.72f,.992f,null,theme.TitleFont);
            var settings=Btn(root.transform,"Settings","設定",.75f,.94f,.86f,.99f);settings.gameObject.AddComponent<AudioSettingsLauncher>();
            var back=Btn(root.transform,"Back","戻る",.87f,.94f,.98f,.99f);
            var state=Label(root.transform,"Phase","",27,.02f,.892f,.50f,.938f);
            var message=Label(root.transform,"Message","対戦準備",25,.51f,.892f,.84f,.938f);
            var deck=Panel(root.transform,"Deck",.85f,.892f,.98f,.938f,theme.Panel);
            Label(deck.transform,"Label","山札",25,0,0,1,1);
            var seats=new BlackjackSeatView[BlackjackMatch.SeatCount];
            for(int i=1;i<5;i++)
            {
                int column=(i-1)%2,row=(i-1)/2;float x=.02f+column*.485f;
                float top=.88f-row*.294f;
                seats[i]=Seat(root.transform,"CPU"+i,x,top-.282f,x+.475f,top,false,panels,labels,hands);
            }
            seats[0]=Seat(root.transform,"Player",.02f,.098f,.98f,.28f,true,panels,labels,hands);
            var bets=new Button[3];
            for(int i=0;i<3;i++)bets[i]=Btn(root.transform,"Bet"+i,"賭け "+(2+2*i),.02f+i*.20f,.025f,.21f+i*.20f,.084f,true);
            var hit=Btn(root.transform,"Hit","HIT",.02f,.025f,.30f,.084f,true);
            var stand=Btn(root.transform,"Stand","STAND",.32f,.025f,.60f,.084f);
            var pause=Btn(root.transform,"Pause","一時停止",.02f,.025f,.17f,.084f);
            var step=Btn(root.transform,"Step","1手進める",.18f,.025f,.33f,.084f);
            var speed=Btn(root.transform,"Speed","速度 ×1",.34f,.025f,.49f,.084f);
            var view=Btn(root.transform,"View","視点変更",.50f,.025f,.65f,.084f);
            var next=Btn(root.transform,"Next","次の局",.78f,.025f,.98f,.084f,true);
            foreach(var b in bets.Concat(new[]{hit,stand,pause,step,speed,view,next}))b.gameObject.SetActive(false);
            EventSystem es=sourceEvent!=null?Object.Instantiate(sourceEvent):new GameObject("EventSystem",typeof(EventSystem),typeof(InControlMenuInput)).GetComponent<EventSystem>();
            if(es.gameObject.scene!=root.scene)SceneManager.MoveGameObjectToScene(es.gameObject,root.scene);
            es.name="EventSystem";es.firstSelectedGameObject=back.gameObject;
            Bind(ctrl,("roundText",round),("phaseText",state),("messageText",message),("deckOrigin",deck.rectTransform),
                ("hit",hit),("stand",stand),("next",next),("back",back),("pause",pause),("step",step),("speed",speed),("view",view));
            ArrayBind(ctrl,"seats",seats);ArrayBind(ctrl,"bets",bets);
            var so=new SerializedObject(ctrl);so.FindProperty("titleScenePath").stringValue=title??"Assets/Scenes/Title.unity";
            if(sourceCutin!=null)so.FindProperty("cutinPlayer").objectReferenceValue=Object.Instantiate(sourceCutin,root.transform,false);
            if(sourceAppearance!=null)
            {
                // 既存ゲームの報酬ポリシーとコインSpriteを継承する。
                var prior=Components<Game.Seven.SevenGameController>(sourceAppearance.gameObject.scene).FirstOrDefault();
                if(prior!=null)
                {
                    var priorSo=new SerializedObject(prior);
                    so.FindProperty("rewardPolicy").objectReferenceValue=priorSo.FindProperty("rewardPolicy")?.objectReferenceValue;
                    var old=priorSo.FindProperty("coinRewardMotion");var current=so.FindProperty("coinRewardMotion");
                    if(old!=null&&current!=null)
                    {
                        var icon=old.FindPropertyRelative("CoinIcon");
                        if(icon!=null)current.FindPropertyRelative("CoinIcon").objectReferenceValue=icon.objectReferenceValue;
                    }
                }
                else
                {
                    var priorDf=Components<Game.Daifugo.DaifugoGameController>(sourceAppearance.gameObject.scene).FirstOrDefault();
                    if(priorDf!=null)so.FindProperty("rewardPolicy").objectReferenceValue=new SerializedObject(priorDf).FindProperty("rewardPolicy")?.objectReferenceValue;
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            labels.Add(round);labels.Add(state);labels.Add(message);
            var catalog=sourceAppearance!=null?new SerializedObject(sourceAppearance).FindProperty("progressionCatalog")?.objectReferenceValue:null;
            Bind(appearance,("boardBackground",bg),("faceDesign",sourceAppearance!=null?sourceAppearance.FaceDesign:null),
                ("backDesign",sourceAppearance!=null?sourceAppearance.BackDesign:null),("boardDesign",sourceAppearance!=null?sourceAppearance.BoardDesign:null),
                ("progressionCatalog",catalog));
            ArrayBind(appearance,"hands",hands);ArrayBind(appearance,"playerPanels",panels);ArrayBind(appearance,"boardLabels",labels);
            foreach(var b in root.GetComponentsInChildren<Button>(true))UIButtonSound.Attach(b);
            if(!ctrl.IsConfigured)throw new InvalidOperationException("BJ UIの参照登録に失敗しました。");
        }
        private static void Bind(Component c,params (string name,Object value)[] refs)
        {var so=new SerializedObject(c);foreach(var r in refs)so.FindProperty(r.name).objectReferenceValue=r.value;so.ApplyModifiedPropertiesWithoutUndo();}
        private static void ArrayBind<T>(Component c,string name,IList<T> items) where T:Object
        {var so=new SerializedObject(c);var p=so.FindProperty(name);p.arraySize=items.Count;for(int i=0;i<items.Count;i++)p.GetArrayElementAtIndex(i).objectReferenceValue=items[i];so.ApplyModifiedPropertiesWithoutUndo();}
    }
}
#endif
