using Framework.Abilities;

namespace Game.Daifugo
{
    public sealed partial class DaifugoMatch
    {
        /// <summary>ローカルルールの確定・発動通知。固有能力および連携統計とは分離する。</summary>
        public AbilityActivationQueue RuleActivations { get; } = new AbilityActivationQueue();

        private readonly System.Collections.Generic.Dictionary<string,int> humanRuleCounts = new System.Collections.Generic.Dictionary<string,int>();
        public System.Collections.Generic.IReadOnlyDictionary<string,int> HumanRuleCounts => humanRuleCounts;
        private void CountHumanRule(string id)
        {
            humanRuleCounts.TryGetValue(id,out int n);
            humanRuleCounts[id]=n+1;
        }
        private void PublishRule(int actor, string id, string name, string detail)
        {
            if(actor==0 && id!="fall")
            {
                CountHumanRule(id);
                if(id=="revolution"&&!RevolutionActive)CountHumanRule("revolutionReturn");
            }
            RuleActivations.Publish(new AbilityActivation(Round, "rule:" + id, name, actor, detail));
        }
    }
}
