using Framework.Abilities;

namespace Game.Daifugo
{
    public sealed partial class DaifugoMatch
    {
        /// <summary>手札を出し切った際の順位確定通知。能力・ルール発動と分離し、統計には含めない。</summary>
        public AbilityActivationQueue FinishActivations { get; } = new AbilityActivationQueue();

        /// <summary>通常の上がりだけを通知する。残り札ありの最下位や都落ちでは呼ばない。</summary>
        private void PublishFinish(int seat, int rank)
        {
            FinishActivations.Publish(new AbilityActivation(Round, "finish:" + rank,
                rank + "位・" + RankName(rank), seat, "手札を出し切りました！"));
        }
    }
}
