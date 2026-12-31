using UnityEngine;
namespace Game.Match
{
    /// <summary>選択された数値トグルを対戦設定に反映する。</summary>
    public sealed class MatchSetupIntChoice : MonoBehaviour
    {
        [SerializeField] private MatchSetupController controller;
        [SerializeField] private bool rounds;
        [SerializeField] private int value;
        /// <summary>対象の設定項目と値を登録する。</summary>
        public void Configure(MatchSetupController target, bool isRounds, int selectedValue)
        { controller = target; rounds = isRounds; value = selectedValue; }
        /// <summary>復元対象の数値か判定する。</summary>
        public bool Matches(MatchSetupData data) => value == (rounds ? data.Rounds : data.InitialPoints);
        /// <summary>選択時のみ設定値を更新する。</summary>
        public void Apply(bool selected)
        { if (!selected || controller == null) return; if (rounds) controller.SetRounds(value); else controller.SetInitialPoints(value); }
    }
}
