using Framework.Audio;
using Framework.Achievements;
using Framework.Customization;
using System.Linq;
using System;
using System.Collections.Generic;
using System.Text;
using DG.Tweening;
using Framework.Match;
using Framework.Abilities.UI;
using Framework.SceneManagement;
using Game.Characters;
using Game.Poker.Abilities;
using Game.Statistics;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Game.Progression
{
    /// <summary>タイトル画面のガチャ・キャラクター図鑑・デザイン管理を共通カタログで表示する。</summary>
    [DisallowMultipleComponent]
    public sealed partial class ProgressionMenu : MonoBehaviour
    {
        [Header("共通データ")]
        [SerializeField] private CharacterCatalog catalog;
        [SerializeField] private PokerBondCatalog bondCatalog;
        [SerializeField] private string abilityStatisticsFile = AbilityStatisticsStore.DefaultFilePath;
        [SerializeField] private Canvas canvas;
        [Header("タイトル側のUI（任意）")]
        [SerializeField] private TMP_Text coinLabel;
        [SerializeField] private TMP_FontAsset font;
        [SerializeField] private Color background = new Color32(28,49,40,255);
        [SerializeField] private Color surface = new Color32(53,78,64,255);
        [SerializeField] private Color gold = new Color32(220,190,124,255);
        [Header("結果演出")]
        [SerializeField, Min(0)] private float revealSeconds = .25f;
        [SerializeField, Min(0)] private float revealInterval = .06f;

        private enum Page { Gacha, Characters, Designs, Customization, Profile, SpecialCode }
        private CustomizationCategory customizationCategory;
        private int customizationPage;
        private string chosenItemId, previewBefore, previewPlaying;
        private Page page;
        /// <summary>ガチャを開く前のBGM。曲が登録された時だけ一時的に切り替える。</summary>
        private string beforeGachaBgm;
        /// <summary>ガチャ曲への切替が成功したか。</summary>
        private bool gachaMusic;
        private RectTransform panel;
        private RectTransform body;
        private TMP_Text header;
        private TMP_Text equippedTitle;
        private TMP_Text notice;
        private PlayerProgress progress;
        private long balance;
        private List<GachaDrawResult> lastResults = new List<GachaDrawResult>();
        /// <summary>新しい抽選に限り、結果の表示に合わせて鳴らす音。</summary>
        private string pendingDrawSound;
        private GachaPrize selected;
        private RectTransform detail;
        private AbilityStatisticsStore statistics;
        private Tween resultTween;
        private bool busy;
        private bool modalActive;
        private Button defaultFocus;
        private GameObject previousFocus;
        private readonly List<Selectable> suspended = new List<Selectable>();

        /// <summary>タイトルの残高ラベルを更新する。</summary>
        private void OnEnable() => RefreshWallet();

        /// <summary>タイトルボタンから開く。</summary>
        public void OpenGacha() { ResetGachaList(); Open(Page.Gacha); }
        public void OpenCharacters() => Open(Page.Characters);
        public void OpenDesigns() => Open(Page.Designs);
        public void OpenCustomization() { characterTitleFilter = ""; titleOwnedOnly=false; costumeCharacterFilter="";costumeOwnedOnly=false;costumeExpression=0;Open(Page.Customization); }
        /// <summary>タイトルまたは共通メニューからプロフィールを開く。</summary>
        public void OpenProfile() { profileTab = 0; Open(Page.Profile); }

        private void Open(Page next)
        {
            if (busy || (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading)) return;
            if (catalog == null) { Debug.LogError("ProgressionMenuにCharacterCatalogを登録してください。", this); return; }
            if (canvas == null) canvas = GetComponentInParent<Canvas>();
            if (canvas == null) { Debug.LogError("ProgressionMenuにCanvasを登録してください。", this); return; }
            if(next!=Page.Customization) StopCustomizationPreview();
            if (panel == null) BuildPanel();
            panel.gameObject.SetActive(true);
            panel.SetAsLastSibling();
            if (!modalActive)
            {
                modalActive = true;
                previousFocus = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
                foreach (var selectable in canvas.rootCanvas.GetComponentsInChildren<Selectable>(true))
                    if (selectable != null && !selectable.transform.IsChildOf(panel) && selectable.interactable)
                    {
                        suspended.Add(selectable);
                        selectable.interactable = false;
                    }
            }
            // ガチャ曲が未登録の場合はタイトル曲をそのまま使用する。
            if (next == Page.Gacha && !gachaMusic)
            {
                var audio = AudioManager.Instance;
                if (audio != null)
                {
                    beforeGachaBgm = audio.CurrentBgm;
                    gachaMusic = audio.PlayBgm("bgm.gacha");
                }
            }
            else if (next != Page.Gacha) RestoreGachaMusic();
            if(next != Page.Gacha) SeasonGacha.Seasonal = false;
            page = next;
            selected = null;
            statistics = null;
            Render();
            FocusDefault();
        }

        /// <summary>UIを閉じ、タイトルへ戻る。抽選結果は既に保存済み。</summary>
        public void Close()
        {
            if (busy) return;
            SeasonGacha.Seasonal = false;
            StopReveal();
            if (panel != null) panel.gameObject.SetActive(false);
            RestoreTitleInput();
            RestoreGachaMusic();
            StopCustomizationPreview();
            RefreshWallet();
        }

        /// <summary>ガチャから離れた時に、元の曲へ戻す。</summary>
        private void RestoreGachaMusic()
        {
            if (!gachaMusic) return;
            gachaMusic = false;
            var audio = AudioManager.Instance;
            if (audio == null || audio.CurrentBgm != "bgm.gacha") return;
            if (!audio.PlayBgm(beforeGachaBgm)) audio.StopBgm();
            beforeGachaBgm = null;
        }

        /// <summary>背面の操作を元の有効状態に戻す。</summary>
        private void RestoreTitleInput()
        {
            foreach(var selectable in suspended)
                if(selectable!=null)selectable.interactable=true;
            suspended.Clear();
            if(modalActive && EventSystem.current!=null)
                EventSystem.current.SetSelectedGameObject(previousFocus!=null&&previousFocus.activeInHierarchy?previousFocus:null);
            previousFocus=null;
            modalActive=false;
        }

        private void FocusDefault()
        {
            if (defaultFocus!=null&&EventSystem.current!=null) EventSystem.current.SetSelectedGameObject(defaultFocus.gameObject);
        }

        /// <summary>残高の読み込み失敗は初期値で上書きしない。</summary>
        public void RefreshWallet()
        {
            try
            {
                balance = CoinWallet.Balance;
                if (coinLabel != null) coinLabel.text = "COIN  " + balance.ToString("N0");
            }
            catch (Exception exception)
            {
                if (coinLabel != null) coinLabel.text = "COIN  --";
                Debug.LogException(exception, this);
            }
        }

        /// <summary>全面オーバーレイを一度だけ構築する。既存のタイトルを変更しない。</summary>
        private void BuildPanel()
        {
            panel = Rect("ProgressionPanel", canvas.rootCanvas.transform, Vector2.zero, Vector2.one);
            panel.gameObject.AddComponent<Image>().color = background;
            header = Label(Rect("Balance", panel, new Vector2(.04f,.91f), new Vector2(.61f,.99f)), "", 32, Color.white);
            header.alignment = TextAlignmentOptions.MidlineLeft;
            equippedTitle=Label(Rect("EquippedTitle",panel,new Vector2(.615f,.91f),new Vector2(.82f,.99f)),"",27,gold);
            defaultFocus = MakeButton(panel, "閉じる", new Vector2(.83f,.925f), new Vector2(.97f,.985f), Close);
            MakeButton(panel, "ガチャ", new Vector2(.035f,.83f), new Vector2(.213f,.90f), OpenGacha);
            MakeButton(panel, "キャラクター", new Vector2(.223f,.83f), new Vector2(.401f,.90f), OpenCharacters);
            MakeButton(panel, "デザイン", new Vector2(.411f,.83f), new Vector2(.589f,.90f), OpenDesigns);
            MakeButton(panel, "カスタマイズ", new Vector2(.599f,.83f), new Vector2(.777f,.90f), OpenCustomization);
            MakeButton(panel, "プロフィール", new Vector2(.787f,.83f), new Vector2(.965f,.90f), OpenProfile);
            notice = Label(Rect("Notice",panel,new Vector2(.04f,.01f),new Vector2(.96f,.065f)), "", 24, gold);
        }

        private void StopReveal()
        {
            if (resultTween != null) { resultTween.Kill(); resultTween = null; }
        }

        /// <summary>ページの最新状態を再構築する。</summary>
        private void Render(string message = "")
        {
            StopReveal();
            string focusName = null;
            if (body != null)
            {
                var focused=EventSystem.current!=null?EventSystem.current.currentSelectedGameObject:null;
                if(focused!=null&&focused.transform.IsChildOf(body))focusName=focused.name;
                body.gameObject.SetActive(false); Destroy(body.gameObject);
            }
            bool expanded = page == Page.Gacha && (showGachaCatalog || showGachaResults);
            body = Rect("Page", panel, new Vector2(.035f,.075f), new Vector2(.965f,expanded ? .91f : .81f));
            if (expanded) body.gameObject.AddComponent<Image>().color = background;
            notice.text = message;
            try
            {
                var state = CoinWallet.Load();
                progress = state.Progress;
                balance = state.Balance;
                if (coinLabel != null) coinLabel.text = "COIN  " + balance.ToString("N0");
                int goal = Mathf.Max(1, (catalog.Gacha ?? new GachaSettings()).MissesPerTicket);
                header.text = "COIN  " + balance.ToString("N0") + "     選択権  " + progress.SelectionTickets +
                    "     外れ  " + progress.MissProgress + " / " + goal;
                CustomizationTitleView.ApplyText(equippedTitle,CustomizationService.Resolve(CustomizationCategory.Title));
                if (page == Page.Gacha) RenderGacha();
                else if(page==Page.Customization) RenderCustomization();
                else if(page==Page.Profile) RenderProfile();
                else if(page==Page.SpecialCode) RenderSpecialCode();
                else RenderCollection();
                if(focusName!=null&&EventSystem.current!=null)
                {
                    var replacement=Array.Find(body.GetComponentsInChildren<Selectable>(),item=>item.name==focusName&&item.IsInteractable());
                    if(replacement!=null)EventSystem.current.SetSelectedGameObject(replacement.gameObject);
                    else FocusDefault();
                }
            }
            catch (Exception exception)
            {
                header.text = "進行データを読み込めません";
                notice.text = "保存データを確認してください。";
                Debug.LogException(exception, this);
                // 途中まで生成した操作UIを破棄し、破損状態での操作をさせない。
                body.gameObject.SetActive(false);
                FocusDefault();
            }
        }

        /// <summary>抽選対象を切り替え、前の抽選結果を消す。</summary>
        private void SwitchSeason(bool seasonal)
        {
            if(busy) return;
            SeasonGacha.Seasonal = seasonal;
            lastResults.Clear();
            ResetGachaList();
            Render();
        }

        private void RenderGacha()
        {
            var settings = catalog.Gacha ?? new GachaSettings();
            shownGachaSeason = SeasonGacha.ActivePool;
            shownCalendarSeason = SeasonGacha.Current;
            if (showGachaCatalog && !showGachaResults)
            {
                RenderGachaList();
                return;
            }
            if (!showGachaResults)
            {
            MakeButton(body,"通常ガチャ",new Vector2(.02f,.91f),new Vector2(.32f,1),()=>SwitchSeason(false));
            var seasonalButton = MakeButton(body,SeasonGacha.Current == 0 ? "開催なし" : SeasonGacha.Names[SeasonGacha.Current]+"限定",new Vector2(.34f,.91f),new Vector2(.66f,1),()=>SwitchSeason(true));
            seasonalButton.interactable = SeasonGacha.Current != 0;
            if(Application.isEditor || Debug.isDebugBuild)
                MakeButton(body,"固定: "+SeasonGacha.DebugLabel,new Vector2(.68f,.91f),new Vector2(.98f,1),()=>{SeasonGacha.CycleDebug();SwitchSeason(SeasonGacha.Current != 0);});
            GachaService.GetWeights(catalog, out long characterWeight, out long designWeight, out long emptyWeight);
            long total = characterWeight + designWeight + emptyWeight;
            string rates = total == 0 ? "抽選比率が未設定" :
                $"キャラ {100.0*characterWeight/total:0.#}%  /  外観・収集品 {100.0*designWeight/total:0.#}%  /  空振り {100.0*emptyWeight/total:0.#}%";
            Label(Rect("Rates",body,new Vector2(.02f,.78f),new Vector2(.98f,.91f)), (SeasonGacha.Seasonal ? "限定 / " : "通常 / ")+rates + "\n重複・空振り " + settings.MissesPerTicket + "回で選択権（累積）", 28, Color.white);
            Label(Rect("Totals",body,new Vector2(.02f,0),new Vector2(.98f,.09f)),
                $"総抽選 {progress.Draws}回　新規キャラ {progress.NewCharacters}　新規デザイン {progress.NewDesigns}　新規収集品 {progress.NewCustomizations}　外れ {progress.Misses}　消費 {progress.CoinsSpent:N0}", 23, Color.white);
            bool hasPrize = GachaService.HasDrawablePrize(catalog,progress);
            var one = MakeButton(body,"1回  " + settings.CostPerDraw + " COIN",new Vector2(.07f,.11f),new Vector2(.47f,.22f),()=>Draw(1));
            var ten = MakeButton(body,"10回  " + (10L*settings.CostPerDraw) + " COIN",new Vector2(.53f,.11f),new Vector2(.93f,.22f),()=>Draw(10));
            bool valid = settings.CostPerDraw > 0 && settings.MissesPerTicket > 0 && hasPrize;
            one.interactable = valid && balance >= settings.CostPerDraw;
            ten.interactable = valid && balance >= 10L*settings.CostPerDraw;
            if (!hasPrize && string.IsNullOrEmpty(notice.text)) notice.text = "抽選で獲得できる未解放報酬はありません。";
            RenderGachaTabs();
            var pool = GachaService.GetDrawPool(catalog, shownGachaSeason, out _);
            int owned = pool.Count(x => GachaService.IsOwned(catalog, progress, x.Prize));
            Label(Rect("PoolTitle",body,new Vector2(.05f,.46f),new Vector2(.95f,.69f)),
                SeasonGacha.Names[shownGachaSeason]+"ガチャ\n"+$"{owned} / {pool.Count} 種類所持",48,gold);
            Label(Rect("PoolRatio",body,new Vector2(.05f,.34f),new Vector2(.95f,.45f)),
                pool.Count==0?"景品未登録":$"収集率 {(double)owned/pool.Count:P1}",32,Color.white);
            return;
            }
            MakeButton(body,"ガチャへ戻る",new Vector2(.72f,.90f),new Vector2(.98f,.99f),()=>{showGachaResults=false;showGachaCatalog=false;Render();});
            Label(Rect("ResultTitle",body,new Vector2(.02f,.90f),new Vector2(.70f,.99f)),"抽選結果",42,gold);
            bool animate = !string.IsNullOrEmpty(pendingDrawSound) && revealSeconds > 0;
            var sequence = DOTween.Sequence().SetUpdate(true);
            resultTween = sequence;
            for (int i = 0; i < lastResults.Count; i++)
            {
                int columns = lastResults.Count == 1 ? 1 : 5;
                int column = i % columns;
                int row = i / columns;
                float width = lastResults.Count == 1 ? .32f : .18f;
                float left = lastResults.Count == 1 ? .34f : .02f + column*.196f;
                float top = lastResults.Count == 1 ? .86f : .86f - row*.40f;
                float bottom = lastResults.Count == 1 ? .12f : top-.38f;
                var cell = Rect("Result"+i,body,new Vector2(left,bottom),new Vector2(left+width,top));
                var result = lastResults[i];
                cell.gameObject.AddComponent<Image>().color = result.IsNew ? gold : surface;
                DrawPrize(cell,result.Prize,result.Prize == null ? "空振り" : result.IsNew ? "NEW" : "重複",
                    result.IsNew ? background : Color.white);
                if (result.TicketsGranted > 0)
                    Label(Rect("Ticket",cell,new Vector2(0,.77f),Vector2.one), "選択権 +" + result.TicketsGranted,24,result.IsNew?background:gold);
                if (animate)
                {
                    cell.localScale = Vector3.one*.78f;
                    sequence.Insert(i*revealInterval,cell.DOScale(1f,revealSeconds).SetEase(Ease.OutBack));
                }
            }
            // 同じ結果を再表示しても、音は再生しない。
            string outcomeSound = pendingDrawSound;
            pendingDrawSound = null;
            if (!string.IsNullOrEmpty(outcomeSound))
            {
                if (revealSeconds > 0)
                    sequence.InsertCallback(Mathf.Max(0, (lastResults.Count - 1) * revealInterval + revealSeconds),
                        () => AudioManager.Instance?.PlaySe(outcomeSound));
                else AudioManager.Instance?.PlaySe(outcomeSound);
            }
            if (!animate) StopReveal();
        }

        /// <summary>抽選は演出より先に同期保存してから表示する。</summary>
        private void Draw(int count)
        {
            if (busy) return;
            if (shownGachaSeason != SeasonGacha.ActivePool || shownCalendarSeason != SeasonGacha.Current)
            {
                RefreshGachaSeason();
                return;
            }
            busy = true;
            try
            {
                if (GachaService.TryDraw(catalog,count,out var results,out string message))
                {
                    lastResults = results;
                    showGachaResults = true;
                    // 抽選成功後に一度だけ再生。再表示や画面切替では再生しない。
                    var audio = AudioManager.Instance;
                    audio?.PlaySe("se.gacha.draw");
                    string outcome = results.Exists(r => r.IsNew) ? "se.gacha.new" :
                        results.Exists(r => r.TicketsGranted > 0) ? "se.gacha.ticket" : "se.gacha.miss";
                    pendingDrawSound = outcome;
                    Render("抽選結果を保存しました。");
                }
                else Render(message);
            }
            catch (Exception exception) { pendingDrawSound = null; Debug.LogException(exception,this); Render("抽選処理に失敗しました。"); }
            finally { busy = false; }
        }

        /// <summary>衣装・BGM・称号・スタンプをページ式で表示。既存デザインの画面は維持する。</summary>
        private void RenderCustomization()
        {
            var customCatalog=CustomizationService.Catalog;
            var state=progress.Customization;
            var categories=new[]{CustomizationCategory.Costume,CustomizationCategory.Bgm,CustomizationCategory.Title,CustomizationCategory.Stamp};
            for(int i=0;i<categories.Length;i++)
            {
                var category=categories[i];float x=i*.25f;
                var button=MakeButton(body,CustomizationService.CategoryName(category),new Vector2(x,.91f),new Vector2(x+.24f,1),()=>{
                    StopCustomizationPreview();customizationCategory=category;customizationPage=0;chosenItemId=null;characterTitleFilter="";titleOwnedOnly=false;costumeCharacterFilter="";costumeOwnedOnly=false;costumeExpression=0;Render();
                });
                button.interactable=customizationCategory!=category;
            }
            var categoryItems=(customCatalog?.Items??Array.Empty<CustomizationItemData>()).Where(x=>x!=null&&customCatalog.Find(x.Id)==x&&x.Category==customizationCategory && SpecialTitleCodes.Visible(x,state)).ToArray();
            bool titles=customizationCategory==CustomizationCategory.Title;
            bool costumes=customizationCategory==CustomizationCategory.Costume;
            bool filtered=titles&&!string.IsNullOrEmpty(characterTitleFilter);
            var allItems=categoryItems.Where(x=>(!filtered||x.RelatedCharacterId==characterTitleFilter)&&
                (!costumes||string.IsNullOrEmpty(costumeCharacterFilter)||CustomScope(x)==costumeCharacterFilter)).ToArray();
            bool ownedOnly=titles&&titleOwnedOnly||costumes&&costumeOwnedOnly;
            var items=ownedOnly?allItems.Where(x=>CustomizationService.IsOwned(state,x)).ToArray():allItems;
            Label(Rect("CustomCount",body,new Vector2(0,.82f),new Vector2(costumes ? .21f : filtered ? .28f : titles ? .40f : .62f,.90f)),
                (filtered?CharacterName(characterTitleFilter)+" / ":"")+"所持 "+allItems.Count(x=>CustomizationService.IsOwned(state,x))+" / "+allItems.Length,27,gold);
            if(costumes)
            {
                MakeButton(body,(string.IsNullOrEmpty(costumeCharacterFilter)?"全キャラ":CharacterName(costumeCharacterFilter))+" ▶",
                    new Vector2(.22f,.82f),new Vector2(.45f,.90f),()=>NextCostumeCharacter(categoryItems));
                MakeButton(body,costumeOwnedOnly?"全状態":"所持のみ",new Vector2(.46f,.82f),new Vector2(.62f,.90f),()=>{
                    costumeOwnedOnly=!costumeOwnedOnly;customizationPage=0;chosenItemId=null;Render();
                });
            }
            if(titles) MakeButton(body,titleOwnedOnly?"全状態":"所持のみ",new Vector2(filtered ? .29f : .41f,.82f),new Vector2(filtered ? .45f : .62f,.90f),()=>{
                titleOwnedOnly=!titleOwnedOnly;customizationPage=0;chosenItemId=null;Render();
            });
            if(titles) MakeButton(body,"配布コード",new Vector2(.66f,.82f),new Vector2(.99f,.90f),()=>Open(Page.SpecialCode));
            if(filtered) MakeButton(body,"全キャラ",new Vector2(.46f,.82f),new Vector2(.62f,.90f),()=>{
                characterTitleFilter="";customizationPage=0;chosenItemId=null;Render();
            });
            const int pageSize=8;
            int pages=Mathf.Max(1,Mathf.CeilToInt(items.Length/(float)pageSize));customizationPage=Mathf.Clamp(customizationPage,0,pages-1);
            var visible=items.Skip(customizationPage*pageSize).Take(pageSize).ToArray();
            if(!visible.Any(x=>x.Id==chosenItemId))chosenItemId=visible.FirstOrDefault()?.Id;
            for(int i=0;i<visible.Length;i++)
            {
                var item=visible[i];float x=(i%4)*.155f,y=.79f-(i/4)*.34f;
                var cell=Rect("Custom_"+item.Id,body,new Vector2(x,y-.32f),new Vector2(x+.147f,y));
                var img=cell.gameObject.AddComponent<Image>();
                img.color=item.Id==chosenItemId?gold:CustomizationService.IsOwned(state,item)?surface:background;
                var b=cell.gameObject.AddComponent<Button>();b.targetGraphic=img;UIButtonSound.Attach(b);
                b.onClick.AddListener(()=>{chosenItemId=item.Id;costumeExpression=0;Render();});
                var sprite=CustomPreview(item);
                if(sprite!=null)
                {
                    var art=Rect("Preview",cell,new Vector2(.08f,.30f),new Vector2(.92f,.95f)).gameObject.AddComponent<Image>();
                    art.sprite=sprite;art.preserveAspect=true;art.raycastTarget=false;
                    if(costumes&&item.Appearance!=null)
                        CircularCutinPortrait.Create(art).Apply(item.Appearance.NormalIcon??sprite,item.Appearance.AccentColor,2f,item.Appearance);
                }
                else Label(Rect("Category",cell,new Vector2(.04f,.30f),new Vector2(.96f,.95f)),item.Category==CustomizationCategory.Stamp?item.StampText:item.DisplayName,24,Color.white);
                string status=CustomEquipped(item,state)?"装備中":CustomizationService.IsOwned(state,item)?"所持済み":"未解放";
                Label(Rect("Name",cell,Vector2.zero,new Vector2(1,.30f)),item.DisplayName+" / "+status,22,item.Id==chosenItemId?background:Color.white);
            }
            MakeButton(body,"前へ",new Vector2(0,0),new Vector2(.18f,.09f),()=>{customizationPage--;chosenItemId=null;Render();}).interactable=customizationPage>0;
            MakeButton(body,"次へ",new Vector2(.44f,0),new Vector2(.62f,.09f),()=>{customizationPage++;chosenItemId=null;Render();}).interactable=customizationPage+1<pages;
            Label(Rect("PageNumber",body,new Vector2(.19f,0),new Vector2(.43f,.09f)),(customizationPage+1)+" / "+pages,24,gold);
            var side=Rect("CustomDetail",body,new Vector2(.65f,0),new Vector2(1,titles ? .81f : .90f));side.gameObject.AddComponent<Image>().color=surface;
            var selectedItem=visible.FirstOrDefault(x=>x.Id==chosenItemId);
            if(selectedItem==null){Label(Rect("Empty",side,new Vector2(.04f,.1f),new Vector2(.96f,.9f)),ownedOnly?"所持している素材はありません。":"素材が未登録です。\nCustomizationCatalogへ追加してください。",26,Color.white);return;}
            var preview=CustomPreview(selectedItem);
            if(costumes) RenderCostumeArt(side,selectedItem);
            else if(preview!=null){var art=Rect("Art",side,new Vector2(.06f,.57f),new Vector2(.94f,.96f)).gameObject.AddComponent<Image>();art.sprite=preview;art.preserveAspect=true;art.raycastTarget=false;}
            else
            {
                var label=Label(Rect("ArtText",side,new Vector2(.06f,.57f),new Vector2(.94f,.96f)),selectedItem.Category==CustomizationCategory.Stamp?selectedItem.StampText:selectedItem.DisplayName,40,Color.white);
                if(selectedItem.Category==CustomizationCategory.Title)CustomizationTitleView.ApplyText(label,selectedItem);
            }
            string slot=CustomScope(selectedItem);
            string info=selectedItem.DisplayName+" / "+selectedItem.Rarity+"\n"+selectedItem.Theme+"\n"+selectedItem.Description+"\n"+selectedItem.AcquisitionHint;
            if(selectedItem.Category==CustomizationCategory.Title)
            {
                var requirement=AchievementService.Catalog.ValidDefinitions().FirstOrDefault(d=>d.TitleRewardIds().Contains(selectedItem.Id));
                if(requirement!=null)
                {
                    long current=progress.Achievements.Unlocks.Any(u=>u!=null&&u.Id==requirement.Id)?requirement.Target:AchievementService.Count(progress.Achievements,requirement);
                    info=selectedItem.DisplayName+" / "+selectedItem.Rarity+"\n"+selectedItem.Theme+"\n"+requirement.Description+
                        "\n進捗 "+Math.Min(current,requirement.Target)+" / "+requirement.Target;
                }
            }
            info+="\n入手："+(selectedItem.GachaEligible?"ガチャ ":"")+(selectedItem.TicketEligible?"選択権 ":"")+
                (!selectedItem.GachaEligible&&!selectedItem.TicketEligible?"実績・その他":"");
            if(selectedItem.GachaEligible)
            {
                var prize=GachaService.GetRegisteredPrizes(catalog).Find(p=>p.Customization==selectedItem);
                if(prize!=null)
                {
                    int season=SeasonGacha.Of(prize);
                    var entry=GachaService.GetDrawPool(catalog,season,out _).Find(p=>p.Prize.Key==prize.Key);
                    info+=" / "+(season==0?"通常":SeasonGacha.Names[season]+"開催時")+" "+GachaChanceText(entry?.Chance??0)+" / 回";
                }
            }
            if(selectedItem.Category==CustomizationCategory.Costume)info+="\n対象："+CharacterName(slot);
            if(selectedItem.Category==CustomizationCategory.Stamp)info+="\n装備 "+state.Stamps.Count+" / 8";
            Label(Rect("Info",side,new Vector2(.04f,.23f),new Vector2(.96f,.56f)),info,25,Color.white);
            bool owned=CustomizationService.IsOwned(state,selectedItem), equipped=CustomEquipped(selectedItem,state);
            bool canClaim=!owned&&GachaService.CanRedeem(catalog,progress,GachaService.KindFor(selectedItem.Category),selectedItem.Id);
            string equipLabel=!owned?(selectedItem.TicketEligible?"選択権1枚で解放":"未解放"):
                selectedItem.Category==CustomizationCategory.Stamp&&equipped?"スタンプを外す":equipped?"装備中":"装備する";
            var equip=MakeButton(side,equipLabel,new Vector2(.04f,.13f),new Vector2(.96f,.22f),()=>{
                if(owned) ChangeCustomization(selectedItem,false);
                else RedeemPrize(GachaService.KindFor(selectedItem.Category),selectedItem.Id);
            });
            equip.interactable=canClaim||owned&&(!equipped||selectedItem.Category==CustomizationCategory.Stamp);
            if(selectedItem.Category==CustomizationCategory.Bgm)
                MakeButton(side,"試聴",new Vector2(.04f,.025f),new Vector2(.47f,.11f),()=>PreviewCustomizationBgm(selectedItem)).interactable=owned;
            var reset=MakeButton(side,selectedItem.Category==CustomizationCategory.Stamp?"全スタンプ解除":"既定に戻す",new Vector2(selectedItem.Category==CustomizationCategory.Bgm ? .50f : .04f,.025f),new Vector2(.96f,.11f),()=>ChangeCustomization(selectedItem,true));
            reset.interactable=selectedItem.Category==CustomizationCategory.Stamp?state.Stamps.Count>0:state.Slots.Any(x=>x.Category==selectedItem.Category&&x.Scope==slot);
        }

        private static Sprite CustomPreview(CustomizationItemData item) => item.Preview!=null?item.Preview:
            item.Category==CustomizationCategory.Costume&&item.Appearance!=null?item.Appearance.NormalIcon:item.StampImage;
        private static string CustomScope(CustomizationItemData item) => item.Category==CustomizationCategory.Costume?(item.Appearance?.CharacterId??""):item.Category==CustomizationCategory.Bgm?"match":"";
        private static bool CustomEquipped(CustomizationItemData item,CustomizationState state) => item.Category==CustomizationCategory.Stamp?state.Stamps.Contains(item.Id):
            state.Slots.Any(x=>x.Category==item.Category&&x.Scope==CustomScope(item)&&x.ItemId==item.Id);
        private void ChangeCustomization(CustomizationItemData item,bool reset)
        {
            try
            {
                bool saved;
                if(item.Category==CustomizationCategory.Stamp)
                {
                    var list=new List<string>(progress.Customization.Stamps);
                    if(reset)list.Clear();else if(!list.Remove(item.Id))list.Add(item.Id);
                    saved=CustomizationService.TrySetStamps(list);
                }
                else saved=CustomizationService.TryEquip(item.Category,CustomScope(item),reset?"":item.Id);
                if(saved)
                {
                    foreach(var view in canvas.GetComponentsInChildren<CustomizationTitleView>(true))view.Refresh();
                    Render("装備を保存しました。");
                }
                else Render("変更なし / 未解放・装備枠上限・素材設定を確認してください。");
            }
            catch(Exception e){Debug.LogException(e,this);Render("装備の保存に失敗しました。");}
        }
        private void PreviewCustomizationBgm(CustomizationItemData item)
        {
            var audio=AudioManager.Instance;
            if(audio==null||!audio.HasSound(item.SoundId,AudioBus.Bgm)){notice.text="SoundCatalogのBGM登録を確認してください。";return;}
            if(string.IsNullOrEmpty(previewPlaying))previewBefore=audio.CurrentBgm;
            if(audio.PlayBgm(item.SoundId)){previewPlaying=item.SoundId;notice.text="試聴中："+item.DisplayName;}
        }
        private void StopCustomizationPreview()
        {
            if(string.IsNullOrEmpty(previewPlaying))return;
            var audio=AudioManager.Instance;
            if(audio!=null&&audio.CurrentBgm==previewPlaying&&!audio.PlayBgm(previewBefore))audio.StopBgm();
            previewPlaying=null;previewBefore=null;
        }

        private void RenderCollection()
        {
            var prizes = GachaService.GetPrizes(catalog).FindAll(p => page == Page.Characters ? p.Kind == PrizeKind.Character : GachaService.IsDesign(p.Kind));
            int owned = prizes.FindAll(p => GachaService.IsOwned(catalog,progress,p)).Count;
            Label(Rect("Count",body,new Vector2(0,.91f),new Vector2(.62f,1)),
                $"{(page == Page.Characters ? "キャラクター" : "デザイン")}  {owned} / {prizes.Count}" +
                (page == Page.Characters && catalog.IsDebugUnlockActive ? "  [DEBUG使用可]" : ""),30,gold);
            float gridRight=page==Page.Characters?.55f:.62f;
            var left = Rect("Grid",body,new Vector2(0,0),new Vector2(gridRight,.90f));
            left.gameObject.AddComponent<Image>().color = surface;
            var scroll = left.gameObject.AddComponent<ScrollRect>();
            var viewport = Rect("Viewport",left,Vector2.zero,Vector2.one);
            viewport.gameObject.AddComponent<Image>().color = surface;
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Rect("Content",viewport,new Vector2(0,1),Vector2.one);
            content.pivot = new Vector2(.5f,1);
            var grid = content.gameObject.AddComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 4;
            grid.spacing = new Vector2(8,8);
            grid.padding = new RectOffset(8,8,8,8);
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport; scroll.content = content; scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            Canvas.ForceUpdateCanvases();
            float cellWidth = Mathf.Max(40,(viewport.rect.width-40)/4);
            grid.cellSize = new Vector2(cellWidth, Mathf.Clamp(cellWidth*.90f,70,190));
            foreach (var prize in prizes)
            {
                var captured = prize;
                bool unlocked = GachaService.IsOwned(catalog,progress,prize);
                var cell = Rect("Prize_"+prize.Key,content,Vector2.zero,Vector2.one);
                var image = cell.gameObject.AddComponent<Image>();
                image.color = unlocked ? Color.Lerp(surface,prize.Color,.35f) : background;
                var button = cell.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                UIButtonSound.Attach(button);
                button.onClick.AddListener(()=>{selected=captured; RenderDetails();});
                string state = unlocked ? "解放済" : "未解放";
                if (prize.Kind == PrizeKind.Character && catalog.IsInitiallyUnlocked(prize.Id)) state = "初期";
                DrawPrize(cell,prize,state,Color.white);
            }
            detail = Rect("Detail",body,new Vector2(gridRight+.025f,0),Vector2.one);
            detail.gameObject.AddComponent<Image>().color = surface;
            if (selected == null || !prizes.Exists(p=>p.Key == selected.Key))
                selected = prizes.Count>0 ? prizes[0] : null;
            RenderDetails();
        }

        /// <summary>図鑑の詳細だけ差し替える。スクロール位置は維持する。</summary>
        private void RenderDetails()
        {
            foreach (Transform child in detail) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
            if (selected == null)
            {
                Label(Rect("Empty",detail,new Vector2(.05f,.2f),new Vector2(.95f,.95f)), "未登録です。\nCharacterCatalogから報酬を追加できます。",28,Color.white);
                if (page == Page.Designs) ResetDesignButtons(detail);
                return;
            }
            bool owned = GachaService.IsOwned(catalog,progress,selected);
            var art = Rect("Preview",detail,new Vector2(.04f,selected.Kind==PrizeKind.Character?.81f:.78f),new Vector2(.96f,.99f));
            DrawPrize(art,selected,owned ? "解放済" : "未解放",Color.white);
            if(selected.Kind==PrizeKind.Character)
            {
                DrawGuideTabs(detail);
                AbilityDetailLayout.ScrollText(detail,font,Describe(selected),25,new Vector2(.05f,.24f),new Vector2(.95f,.635f),out _);
            }
            else
            {
                AbilityDetailLayout.ScrollText(detail,font,Describe(selected),25,new Vector2(.05f,.24f),new Vector2(.95f,.77f),out _);
            }
            if (selected.Kind == PrizeKind.Character)
            {
                var claim = MakeButton(detail,owned ? "解放済み" : "選択権 1枚で解放",new Vector2(.05f,.12f),new Vector2(.95f,.21f),Redeem);
                claim.interactable = !owned && progress.SelectionTickets>0;
                MakeButton(detail,"衣装一覧",new Vector2(.05f,.025f),new Vector2(.95f,.105f),()=>OpenCharacterCostumes(selected.Id));
            }
            else
            {
                bool claimable=(catalog.Gacha??new GachaSettings()).AllowDesignTickets;
                var equip=MakeButton(detail,owned?"選択したデザインを使用":claimable?"選択権1枚で解放":"未解放",new Vector2(.05f,.14f),new Vector2(.95f,.22f),()=>{
                    if(owned) Equip(selected.Kind,selected.Id); else Redeem();
                });
                equip.interactable=owned||GachaService.CanRedeem(catalog,progress,selected.Kind,selected.Id);
                ResetDesignButtons(detail);
            }
        }

        private void ResetDesignButtons(RectTransform parent)
        {
            MakeButton(parent,"表面 初期",new Vector2(.05f,.04f),new Vector2(.34f,.12f),()=>Equip(PrizeKind.Face,""));
            MakeButton(parent,"裏面 初期",new Vector2(.355f,.04f),new Vector2(.645f,.12f),()=>Equip(PrizeKind.Back,""));
            MakeButton(parent,"盤面 初期",new Vector2(.66f,.04f),new Vector2(.95f,.12f),()=>Equip(PrizeKind.Board,""));
        }

        /// <summary>図鑑にゲーム別能力・連携・実プレイ統計を表示する。</summary>
        private string Describe(GachaPrize prize)
        {
            if (prize.Kind != PrizeKind.Character)
            {
                string current = prize.Kind==PrizeKind.Face?progress.FaceId:prize.Kind==PrizeKind.Back?progress.BackId:progress.BoardId;
                return (current==prize.Id?"装備中\n":"") + "種類: " +
                    (prize.Kind==PrizeKind.Face?"カード表面":prize.Kind==PrizeKind.Back?"カード裏面":"盤面");
            }
            return DescribeCharacter(prize.Character);
        }

        private void Redeem()
        {
            if(selected!=null) RedeemPrize(selected.Kind,selected.Id);
        }

        /// <summary>選択権を使用し、同じ詳細ページで所持状態を更新する。</summary>
        private void RedeemPrize(PrizeKind kind,string id)
        {
            if (busy) return;
            busy=true;
            try { Render(GachaService.TryRedeem(catalog,kind,id)?"報酬を解放しました。":"選択権または解放状態を確認してください。"); }
            catch(Exception exception){Debug.LogException(exception,this);Render("解放処理に失敗しました。");}
            finally{busy=false;}
        }

        private void Equip(PrizeKind kind,string id)
        {
            if (busy) return;
            busy=true;
            try{Render(GachaService.TryEquip(catalog,kind,id)?"デザインを保存しました。":"変更なし / 未解放のデザインです。");}
            catch(Exception exception){Debug.LogException(exception,this);Render("デザインの保存に失敗しました。");}
            finally{busy=false;}
        }

        private void DrawPrize(RectTransform rect,GachaPrize prize,string status,Color textColor)
        {
            // 素材未設定時は色と文字だけを表示する。既存画像への依存を増やさない。
            if(prize!=null&&prize.Preview!=null)
            {
                var image=Rect("Image",rect,new Vector2(.08f,.30f),new Vector2(.92f,.95f)).gameObject.AddComponent<Image>();
                image.sprite=prize.Preview;image.preserveAspect=true;image.raycastTarget=false;
                if (prize.Kind==PrizeKind.Character && prize.Character!=null)
                {
                    var style=page==Page.Characters?prize.Character.EquippedAppearance:prize.Character.Appearance;
                    var portrait=CircularCutinPortrait.Create(image);
                    portrait.Apply(style!=null&&style.NormalIcon!=null?style.NormalIcon:prize.Preview,style!=null?style.AccentColor:gold,3f,style);
                }
                else if(prize.Kind==PrizeKind.Costume&&prize.Customization!=null&&prize.Customization.Appearance!=null)
                {
                    var style=prize.Customization.Appearance;
                    CircularCutinPortrait.Create(image).Apply(style.NormalIcon??prize.Preview,style.AccentColor,3f,style);
                }
            }
            else if(prize?.Customization!=null)
            {
                var item=prize.Customization;
                var art=Label(Rect("ItemText",rect,new Vector2(.06f,.32f),new Vector2(.94f,.94f)),
                    item.Category==CustomizationCategory.Stamp?item.StampText:item.Category==CustomizationCategory.Bgm?"♪ BGM":item.DisplayName,34,textColor);
                if(item.Category==CustomizationCategory.Title) CustomizationTitleView.ApplyText(art,item);
            }
            else if(prize!=null)
            {
                var swatch=Rect("Color",rect,new Vector2(.24f,.36f),new Vector2(.76f,.90f)).gameObject.AddComponent<Image>();
                swatch.color=prize.Color;swatch.raycastTarget=false;
            }
            Label(Rect("Name",rect,new Vector2(.02f,0),new Vector2(.98f,.31f)),
                (prize==null?"":prize.Name+"\n")+
                (prize?.Customization!=null?CustomizationService.CategoryName(prize.Customization.Category)+" / "+prize.Customization.Rarity+" / ":"")+status,22,textColor);
        }

        private static RectTransform Rect(string name,Transform parent,Vector2 min,Vector2 max)
        {
            var go=new GameObject(name,typeof(RectTransform));go.layer=parent.gameObject.layer;
            var rect=(RectTransform)go.transform;rect.SetParent(parent,false);
            rect.anchorMin=min;rect.anchorMax=max;rect.offsetMin=Vector2.zero;rect.offsetMax=Vector2.zero;
            return rect;
        }

        private TMP_Text Label(RectTransform rect,string value,float size,Color color)
        {
            var label=rect.gameObject.AddComponent<TextMeshProUGUI>();
            if(font!=null)label.font=font;
            label.text=value;label.color=color;label.fontSize=size;label.richText=false;
            label.enableAutoSizing=true;label.fontSizeMin=12;label.fontSizeMax=size;
            label.alignment=TextAlignmentOptions.Center;label.raycastTarget=false;
            return label;
        }

        private Button MakeButton(Transform parent,string value,Vector2 min,Vector2 max,UnityEngine.Events.UnityAction action)
        {
            var rect=Rect(value,parent,min,max);
            var image=rect.gameObject.AddComponent<Image>();image.color=gold;
            var button=rect.gameObject.AddComponent<Button>();button.targetGraphic=image;UIButtonSound.Attach(button);button.onClick.AddListener(action);
            Label(Rect("Label",rect,Vector2.zero,Vector2.one),value,28,background);
            return button;
        }

        private void OnDisable()
        {
            StopReveal();
            if(panel!=null)panel.gameObject.SetActive(false);
            RestoreTitleInput();
            RestoreGachaMusic();
            StopCustomizationPreview();
        }

        private void OnDestroy()
        {
            StopReveal();
            if(panel!=null)Destroy(panel.gameObject);
        }
    }
}
