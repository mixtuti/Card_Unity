using Framework.Achievements;
using System;
using System.Collections;
using System.Linq;
using Framework.Abilities.UI;
using Framework.Audio;
using Framework.Match;
using Framework.Match.UI;
using Framework.SceneManagement;
using UnityEngine.EventSystems;
using Framework.UI;
using Game.Characters;
using Game.Cards;
using Game.Cards.UI;
using Game.Cards.Design;
using Game.Table.Design;
using Game.Match;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
namespace Game.Snack
{
    /// <summary>おやつ取り合いの卓表示、演出、共通リザルトを管理する。ゲーム判定はSnackMatchに委譲する。</summary>
    public sealed partial class SnackGameController : MonoBehaviour
    {
        [SerializeField] private TMP_FontAsset font;
        [SerializeField] private UIThemeSettings theme;
        [SerializeField] private CharacterCatalog progressionCatalog;
        // 既存ゲームと共通のカード・盤面アセット。
        [SerializeField] private CardView cardPrefab;
        [SerializeField] private CardFaceDesign faceDesign;
        [SerializeField] private CardBackDesign backDesign;
        [SerializeField] private BoardDesign boardDesign;
        [Header("盤面・取り合い表示")]
        [SerializeField] private Color collisionPanelColor = new Color32(105, 43, 46, 255);
        [SerializeField] private Color collisionAccentColor = new Color32(255, 125, 125, 255);
        // 報酬設定は複製して7局基準で計算し、他ゲームのアセットを変更しない。
        [SerializeField] private MatchRewardPolicy rewardPolicy;
        [SerializeField] private bool enableCoinRewards = true;
        [SerializeField] private CoinRewardMotionSettings coinRewardMotion = new CoinRewardMotionSettings();
        [SerializeField] private string titleScenePath = "Assets/Scenes/Title.unity";
        [SerializeField] private string backgroundMusicId = "bgm.snack", fallbackMusicId = "bgm.poker";
        [SerializeField] private string selectSoundId = "se.card.select", revealSoundId = "se.card.reveal", winSoundId = "se.poker.round.end";
        [SerializeField, Min(0.05f)] private float cpuThinkSeconds = .55f, resultSeconds = 2f;
        private MatchResultPanel result;
        private Framework.Customization.MatchStampPanel stampPanel;
        private SceneLoader loader;
        private bool rewardSettled, navigating;
        private string rewardId;
        // 確定前の選択札。CPUや対戦モデルには渡さない。
        private int selectedCard = -1;
        private MatchSetupData setup;
        private SnackMatch match;
        private Transform root;
        private bool paused;
        private int speed=1, perspective;
        private float timer;
        private IEnumerator Start(){
            // オンライン時はソロ用の試合・報酬・入力初期化を行わない。
            if(Game.Online.OnlineTurnTable.TryEnter(this,Framework.Network.Integrations.Mirror.LobbyGameKind.Snack,null,theme!=null&&theme.DefaultFont!=null?theme.DefaultFont:font,cardPrefab,
                (r,onlineSeats)=>Game.Online.OnlineTurnSession.Create(Framework.Network.Integrations.Mirror.LobbyGameKind.Snack,onlineSeats,
                    new SnackMatch(r.Rounds,characterIds:r.Abilities?Game.Online.OnlineTurnSession.Characters(onlineSeats):null,bondsEnabled:r.Abilities&&r.Bonds,overrides:abilityOverrides,bondOverrides:bondOverrides)),rewardPolicy,enableCoinRewards,backgroundMusicId,null,cutinPlayer,faceDesign,backDesign,boardDesign))yield break;

            setup=MatchSetupData.Pending;
            if(setup==null||setup.Game!=MatchGameKind.Snack||setup.Characters==null||setup.Characters.Length!=4||setup.Characters.Any(c=>c==null)){Debug.LogError("MatchSetupから開始してください。");yield break;}
            MatchSetupData.Pending=null;
            // 共通の外観管理を利用し、保存済みの卓・カード選択を反映する。
            var appearance = GetComponent<TableAppearanceController>();
            if(appearance!=null){faceDesign=appearance.FaceDesign;backDesign=appearance.BackDesign;boardDesign=appearance.BoardDesign;}
            while (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading) yield return null;
            var audio = AudioManager.Instance;
            if(audio != null && !audio.PlayEquippedMatchBgm() && !audio.PlayBgm(backgroundMusicId)) audio.PlayBgm(fallbackMusicId);
            Restart();
        }
        /// <summary>同じ参加者で新規対戦を開始し、報酬IDを更新する。</summary>
        private void Restart()
        {
            if(navigating) return;
            if(result != null) result.Hide();
            match = new SnackMatch(setup.Rounds,characterIds:setup.Abilities?setup.Characters.Select(c=>c.CharacterId).ToArray():null,bondsEnabled:setup.Abilities&&setup.Bonds,overrides:abilityOverrides,bondOverrides:bondOverrides);
            BeginAbilityPresentation();
            rewardId = Guid.NewGuid().ToString("N"); rewardSettled = false;
            selectedCard = -1; paused = false; perspective = 0; timer = 0;
            Refresh();PresentNotices();
        }

