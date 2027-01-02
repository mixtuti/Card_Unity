using System.Collections;
using System.Linq;
using Framework.Abilities;
using Framework.Abilities.UI;
using Framework.Audio;
using UnityEngine;

namespace Game.Daifugo
{
    public sealed partial class DaifugoGameController
    {
        [Header("上がり演出")]
        [SerializeField] private bool showFinishCutins = true;
        [SerializeField, Min(0f)] private float firstFinishHoldSeconds = .8f;
        [SerializeField, Min(0f)] private float otherFinishHoldSeconds = .45f;
        [SerializeField, Min(0f)] private float finishPulseSeconds = .35f;
        [SerializeField, Min(1f)] private float finishPulseScale = 1.18f;
        [SerializeField] private Color firstFinishColor = new Color32(255, 213, 119, 255);
        [SerializeField] private Color secondFinishColor = new Color32(223, 237, 248, 255);
        [SerializeField] private Color otherFinishColor = new Color32(230, 195, 160, 255);
        [SerializeField] private string firstFinishSoundId = "se.poker.win";
        [SerializeField] private string otherFinishSoundId = "se.cutin.ability";
        [SerializeField] private AudioClip firstFinishSound, otherFinishSound;

        /// <summary>確定した順位を一度だけ演出。追加操作・能力・場流しの処理後、次の手番より前に再生。</summary>
        private IEnumerator PresentFinishNotices()
        {
            while (match.FinishActivations.TryTake(out AbilityActivation notice))
            {
                if (!showFinishCutins) continue;
                int seat = notice.ActorSeat;
                int rank = match.Seats[seat].Rank;
                bool first = rank == 1;
                var identity = identities[seat];
                var style = identity != null ? identity.EquippedAppearance : null;
                float hold = first ? firstFinishHoldSeconds : otherFinishHoldSeconds;
                Color color = first ? firstFinishColor : rank == 2 ? secondFinishColor : otherFinishColor;
                string soundId = first ? firstFinishSoundId : otherFinishSoundId;
                AudioClip clip = first ? firstFinishSound : otherFinishSound;
                // 既存の登録SEを再利用し、明示指定のクリップがあれば優先。
                if (clip == null && !string.IsNullOrEmpty(soundId))
                    clip = AudioManager.Instance?.Catalog?.Find(soundId, AudioBus.Se)?.Clips?.FirstOrDefault(c => c != null);
                UpdateLabels();
                messageText.text = Name(seat) + "：" + notice.DisplayName + " 確定！";
                if (cutinPlayer != null && cutinPlayer.CanPlay)
                {
                    cutinPlayer.Enqueue(new AbilityCutinRequest(notice, Name(seat),
                        style != null ? style.NormalIcon : null, actorId: identity != null ? identity.CharacterId : "",
                        categoryOverride: "上がり！", highlightOverride: color, soundOverride: clip,
                        holdOverride: hold, actorAppearance: style, actorBlackened: match.IsDarkened(seat)));
                    while (cutinPlayer.IsPlaying) yield return null;
                }
                else
                {
                    if (clip != null && AudioManager.Instance != null)
                        AudioManager.Instance.PlaySe(string.IsNullOrEmpty(soundId) ? "se.cutin.ability" : soundId, clip);
                    else Sound(soundId, revolutionSound);
                    if (hold > 0f) yield return new WaitForSecondsRealtime(hold);
                }
                SeatView(seat).PlayFinishPulse(finishPulseSeconds, finishPulseScale);
                if (finishPulseSeconds > 0f && finishPulseScale > 1f)
                    yield return new WaitForSecondsRealtime(finishPulseSeconds);
            }
        }
    }
}
