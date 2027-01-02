using Framework.Achievements;
using System;
using System.Collections;
using System.Linq;
using Framework.Abilities;
using Framework.Abilities.UI;
using Framework.Audio;
using Game.Statistics;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Game.Snack
{
    public sealed partial class SnackGameController
    {
        [Header("固有能力・連携")]
        [SerializeField] private SnackAbilityRule[] abilityOverrides=Array.Empty<SnackAbilityRule>();
        [SerializeField] private SnackBondRule[] bondOverrides=Array.Empty<SnackBondRule>();
        [SerializeField] private AbilityCutinPlayer cutinPlayer;
        [SerializeField] private Sprite goldTwinIcon,silverTwinIcon;
        private Sprite TwinIcon(int i)=>match.Rule(i)?.CharacterId=="kingin"?Framework.Customization.CustomizationAppearance.TwinIcon("kingin",match.Round%2==1,match.Round%2==1?goldTwinIcon:silverTwinIcon):null;
        /// <summary>調整配列の空欄だけ既定値で初期化。手動編集済みデータは保護する。</summary>
        public void InitializeAbilityTuning()
        {
            if(abilityOverrides==null||abilityOverrides.Length==0)abilityOverrides=SnackAbilityRule.Defaults();
            if(bondOverrides==null||bondOverrides.Length==0)bondOverrides=SnackBondRule.Defaults();
        }
        [SerializeField] private bool showAbilityCutins=true, saveAbilityStatistics=true;
        [SerializeField,Min(.1f)] private float abilityHoldSeconds=.75f;
        [SerializeField] private string balanceVersion="snack-v0.2.0";
        private bool abilityBusy;
        private GameObject abilityModal;
        private AbilityStatisticsStore statistics;
        private int recordedRound;

        private void BeginAbilityPresentation()
        {
            recordedRound=0;abilityBusy=false;statistics=null;
            if(setup.Abilities&&saveAbilityStatistics)
                try{statistics=new AbilityStatisticsStore();}catch(Exception e){Debug.LogException(e,this);}
        }

        /// <summary>局終了時だけ保存し、観戦も人間操作と別の統計にする。</summary>
        private void RecordAbilityRound()
        {
            if(setup.Spectator&&match.Revealed)
                AchievementMatchFacts.RecordSpectatedRound(rewardId,AchievementGame.Snack,match.Round,
                   match.Winner>=0&&match.Award>=15?"megaPot":null,
                   match.Winner<0&&Enumerable.Range(0,SnackMatch.SeatCount).Select(i=>SnackMatch.Rank(match.RevealedCard(i))).Distinct().Count()==1?"allCollision":null);
            if(!setup.Spectator&&enableCoinRewards&&match.Revealed)
            {
                bool won=match.Winner==0;int card=match.RevealedCard(0),target=match.Target;
                int distance=Math.Abs(SnackMatch.Rank(card)-SnackMatch.Rank(target));
                var batch=new AchievementRoundBatch(rewardId,AchievementGame.Snack,setup.Characters[0].CharacterId,match.Round,match.Rounds,won);
                batch.BeforeScores=match.RoundStartScores;batch.Lost=match.Winner>=0&&!won;
                batch.Feature("aceWin",won&&SnackMatch.Rank(card)==1);
                batch.Feature("kingWin",won&&SnackMatch.Rank(card)==13);
                batch.Feature("allCollision",Enumerable.Range(0,SnackMatch.SeatCount).Select(i=>SnackMatch.Rank(match.RevealedCard(i))).Distinct().Count()==1);
                batch.Feature("exactCollisionLoss",card==target&&match.Collision(0)&&!won);
                batch.Feature("collisionRound",match.Collision(0));
                batch.Feature("lastPlace",Enumerable.Range(1,SnackMatch.SeatCount-1).All(i=>match.Points(0)<match.Points(i)));
                if(match.HumanResourceFull)batch.Add(AchievementEvent.CharacterResourcePeak,"full");
                if(match.Rule(0)!=null)batch.Add(AchievementEvent.CharacterAbilityEffect,match.Rule(0).CharacterId,match.ActivationCount(0));
                batch.Add(AchievementEvent.CharacterAbilityPoints,"snack",Math.Max(0,match.AbilityDelta(0)));
                batch.Feature("exactRank",won&&distance==0);
                batch.Feature("exactCard",won&&card==target);
                batch.Feature("nearWin",won&&distance==1);
                batch.Feature("farWin",won&&distance>=4);
                batch.Feature("sameSuitWin",won&&SnackMatch.Suit(card)==SnackMatch.Suit(target));
                batch.Feature("collision",match.Collision(0));
                batch.Feature("collisionWin",won&&match.Collision(0));
                batch.Feature("noWinner",match.Winner<0);
                batch.Feature("threeNoWinner",match.NoWinnerStreak==3);
                batch.Feature("carryWin",won&&match.RoundCarryIn>0);
                batch.Feature("bigPot",won&&match.Award>=10);
                batch.Feature("megaPot",won&&match.Award>=15);
                batch.Feature("carryThreeWin",won&&match.PreviousNoWinnerStreak>=3);
                batch.Feature("clean13",match.Finished&&match.Rounds==13&&match.HumanCollisionRounds==0);
                batch.Ability("snack",match.ActivationCount(0),match.ResourceGained(0),match.ResourceSpent(0),match.RecoveryCount(0));
                foreach(var b in match.Bonds(0))batch.Bond(b.Rule.Id,0==b.A?b.CountA:b.CountB);
                batch.Commit();
            }
            if(statistics==null||!match.Revealed||recordedRound==match.Round)return;
            recordedRound=match.Round;
            try
            {
                for(int i=0;i<SnackMatch.SeatCount;i++)
                {
                    var r=match.Rule(i);if(r==null)continue;
                    int n=match.ActivationCount(i);bool human=!setup.Spectator&&i==0,won=match.Winner==i;
                    statistics.Record("snack",r.CharacterId,"snack:"+r.CharacterId,human,won,n>0,false,n>0,match.AbilityDelta(i),0,balanceVersion,
                        resourceGained:match.ResourceGained(i),resourceSpent:match.ResourceSpent(i),recovered:match.RecoveryCount(i),activationCount:n);
                    foreach(var b in match.Bonds(i))
                    {
                        int count=i==b.A?b.CountA:b.CountB;
                        statistics.Record("snack",r.CharacterId,"bond:"+b.Rule.Id,human,won,count>0,false,count>0,0,0,balanceVersion,activationCount:count);
                    }
                }
                statistics.Save();
            }catch(Exception e){Debug.LogException(e,this);}
        }

        private void PresentNotices()
        {
            if(!abilityBusy)StartCoroutine(PlayNotices());
        }

        /// <summary>共通カットインを順番に再生し、次局・CPU・手札クリックを停止する。</summary>
        private IEnumerator PlayNotices()
        {
            abilityBusy=true;
            var group=root!=null?root.GetComponent<CanvasGroup>():null;
            if(group==null&&root!=null)group=root.gameObject.AddComponent<CanvasGroup>();
            if(group!=null){group.interactable=false;group.blocksRaycasts=false;}
            var focus=EventSystem.current!=null?EventSystem.current.currentSelectedGameObject:null;
            if(EventSystem.current!=null)EventSystem.current.SetSelectedGameObject(null);
            try
            {
                while(match.TryTakeAbility(out var n))
                {
                    if(!showAbilityCutins)continue;
                    if(cutinPlayer==null||!cutinPlayer.CanPlay)cutinPlayer=gameObject.scene.GetRootGameObjects()
                        .SelectMany(g=>g.GetComponentsInChildren<AbilityCutinPlayer>(true)).FirstOrDefault(p=>p!=null&&p.CanPlay);
                    string category=n.IsBond?"連携能力":n.Kind==AbilityNotificationKind.Recovery?"能力回復":n.Kind==AbilityNotificationKind.ResourceGain?"リソース獲得":(n.AbilityId=="presentation:twinStart"||n.AbilityId=="presentation:twinSwitch")?"交代":"固有能力";
                    var a=setup.Characters[n.ActorSeat];var b=n.IsBond?setup.Characters[n.PartnerSeat]:null;
                    if(cutinPlayer!=null&&cutinPlayer.CanPlay)
                    {
                        // 動的に再生成する卓UIよりも前面に配置する。
                        var cutinCanvas = cutinPlayer.GetComponentInParent<Canvas>();
                        if (cutinCanvas != null && root != null && root.IsChildOf(cutinCanvas.transform))
                        {
                            Transform layer = cutinPlayer.transform;
                            while (layer.parent != cutinCanvas.transform && layer.parent != null && layer != cutinCanvas.transform)
                                layer = layer.parent;
                            if (layer.parent == cutinCanvas.transform && layer != root) layer.SetAsLastSibling();
                        }
                        cutinPlayer.transform.SetAsLastSibling();
                        cutinPlayer.Enqueue(new AbilityCutinRequest(n,a.DisplayName,TwinIcon(n.ActorSeat)!=null?TwinIcon(n.ActorSeat):a.EquippedAppearance!=null?a.EquippedAppearance.NormalIcon:null,
                            b!=null?b.DisplayName:"",b!=null&&b.EquippedAppearance!=null?b.EquippedAppearance.NormalIcon:null,a.CharacterId,b!=null?b.CharacterId:"",
                            categoryOverride:category,holdOverride:abilityHoldSeconds/Mathf.Max(1,setup.Spectator?speed:1),
                            actorBlackened:match.IsBlackened(n.ActorSeat),partnerBlackened:n.IsBond&&match.IsBlackened(n.PartnerSeat),
                            actorAppearance:a.EquippedAppearance,partnerAppearance:b!=null?b.EquippedAppearance:null));
                        while(cutinPlayer!=null&&cutinPlayer.IsPlaying)yield return null;
                    }
                    else
                    {
                        // 独自の簡易帯は使用せず、共通演出の設定不足を通知する。
                        Debug.LogWarning("Snack: 共通カットインが再生できません。Setup Abilities and Cutins を実行してください。", this);
                        Sound(n.IsBond?"se.cutin.bond":"se.cutin.ability");
                    }
                }
            }
            finally
            {
                if(group!=null){group.interactable=true;group.blocksRaycasts=true;}
                abilityBusy=false;timer=0;
                if(EventSystem.current!=null&&focus!=null&&focus.activeInHierarchy)EventSystem.current.SetSelectedGameObject(focus);
            }
        }

        /// <summary>アイコン全体をクリックして能力説明を表示する。</summary>
        private void AttachIconInfo(GameObject icon,int actor)
        {
            if(!setup.Abilities)return;
            var hit=Stretch("Info",icon.transform,Vector2.zero,Vector2.one);
            var image=hit.gameObject.AddComponent<Image>();image.color=new Color(1,1,1,0);image.raycastTarget=true;
            var button=hit.gameObject.AddComponent<Button>();button.targetGraphic=image;
            button.onClick.AddListener(()=>ShowAbilityInfo(actor));UIButtonSound.Attach(button);
        }

        private void ShowAbilityInfo(int actor)
        {
            if(abilityBusy||abilityModal!=null||navigating||AudioSettingsPanel.IsOpen)return;
            var r=match.Rule(actor);
            string body="<b>【固有能力】</b>\n"+(r==null?"固有能力なし":r.Name+"\n"+match.AbilityStatus(actor)+"\n"+r.Description)+"\n\n<b>【連携能力】</b>";
            if(!match.Bonds(actor).Any())body+="\n有効な連携なし";
            foreach(var b in match.Bonds(actor))
            {
                int left=b.Rule.Id=="dragons"?(b.A==actor?b.LeftA:b.LeftB):b.Remaining;
                body+="\n\n"+b.Rule.Name+" / "+setup.Characters[b.A==actor?b.B:b.A].DisplayName+" / 残り "+left+"回\n"+b.Rule.Description;
            }
            if(!setup.Spectator&&actor==0&&!string.IsNullOrEmpty(match.PrivateIntel(0)))body+="\n\n自分だけの確認情報：\n"+match.PrivateIntel(0);
            var overlay=AbilityDetailLayout.Modal(root.parent,"SnackAbilityInfo",out var panel);
            abilityModal=overlay.gameObject;
            var group=root.GetComponent<CanvasGroup>();if(group==null)group=root.gameObject.AddComponent<CanvasGroup>();
            group.interactable=false;group.blocksRaycasts=false;
            var detailFont=theme!=null&&theme.DefaultFont!=null?theme.DefaultFont:font;
            AbilityDetailLayout.Heading(panel,detailFont,setup.Characters[actor].DisplayName+" / 能力情報");
            AbilityDetailLayout.ScrollText(panel,detailFont,body,28,new Vector2(.035f,.145f),new Vector2(.965f,.865f),out _);
            var close=AbilityDetailLayout.Button(panel,detailFont,"閉じる",new Vector2(.65f,.025f),new Vector2(.95f,.115f),ClosePanel);
            Canvas.ForceUpdateCanvases();AbilityDetailLayout.Focus(overlay,close);
        }

        private void OpenAbility()
        {
            if(abilityBusy||abilityModal!=null||setup.Spectator||AudioSettingsPanel.IsOpen)return;
            var options=match.AbilityOptions(0,selectedCard);if(options.Length==0)return;
            var r=match.Rule(0);
            OpenPanel(r.Name,r.Description,options,target=>{
                ClosePanel();
                if(match.ActivateAbility(0,selectedCard,target))
                {
                    if(!match.LegalCards(0).Contains(selectedCard))selectedCard=-1;
                    Refresh();PresentNotices();
                }
            });
        }

        private static RectTransform Stretch(string name,Transform parent,Vector2 min,Vector2 max)
        {
            var go=new GameObject(name,typeof(RectTransform));var rect=(RectTransform)go.transform;
            rect.SetParent(parent,false);rect.anchorMin=min;rect.anchorMax=max;rect.offsetMin=Vector2.zero;rect.offsetMax=Vector2.zero;
            return rect;
        }
        private void OpenPanel(string title,string description,int[] options,Action<int> choose)
        {
            var overlay=Stretch("SnackAbilityModal",root.parent,Vector2.zero,Vector2.one);
            abilityModal=overlay.gameObject;overlay.gameObject.AddComponent<Image>().color=new Color(0,0,0,.7f);
            var group=root.GetComponent<CanvasGroup>();if(group==null)group=root.gameObject.AddComponent<CanvasGroup>();
            group.interactable=false;group.blocksRaycasts=false;
            var panel=Stretch("Panel",overlay,new Vector2(.12f,.10f),new Vector2(.88f,.90f));panel.gameObject.AddComponent<Image>().color=new Color32(37,70,55,255);
            var t=Text(panel,title,34,50);Place(t.rectTransform,new Vector2(.04f,.86f),new Vector2(.96f,.98f));
            var d=Text(panel,description,27,50);Place(d.rectTransform,new Vector2(.06f,options.Length==0?.14f:.46f),new Vector2(.94f,.84f));d.alignment=TextAlignmentOptions.TopLeft;
            for(int i=0;i<options.Length;i++)
            {
                int option=options[i];string label=option<0?"発動":setup.Characters[option].DisplayName;
                var b=Button(panel,label,()=>choose(option));float w=.88f/options.Length;
                Place((RectTransform)b.transform,new Vector2(.06f+i*w,.22f),new Vector2(.06f+(i+1)*w-.01f,.39f));
            }
            var close=Button(panel,options.Length==0?"閉じる":"キャンセル",ClosePanel);
            Place((RectTransform)close.transform,new Vector2(.35f,.035f),new Vector2(.65f,.13f));
            if(EventSystem.current!=null)EventSystem.current.SetSelectedGameObject(close.gameObject);
        }
        private static void Place(RectTransform rt,Vector2 min,Vector2 max)
        {rt.anchorMin=min;rt.anchorMax=max;rt.offsetMin=rt.offsetMax=Vector2.zero;}
        private void ClosePanel()
        {
            if(abilityModal!=null){abilityModal.SetActive(false);Destroy(abilityModal);abilityModal=null;}
            if(root!=null){var g=root.GetComponent<CanvasGroup>();if(g!=null){g.interactable=true;g.blocksRaycasts=true;}}
            Refresh();
        }
    }
}