        private void Update()
        {
            if(match == null || abilityBusy || abilityModal!=null || paused || rewardSettled || navigating || AudioSettingsPanel.IsOpen) return;
            // 操作中の再生成を防ぐ。人間が確定した後にCPUが順番に選ぶ。
            if(!setup.Spectator && !match.Finished && (!match.Selected(0) || match.Revealed)) return;
            timer += Time.unscaledDeltaTime * speed;
            if(timer < (match.Revealed ? resultSeconds : cpuThinkSeconds)) return;
            timer = 0; Step(false);
        }

        /// <summary>観戦では一手ずつ進める。最後の選択で4枚を同時公開する。</summary>
        private void Step(bool manual)
        {
            if(navigating || rewardSettled || abilityBusy || abilityModal!=null || AudioSettingsPanel.IsOpen) return;
            if(match.Finished) { ShowResult(); return; }
            if(match.Revealed)
            {
                if(setup.Spectator || manual) { match.Advance(); selectedCard = -1; timer = 0; Refresh(); PresentNotices(); }
                return;
            }
            for(int i=0;i<4;i++)
                if((setup.Spectator||i!=0)&&!match.Selected(i))
                {
                    if(match.CpuChoose(i)) { AfterChoice(); }
                    return;
                }
        }

        private void AfterChoice()
        {
            if(match.Revealed)
            {
                Sound(revealSoundId, "se.card.select");
                if(match.Winner >= 0) Sound(winSoundId, "se.result.show");
            }
            else Sound(selectSoundId);
            Refresh();RecordAbilityRound();PresentNotices();
        }

        private void ConfirmChoice()
        {
            if(navigating || abilityBusy || abilityModal!=null || setup.Spectator || selectedCard < 0 || AudioSettingsPanel.IsOpen) return;
            if(match.Choose(0, selectedCard)) { selectedCard = -1; timer = 0; AfterChoice(); }
        }

