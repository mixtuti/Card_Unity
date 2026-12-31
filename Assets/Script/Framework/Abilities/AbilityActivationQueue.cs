using System.Collections.Generic;

namespace Framework.Abilities
{
    /// <summary>ルール処理中に生じた演出通知を発生順に受け渡す。ゲーム状態を変更しない。</summary>
    public sealed class AbilityActivationQueue
    {
        /// <summary>まだUIへ渡していない発動。</summary>
        private readonly Queue<AbilityActivation> pending = new Queue<AbilityActivation>();

        /// <summary>確定通知を末尾に追加する。</summary>
        /// <param name="activation">公開可能な発動情報</param>
        public void Publish(AbilityActivation activation)
        {
            if (activation != null) pending.Enqueue(activation);
        }

        /// <summary>通知を一度だけ取り出す。</summary>
        /// <param name="activation">次の通知。空ならnull</param>
        /// <returns>通知が取得できたか</returns>
        public bool TryTake(out AbilityActivation activation)
        {
            activation = pending.Count > 0 ? pending.Dequeue() : null;
            return activation != null;
        }
    }
}
