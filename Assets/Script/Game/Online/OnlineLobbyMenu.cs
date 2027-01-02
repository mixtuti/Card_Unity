using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Framework.Match;
using Game.Characters;
using Framework.Customization;
using Framework.Network.Integrations.Mirror;
using Framework.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.Online
{
    /// <summary>友人用接続テストUI。既存のCanvas・EventSystem・フォントを利用する。</summary>
    public sealed partial class OnlineLobbyMenu : MonoBehaviour
    {
        // 取得済みコイン等の保存と切り離した接続履歴。
        private const string SettingsFile = "online-connection.es3";
        private readonly List<Selectable> suspended = new List<Selectable>();
        private FriendNetworkManager network;
        private Canvas canvas;
        private TMP_FontAsset font;
        private UIThemeSettings theme;
        private GameObject previousFocus;
        private TMP_InputField nameInput, addressInput, portInput;
        private TMP_Text status, roster, readyLabel, addressHint;
        private Button host, join, leave, ready, ping, close;
        private bool closed, savedThisSession;
        private string localAddresses;
        private string validationMessage = "";
        private float nextRefresh;
        private Color Background => theme != null ? theme.Background : new Color32(28,50,40,255);
        private Color Panel => theme != null ? theme.Panel : new Color32(48,75,60,255);
        private Color Primary => theme != null ? theme.Primary : new Color32(216,183,117,255);
        private Color TextColor => theme != null ? theme.Text : new Color32(243,221,176,255);
        private Color ButtonText => new Color32(25,34,29,255);

        public static void Open(Canvas canvas, FriendNetworkManager network, UIThemeSettings theme, TMP_FontAsset fallback, CharacterCatalog characterCatalog)
        {
            if (canvas.GetComponentInChildren<OnlineLobbyMenu>(true) != null) return;
            var root = Rect(canvas.transform, "GeneratedOnlineLobby", 0, 0, 1, 1);
            root.SetAsLastSibling();
            var menu = root.gameObject.AddComponent<OnlineLobbyMenu>();
            menu.canvas = canvas;
            menu.network = network;
            menu.theme = theme;
            menu.appearanceCatalog = new OnlineAppearanceCatalog(characterCatalog, CustomizationService.Catalog);
            network.AppearanceValidator = menu.appearanceCatalog.Validate;
            menu.font = theme != null && theme.DefaultFont != null ? theme.DefaultFont : fallback != null ? fallback : TMP_Settings.defaultFontAsset;
            menu.Build(root);
        }

        private void Build(RectTransform root)
        {
            previousFocus = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            foreach (var selectable in canvas.GetComponentsInChildren<Selectable>(true))
                if (selectable != null && selectable.interactable && selectable.gameObject.activeInHierarchy && !selectable.transform.IsChildOf(root))
                { suspended.Add(selectable); selectable.interactable = false; }

            Image(root, new Color32(0,0,0,205), true);
            var window = Rect(root,"Window",.045f,.045f,.955f,.955f);
            Image(window, Background, true);
            Label(Rect(window,"Title",.035f,.88f,.76f,.98f),"オンライン対戦 / ロビー",42,Primary);
            close = ButtonAt(window,"Close","閉じる",.80f,.90f,.965f,.97f,Close,out _);
            var settings = Rect(window,"Connection",.035f,.19f,.465f,.855f);
            connectionPanel = settings.gameObject;
            Image(settings,Panel);
            Label(Rect(settings,"NameLabel",.045f,.84f,.95f,.96f),"表示名",27,TextColor);
            nameInput = Input(settings,"Name",.045f,.72f,.955f,.84f,FriendNetworkManager.MaxNameLength,false);
            Label(Rect(settings,"AddressLabel",.045f,.60f,.95f,.72f),"参加先IPアドレス・ホスト名",27,TextColor);
            addressInput = Input(settings,"Address",.045f,.48f,.955f,.60f,253,false);
            Label(Rect(settings,"PortLabel",.045f,.37f,.49f,.47f),"ポート（UDP）",24,TextColor);
            portInput = Input(settings,"Port",.50f,.37f,.955f,.48f,5,true);
            portInput.onValueChanged.AddListener(_ => validationMessage = "");
            host = ButtonAt(settings,"Host","ルーム作成",.045f,.20f,.49f,.33f,StartHost,out _);
            join = ButtonAt(settings,"Join","ルーム参加",.51f,.20f,.955f,.33f,StartJoin,out _);
            leave = ButtonAt(window,"Leave","退出 / ホスト終了",.755f,.105f,.965f,.175f,() => network.Leave(),out _);

            var right = Rect(window,"Lobby",.485f,.19f,.965f,.855f);
            Image(right,Panel);
            roster = Label(Rect(right,"LobbyTitle",.045f,.88f,.95f,.98f),"参加者",32,Primary);
            BuildRoster(right);
            ready = ButtonAt(right,"Ready","準備する",.045f,.035f,.49f,.16f,() => network.ToggleReady(),out readyLabel);
            ping = ButtonAt(right,"Ping","通信テスト",.51f,.035f,.955f,.16f,() => network.SendPing(),out _);

            status = Label(Rect(window,"Status",.035f,.105f,.745f,.185f),"",28,Primary);
            addressHint = Label(Rect(window,"AddressHint",.035f,.025f,.965f,.105f),"",22,TextColor);
            ReadSettings();
            InitLocalSelection();
            BuildCharacterPanel(window);
            BuildRoomPanels(window);
            // 下部にホスト操作を追加するため、状態表示を狭めずヒント行へ。
            
            localAddresses = GetLocalIPv4();
            Refresh();
            if (EventSystem.current != null && !network.Joined) EventSystem.current.SetSelectedGameObject(host.gameObject);
        }

        private void ReadSettings()
        {
            string name = PlayerProfileData.DefaultName;
            string address = "127.0.0.1";
            string port = network.Port.ToString();
            try { localProgress = CoinWallet.ReadProgress(); name = localProgress.Profile.DisplayName; }
            catch (Exception e) { Debug.LogWarning("表示名を読み込めません: " + e.Message); }
            try
            {
                if (ES3.KeyExists("last-address", SettingsFile)) address = ES3.Load<string>("last-address", SettingsFile);
                if (ES3.KeyExists("last-port", SettingsFile)) port = ES3.Load<string>("last-port", SettingsFile);
            }
            catch (Exception e) { Debug.LogWarning("接続履歴を読み込めません: " + e.Message); }
            nameInput.SetTextWithoutNotify(name);
            addressInput.SetTextWithoutNotify(address);
            portInput.SetTextWithoutNotify(port);
        }

        private void SaveJoinSettings()
        {
            try
            {
                ES3.Save("last-address", network.networkAddress, SettingsFile);
                ES3.Save("last-port", network.Port.ToString(), SettingsFile);
            }
            catch (Exception e) { Debug.LogWarning("接続履歴を保存できません: " + e.Message); }
        }

        private bool TryPort(out ushort port)
        {
            if (ushort.TryParse(portInput.text, out port) && port > 0) return true;
            // 入力欄を既定ポートへ戻すだけで、意図しない接続は開始しない。
            portInput.SetTextWithoutNotify(network.Port.ToString());
            validationMessage = "ポートは1～65535で入力してください。";
            SetText(status,validationMessage);
            return false;
        }

        private void StartHost()
        {
            validationMessage = "";
            if (!TryPort(out ushort port)) return;
            network.SetAppearance(CurrentLocalAppearance());
            network.CreateRoom(nameInput.text, port);
            Refresh();
        }

        private void StartJoin()
        {
            validationMessage = "";
            if (!TryPort(out ushort port)) return;
            network.SetAppearance(CurrentLocalAppearance());
            network.JoinRoom(nameInput.text,addressInput.text,port);
            Refresh();
        }

        private void Update()
        {
            if (network == null) { Close(); return; }
            network.Poll();
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + .125f;
            Refresh();
        }

        private void Refresh()
        {
            bool busy = network.Busy, joined = network.Joined;
            nameInput.interactable = addressInput.interactable = portInput.interactable = !busy;
            host.interactable = join.interactable = !busy;
            leave.interactable = busy; ping.interactable = joined && network.Room.Phase<LobbyRoomPhase.Loading;
            close.interactable = !busy;
            if (joined && !network.Hosting && !savedThisSession)
            { savedThisSession = true; SaveJoinSettings(); }
            if (!busy) savedThisSession = false;
            SetText(status, string.IsNullOrEmpty(validationMessage) ? network.Status : validationMessage);
            var members = network.Members;
            SetText(roster,joined ? "参加者   " + members.Length + " / " + network.Capacity + " 人" :
                busy ? "参加情報を待っています…" : "参加者（未接続）");
            RefreshAppearanceUI(joined, members);
            ready.interactable = joined && network.Room.Phase==LobbyRoomPhase.Ready && members.Any(m => m.Id == network.SelfId && appearanceCatalog.FindCharacter(m.Appearance.CharacterId) != null);
            RefreshRoomPanels(joined);
            SetText(readyLabel, joined && members.Any(m => m.Id == network.SelfId && m.Ready) ? "準備を解除" : "準備する");
            SetText(addressHint, network.Hosting ? "このPCのIPv4候補：" + localAddresses + " / UDP " + network.Port :
                "同じPC：127.0.0.1　別PC：ホストのLAN/VPNアドレス（信頼できる友人のみ）");
            // 操作中のボタンが無効になった場合は有効な操作へフォーカスを戻す。
            var es = EventSystem.current;
            if (es != null && es.currentSelectedGameObject == null)
                es.SetSelectedGameObject((joined && ready.interactable ? ready : busy ? leave : host).gameObject);
            if (es != null && es.currentSelectedGameObject != null)
            {
                var selected = es.currentSelectedGameObject.GetComponent<Selectable>();
                if (selected != null && selected.transform.IsChildOf(transform) && (!selected.interactable || !selected.gameObject.activeInHierarchy))
                    es.SetSelectedGameObject((busy ? leave : host).gameObject);
            }
        }

        private static void SetText(TMP_Text label, string value)
        { if (label.text != value) label.text = value; }

        /// <summary>外部サービスへ送信せず、PCの有効なIPv4候補を一覧にする。</summary>
        private static string GetLocalIPv4()
        {
            try
            {
                var ips = NetworkInterface.GetAllNetworkInterfaces()
                    .Where(n => n.OperationalStatus == OperationalStatus.Up)
                    .SelectMany(n => n.GetIPProperties().UnicastAddresses)
                    .Select(a => a.Address).Where(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a))
                    .Select(a => a.ToString()).Distinct().Take(5).ToArray();
                return ips.Length > 0 ? string.Join(" / ",ips) : "127.0.0.1";
            }
            catch { return "取得できません（ipconfigで確認）"; }
        }

        private void Close()
        {
            if (closed || network != null && network.Busy) return;
            closed = true;
            Restore();
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void Restore()
        {
            foreach (var selectable in suspended) if (selectable != null) selectable.interactable = true;
            suspended.Clear();
            if (previousFocus != null && previousFocus.activeInHierarchy && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(previousFocus);
            previousFocus = null;
        }

        private void OnDestroy()
        {
            if (closed) return;
            if (network != null && network.Busy && !(OnlineMatchFlow.For(network)?.KeepConnectionOnDestroy ?? false)) network.Leave();
            Restore();
        }

        private static RectTransform Rect(Transform parent,string name,float x,float y,float r,float t)
        {
            var go = new GameObject(name,typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent,false); rect.anchorMin = new Vector2(x,y); rect.anchorMax = new Vector2(r,t);
            rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static Image Image(RectTransform rect,Color color,bool raycast = false)
        {
            var img = rect.gameObject.AddComponent<Image>();
            img.color=color; img.raycastTarget=raycast; return img;
        }

        private TMP_Text Label(RectTransform rect,string text,float size,Color color)
        {
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if(font != null) label.font=font;
            label.text=text; label.fontSize=size; label.color=color; label.alignment=TextAlignmentOptions.Left;
            label.enableAutoSizing=true; label.fontSizeMin=14; label.fontSizeMax=size;
            label.richText=false; label.raycastTarget=false;
            return label;
        }

        private TMP_InputField Input(Transform parent,string name,float x,float y,float r,float t,int limit,bool number)
        {
            var rect=Rect(parent,name,x,y,r,t);
            var image=Image(rect,Background,true);
            var input=rect.gameObject.AddComponent<TMP_InputField>();
            input.targetGraphic=image;
            var viewport=Rect(rect,"Viewport",.035f,.05f,.965f,.95f);
            viewport.gameObject.AddComponent<RectMask2D>();
            var value=Label(Rect(viewport,"Value",0,0,1,1),"",28,TextColor);
            value.enableAutoSizing=false;
            input.textViewport=viewport; input.textComponent=value;
            input.contentType=number?TMP_InputField.ContentType.IntegerNumber:TMP_InputField.ContentType.Standard;
            input.lineType=TMP_InputField.LineType.SingleLine;
            input.characterLimit=limit; input.richText=false;
            return input;
        }

        private Button ButtonAt(Transform parent,string name,string text,float x,float y,float r,float t,
            UnityEngine.Events.UnityAction action,out TMP_Text label)
        {
            var rect=Rect(parent,name,x,y,r,t);
            var image=Image(rect,Primary,true);
            var button=rect.gameObject.AddComponent<Button>();
            button.targetGraphic=image;
            var colors=button.colors;
            colors.highlightedColor=new Color32(255,241,203,255);
            colors.selectedColor=colors.highlightedColor;
            colors.disabledColor=new Color32(122,132,123,255);
            button.colors=colors;
            label=Label(Rect(rect,"Label",.03f,.02f,.97f,.98f),text,27,ButtonText);
            label.alignment=TextAlignmentOptions.Center;
            button.onClick.AddListener(action);
            return button;
        }
    }
}