        private void Refresh(){
            if(root!=null){root.gameObject.SetActive(false);Destroy(root.gameObject);}
            var canvas=GetComponentInChildren<Canvas>();
            var go=new GameObject("Snack UI",typeof(RectTransform),typeof(VerticalLayoutGroup));root=go.transform;root.SetParent(canvas.transform,false);
            if(stampPanel!=null)root.SetSiblingIndex(Mathf.Max(0,stampPanel.transform.GetSiblingIndex()));
            var rect=(RectTransform)root;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=new Vector2(24,20);rect.offsetMax=new Vector2(-24,-20);
            var layout=go.GetComponent<VerticalLayoutGroup>();layout.spacing=6;layout.childForceExpandHeight=false;layout.childForceExpandWidth=true;
            var background = canvas.transform.Find("Background");
            var bg = background != null ? background.GetComponent<Image>() : null;
            // 選択済み盤面を優先し、未設定時は共通テーマの緑色を使用する。
            if (bg != null)
            {
                bg.sprite = boardDesign != null ? boardDesign.BackgroundSprite : theme != null ? theme.BackgroundSprite : null;
                bg.color = boardDesign != null ? boardDesign.BackgroundColor : theme != null ? theme.Background : new Color32(28, 50, 40, 255);
                bg.preserveAspect = boardDesign != null && boardDesign.BackgroundPreserveAspect;
            }
            var header=Text(root,$"おやつ取り合い     {match.Round}/{match.Rounds}局     配当 {match.Pot}点",30,42);
            if(!setup.Spectator&&stampPanel==null)
                stampPanel=Framework.Customization.MatchStampPanel.Create(this,header,null,
                    ()=>setup!=null&&!setup.Spectator&&match!=null&&!match.Finished&&!navigating&&!rewardSettled,
                    ()=>!abilityBusy&&abilityModal==null,Framework.Customization.MatchStampPanel.Layout.Snack);
            // 目標札と結果を中央に配置する。
            var target=Row(138); target.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth=false;Text(target,"目標カード",23,40).GetComponent<LayoutElement>().preferredWidth=280;Card(target,match.Target,false,null,96,134);Text(target,match.Revealed?(match.Winner<0?"持ち越し "+match.Carry+"点":setup.Characters[match.Winner].DisplayName+" +"+match.Award+"点"):"全員選択後に公開",23,40).GetComponent<LayoutElement>().preferredWidth=280;
            var seats=Row(242);
            for(int i=0;i<4;i++){
                var panel=new GameObject("Seat "+i,typeof(RectTransform),typeof(Image),typeof(VerticalLayoutGroup),typeof(LayoutElement));panel.transform.SetParent(seats,false);
                panel.GetComponent<Image>().color=boardDesign!=null?boardDesign.PanelColor:theme!=null?theme.Panel:new Color32(48,75,60,255);panel.GetComponent<Image>().sprite=boardDesign!=null?boardDesign.PanelSprite:null;
                var pl=panel.GetComponent<VerticalLayoutGroup>();pl.childAlignment=TextAnchor.MiddleCenter;pl.childForceExpandHeight=false;pl.childForceExpandWidth=false;pl.spacing=2; pl.padding=new RectOffset(6,6,6,6);
                // 子ラベルのpreferredWidthに影響されず、4席の横幅を均等にする。
                var seatLayout=panel.GetComponent<LayoutElement>();seatLayout.minWidth=0;seatLayout.preferredWidth=0;seatLayout.flexibleWidth=1;
                var panelImage=panel.GetComponent<Image>();
                if(panelImage.sprite!=null && panelImage.sprite.border.sqrMagnitude>0)panelImage.type=Image.Type.Sliced;
                var character=setup.Characters[i];var appearance=character.EquippedAppearance;
                // 公開後に取り合いで失格した座席のみ赤色にする。救済された札は除外する。
                bool collided = match.Revealed && match.Collision(i) && !match.IsEligible(i);
                if (collided)
                {
                    panelImage.color = collisionPanelColor;
                    var collisionOutline = panel.AddComponent<Outline>();
                    collisionOutline.effectColor = collisionAccentColor;
                    collisionOutline.effectDistance = new Vector2(3f, -3f);
                    collisionOutline.useGraphicAlpha = false;
                }
                // 卓の共通配色を維持し、勝者は金色の枠で強調する。
                if (match.Revealed && match.Winner == i)
                {
                    var outline = panel.AddComponent<Outline>();
                    outline.effectColor = new Color32(255, 213, 112, 255);
                    outline.effectDistance = new Vector2(3f, -3f);
                    outline.useGraphicAlpha = false;
                }
                if(appearance!=null){var sprite=match.Revealed&&match.Winner==i?appearance.HappyIcon:appearance.NormalIcon;if(sprite==null)sprite=appearance.NormalIcon;if(TwinIcon(i)!=null)sprite=TwinIcon(i);if(match.IsBlackened(i)&&appearance.BlackenedIcon!=null)sprite=appearance.BlackenedIcon;if(sprite!=null){var icon=new GameObject("Icon",typeof(RectTransform),typeof(Image),typeof(LayoutElement));icon.transform.SetParent(panel.transform,false);CircularCutinPortrait.Create(icon.GetComponent<Image>()).Apply(sprite,match.IsBlackened(i)?appearance.BlackenedAccentColor:appearance.AccentColor,3f,appearance,match.IsBlackened(i)&&appearance.BlackenedIcon==null?appearance.BlackenedFallbackTint:(Color?)null); int actor=i; AttachIconInfo(icon,actor);var el=icon.GetComponent<LayoutElement>();el.preferredWidth=54;el.preferredHeight=54;}}
                var nameLabel = Text(panel.transform,character.DisplayName+"  "+match.Points(i)+"点",19,25);
                if (match.Revealed && match.Winner == i) nameLabel.color = new Color32(255, 213, 112, 255);
                else if (collided) nameLabel.color = collisionAccentColor;
                // 名前欄を席の横幅まで広げる。高さは変えず他の表示を押し出さない。
                bool showTitle = !setup.Spectator && i == 0;
                if(showTitle&&stampPanel!=null)stampPanel.SetAnchor((RectTransform)panel.transform);
                var nameLayout=nameLabel.GetComponent<LayoutElement>();
                nameLayout.minWidth=0;nameLayout.preferredWidth=0;nameLayout.flexibleWidth=1;
                Framework.Customization.CustomizationSeatTitle.Present(nameLabel,showTitle);
                if(match.Revealed)Card(panel.transform,match.RevealedCard(i),false,null,66,92);else if(match.Selected(i))Card(panel.transform,0,true,null,66,92);else Text(panel.transform,"選択中…",18,92);
                var statusLabel = Text(panel.transform,match.Revealed?(match.Winner==i?"勝利 / 距離 "+match.JudgedDistance(i):!match.IsEligible(i)?(match.Collision(i)?"取り合い":"条件外"):"距離 "+match.JudgedDistance(i)):match.Selected(i)?"選択済み":"残り "+match.Hand(i).Length+"枚",18,25);
                if (collided) statusLabel.color = collisionAccentColor;
                if(setup.Abilities)Text(panel.transform,match.AbilityStatus(i),15,22);
            }
            int seat=setup.Spectator?perspective:0;
            Text(root,match.Finished?"最終順位："+string.Join(" / ",Enumerable.Range(0,4).OrderBy(i=>match.Placement(i)).Select(i=>match.Placement(i)+"位 "+setup.Characters[i].DisplayName)):setup.Characters[seat].DisplayName+" の手札"+(!setup.Spectator&&!string.IsNullOrEmpty(match.PrivateIntel(0))?" / 確認情報："+match.PrivateIntel(0):""),22,32);
            Canvas.ForceUpdateCanvases();
            var cards=match.Hand(seat);var hand=Row(138);var hl=hand.GetComponent<HorizontalLayoutGroup>();hl.childForceExpandWidth=false;hl.childAlignment=TextAnchor.MiddleCenter;
            int cardWidth=Mathf.Clamp(Mathf.FloorToInt((rect.rect.width-8*Mathf.Max(0,cards.Length-1))/Mathf.Max(1,cards.Length)),44,92);
            if(rect.rect.width<=0)cardWidth=Mathf.Min(80,Mathf.FloorToInt(1100f/Mathf.Max(1,cards.Length)));
            foreach(int card in cards){bool canPlay=!setup.Spectator&&!match.Revealed&&!match.Selected(0)&&match.LegalCards(0).Contains(card);Card(hand,card,false,canPlay?(UnityEngine.Events.UnityAction)(()=>{selectedCard=selectedCard==card?-1:card;Sound(selectSoundId);Refresh();}):null,cardWidth,Mathf.RoundToInt(cardWidth*1.4f),selectedCard==card&&canPlay);}
            var controls=Row(48);
            if(match.Finished)Button(controls,"リザルト",ShowResult);
            else if(!setup.Spectator&&match.Revealed)Button(controls,"次局",()=>Step(true));
            else if(!setup.Spectator)Button(controls,"札を確定",ConfirmChoice).interactable=selectedCard>=0&&!match.Selected(0)&&match.LegalCards(0).Contains(selectedCard);
            if(setup.Abilities&&!setup.Spectator&&!match.Revealed&&!match.Selected(0))Button(controls,"能力",OpenAbility).interactable=match.AbilityOptions(0,selectedCard).Length>0;
            if(setup.Spectator){Button(controls,paused?"再開":"一時停止",()=>{paused=!paused;Refresh();});Button(controls,"ステップ",()=>{if(paused)Step(true);}).interactable=paused;Button(controls,speed+"倍",()=>{speed=speed==4?1:speed*2;Refresh();});Button(controls,"視点切替",()=>{perspective=(perspective+1)%4;Refresh();});}
            Button(controls,"設定",()=>AudioSettingsPanel.Open(theme!=null&&theme.DefaultFont!=null?theme.DefaultFont:font));
            Button(controls,"対戦設定へ",()=>Navigate(false,false)).interactable=!match.Finished;
            Canvas.ForceUpdateCanvases();
            // 選択可能な先頭要素を復元してInControlの決定操作を維持する。
            if(EventSystem.current!=null)
            {
                var focus=selectedCard>=0?hand.Find("Card "+selectedCard):null;
                var buttons=root.GetComponentsInChildren<Button>().Where(b=>b.interactable).ToArray();
                var focusButton=focus!=null?focus.GetComponentInChildren<Button>():null;
                if(focusButton==null)focusButton=buttons.FirstOrDefault();
                if(focusButton!=null)EventSystem.current.SetSelectedGameObject(focusButton.gameObject);
            }
        }
        // Snack内部IDを共通カードの額面・マークへ変換する。
        private void Card(Transform parent,int id,bool hidden,UnityEngine.Events.UnityAction action,int width=68,int height=96,bool selected=false){
            if(cardPrefab==null){var b=Button(parent,hidden?"◆":SnackMatch.Label(id),()=>action?.Invoke());b.interactable=action!=null;b.name="Card "+id; if(selected)b.GetComponent<Image>().color=Color.yellow;var e=b.GetComponent<LayoutElement>();e.preferredWidth=width;e.preferredHeight=height;e.flexibleWidth=0;return;}
            var view=Instantiate(cardPrefab,parent,false);view.name="Card "+id;var layout=view.GetComponent<LayoutElement>();if(layout==null)layout=view.gameObject.AddComponent<LayoutElement>();layout.minWidth=layout.preferredWidth=width;layout.minHeight=layout.preferredHeight=height;layout.flexibleWidth=layout.flexibleHeight=0;
            view.ApplyDesigns(faceDesign,backDesign);
            if(hidden)view.BindHidden();else view.Bind(new CardData((CardSuit)(SnackMatch.Suit(id)+1),(CardRank)SnackMatch.Rank(id)),true,action!=null);
            if(action!=null)view.Clicked+=_=>action();if(selected)view.SetSelected(true,false);
        }
        private Transform Row(int height=60){var go=new GameObject("Row",typeof(RectTransform),typeof(HorizontalLayoutGroup),typeof(LayoutElement));go.transform.SetParent(root,false);go.GetComponent<LayoutElement>().preferredHeight=height;var l=go.GetComponent<HorizontalLayoutGroup>();l.spacing=8;l.childForceExpandWidth=true;l.childForceExpandHeight=false;l.childAlignment=TextAnchor.MiddleCenter;return go.transform;}
        private TMP_Text Text(Transform parent,string value,int size,int height){var go=new GameObject("Text",typeof(RectTransform),typeof(TextMeshProUGUI),typeof(LayoutElement));go.transform.SetParent(parent,false);go.GetComponent<LayoutElement>().preferredHeight=height;var t=go.GetComponent<TextMeshProUGUI>();if(theme!=null&&theme.DefaultFont!=null)t.font=theme.DefaultFont;else if(font!=null)t.font=font;t.text=value;t.fontSize=size;t.enableAutoSizing=true;t.fontSizeMin=12;t.fontSizeMax=size;t.alignment=TextAlignmentOptions.Center;t.color=boardDesign!=null?boardDesign.LabelColor:theme!=null?theme.Text:new Color32(248,236,203,255);t.raycastTarget=false;return t;}
        private Button Button(Transform parent,string label,UnityEngine.Events.UnityAction action){var go=new GameObject(label,typeof(RectTransform),typeof(Image),typeof(Button),typeof(LayoutElement));go.transform.SetParent(parent,false);go.GetComponent<LayoutElement>().flexibleWidth=1;go.GetComponent<Image>().color=Color.white;var b=go.GetComponent<Button>();b.targetGraphic=go.GetComponent<Image>();
            var colors=b.colors;colors.normalColor=theme!=null?theme.Panel:new Color(.18f,.32f,.36f);colors.highlightedColor=theme!=null?theme.Selected:new Color(.35f,.5f,.45f);colors.selectedColor=colors.highlightedColor;colors.pressedColor=colors.highlightedColor;colors.disabledColor=theme!=null?theme.Disabled:Color.gray;b.colors=colors;
            go.GetComponent<LayoutElement>().preferredHeight=44;b.onClick.AddListener(action);var t=Text(go.transform,label,24,50);if(theme!=null){if(theme.ButtonFont!=null)t.font=theme.ButtonFont;t.color=theme.Text;}var r=t.rectTransform;r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;return b;}
        /// <summary>共通音源から登録済みの最初のSEを再生する。</summary>
        private static void Sound(params string[] ids)
        {
            var audio=AudioManager.Instance;
            if(audio==null)return;
            foreach(string id in ids) if(!string.IsNullOrEmpty(id)&&audio.HasSound(id)){audio.PlaySe(id);return;}
        }

