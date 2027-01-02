using System;
using System.Collections;
using System.Collections.Generic;
using Framework.Abilities;
using Framework.Abilities.UI;
using Framework.Audio;
using UnityEngine;

namespace Game.Blackjack
{
    public sealed partial class BlackjackGameController
    {
        [Header("BJ 状態演出")]
        [SerializeField] private bool showNaturalCutin=true;
        [SerializeField] private bool showBustCutin;
        [SerializeField] private Color naturalHighlight=new Color32(255,216,126,255);
        [SerializeField] private Color bustHighlight=new Color32(188,195,194,255);
        [SerializeField,Min(0f)] private float naturalCutinHold=1.1f,bustCutinHold=.65f;
        [SerializeField,Min(0f)] private float statePulseLeadSeconds=.25f;
        [SerializeField,Min(0f)] private float transferSeconds=.18f;
        private bool warnedCutin;

        /// <summary>共通プレイヤーだけを使用する。別デザインの簡易バナーは生成しない。</summary>
        private IEnumerator PlaySharedCutin(int actor,string id,string title,string detail,string category,
            string soundId,Color? highlight,float? hold)
        {
            if(cutinPlayer==null||!cutinPlayer.CanPlay)
            {
                if(!warnedCutin)
                {
                    warnedCutin=true;
                    Debug.LogWarning("BJの共通カットインが未設定/無効です。Apply Presentation Upgradeを実行し、AbilityCutinPlayerを確認してください。",this);
                }
                Sound(soundId);yield break;
            }
            var character=setup.Characters[actor];var style=character.EquippedAppearance;
            var icon=TwinIcon(actor)??(style!=null?style.NormalIcon:null);
            var clip=FindCutinClip(soundId);
            cutinPlayer.Enqueue(new AbilityCutinRequest(new AbilityActivation(match.Round,id,title,actor,detail),
                Name(actor)+TwinSuffix(actor),icon,actorId:character.CharacterId,categoryOverride:category,
                highlightOverride:highlight,soundOverride:clip,holdOverride:hold,actorAppearance:style));
            while(cutinPlayer.IsPlaying)yield return null;
        }

        private static AudioClip FindCutinClip(string id)
        {
            var entry=AudioManager.Instance?.Catalog?.Find(id,AudioBus.Se);
            if(entry?.Clips!=null)foreach(var clip in entry.Clips)if(clip!=null)return clip;
            return null;
        }

        /// <summary>公開札の描画位置だけを記録。伏せ札の実物IDと位置は移動演出に使用しない。</summary>
        private Dictionary<int,(int seat,int hand,int card,Vector3 origin)> CapturePublicCardPositions(bool revealed)
        {
            var positions=new Dictionary<int,(int seat,int hand,int card,Vector3 origin)>();
            for(int i=0;i<match.Seats.Count;i++)for(int j=0;j<match.Seats[i].Hands.Count;j++)
            {
                var cards=match.Seats[i].Hands[j].Hand;var view=View(i).HandAt(j);
                if(view==null)continue;
                for(int k=0;k<cards.Count;k++)
                {
                    if(i==match.Dealer&&!revealed&&k>0)continue;
                    var card=view.GetCardView(k);
                    if(card!=null)positions[cards[k].Id]=(i,j,k,card.VisualWorldPosition);
                }
            }
            return positions;
        }

        /// <summary>手札交換で移動した公開札を、以前の表示位置から短く滑らせる。</summary>
        private List<(int seat,int hand,int card,Vector3 origin)> FindMovedCards(
            Dictionary<int,(int seat,int hand,int card,Vector3 origin)> old,bool revealedBefore)
        {
            var result=new List<(int seat,int hand,int card,Vector3 origin)>();
            for(int i=0;i<match.Seats.Count;i++)for(int j=0;j<match.Seats[i].Hands.Count;j++)
            {
                var cards=match.Seats[i].Hands[j].Hand;
                for(int k=0;k<cards.Count;k++)
                {
                    if(i==match.Dealer&&!revealedBefore&&k>0)continue;
                    if(old.TryGetValue(cards[k].Id,out var from)&&(from.seat!=i||from.hand!=j||from.card!=k))
                        result.Add((i,j,k,from.origin));
                }
            }
            return result;
        }

        /// <summary>公開済みの状態だけを記録する。配牌途中のディーラーBJは通知しない。</summary>
        private HashSet<BlackjackHand> VisibleStateHands(bool revealed,Func<BlackjackHand,bool> predicate)
        {
            var result=new HashSet<BlackjackHand>();
            for(int i=0;i<match.Seats.Count;i++)
            {
                if(i==match.Dealer&&!revealed)continue;
                foreach(var h in match.Seats[i].Hands)if(predicate(h))result.Add(h);
            }
            return result;
        }

        /// <summary>状態に入った時に一度だけ演出。観戦の視点切替や再描画では再発動しない。</summary>
        private IEnumerator PresentHandStates(HashSet<BlackjackHand> oldNatural,HashSet<BlackjackHand> oldBust)
        {
            for(int i=0;i<match.Seats.Count;i++)
            {
                if(i==match.Dealer&&!match.DealerRevealed)continue;
                for(int j=0;j<match.Seats[i].Hands.Count;j++)
                {
                    var h=match.Seats[i].Hands[j];
                    if(h.Natural&&!oldNatural.Contains(h))
                    {
                        View(i).PulseState(j);
                        messageText.text=Name(i)+" / BLACK JACK！";
                        if(statePulseLeadSeconds>0f)yield return new WaitForSecondsRealtime(statePulseLeadSeconds/Mathf.Max(1f,playback.Speed));
                        if(showNaturalCutin)
                            yield return PlaySharedCutin(i,"blackjack:rule:natural","BLACK JACK","最初の2枚で21点",
                                "大役成立",naturalSoundId,naturalHighlight,naturalCutinHold);
                        else Sound(naturalSoundId);
                    }
                    else if(h.State==BlackjackHandState.Bust&&!oldBust.Contains(h))
                    {
                        messageText.text=Name(i)+" / BUST（"+h.Total+"点）";
                        if(showBustCutin)
                            yield return PlaySharedCutin(i,"blackjack:rule:bust","BUST","21点を超えました",
                                "バースト",bustSoundId,bustHighlight,bustCutinHold);
                        else Sound(bustSoundId);
                    }
                    else if(oldBust.Contains(h)&&h.State!=BlackjackHandState.Bust)
                    {
                        messageText.text=Name(i)+" / BUSTから復活！";
                        View(i).PulseState(j);
                        if(statePulseLeadSeconds>0f)yield return new WaitForSecondsRealtime(statePulseLeadSeconds/Mathf.Max(1f,playback.Speed));
                    }
                    else if(oldNatural.Contains(h)&&!h.Natural)
                        messageText.text=Name(i)+" / BLACK JACKが崩れた！";
                }
            }
        }
    }
}
