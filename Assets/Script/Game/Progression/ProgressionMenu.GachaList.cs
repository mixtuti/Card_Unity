using System;
using System.Collections.Generic;
using System.Linq;
using Framework.Customization;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Progression
{
    public sealed partial class ProgressionMenu
    {
        // 一覧のフィルター・選択は画面内だけで保持し、セーブ形式は変更しない。
        private const int GachaColumns = 3, GachaRows = 2;
        private int gachaListPage, gachaOwnershipFilter, gachaKindFilter, gachaRarityFilter;
        private bool showGachaResults, showAllRegistered, showGachaCatalog;
        private string gachaSelectedKey;
        private int shownGachaSeason, shownCalendarSeason;
        private float nextGachaCalendarCheck;

        private static readonly string[] GachaKinds = { "すべて", "キャラ", "カード表面", "カード裏面", "卓上", "衣装", "BGM", "称号", "スタンプ" };
        private static readonly string[] GachaRarities = { "すべて", "標準（設定なし）", "Normal", "Rare", "Epic", "Legendary" };
        private static readonly string[] GachaOwnership = { "すべて", "未所持", "所持済み", "装備中" };

        /// <summary>別のガチャに移動した場合に選択・絞り込みをリセットする。</summary>
        private void ResetGachaList()
        {
            gachaListPage = gachaOwnershipFilter = gachaKindFilter = gachaRarityFilter = 0;
            showGachaResults = showAllRegistered = showGachaCatalog = false;
            gachaSelectedKey = null;
        }

        /// <summary>画面を開いたまま日付が変わった場合も対象を更新する。</summary>
        private void Update()
        {
            if (busy || !modalActive || page != Page.Gacha || panel == null || !panel.gameObject.activeInHierarchy ||
                Time.unscaledTime < nextGachaCalendarCheck) return;
            nextGachaCalendarCheck = Time.unscaledTime + 1f;
            if (shownCalendarSeason != SeasonGacha.Current || shownGachaSeason != SeasonGacha.ActivePool)
                RefreshGachaSeason();
        }

        private void RefreshGachaSeason()
        {
            if (SeasonGacha.Current == 0) SeasonGacha.Seasonal = false;
            lastResults.Clear();
            ResetGachaList();
            Render("開催期間が変わったため抽選対象を更新しました。");
        }

        /// <summary>現在の排出一覧・全登録品・直近の結果を切り替える。</summary>
        private void RenderGachaTabs()
        {
            MakeButton(body, "排出景品を確認", new Vector2(.02f,.24f), new Vector2(.32f,.33f), () =>
            { showGachaCatalog=true; showAllRegistered=false; gachaListPage=0; Render(); });
            MakeButton(body, "全登録品を確認", new Vector2(.34f,.24f), new Vector2(.65f,.33f), () =>
            { showGachaCatalog=true; showAllRegistered=true; gachaListPage=0; Render(); });
            MakeButton(body, "抽選結果", new Vector2(.67f,.24f), new Vector2(.98f,.33f), () =>
            { showGachaResults=true; Render(); }).interactable=lastResults.Count>0;
        }

        private bool IsGachaEquipped(GachaPrize p)
        {
            if (!GachaService.IsOwned(catalog, progress, p)) return false;
            if (p.Customization != null) return CustomEquipped(p.Customization, progress.Customization);
            switch (p.Kind)
            {
                case PrizeKind.Face: return progress.FaceId == p.Id;
                case PrizeKind.Back: return progress.BackId == p.Id;
                case PrizeKind.Board: return progress.BoardId == p.Id;
                default: return false;
            }
        }

        private string GachaStatus(GachaPrize p) => IsGachaEquipped(p) ? "装備中" :
            GachaService.IsOwned(catalog, progress, p) ? "所持済み" : "未所持";

        private static string GachaChanceText(double chance) => chance <= 0 ? "対象外" :
            chance < .000001 ? "<0.0001%" : chance.ToString("0.####%");

        private static string GachaRarityText(GachaPrize p) =>
            p.Customization == null ? "標準" : p.Customization.Rarity.ToString();

        /// <summary>現在のガチャの全候補数・所持数を、フィルターに関係なく表示する。</summary>
        private void RenderGachaList()
        {
            MakeButton(body,"ガチャへ戻る",new Vector2(.72f,.91f),new Vector2(.98f,.99f),()=>{showGachaCatalog=false;Render();});
            Label(Rect("ListTitle",body,new Vector2(.02f,.91f),new Vector2(.70f,.99f)),showAllRegistered?"全登録品":"排出景品一覧",40,gold);
            var pool = GachaService.GetDrawPool(catalog, shownGachaSeason, out _);
            var chances = pool.ToDictionary(x => x.Prize.Key, x => x.Chance, StringComparer.Ordinal);
            List<GachaPrize> registered = showAllRegistered ? GachaService.GetRegisteredPrizes(catalog) :
                pool.Select(x => x.Prize).ToList();
            registered.RemoveAll(p=>!SpecialTitleCodes.Visible(p.Customization,progress.Customization));
            int owned = registered.Count(p => GachaService.IsOwned(catalog, progress, p));
            string ratio = registered.Count == 0 ? "—" : ((double)owned / registered.Count).ToString("0.#%");
            string caption = (showAllRegistered ? "全登録品（期間外・報酬専用含む）" : "現在の排出景品") +
                $"  {owned}/{registered.Count} 所持  ({ratio})";
            if (registered.Count > 0 && owned == registered.Count) caption += "  コンプリート";
            Label(Rect("GachaCount", body, new Vector2(.02f,.84f), new Vector2(.98f,.90f)), caption, 25, gold);
            var track = Rect("CollectionTrack",body,new Vector2(.02f,.83f),new Vector2(.98f,.839f));
            track.gameObject.AddComponent<Image>().color = surface;
            if(registered.Count>0 && owned>0)
                Rect("CollectionFill",track,Vector2.zero,new Vector2((float)owned/registered.Count,1)).gameObject.AddComponent<Image>().color = gold;

            MakeButton(body, "所持: "+GachaOwnership[gachaOwnershipFilter], new Vector2(.02f,.75f), new Vector2(.32f,.82f), () =>
            { gachaOwnershipFilter=(gachaOwnershipFilter+1)%GachaOwnership.Length; GachaFilterChanged(); });
            MakeButton(body, "種類: "+GachaKinds[gachaKindFilter], new Vector2(.34f,.75f), new Vector2(.65f,.82f), () =>
            { gachaKindFilter=(gachaKindFilter+1)%GachaKinds.Length; GachaFilterChanged(); });
            MakeButton(body, "レア: "+GachaRarities[gachaRarityFilter], new Vector2(.67f,.75f), new Vector2(.98f,.82f), () =>
            { gachaRarityFilter=(gachaRarityFilter+1)%GachaRarities.Length; GachaFilterChanged(); });

            var filtered = registered.Where(p =>
                (gachaOwnershipFilter==0 || gachaOwnershipFilter==1&&!GachaService.IsOwned(catalog,progress,p) ||
                 gachaOwnershipFilter==2&&GachaService.IsOwned(catalog,progress,p) || gachaOwnershipFilter==3&&IsGachaEquipped(p)) &&
                (gachaKindFilter==0 || (int)p.Kind==gachaKindFilter) &&
                (gachaRarityFilter==0 || (gachaRarityFilter==1 ? p.Customization==null :
                    p.Customization!=null&&(int)p.Customization.Rarity==gachaRarityFilter-2))).ToList();
            int perPage = GachaColumns*GachaRows;
            int pages = Mathf.Max(1, (filtered.Count+perPage-1)/perPage);
            gachaListPage = Mathf.Clamp(gachaListPage,0,pages-1);
            var visible = filtered.Skip(gachaListPage*perPage).Take(perPage).ToList();
            var chosen = visible.Find(p=>p.Key==gachaSelectedKey) ?? visible.FirstOrDefault();
            gachaSelectedKey = chosen?.Key;

            var grid = Rect("GachaGrid",body,new Vector2(.02f,.12f),new Vector2(.69f,.73f));
            for(int i=0;i<visible.Count;i++)
            {
                var p = visible[i];
                float left=(float)(i%GachaColumns)/GachaColumns;
                float top=1f-(float)(i/GachaColumns)/GachaRows;
                var cell=Rect("GachaPrize_"+p.Key,grid,new Vector2(left,top-1f/GachaRows+.015f),
                    new Vector2(left+1f/GachaColumns-.012f,top-.012f));
                var image=cell.gameObject.AddComponent<Image>();
                image.color=p.Key==gachaSelectedKey?Color.Lerp(surface,gold,.35f):surface;
                var button=cell.gameObject.AddComponent<Button>(); button.targetGraphic=image;
                Framework.Audio.UIButtonSound.Attach(button);
                button.onClick.AddListener(()=>{gachaSelectedKey=p.Key;Render();});
                chances.TryGetValue(p.Key,out double chance);
                // 画像と名前・状態を従来の景品コンポーネントで表示する。
                DrawPrize(cell,p,GachaStatus(p)+" / "+GachaChanceText(chance),Color.white);
            }
            if(visible.Count==0)
                Label(Rect("EmptyList",grid,Vector2.zero,Vector2.one),
                    registered.Count==0?"景品が未登録、または排出設定がありません。":"条件に一致する景品がありません。",26,Color.white);

            MakeButton(body,"前へ",new Vector2(.02f,.02f),new Vector2(.18f,.10f),()=>{gachaListPage--;gachaSelectedKey=null;Render();}).interactable=gachaListPage>0;
            Label(Rect("GachaPage",body,new Vector2(.19f,.02f),new Vector2(.51f,.10f)),
                $"{gachaListPage+1}/{pages} ページ  ({filtered.Count}件)",23,Color.white);
            MakeButton(body,"次へ",new Vector2(.52f,.02f),new Vector2(.69f,.10f),()=>{gachaListPage++;gachaSelectedKey=null;Render();}).interactable=gachaListPage+1<pages;

            var side=Rect("GachaDetail",body,new Vector2(.705f,.02f),new Vector2(.98f,.73f));
            side.gameObject.AddComponent<Image>().color=surface;
            if(chosen==null)
            {
                Label(Rect("DetailEmpty",side,Vector2.zero,Vector2.one),"景品を選択してください",25,Color.white);
                return;
            }
            chances.TryGetValue(chosen.Key,out double selectedChance);
            var art=Rect("Preview",side,new Vector2(.05f,.48f),new Vector2(.95f,.995f));
            DrawPrize(art,chosen,GachaStatus(chosen),Color.white);
            int season=SeasonGacha.Of(chosen);
            string info=GachaKinds[(int)chosen.Kind]+" / "+GachaRarityText(chosen)+" / "+SeasonGacha.Names[season]+
                "\n現在の排出率: "+GachaChanceText(selectedChance);
            if(selectedChance>0 && GachaService.IsOwned(catalog,progress,chosen)) info+="（重複）";
            if(chosen.Customization!=null)
            {
                var item=chosen.Customization;
                if(item.Category==CustomizationCategory.Costume) info+="\n対象: "+CharacterName(CustomScope(item));
                if(!string.IsNullOrWhiteSpace(item.AcquisitionHint)) info+="\n"+item.AcquisitionHint;
                if(!string.IsNullOrWhiteSpace(item.Description)) info+="\n"+item.Description;
            }
            if(selectedChance<=0) info+="\n現在のガチャからは排出されません";
            // 詳細は縦スクロール。長文の衣装説明などでもページ全体を押し広げない。
            var area=Rect("Info",side,new Vector2(.04f,.025f),new Vector2(.96f,.47f));
            area.gameObject.AddComponent<Image>().color=background;
            area.gameObject.AddComponent<RectMask2D>();
            var scroll=area.gameObject.AddComponent<ScrollRect>();
            var content=Rect("Text",area,new Vector2(0,1),Vector2.one);
            content.pivot=new Vector2(.5f,1);
            var label=Label(content,info,21,Color.white);
            label.enableAutoSizing=false;
            label.alignment=TMPro.TextAlignmentOptions.TopLeft;
            label.margin=new Vector4(6,4,6,4);
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport=area;scroll.content=content;scroll.horizontal=false;scroll.movementType=ScrollRect.MovementType.Clamped;
        }

        private void GachaFilterChanged()
        {
            gachaListPage=0;gachaSelectedKey=null;Render();
        }
    }
}