        /// <summary>7局を基準に順位報酬を確定し、共通セーブとコイン演出に渡す。</summary>
        private void ShowResult()
        {
            if(rewardSettled || !match.Finished || navigating || abilityBusy || abilityModal!=null) return;
            rewardSettled=true;
            var entries=Enumerable.Range(0,4).OrderBy(i=>match.Placement(i)).Select(i=>
            {
                var c=setup.Characters[i];var a=c.EquippedAppearance;
                return new MatchResultEntry(match.Placement(i),c.DisplayName,match.Points(i),a!=null?a.NormalIcon:null,a,!setup.Spectator&&i==0);
            }).ToArray();
            var facts=AchievementMatchFacts.Create(match.Round,match.Rounds,Enumerable.Range(0,SnackMatch.SeatCount).Select(match.Points).ToArray(),
                setup.Characters.Select(c=>c.CharacterId).ToArray(),!setup.Abilities&&!setup.Bonds,false)
                .Feature("lastSnackComeback",match.Placement(0)==1&&match.Winner==0&&match.RoundStartScores[0]<match.RoundStartScores.Max()&&match.Points(0)>Enumerable.Range(1,SnackMatch.SeatCount-1).Max(match.Points));
            if(setup.Spectator)AchievementMatchFacts.RecordSpectated(rewardId,AchievementGame.Snack,match.Round,facts.Scores,facts.Characters,facts.Winners);
            int coins=0;long balance=0;bool saved=false;
            string message=setup.Spectator?"観戦実績のみ / 通常報酬なし":"コイン報酬なし";
            if(!setup.Spectator&&enableCoinRewards)
            {
                var policy=rewardPolicy!=null?Instantiate(rewardPolicy):ScriptableObject.CreateInstance<MatchRewardPolicy>();
                try
                {
                    policy.ReferenceRounds=SnackMatch.ReferenceRounds;
                    coins=policy.Calculate(match.Placement(0),4,match.Round);
                    balance=CoinWallet.Claim(rewardId,coins,setup.Characters[0].CharacterId,match.Placement(0),match.Round,match.Points(0), AchievementGame.Snack, facts);
                    saved=true;
                }
                catch(Exception e){coins=0;message="報酬保存失敗";Debug.LogException(e,this);}
                finally{Destroy(policy);}
            }
            if(result==null)result=MatchResultPanel.Create(root.parent,theme!=null&&theme.DefaultFont!=null?theme.DefaultFont:font);
            result.ConfigureCoinMotion(coinRewardMotion);
            result.Show(entries,match.Round,match.Rounds,coins,balance,saved,message,Restart,()=>Navigate(true,false),()=>Navigate(false,true),()=>Navigate(false,false));
        }

