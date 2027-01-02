using System;
using System.Collections.Generic;
using System.Linq;
using Game.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Framework.Achievements.UI
{
    /// <summary>共通の実績一覧。ページ式にしてマウス・キーボード・InControlで操作できる。</summary>
    public sealed class AchievementMenu : MonoBehaviour
    {
        private const int PageSize = 6;
        private TMP_InputField pageInput;
        private readonly List<Selectable> suspended = new List<Selectable>();
        private GameObject previousFocus;
        private Canvas canvas;
        private RectTransform rows;
        private TMP_FontAsset font;
        private RectTransform totalTrack;
        private TMP_Text raritySummary;
        private string search = "";
        private TMP_InputField searchInput;
        private TMP_Text summary, filterLabel, gameLabel, pageLabel, categoryLabel, rarityLabel, characterLabel, sortLabel;
        private Button close, prev, next;
        private AchievementGame game = AchievementGame.Any;
        // 0=全て、1=解除済、2=未解除。
        private int filter, page, categoryFilter, rarityFilter, characterIndex, sort;
        private static readonly string[] Categories = {"全分類","戦績","特殊条件","能力","連携","キャラ","収集","敗北","観戦","カレンダー","実績ハンター","オンライン","隠し実績"};
        private bool closed;

        /// <summary>同じCanvasに二重生成しない。必要なUIは自動で構築する。</summary>
        public static void Open(Canvas canvas, TMP_FontAsset fallback)
        {
            if (canvas.GetComponentInChildren<AchievementMenu>(true) != null) return;
            AchievementService.Reconcile();
            var root = AchievementUi.Fill(canvas.transform,"GeneratedAchievementMenu");
            root.SetAsLastSibling();
            var menu = root.gameObject.AddComponent<AchievementMenu>();
            menu.canvas = canvas;
            var settings = AchievementService.Catalog;
            menu.font = settings.Font != null ? settings.Font :
                settings.Theme != null && settings.Theme.DefaultFont != null ? settings.Theme.DefaultFont :
                fallback != null ? fallback : AchievementUi.Font;
            menu.Build(root);
        }

        /// <summary>背面操作を止めて一覧、フィルター、ページ切替を作る。</summary>
        private void Build(RectTransform root)
        {
            previousFocus = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            foreach (var s in canvas.GetComponentsInChildren<Selectable>(true))
                if (s != null && s.interactable && s.gameObject.activeInHierarchy && !s.transform.IsChildOf(root))
                { suspended.Add(s); s.interactable = false; }
            AchievementUi.Image(root,new Color32(0,0,0,195),true);
            var box = AchievementUi.Rect(root,"Window",new Vector2(.08f,.055f),new Vector2(.92f,.945f),Vector2.zero,Vector2.zero);
            AchievementUi.Image(box,AchievementUi.Background,true);
            var top = Area(box,"Header",.03f,.90f,.97f,.99f);
            AchievementUi.Label(Area(top,"Title",0,0,.25f,1),"実績",52,font,AchievementUi.Gold);
            summary = AchievementUi.Label(Area(top,"Summary",.25f,0,.765f,1),"",24,font,AchievementUi.Text);
            close = MakeButton(Area(top,"Close",.82f,.15f,1,.85f),"閉じる",Close,out _);
            totalTrack = Area(box,"TotalProgress",.03f,.875f,.97f,.895f);
            AchievementUi.Image(totalTrack,AchievementUi.Panel);
            raritySummary = AchievementUi.Label(Area(box,"RaritySummary",.03f,.84f,.97f,.875f),"",23,font,AchievementUi.Gold,TextAlignmentOptions.Center);
            MakeButton(Area(box,"Filter",.03f,.765f,.23f,.835f),"",() => { filter = (filter+1)%4; page=0; Refresh(); },out filterLabel);
            MakeButton(Area(box,"GameFilter",.24f,.765f,.51f,.835f),"",() => { game = (AchievementGame)(((int)game+1)%7); page=0; Refresh(); },out gameLabel);
            MakeButton(Area(box,"CategoryFilter",.52f,.765f,.73f,.835f),"",() => { categoryFilter=(categoryFilter+1)%Categories.Length; page=0; Refresh(); },out categoryLabel);
            MakeButton(Area(box,"RarityFilter",.74f,.765f,.97f,.835f),"",() => { rarityFilter=(rarityFilter+1)%6; page=0; Refresh(); },out rarityLabel);
            MakeButton(Area(box,"CharacterPrev",.03f,.69f,.10f,.755f),"◀",() => MoveCharacter(-1),out _);
            MakeButton(Area(box,"CharacterFilter",.11f,.69f,.40f,.755f),"",() => MoveCharacter(1),out characterLabel);
            MakeButton(Area(box,"CharacterNext",.41f,.69f,.48f,.755f),"▶",() => MoveCharacter(1),out _);
            MakeButton(Area(box,"Sort",.50f,.69f,.75f,.755f),"",() => {sort=(sort+1)%5;page=0;Refresh();},out sortLabel);
            MakeButton(Area(box,"Reset",.76f,.69f,.97f,.755f),"絞り込み解除",() => {filter=page=categoryFilter=rarityFilter=characterIndex=sort=0;search="";searchInput.SetTextWithoutNotify("");game=AchievementGame.Any;Refresh();},out _);
            var searchRect = Area(box,"Search",.03f,.615f,.97f,.68f);
            AchievementUi.Image(searchRect,AchievementUi.Panel,true);
            searchInput = searchRect.gameObject.AddComponent<TMP_InputField>();
            var viewport = Area(searchRect,"Viewport",.02f,.05f,.98f,.95f);
            viewport.gameObject.AddComponent<RectMask2D>();
            var value = AchievementUi.Label(AchievementUi.Fill(viewport,"Value"),"",26,font,AchievementUi.Text);
            var hint = AchievementUi.Label(AchievementUi.Fill(viewport,"Hint"),"実績名・条件を検索",24,font,AchievementUi.Gold);
            searchInput.textViewport = viewport;
            searchInput.textComponent = value;
            searchInput.placeholder = hint;
            searchInput.onValueChanged.AddListener(v => { search=v; page=0; Refresh(); });
            rows = Area(box,"Rows",.03f,.12f,.97f,.605f);
            prev = MakeButton(Area(box,"Previous",.03f,.025f,.21f,.095f),"前へ",() => { page--; Refresh(); },out _);
            next = MakeButton(Area(box,"Next",.765f,.025f,.97f,.095f),"次へ",() => { page++; Refresh(); },out _);
            var pageRect = Area(box,"PageInput",.31f,.025f,.44f,.095f);
            var pageImage = AchievementUi.Image(pageRect,new Color32(52,67,60,255),true);
            pageInput = pageRect.gameObject.AddComponent<TMP_InputField>();
            pageInput.targetGraphic = pageImage;
            var pageViewport = Area(pageRect,"Viewport",.05f,.05f,.95f,.95f);
            pageViewport.gameObject.AddComponent<RectMask2D>();
            pageInput.textViewport = pageViewport;
            pageInput.textComponent = AchievementUi.Label(AchievementUi.Fill(pageViewport,"Value"),"",26,font,Color.white,TextAlignmentOptions.Center);
            pageInput.contentType = TMP_InputField.ContentType.IntegerNumber;
            pageInput.characterLimit = 9;
            pageInput.onEndEdit.AddListener(v => { if(int.TryParse(v,out int number)) page=Mathf.Max(1,number)-1; Refresh(); });
            pageLabel = AchievementUi.Label(Area(box,"Page",.45f,.025f,.72f,.095f),"",26,font,AchievementUi.Text,TextAlignmentOptions.Left);
            Refresh();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(close.gameObject);
        }

        private static RectTransform Area(Transform parent,string name,float x,float y,float r,float t) =>
            AchievementUi.Rect(parent,name,new Vector2(x,y),new Vector2(r,t),Vector2.zero,Vector2.zero);

        private Button MakeButton(RectTransform rect,string label,UnityEngine.Events.UnityAction action,out TMP_Text text)
        {
            var image = AchievementUi.Image(rect,AchievementUi.Gold,true);
            var button = rect.gameObject.AddComponent<Button>(); button.targetGraphic=image;
            var colors=button.colors; colors.highlightedColor=new Color32(255,240,195,255); colors.selectedColor=colors.highlightedColor;
            colors.disabledColor=new Color32(100,110,102,255); button.colors=colors;
            text=AchievementUi.Label(AchievementUi.Fill(rect,"Label"),label,28,font,new Color32(25,34,29,255),TextAlignmentOptions.Center);
            button.onClick.AddListener(action);
            return button;
        }

        /// <summary>キャラクター一覧を前後に切り替える。0は全キャラ。</summary>
        private void MoveCharacter(int delta)
        {
            int count=(AchievementService.Catalog.Characters?.GetOrderedCharacters().Count??0)+1;
            characterIndex=(characterIndex+delta+count)%count;page=0;Refresh();
        }

        /// <summary>保存の再読み込みと条件による一覧絞り込み。進捗は表示だけで変更しない。</summary>
        private void Refresh()
        {
            foreach (Transform child in rows) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
            try
            {
                var settings = AchievementService.Catalog;
                var ledger = AchievementService.Read();
                var all = settings.ValidDefinitions().ToArray();
                var unlockedIds = new HashSet<string>(ledger.Unlocks.Where(x=>x!=null).Select(x=>x.Id));
                int pending=all.Count(d=>!AchievementService.IsAvailable(d,settings)&&!unlockedIds.Contains(d.Id));
                int unlocked=all.Count(d=>unlockedIds.Contains(d.Id));
                int total = all.Length-pending;
                float rate = total == 0 ? 0 : unlocked/(float)total;
                summary.text=unlocked+" / "+total+" 解除済み  "+rate.ToString("P1");
                foreach (Transform child in totalTrack) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
                if(rate>0) AchievementUi.Image(Area(totalTrack,"Fill",0,0,rate,1),AchievementUi.Gold);
                raritySummary.text=string.Join("     ",Enumerable.Range(0,5).Select(r=>AchievementCatalog.RarityName((AchievementRarity)r)+" "+all.Count(d=>(int)d.Rarity==r&&unlockedIds.Contains(d.Id))));
                filterLabel.text=filter==0?"表示：すべて":filter==1?"表示：解除済":filter==2?"表示：未解除":"表示：挑戦可能";
                gameLabel.text="ゲーム："+(game==AchievementGame.Any?"すべて":AchievementCatalog.GameName(game));
                categoryLabel.text=Categories[categoryFilter];
                rarityLabel.text=rarityFilter==0?"全レア度":AchievementCatalog.RarityName((AchievementRarity)(rarityFilter-1));
                var chars=settings.Characters?.GetOrderedCharacters();
                characterIndex=Mathf.Clamp(characterIndex,0,chars?.Count??0);
                string characterId=characterIndex==0?"":chars[characterIndex-1].CharacterId;
                characterLabel.text="キャラ："+(characterIndex==0?"すべて":chars[characterIndex-1].DisplayName);
                sortLabel.text=sort==0?"順序：登録順":sort==1?"順序：レア度":sort==2?"順序：達成率":sort==3?"順序：解除日時":"順序：名称";
                var query=all.Where(d=>(categoryFilter==0||(categoryFilter==12?d.HiddenUntilUnlocked:Category(d)==categoryFilter))&&
                    (rarityFilter==0||(int)d.Rarity==rarityFilter-1)&&(game==AchievementGame.Any||d.Game==game)&&
                    (string.IsNullOrEmpty(characterId)||d.CharacterId==characterId)&&
                    (filter==0||filter==1&&unlockedIds.Contains(d.Id)||filter==2&&!unlockedIds.Contains(d.Id)||
                        filter==3&&!unlockedIds.Contains(d.Id)&&AchievementService.IsAvailable(d,settings)));
                if(sort==1)query=query.OrderByDescending(d=>d.HiddenUntilUnlocked&&!unlockedIds.Contains(d.Id)?-1:(int)d.Rarity);
                if(sort==2)query=query.OrderByDescending(d=>d.HiddenUntilUnlocked&&!unlockedIds.Contains(d.Id)?0:Math.Min(1,AchievementService.Count(ledger,d)/(double)d.Target));
                if(!string.IsNullOrWhiteSpace(search)) query=query.Where(d=>(!d.HiddenUntilUnlocked||unlockedIds.Contains(d.Id))&&((d.Title??"").IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0||(d.Description??"").IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0));
                if(sort==3) query=query.OrderByDescending(d=>ledger.Unlocks.Find(u=>u!=null&&u.Id==d.Id)?.UnlockedUtc??"");
                if(sort==4) query=query.OrderBy(d=>d.HiddenUntilUnlocked&&!unlockedIds.Contains(d.Id)?"？？？":d.Title);
                var items=query.ToArray();
                int pages = Mathf.Max(1,Mathf.CeilToInt(items.Length/(float)PageSize));
                page = Mathf.Clamp(page,0,pages-1); prev.interactable=page>0; next.interactable=page+1<pages;
                pageInput.SetTextWithoutNotify((page+1).ToString());
                pageLabel.text="/ "+pages+" ページ";
                var slice=items.Skip(page*PageSize).Take(PageSize).ToArray();
                if (slice.Length==0) AchievementUi.Label(AchievementUi.Fill(rows,"Empty"),"該当する実績はありません。",32,font,AchievementUi.Text,TextAlignmentOptions.Center);
                for (int i=0;i<slice.Length;i++) DrawRow(slice[i],ledger,settings,i);
                // 無効になったページボタンにフォーカスが残らないようにする。
                var current=EventSystem.current;
                if(current!=null && ((current.currentSelectedGameObject==prev.gameObject&&!prev.interactable) ||
                    (current.currentSelectedGameObject==next.gameObject&&!next.interactable))) current.SetSelectedGameObject(close.gameObject);
            }
            catch (Exception e)
            {
                summary.text="実績データを読み込めません";
                prev.interactable=next.interactable=false;
                Debug.LogException(e,this);
            }
        }

        /// <summary>複数百件から探しやすい分類。キャラ指定実績はキャラ分類を優先する。</summary>
        private static int Category(AchievementDefinition d)
        {
            if(d.Category!=AchievementCategory.Auto)return (int)d.Category;
            if (!string.IsNullOrEmpty(d.CharacterId)) return 5;
            switch(d.Event)
            {
                case AchievementEvent.RuleFeature: case AchievementEvent.PokerHand: case AchievementEvent.BlackjackNatural:
                case AchievementEvent.OpponentDropped: case AchievementEvent.OpponentEliminated: return 2;
                case AchievementEvent.AbilityUsed: case AchievementEvent.ResourceGained: case AchievementEvent.ResourceSpent:
                case AchievementEvent.AbilityRecovered: return 3;
                case AchievementEvent.BondUsed: return 4;
                case AchievementEvent.GachaDraw: case AchievementEvent.GachaTriple: case AchievementEvent.CoinsEarned:
                case AchievementEvent.CoinsSpent: case AchievementEvent.Encounter: case AchievementEvent.TicketUsed:
                case AchievementEvent.DistinctGamesPlayed: case AchievementEvent.DistinctGamesWon: case AchievementEvent.DistinctCharactersPlayed:
                case AchievementEvent.DistinctCharactersWon: case AchievementEvent.DistinctPokerHands: case AchievementEvent.DistinctBonds: return 6;
                default: return 1;
            }
        }

        private void DrawRow(AchievementDefinition definition, AchievementLedger ledger, AchievementCatalog settings, int index)
        {
            float top=1-index/(float)PageSize, bottom=top-1f/PageSize;
            var row=AchievementUi.Rect(rows,"Achievement_"+definition.Id,new Vector2(0,bottom),new Vector2(1,top),new Vector2(0,4),new Vector2(0,-4));
            var entry=ledger.Unlocks.Find(u=>u!=null&&u.Id==definition.Id);
            bool unlocked=entry!=null,hidden=definition.HiddenUntilUnlocked&&!unlocked;
            long count=Math.Min(AchievementService.Count(ledger,definition),definition.Target);
            // 未解除でも条件を読みやすくし、背景とアクセントで状態を区別する。
            var rarityColor=AchievementUi.RarityColor(definition.Rarity);
            Color color=unlocked?rarityColor:new Color32(210,219,214,255);
            Color conditionColor=unlocked?new Color32(232,239,225,255):new Color32(190,202,195,255);
            Color rewardColor=unlocked?rarityColor:new Color32(170,184,176,255);
            Color rowColor=unlocked?new Color32(58,79,53,255):hidden?new Color32(36,43,42,255):count>0?new Color32(48,60,57,255):new Color32(41,51,48,255);
            AchievementUi.Image(row,rowColor);
            AchievementUi.Image(Area(row,"Accent",0,0,.005f,1),unlocked?rarityColor:hidden?new Color32(75,87,81,255):Color.Lerp(rarityColor,rowColor,.65f));
            // ほぼ正方形のアイコン欄。元画像の比率を保つ。
            var iconSlot=Area(row,"BadgeSlot",.015f,.13f,.083f,.87f);
            var icon=AchievementUi.Fill(iconSlot,"Badge");
            var aspect=icon.gameObject.AddComponent<AspectRatioFitter>(); aspect.aspectMode=AspectRatioFitter.AspectMode.FitInParent; aspect.aspectRatio=1;
            AchievementUi.Badge(icon,definition,unlocked,font,hidden);
            // 未解除アイコンは既存スプライトを変更せず暗めに表示する。
            if(!unlocked)
            {
                var badgeImage=icon.Find("Icon")?.GetComponent<Image>();
                if(badgeImage!=null) badgeImage.color=new Color32(150,157,153,255);
            }
            AchievementUi.Label(Area(row,"Title",.10f,.57f,.67f,.96f),hidden?"隠し実績":definition.Title,27,font,color);
            AchievementUi.Label(Area(row,"Condition",.10f,.25f,.67f,.57f),hidden?"条件は解除後に表示されます":definition.Description,22,font,conditionColor);
            string rewardText=unlocked?entry.RewardText:AchievementService.TryRewardText(settings,definition,out var configured)?configured:"報酬未設定";
            AchievementUi.Label(Area(row,"Reward",.10f,.02f,.67f,.25f),hidden?"報酬：???":string.IsNullOrWhiteSpace(rewardText)?"":"報酬："+rewardText,19,font,rewardColor);
            bool pending=!AchievementService.IsAvailable(definition,settings)&&!unlocked;
            string status=pending?"通信機能準備中":hidden?"???":AchievementCatalog.RarityName(definition.Rarity)+" / "+(unlocked?"解除済み":count+" / "+definition.Target);
            AchievementUi.Label(Area(row,"Count",.69f,.53f,.97f,.95f),status,24,font,color,TextAlignmentOptions.Right);
            var track=Area(row,"Progress",.70f,.31f,.97f,.45f);
            AchievementUi.Image(track,AchievementUi.Background);
            float progress=pending||hidden?0:unlocked?1:Mathf.Clamp01(count/(float)definition.Target);
            if(progress>0) AchievementUi.Image(Area(track,"Fill",0,0,progress,1),unlocked?rarityColor:new Color32(190,169,111,255));
            if(unlocked && DateTime.TryParse(entry.UnlockedUtc,null,System.Globalization.DateTimeStyles.RoundtripKind,out var date))
                AchievementUi.Label(Area(row,"Date",.69f,.01f,.97f,.30f),date.ToLocalTime().ToString("yyyy/MM/dd"),20,font,AchievementUi.Text,TextAlignmentOptions.Right);
        }

        public void Close()
        {
            if (closed) return;
            closed=true;
            Restore();
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        /// <summary>閉じた際にタイトルの操作状態とコイン表示を元に戻す。</summary>
        private void Restore()
        {
            foreach (var s in suspended) if (s!=null) s.interactable=true;
            suspended.Clear();
            if (EventSystem.current!=null && previousFocus!=null && previousFocus.activeInHierarchy)
                EventSystem.current.SetSelectedGameObject(previousFocus);
            if (canvas!=null) foreach (var menu in canvas.GetComponentsInChildren<ProgressionMenu>(false)) menu.RefreshWallet();
            previousFocus=null;
        }
        private void OnDestroy() { if (!closed) Restore(); }
    }
}
