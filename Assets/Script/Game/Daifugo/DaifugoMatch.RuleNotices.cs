using Framework.Abilities;

namespace Game.Daifugo
{
    public sealed partial class DaifugoMatch
    {
        /// <summary>ローカルルールの確定・発動通知。固有能力および連携統計とは分離する。</summary>
        public AbilityActivationQueue RuleActivations { get; } = new AbilityActivationQueue();

        private void PublishRule(int actor, string id, string name, string detail)
        {
            RuleActivations.Publish(new AbilityActivation(Round, "rule:" + id, name, actor, detail));
        }
    }
}
