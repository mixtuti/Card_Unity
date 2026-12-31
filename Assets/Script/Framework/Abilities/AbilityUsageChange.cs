using System.Collections.Generic;

namespace Framework.Abilities
{
    /// <summary>発動時点の有限回数とリソースの変化。後から試合状態を参照し直さない。</summary>
    public sealed class AbilityUsageChange
    {
        /// <summary>有限使用残数の発動前・発動後。無制限ならnull。</summary>
        public int? Before { get; }
        /// <summary>発動後の有限使用残数。</summary>
        public int? After { get; }
        /// <summary>蓄積の発動前・発動後。蓄積のない能力ならnull。</summary>
        public int? ResourceBefore { get; }
        /// <summary>発動後の蓄積数。</summary>
        public int? ResourceAfter { get; }
        /// <summary>蓄積リソースの表示名。</summary>
        public string ResourceName { get; }

        /// <summary>確定した消費量を通知に保存する。</summary>
        public AbilityUsageChange(int? before, int? after, int? resourceBefore = null, int? resourceAfter = null, string resourceName = "蓄積")
        {
            Before = before;
            After = after;
            ResourceBefore = resourceBefore;
            ResourceAfter = resourceAfter;
            ResourceName = resourceName;
        }

        /// <summary>変化した項目だけをカットイン用の短い文字列にする。</summary>
        public string Describe()
        {
            var parts = new List<string>();
            if (Before.HasValue && After.HasValue && Before != After)
                parts.Add("残り " + Before.Value + " → " + After.Value + "回");
            if (ResourceBefore.HasValue && ResourceAfter.HasValue && ResourceBefore != ResourceAfter)
                parts.Add(ResourceName + " " + ResourceBefore.Value + " → " + ResourceAfter.Value);
            return string.Join(" / ", parts);
        }
    }
}
