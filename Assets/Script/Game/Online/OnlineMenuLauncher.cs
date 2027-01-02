using System.Linq;
using Framework.UI;
using Framework.SceneManagement;
using Framework.Achievements;
using Game.Characters;
using Framework.Network.Integrations.Mirror;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Online
{
    /// <summary>既存タイトルのOnlineボタンに付ける。オフラインのシーン遷移には影響しない。</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(Button))]
    public sealed class OnlineMenuLauncher : MonoBehaviour
    {
        [SerializeField] private FriendNetworkManager manager;
        [SerializeField] private UIThemeSettings theme;
        [SerializeField] private CharacterCatalog characterCatalog;
        [SerializeField] private TMP_FontAsset fallbackFont;
        [Header("オンライン対戦シーン")]
        [SerializeField] private SceneField pokerScene = new SceneField();
        [SerializeField] private SceneField daifugoScene = new SceneField(), sevenScene = new SceneField(), blackjackScene = new SceneField(), sevenBridgeScene = new SceneField(), snackScene = new SceneField();
        private Button button;

        private void OnEnable()
        {
            button = GetComponent<Button>();
            button.onClick.AddListener(Open);
        }

        private void OnDisable()
        {
            if (button != null) button.onClick.RemoveListener(Open);
        }

        /// <summary>既存Canvasにオンラインメニューを重ねる。</summary>
        public void Open() => TryOpen();

        /// <summary>タイトルの有効なCanvasと通信Managerが揃った場合だけ開く。</summary>
        internal bool TryOpen()
        {
            var canvas = GetComponentInParent<Canvas>();
            var network = global::Mirror.NetworkManager.singleton as FriendNetworkManager;
            if (network == null) network = manager;
            if (canvas == null || !canvas.isActiveAndEnabled)
                canvas = FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                    .FirstOrDefault(c => c.gameObject.scene == gameObject.scene && c.isRootCanvas && c.isActiveAndEnabled);
            if (canvas == null || network == null) return false;
            var label = GetComponentInChildren<TMP_Text>(true);
            var catalog=characterCatalog != null ? characterCatalog : AchievementService.Catalog?.Characters;
            OnlineMatchFlow.Configure(network,catalog,gameObject.scene.path,
                pokerScene!=null&&pokerScene.IsAssigned?pokerScene.ScenePath:"Assets/Scenes/Poker.unity");
            var flow=OnlineMatchFlow.For(network);
            void Register(LobbyGameKind kind,SceneField field)=>flow.SetGameScene(kind,field!=null&&field.IsAssigned?field.ScenePath:"Assets/Scenes/"+kind+".unity");
            Register(LobbyGameKind.Daifugo,daifugoScene);Register(LobbyGameKind.Seven,sevenScene);Register(LobbyGameKind.Blackjack,blackjackScene);
            Register(LobbyGameKind.SevenBridge,sevenBridgeScene);Register(LobbyGameKind.Snack,snackScene);
            OnlineLobbyMenu.Open(canvas.rootCanvas, network, theme, fallbackFont != null ? fallbackFont : label != null ? label.font : null,catalog);
            return true;
        }
    }
}
