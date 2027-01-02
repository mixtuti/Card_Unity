using System;
using System.Collections.Generic;
namespace Framework.Customization
{
    /// <summary>JSON保存用の装備枠。衣装はキャラID、BGMは用途IDをScopeに指定する。</summary>
    [Serializable] public sealed class CustomizationSlot
    {
        public CustomizationCategory Category;
        public string Scope, ItemId;
    }
    [Serializable] public sealed class CustomizationState
    {
        public List<string> Owned = new List<string>();
        public List<CustomizationSlot> Slots = new List<CustomizationSlot>();
        public List<string> Stamps = new List<string>();
        public List<string> UsedIds = new List<string>();
        /// <summary>一度でも装備したカテゴリ付きID。既存の使用履歴とは別に管理する。</summary>
        public List<string> EquippedKeys = new List<string>();
        public long StampUses;
        public bool HideStamps;
        public void Normalize()
        {
            if (Owned == null) Owned = new List<string>();
            if (Slots == null) Slots = new List<CustomizationSlot>();
            if (Stamps == null) Stamps = new List<string>();
            if (EquippedKeys == null) EquippedKeys = new List<string>();
            if (UsedIds == null) UsedIds = new List<string>();
            Slots.RemoveAll(x => x == null);
            if (Stamps.Count > 8) Stamps.RemoveRange(8, Stamps.Count - 8);
        }
    }
}
