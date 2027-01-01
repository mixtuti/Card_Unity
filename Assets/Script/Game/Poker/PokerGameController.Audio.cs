using Framework.Audio;
using UnityEngine;

namespace Game.Poker
{
    public sealed partial class PokerGameController
    {
        /// <summary>盤面・操作に伴うSEを使うか。カットインや共通UIのSEは別管理。</summary>
        [Header("サウンド")]
        [SerializeField] private bool playGameSounds = true;
        /// <summary>直前に音を鳴らした局面と局番号。</summary>
        private PokerPhase? previousAudioPhase;
        private int previousAudioRound = -1;
        /// <summary>反転・黒化の前回状態。再描画で音を連打しないために使用する。</summary>
        private bool previousAudioNumbers, previousAudioRoles;
        private readonly bool[] previousAudioBlackened = new bool[PokerMatch.SeatCount];

        /// <summary>再戦時に音声用の局面記録を初期化し、対戦BGMに戻す。</summary>
        private void ResetPokerAudio()
        {
            previousAudioPhase = null;
            previousAudioRound = -1;
            previousAudioNumbers = previousAudioRoles = false;
            System.Array.Clear(previousAudioBlackened, 0, previousAudioBlackened.Length);
            AudioManager.Instance?.PlaySceneMusic(gameObject.scene);
        }

        /// <summary>ゲーム固有の効果音を共通カタログから再生する。</summary>
        private void PokerSe(string id) { if (playGameSounds) AudioManager.Instance?.PlaySe(id); }

        /// <summary>実際に局面が変化した時だけ、配札・交換・決着・状態変化の音を再生する。</summary>
        private void RefreshPokerAudio(bool exchangeAnimated = false)
        {
            if (match == null) return;
            if (previousAudioRound != match.Round)
            {
                if (!animateDeal) PokerSe("se.card.deal");
            }
            else if (previousAudioPhase != match.Phase)
            {
                if (previousAudioPhase == PokerPhase.Bet) PokerSe("se.poker.bet");
                if (previousAudioPhase == PokerPhase.Exchange && !exchangeAnimated) PokerSe("se.card.exchange");
                if (match.Phase == PokerPhase.Result)
                {
                    // 勝敗別の音がない場合は共通の公開音で補完する。
                    string id = spectatorMode ? "se.poker.showdown" :
                        match.Seats[PokerMatch.HumanSeat].Won ? "se.poker.win" : "se.poker.lose";
                    var audio = AudioManager.Instance;
                    PokerSe(audio != null && audio.HasSound(id) ? id : "se.poker.reveal");
                }
            }
            previousAudioRound = match.Round;
            previousAudioPhase = match.Phase;
            bool numbers = match.Phase != PokerPhase.Finished && match.ReverseNumbers;
            bool roles = match.Phase != PokerPhase.Finished && match.ReverseRoles;
            if ((numbers && !previousAudioNumbers) || (roles && !previousAudioRoles))
            {
                string id = numbers && roles ? "se.status.reverse.both" :
                    numbers ? "se.status.reverse.numbers" : "se.status.reverse.roles";
                PokerSe(id);
            }
            previousAudioNumbers = numbers;
            previousAudioRoles = roles;
            bool newBlackened = false;
            for (int i = 0; i < previousAudioBlackened.Length; i++)
            {
                bool current = IsSeatBlackened(i);
                if (current && !previousAudioBlackened[i]) newBlackened = true;
                previousAudioBlackened[i] = current;
            }
            if (newBlackened) PokerSe("se.status.blackened");
        }

        /// <summary>大役カットインを出さない場合も、役別音源または共通大役音を鳴らす。</summary>
        private void PlayStrongHandSound(PokerHandValue value)
        {
            if (!playGameSounds || AudioManager.Instance == null) return;
            var audio = AudioManager.Instance;
            string id = "se.hand." + value.Rank;
            PokerSe(audio.HasSound(id) ? id : "se.hand.special");
        }
    }
}
