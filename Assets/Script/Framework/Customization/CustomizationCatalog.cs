using System;
using UnityEngine;
namespace Framework.Customization
{
    /// <summary>追加素材の登録先。重複IDは安全のため解決しない。</summary>
    [CreateAssetMenu(menuName="Card Games/Customization/Catalog")]
    public sealed class CustomizationCatalog : ScriptableObject
    {
        public const string ResourcePath = "Customization/CustomizationCatalog";
        public CustomizationItemData[] Items = Array.Empty<CustomizationItemData>();
        public CustomizationItemData Find(string id)
        {
            if (string.IsNullOrWhiteSpace(id) || Items == null) return null;
            CustomizationItemData result = null;
            foreach (var item in Items)
                if (item != null && item.Id == id) { if (result != null) return null; result = item; }
            return result;
        }
    }
}
