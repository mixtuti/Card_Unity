#if UNITY_EDITOR
using System.Linq;
using Framework.Network.Integrations.Mirror;
using Framework.UI;
using Game.Online;
using kcp2k;
using Mirror;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Game.EditorTools
{
    /// <summary>既存タイトルのオンラインボタンだけを接続し、通信Managerを生成する。</summary>
    public static class OnlineSetupEditor
    {
        private const string Menu = "Tools/Card Games/Online/";
        private const string ThemePath = "Assets/Data/UIThemeSettings.asset";

        [MenuItem(Menu + "1. Setup Online Button")]
        public static void Setup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var selected = Selection.activeGameObject;
            var button = selected != null ? selected.GetComponent<Button>() : null;
            var canvas = selected != null ? selected.GetComponentInParent<Canvas>() : null;
            if (button == null || button.gameObject.name != "Online")
            {
                var matches = canvas == null ? new Button[0] : canvas.GetComponentsInChildren<Button>(true)
                    .Where(b => b.gameObject.name == "Online" && b.gameObject.activeInHierarchy).ToArray();
                if (matches.Length == 1) button = matches[0];
                else { Debug.LogError("タイトルCanvas、またはOnlineボタンを選択してください。"); return; }
            }
            if (canvas == null || !button.gameObject.activeInHierarchy)
            { Debug.LogError("有効なタイトルのOnlineボタンを選択してください。"); return; }
            var scene = button.gameObject.scene;
            var allManagers = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<NetworkManager>(true)).ToArray();
            if (allManagers.Length > 1 || (allManagers.Length == 1 && !(allManagers[0] is FriendNetworkManager)))
            { Debug.LogError("別のNetworkManagerが存在します。MirrorのManagerは1個だけにしてください。"); return; }
            if (button.onClick.GetPersistentEventCount() > 0)
            { Debug.LogError("Onlineボタンに既存OnClickがあります。Inspectorで内容を確認してから削除し、再実行してください。"); return; }
            var manager = allManagers.FirstOrDefault() as FriendNetworkManager;
            if (manager != null && (manager.GetComponent<NetworkIdentity>() != null || manager.transform.parent != null || !manager.gameObject.activeInHierarchy || !manager.enabled))
            { Debug.LogError("既存のFriendNetworkManagerは有効なScene RootかつNetworkIdentityなしにしてください。"); return; }
            if (!EditorUtility.DisplayDialog("オンライン接続設定","既存タイトルを保持し、Onlineボタンと通信Managerだけを設定します。","設定","中止")) return;

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Setup online lobby");
            try
            {
                if (manager == null)
                {
                    var go = new GameObject("CardGameNetworkManager");
                    Undo.RegisterCreatedObjectUndo(go,"Create network manager");
                    if (go.scene != scene) UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go,scene);
                    Undo.AddComponent<KcpTransport>(go);
                    manager=Undo.AddComponent<FriendNetworkManager>(go);
                    Undo.RecordObject(manager,"Configure network");
                    manager.transport=go.GetComponent<KcpTransport>();
                    manager.autoCreatePlayer=false;
                    manager.playerPrefab=null;
                    manager.onlineScene="";
                    manager.offlineScene="";
                    manager.maxConnections=5;
                    manager.networkAddress="localhost";
                    manager.runInBackground=true;
                    manager.dontDestroyOnLoad=true;
                }
                var kcp=manager.GetComponent<KcpTransport>();
                if (manager.transport != kcp || kcp == null || !kcp.enabled || manager.autoCreatePlayer ||
                    !string.IsNullOrEmpty(manager.onlineScene) || !string.IsNullOrEmpty(manager.offlineScene))
                    throw new System.InvalidOperationException("既存ManagerのTransport、Auto Create Player、Scene欄を確認してください。");

                var launcher=button.GetComponent<OnlineMenuLauncher>();
                if(launcher==null) launcher=Undo.AddComponent<OnlineMenuLauncher>(button.gameObject);
                Undo.RecordObject(launcher,"Connect online button");
                var so=new SerializedObject(launcher);
                so.FindProperty("manager").objectReferenceValue=manager;
                var label=button.GetComponentInChildren<TMP_Text>(true);
                var theme=AssetDatabase.LoadAssetAtPath<UIThemeSettings>(ThemePath);
                so.FindProperty("theme").objectReferenceValue=theme;
                if(label!=null) so.FindProperty("fallbackFont").objectReferenceValue=label.font;
                so.ApplyModifiedProperties();
                Undo.RecordObject(button,"Enable online button");
                button.interactable=true;
                if(label!=null)
                { Undo.RecordObject(label,"Online label"); label.text="オンライン"; }
                PrefabUtility.RecordPrefabInstancePropertyModifications(button);
                PrefabUtility.RecordPrefabInstancePropertyModifications(launcher);
                if(label!=null) PrefabUtility.RecordPrefabInstancePropertyModifications(label);
                EditorSceneManager.MarkSceneDirty(scene);
                Undo.CollapseUndoOperations(group);
                Selection.activeGameObject=manager.gameObject;
                Debug.Log("Online Setup: PASS / KCP UDP "+kcp.Port+" / 最大 "+manager.maxConnections+" 人。シーンを保存してください。",manager);
            }
            catch(System.Exception e)
            { Undo.RevertAllDownToGroup(group); Debug.LogException(e); }
        }

        /// <summary>表示名の検証だけを行う。通信やセーブは開始しない。</summary>
        [MenuItem(Menu + "2. Test Lobby Validation (No Save)")]
        public static void Test()
        {
            bool ok = FriendNetworkManager.TryName("  天禄  ",out string name) && name=="天禄" &&
                !FriendNetworkManager.TryName("",out _) && !FriendNetworkManager.TryName("<b>test",out _) &&
                !FriendNetworkManager.TryName("test\nname",out _) &&
                !FriendNetworkManager.TryName(new string('x',21),out _) &&
                FriendNetworkManager.TryName("友達🐾",out _);
            if(!ok) throw new System.InvalidOperationException("Online Lobby Validation: FAIL");
            Debug.Log("Online Lobby Validation: PASS (No Save)");
        }
    }
}
#endif
