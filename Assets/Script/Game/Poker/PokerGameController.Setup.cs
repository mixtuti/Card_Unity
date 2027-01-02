using Game.Match;
using Game.Poker.Abilities;
using UnityEngine.SceneManagement;
namespace Game.Poker
{
    public sealed partial class PokerGameController
    {
        private MatchSetupData activeSetup;
        /// <summary>選択画面の設定をUI購読より前に反映する。</summary>
        private void ApplyPendingSetup()
        {
            MatchSetupData setup = MatchSetupData.Pending;
            if (setup == null || setup.ScenePath != SceneManager.GetActiveScene().path) return;
            MatchSetupData.Pending = null;
            activeSetup = setup;
            spectatorMode = setup.Spectator;
            enableAbilities = setup.Abilities;
            enableBonds = setup.Bonds;
            includeJoker = setup.Joker;
            allowRaise = setup.Raise;
            useMultiplier = setup.Multiplier;
            maxRounds = setup.Rounds;
            initialPoints = setup.InitialPoints;
            seatAbilities = new PokerAbilityDefinition[4];
            for (int i = 0; i < 4; i++)
            {
                var character = setup.Characters[i];
                seatAbilities[i] = character.PokerAbility;
                selectedAppearances[i] = character.EquippedAppearance;
                seats[i].SetIdentity(character.DisplayName, character.EquippedAppearance != null ? character.EquippedAppearance.NormalIcon : null);
            }
        }
    }
}
