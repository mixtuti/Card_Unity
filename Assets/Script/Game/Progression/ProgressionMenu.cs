using Framework.Audio;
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
    public sealed class ProgressionMenu : MonoBehaviour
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

        private enum Page { Gacha, Characters, Designs }
        private Page page;
        /// <summary>ガチャを開く前のBGM。曲が登録された時だけ一時的に切り替える。</summary>
        private string beforeGachaBgm;
        /// <summary>ガチャ曲への切替が成功したか。</summary>
        private bool gachaMusic;
        private RectTransform panel;
        private RectTransform body;
        private TMP_Text header;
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
        public void OpenGacha() => Open(Page.Gacha);
        public void OpenCharacters() => Open(Page.Characters);
        public void OpenDesigns() => Open(Page.Designs);

        private void Open(Page next)
        {
            if (busy || (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading)) return;
            if (catalog == null) { Debug.LogError("ProgressionMenuにCharacterCatalogを登録してください。", this); return; }
            if (canvas == null) canvas = GetComponentInParent<Canvas>();
            if (canvas == null) { Debug.LogError("ProgressionMenuにCanvasを登録してください。", this); return; }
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
            StopReveal();
            if (panel != null) panel.gameObject.SetActive(false);
            RestoreTitleInput();
            RestoreGachaMusic();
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
            header = Label(Rect("Balance", panel, new Vector2(.04f,.91f), new Vector2(.73f,.99f)), "", 32, Color.white);
            header.alignment = TextAlignmentOptions.MidlineLeft;
            defaultFocus = MakeButton(panel, "閉じる", new Vector2(.83f,.925f), new Vector2(.97f,.985f), Close);
            MakeButton(panel, "ガチャ", new Vector2(.04f,.83f), new Vector2(.32f,.90f), OpenGacha);
            MakeButton(panel, "キャラクター", new Vector2(.36f,.83f), new Vector2(.64f,.90f), OpenCharacters);
            MakeButton(panel, "デザイン", new Vector2(.68f,.83f), new Vector2(.96f,.90f), OpenDesigns);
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
            body = Rect("Page", panel, new Vector2(.035f,.075f), new Vector2(.965f,.81f));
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
                if (page == Page.Gacha) RenderGacha();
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

        private void RenderGacha()
        {
            var settings = catalog.Gacha ?? new GachaSettings();
            GachaService.GetWeights(catalog, out long characterWeight, out long designWeight, out long emptyWeight);
            long total = characterWeight + designWeight + emptyWeight;
            string rates = total == 0 ? "抽選比率が未設定" :
                $"キャラ {100.0*characterWeight/total:0.#}%  /  デザイン {100.0*designWeight/total:0.#}%  /  空振り {100.0*emptyWeight/total:0.#}%";
            Label(Rect("Rates",body,new Vector2(.02f,.87f),new Vector2(.98f,1)), rates + "\n重複・空振り " + settings.MissesPerTicket + "回でキャラ選択権（累積）", 28, Color.white);
            Label(Rect("Totals",body,new Vector2(.02f,0),new Vector2(.98f,.09f)),
                $"総抽選 {progress.Draws}回　新規キャラ {progress.NewCharacters}　新規デザイン {progress.NewDesigns}　外れ {progress.Misses}　消費 {progress.CoinsSpent:N0}", 23, Color.white);
            bool hasPrize = GachaService.GetPrizes(catalog).Exists(p => !GachaService.IsOwned(catalog, progress,p) &&
                (p.Kind == PrizeKind.Character ? characterWeight > 0 : designWeight > 0));
            var one = MakeButton(body,"1回  " + settings.CostPerDraw + " COIN",new Vector2(.07f,.11f),new Vector2(.47f,.22f),()=>Draw(1));
            var ten = MakeButton(body,"10回  " + (10L*settings.CostPerDraw) + " COIN",new Vector2(.53f,.11f),new Vector2(.93f,.22f),()=>Draw(10));
            bool valid = settings.CostPerDraw > 0 && settings.MissesPerTicket > 0 && hasPrize;
            one.interactable = valid && balance >= settings.CostPerDraw;
            ten.interactable = valid && balance >= 10L*settings.CostPerDraw;
            if (!hasPrize && string.IsNullOrEmpty(notice.text)) notice.text = "抽選で獲得できる未解放報酬はありません。";
            if (lastResults.Count == 0)
            {
                pendingDrawSound = null;
                Label(Rect("Ready",body,new Vector2(.08f,.25f),new Vector2(.92f,.84f)),
                    "対戦で集めたコインで仲間やデザインを解放しよう！", 38,gold);
                return;
            }
            var sequence = DOTween.Sequence().SetUpdate(true);
            resultTween = sequence;
            for (int i = 0; i < lastResults.Count; i++)
            {
                int columns = lastResults.Count == 1 ? 1 : 5;
                int column = i % columns;
                int row = i / columns;
                float width = lastResults.Count == 1 ? .32f : .18f;
                float left = lastResults.Count == 1 ? .34f : .02f + column*.196f;
                float top = lastResults.Count == 1 ? .84f : .84f - row*.29f;
                float bottom = lastResults.Count == 1 ? .27f : top-.265f;
                var cell = Rect("Result"+i,body,new Vector2(left,bottom),new Vector2(left+width,top));
                var result = lastResults[i];
                cell.gameObject.AddComponent<Image>().color = result.IsNew ? gold : surface;
                DrawPrize(cell,result.Prize,result.Prize == null ? "空振り" : result.IsNew ? "NEW" : "重複",
                    result.IsNew ? background : Color.white);
                if (result.TicketsGranted > 0)
                    Label(Rect("Ticket",cell,new Vector2(0,.77f),Vector2.one), "選択権 +" + result.TicketsGranted,24,result.IsNew?background:gold);
                if (revealSeconds > 0)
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
            if (revealSeconds <= 0) StopReveal();
        }

        /// <summary>抽選は演出より先に同期保存してから表示する。</summary>
        private void Draw(int count)
        {
            if (busy) return;
            busy = true;
            try
            {
                if (GachaService.TryDraw(catalog,count,out var results,out string message))
                {
                    lastResults = results;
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

        private void RenderCollection()
        {
            var prizes = GachaService.GetPrizes(catalog).FindAll(p => page == Page.Characters ? p.Kind == PrizeKind.Character : p.Kind != PrizeKind.Character);
            int owned = prizes.FindAll(p => GachaService.IsOwned(catalog,progress,p)).Count;
            Label(Rect("Count",body,new Vector2(0,.91f),new Vector2(.62f,1)),
                $"{(page == Page.Characters ? "キャラクター" : "デザイン")}  {owned} / {prizes.Count}" +
                (page == Page.Characters && catalog.IsDebugUnlockActive ? "  [DEBUG使用可]" : ""),30,gold);
            var left = Rect("Grid",body,new Vector2(0,0),new Vector2(.62f,.90f));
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
            detail = Rect("Detail",body,new Vector2(.65f,0),Vector2.one);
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
            var art = Rect("Preview",detail,new Vector2(.04f,.78f),new Vector2(.96f,.99f));
            DrawPrize(art,selected,owned ? "解放済" : "未解放",Color.white);
            var textArea = Rect("Description",detail,new Vector2(.05f,.24f),new Vector2(.95f,.77f));
            var scroll = textArea.gameObject.AddComponent<ScrollRect>();
            textArea.gameObject.AddComponent<Image>().color = background;
            textArea.gameObject.AddComponent<RectMask2D>();
            var content = Rect("Text",textArea,new Vector2(0,1),Vector2.one);
            content.pivot = new Vector2(.5f,1);
            var label = Label(content,Describe(selected),23,Color.white);
            label.enableAutoSizing=false;
            label.alignment=TextAlignmentOptions.TopLeft;
            label.margin=new Vector4(10,8,10,8);
            var fit=content.gameObject.AddComponent<ContentSizeFitter>();fit.verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport=textArea;scroll.content=content;scroll.horizontal=false;scroll.movementType=ScrollRect.MovementType.Clamped;
            if (selected.Kind == PrizeKind.Character)
            {
                var claim = MakeButton(detail,owned ? "解放済み" : "選択権 1枚で解放",new Vector2(.05f,.05f),new Vector2(.95f,.20f),Redeem);
                claim.interactable = !owned && progress.SelectionTickets>0;
            }
            else
            {
                var equip=MakeButton(detail,"選択したデザインを使用",new Vector2(.05f,.14f),new Vector2(.95f,.22f),()=>Equip(selected.Kind,selected.Id));
                equip.interactable=owned;
                ResetDesignButtons(detail);
            }
        }

        private void ResetDesignButtons(RectTransform parent)
        {
            MakeButton(parent,"表面 初期",new Vector2(.05f,.04f),new Vector2(.34f,.12f),()=>Equip(PrizeKind.Face,""));
            MakeButton(parent,"裏面 初期",new Vector2(.355f,.04f),new Vector2(.645f,.12f),()=>Equip(PrizeKind.Back,""));
            MakeButton(parent,"盤面 初期",new Vector2(.66f,.04f),new Vector2(.95f,.12f),()=>Equip(PrizeKind.Board,""));
        }

        /// <summary>図鑑に既存能力・連携・実プレイ統計を表示する。未翻訳の列挙値は開発用表記。</summary>
        private string Describe(GachaPrize prize)
        {
            if (prize.Kind != PrizeKind.Character)
            {
                string current = prize.Kind==PrizeKind.Face?progress.FaceId:prize.Kind==PrizeKind.Back?progress.BackId:progress.BoardId;
                return (current==prize.Id?"装備中\n":"") + "種類: " +
                    (prize.Kind==PrizeKind.Face?"カード表面":prize.Kind==PrizeKind.Back?"カード裏面":"盤面");
            }
            var character = prize.Character;
            var text = new StringBuilder();
            if (!string.IsNullOrEmpty(character.Description)) text.AppendLine(character.Description).AppendLine();
            var stat=progress.CharacterStats.Find(s=>s!=null&&s.CharacterId==character.CharacterId);
            text.AppendLine("【対戦記録】");
            text.AppendLine(stat==null?"試合 0 / 勝利 0":$"試合 {stat.Matches} / 勝利 {stat.Wins} / {stat.Rounds}局");
            if (statistics==null) statistics=new AbilityStatisticsStore(abilityStatisticsFile);
            text.AppendLine().AppendLine("【固有能力】");
            if (character.PokerAbility!=null)
                foreach (var rule in character.PokerAbility.CreateSnapshot().Rules)
                {
                    if (rule==null) continue;
                    text.AppendLine(rule.DisplayName);
                    text.Append("  ").Append(rule.Condition).Append(" / 最大 ").Append(rule.MaxUses==0?"無制限":rule.MaxUses.ToString()).AppendLine();
                    if (rule.CooldownRounds>0) text.AppendLine("  休止 "+rule.CooldownRounds+"局");
                    if (rule.Action!=PokerAbilityAction.None) text.AppendLine("  "+rule.Action+" / "+rule.ActionAmount);
                    foreach (var effect in rule.Effects??Array.Empty<PokerAbilityEffect>())
                        if(effect!=null) text.AppendLine("  "+effect.Type+" "+effect.Points);
                    text.AppendLine("  発動 "+ActivationCount(character.CharacterId,rule.AbilityId));
                }
            text.AppendLine().AppendLine("【連携能力】");
            foreach (var rule in bondCatalog!=null?bondCatalog.CreateSnapshot():PokerBondPresets.Create())
            {
                if (rule.FirstCharacterId!=character.CharacterId&&rule.SecondCharacterId!=character.CharacterId) continue;
                string partner=rule.FirstCharacterId==character.CharacterId?rule.SecondCharacterId:rule.FirstCharacterId;
                var target=catalog.GetOrderedCharacters().Find(c=>c.CharacterId==partner);
                text.AppendLine(rule.DisplayName+" / "+(target!=null?target.DisplayName:partner));
                text.AppendLine("  "+rule.Condition+" / "+rule.Points+"点 / 発動 "+ActivationCount("bond:"+rule.BondId,"bond:"+rule.BondId));
            }
            return text.ToString();
        }

        private string ActivationCount(string characterId,string abilityId)
        {
            if (statistics==null||!statistics.IsWritable) return "--";
            long count=0;
            foreach(var entry in statistics.Data.Entries)
                if(entry!=null&&entry.IsHuman&&entry.GameId=="poker"&&entry.CharacterId==characterId&&entry.AbilityId==abilityId)
                    count+=entry.ActivatedCount;
            return count.ToString();
        }

        private void Redeem()
        {
            if (busy || selected==null) return;
            busy=true;
            try { Render(GachaService.TryRedeem(catalog,selected.Id)?"キャラクターを解放しました。":"選択権または解放状態を確認してください。"); }
            catch(Exception exception){Debug.LogException(exception,this);Render("解放処理に失敗しました。");}
            finally{busy=false;}
        }

        private void Equip(PrizeKind kind,string id)
        {
            if (busy) return;
            busy=true;
            try{Render(GachaService.TryEquip(catalog,kind,id)?"デザインを保存しました。":"未解放のデザインです。");}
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
                    var style=prize.Character.Appearance;
                    var portrait=CircularCutinPortrait.Create(image);
                    portrait.Apply(prize.Preview,style!=null?style.AccentColor:gold,3f,style);
                }
            }
            else if(prize!=null)
            {
                var swatch=Rect("Color",rect,new Vector2(.24f,.36f),new Vector2(.76f,.90f)).gameObject.AddComponent<Image>();
                swatch.color=prize.Color;swatch.raycastTarget=false;
            }
            Label(Rect("Name",rect,new Vector2(.02f,0),new Vector2(.98f,.31f)),
                (prize==null?"":prize.Name+"\n")+status,22,textColor);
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
        }

        private void OnDestroy()
        {
            StopReveal();
            if(panel!=null)Destroy(panel.gameObject);
        }
    }
}
