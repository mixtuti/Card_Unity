using System;
using System.Collections.Generic;
using Framework.Match;
using Framework.Achievements;
using System.Linq;
using UnityEngine;
namespace Framework.Customization
{
    /// <summary>既存ウォレットと同じ保存単位で所持・装備を更新する。メインスレッド専用。</summary>
    public static class CustomizationService
    {
        private static CustomizationState cached;
        private static CustomizationCatalog runtimeCatalog;
        /// <summary>対戦描画中はES3の連続読み込みを避ける。</summary>
        public static CustomizationCatalog Catalog => Application.isPlaying ?
            (runtimeCatalog != null ? runtimeCatalog : (runtimeCatalog = Resources.Load<CustomizationCatalog>(CustomizationCatalog.ResourcePath))) :
            Resources.Load<CustomizationCatalog>(CustomizationCatalog.ResourcePath);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { cached=null;runtimeCatalog=null; }
        internal static void Invalidate() { cached=null; }
        private static CustomizationState Read()
        {
            if(cached!=null)return cached;
            try{return cached=CoinWallet.ReadProgress().Customization;}
            catch(Exception e){Debug.LogWarning("装備データ読み込み失敗: "+e.Message);return cached=new CustomizationState();}
        }
        /// <summary>UIのカテゴリ名。</summary>
        public static string CategoryName(CustomizationCategory c) => c==CustomizationCategory.Costume?"衣装":c==CustomizationCategory.Bgm?"BGM":c==CustomizationCategory.Title?"称号":"スタンプ";
        /// <summary>既存の実績で取得した衣装の所有権も使用可能とする。</summary>
        internal static void MergeLegacy(PlayerProgress p)
        {
            foreach(var id in p.Achievements.CostumeIds)
                if(!string.IsNullOrEmpty(id)&&!p.Customization.Owned.Contains(id)&&Catalog?.Find(id)?.Category==CustomizationCategory.Costume)
                    p.Customization.Owned.Add(id);
        }
        public static bool IsOwned(CustomizationState state, CustomizationItemData item) => item != null && (item.InitiallyOwned || state.Owned.Contains(item.Id));
        private static CustomizationItemData Find(string id) { var c = Catalog; return c == null ? null : c.Find(id); }
        /// <summary>報酬付与用。呼び出し元で入手条件を検証すること。</summary>
        public static bool TryGrant(string id)
        {
            var item = Find(id);
            return item != null && Update(s => { var c = s.Progress.Customization; if (IsOwned(c,item)) return false; c.Owned.Add(id); return true; });
        }
        public static bool Valid(CustomizationItemData item, CustomizationCategory category, string scope)
        {
            return item != null && item.Category == category && (category != CustomizationCategory.Costume || (item.Appearance != null && item.Appearance.CharacterId == scope && !string.IsNullOrWhiteSpace(scope))) && (category != CustomizationCategory.Bgm || !string.IsNullOrWhiteSpace(item.SoundId)) && (category != CustomizationCategory.Stamp || item.StampImage != null || !string.IsNullOrWhiteSpace(item.StampText));
        }
        /// <summary>空IDで既定設定に戻す。スタンプは専用APIで設定する。</summary>
        public static bool TryEquip(CustomizationCategory category, string scope, string id)
        {
            if (category == CustomizationCategory.Stamp) return false;
            scope = scope ?? ""; if (category == CustomizationCategory.Title) scope = "";
            if (category != CustomizationCategory.Title && string.IsNullOrWhiteSpace(scope)) return false;
            var item = Find(id);
            return Update(s => {
                var c = s.Progress.Customization;
                if (!string.IsNullOrEmpty(id) && (!Valid(item,category,scope) || !IsOwned(c,item))) return false;
                var old=c.Slots.Find(x=>x.Category==category&&x.Scope==scope);
                if((old?.ItemId??"")== (id??""))return false;
                c.Slots.RemoveAll(x => x.Category == category && x.Scope == scope);
                if (!string.IsNullOrEmpty(id)) c.Slots.Add(new CustomizationSlot { Category=category, Scope=scope, ItemId=id });
                RecordChange(s.Progress,category.ToString(),new[]{id});
                return true;
            });
        }
        /// <summary>装備済みかつ現在も有効な素材を取得する。</summary>
        public static CustomizationItemData Resolve(CustomizationCategory category, string scope = "")
        {
            var c = Read();
            var slot = c.Slots.Find(x => x.Category == category && x.Scope == scope);
            var item = slot == null ? null : Find(slot.ItemId);
            return Valid(item,category,scope) && IsOwned(c,item) ? item : null;
        }
        public static bool TrySetStamps(IList<string> ids)
        {
            if (ids == null || ids.Count > 8 || new HashSet<string>(ids).Count != ids.Count) return false;
            return Update(s => {
                var c = s.Progress.Customization;
                foreach (var id in ids) { var item = Find(id); if (!Valid(item,CustomizationCategory.Stamp,"") || !IsOwned(c,item)) return false; }
                if(System.Linq.Enumerable.SequenceEqual(c.Stamps,ids))return false;
                RecordChange(s.Progress,CustomizationCategory.Stamp.ToString(),ids);
                c.Stamps = new List<string>(ids); return true;
            });
        }
        /// <summary>装備保存と実績付与を同じトランザクションで確定する。</summary>
        internal static bool Update(Func<CoinWallet.State,bool> action)
        {
            var notices=new List<AchievementService.Notice>();
            bool saved=CoinWallet.TryUpdate(s=>{
                if(!action(s))return false;
                AchievementService.Evaluate(s,AchievementService.Catalog,notices);
                return true;
            });
            if(saved)AchievementService.Publish(notices);
            return saved;
        }
        /// <summary>実際に変化した操作だけを数え、同じ素材の再装備は種類数に加えない。</summary>
        internal static void RecordChange(PlayerProgress p,string category,IEnumerable<string> ids)
        {
            var ledger=p.Achievements;
            long old=AchievementService.ReadCounter(ledger,AchievementEvent.CustomizationChanged,AchievementGame.Any,category);
            AchievementService.SetCounter(ledger,AchievementEvent.CustomizationChanged,AchievementGame.Any,category,checked(old+1));
            foreach(string id in ids.Where(x=>!string.IsNullOrEmpty(x)))
            {
                string key=category+":"+id;
                if(!p.Customization.EquippedKeys.Contains(key))p.Customization.EquippedKeys.Add(key);
            }
        }
        /// <summary>装備順に、有効かつ所持しているスタンプを取得する。</summary>
        public static CustomizationItemData[] EquippedStamps()
        {
            var state=Read();
            return state.Stamps.Distinct().Select(Find).Where(item=>Valid(item,CustomizationCategory.Stamp,"")&&IsOwned(state,item)).Take(8).ToArray();
        }
        /// <summary>実際に使用した時点で呼ぶ。装備変更だけでは使用履歴を増やさない。</summary>
        public static bool RecordUse(string id)
        {
            var item = Find(id);
            return item != null && Update(s => {
                var c = s.Progress.Customization;
                if (!IsOwned(c,item)) return false;
                if (item.Category == CustomizationCategory.Stamp) { if (!c.Stamps.Contains(id)||!Valid(item,CustomizationCategory.Stamp,"")) return false; checked { c.StampUses++; } }
                else if (!c.Slots.Exists(x => x.ItemId == id)) return false;
                if (!c.UsedIds.Contains(id)) c.UsedIds.Add(id); return true;
            });
        }
        public static bool SetHideStamps(bool hide) => CoinWallet.TryUpdate(s => { s.Progress.Customization.HideStamps = hide; return true; });
    }
}