        /// <summary>ローディングを経由してタイトルまたは対戦設定に戻る。</summary>
        private void Navigate(bool title,bool characters)
        {
            if(navigating||abilityBusy||abilityModal!=null||AudioSettingsPanel.IsOpen)return;
            string path=title?titleScenePath:setup.SetupScenePath;
            if(string.IsNullOrEmpty(path)||!Application.CanStreamedLevelBeLoaded(path)){Debug.LogError("Scene List未登録："+path);return;}
            loader=SceneLoader.Instance;
            if(loader!=null&&loader.IsLoading)return;
            if(!title){MatchSetupData.Returning=setup;MatchSetupData.ReturnToCharacters=characters;}
            navigating=true;
            try
            {
                if(loader!=null){loader.LoadingFailed+=LoadFailed;if(!loader.LoadScene(path))LoadFailed(path);}
                else if(SceneManager.LoadSceneAsync(path)==null)LoadFailed(path);
            }
            catch(Exception e){LoadFailed(path);Debug.LogException(e,this);}
        }

        private void LoadFailed(string path)
        {
            if(loader!=null)loader.LoadingFailed-=LoadFailed;
            MatchSetupData.Returning=null;MatchSetupData.ReturnToCharacters=false;navigating=false;
            Debug.LogError("遷移失敗："+path);
        }

        private void OnDestroy(){if(loader!=null)loader.LoadingFailed-=LoadFailed;}
    }
}
