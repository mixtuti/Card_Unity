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
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.SevenBridge
{
    public sealed partial class SevenBridgeGameController
    {
        [Header("固有・連携能力")]
        [SerializeField] private BridgeAbilityRule[] abilityRules;
        [SerializeField] private BridgeBondRule[] bondRules;
        [SerializeField, Min(1)] private int matchUseBonusInterval=8;
        [SerializeField, Min(0)] private int matchUseBonus=1;
        [SerializeField] private bool showAbilityCutins=true, saveAbilityStatistics=true;
        [SerializeField, Min(0f)] private float abilityHoldSeconds=.75f;
        [SerializeField] private string abilityBalanceVersion="bridge-v0.2.0";
        [SerializeField] private string abilitySoundId="se.cutin.ability", bondSoundId="se.cutin.bond", recoverySoundId="se.cutin.ability";
        private Button abilityButton,bondButton;
        private GameObject abilityModal;
        private AbilityStatisticsStore statistics;
        private int recordedRound;
        [SerializeField] private bool logAbilityNotices;
        private bool abilityCutinWarning;
        private bool ModalOpen => abilityModal!=null&&abilityModal.activeSelf;

        /// <summary>既定値から調整用配列を作る。既存の上書き設定を維持する。</summary>
        [ContextMenu("能力設定を生成・補完")]
        private void GenerateAbilityRules()
        {
            abilityRules=BridgeAbilityRule.Merge(abilityRules);
            var existing=(bondRules??Array.Empty<BridgeBondRule>()).Where(x=>x!=null&&!string.IsNullOrEmpty(x.Id)).ToList();
            foreach(var r in BridgeBondRule.Defaults())if(!existing.Any(x=>x.Id==r.Id))existing.Add(r);
            bondRules=existing.ToArray();
        }
        private void InitializeAbilityUI()
        {
            // 既存シーンのボタンとフォントを利用し、生成ツールの再実行は不要。
            abilityButton=Instantiate(next,next.transform.parent,false); abilityButton.name="Ability";
            abilityButton.onClick=new Button.ButtonClickedEvent();
            abilityButton.onClick.AddListener(()=>OpenChoices(false)); abilityButton.gameObject.SetActive(false);
            bondButton=Instantiate(next,next.transform.parent,false); bondButton.name="Bond";
            bondButton.onClick=new Button.ButtonClickedEvent();
            bondButton.onClick.AddListener(()=>OpenChoices(true)); bondButton.gameObject.SetActive(false);
            var a=(RectTransform)abilityButton.transform;var b=(RectTransform)bondButton.transform;
            float mid=(a.anchorMin.x+a.anchorMax.x)*.5f;
            a.anchorMax=new Vector2(mid-.004f,a.anchorMax.y);
            b.anchorMin=new Vector2(mid+.004f,b.anchorMin.y);
            for(int i=0;i<seats.Length;i++)
            {
                int slot=i; seats[slot].BindAbilityInfo(()=>ShowAbilityInfo(SeatAt(slot)));
            }
        }
        private void BeginStatistics()
        {
            recordedRound=0;
            statistics=saveAbilityStatistics&&setup.BridgeAbilities?new AbilityStatisticsStore():null;
        }
        private void RecordRound()
        {
            if(Spectator&&match.Phase==BridgePhase.RoundResult)
                AchievementMatchFacts.RecordSpectatedRound(rewardId,AchievementGame.SevenBridge,match.Round,
                    match.Seats.Any(s=>s.Melds.Any(m=>m.Kind==BridgeMeldKind.Run&&m.Cards.Count>=6))?"longRun6":null);
            if(!Spectator&&enableCoinRewards&&match.Phase==BridgePhase.RoundResult)
            {
                bool won=match.Winner==0;
                var batch=new AchievementRoundBatch(rewardId,AchievementGame.SevenBridge,setup.Characters[0].CharacterId,match.Round,match.MaxRounds,won);
                batch.BeforeScores=match.RoundStartScores;batch.Lost=match.Winner>=0&&!won;
                var h=match.Seats[0];
                batch.Feature("oneTurnMeldWin",won&&match.HumanFirstPublicMove>=0&&match.HumanFirstPublicMove==match.Moves-(match.HumanWinOnDrop?1:0));
                batch.Feature("allSevens",match.HumanPublicSevens>=4);
                batch.Feature("longRun6",match.HumanLongestRun>=6);
                batch.Feature("noPublicLoss",batch.Lost&&match.HumanFirstPublicMove<0);
                batch.Feature("oneLeftLoss",batch.Lost&&h.Hand.Count==1);
                batch.Feature("fourSevensLoss",batch.Lost&&h.Hand.Count(c=>!c.IsJoker&&(int)c.Rank==7)==4);
                batch.Feature("moveLimit",match.HitMoveLimit);
                batch.Feature("zeroRemaining",h.Hand.Count==0);
                var currentRule=match.Rule(0);
                if(currentRule!=null)batch.Add(AchievementEvent.CharacterAbilityEffect,currentRule.CharacterId,match.ActivationCount(0));
                batch.FeatureCount("set",match.HumanSetCount);batch.FeatureCount("run",match.HumanRunCount);
                batch.FeatureCount("seven",match.HumanSevenCount);batch.FeatureCount("attach",match.HumanAttachCount);
                batch.FeatureCount("otherAttach",match.HumanOtherAttachCount);batch.FeatureCount("jokerMeld",match.HumanJokerMeldCount);
                batch.FeatureCount("longRun",match.HumanLongRunCount);batch.FeatureCount("specialMeld",match.HumanSpecialMeldCount);
                batch.Feature("noDropWin",won&&match.HumanDropCount==0);
                batch.Feature("bothKindsWin",won&&match.HumanSetCount>0&&match.HumanRunCount>0);
                batch.Feature("threeSevens",match.HumanSevenCount>=3);
                batch.Feature("fourSevens",match.HumanSevenCount>=4);
                batch.Feature("attachWin",won&&match.HumanOtherAttachCount>=3);
                batch.Feature("firstTurnWin",won&&match.Moves==0);
                batch.Feature("drawRound",match.Winner<0);
                batch.Ability("bridge",match.ActivationCount(0),match.ResourceGained(0),match.ResourceSpent(0),match.RecoveryCount(0));
                foreach(var b in match.Bonds(0))batch.Bond(b.Rule.Id,b.Count);
                batch.Commit();
            }
            if(statistics==null||match.Phase!=BridgePhase.RoundResult||recordedRound==match.Round)return;
            recordedRound=match.Round;
            for(int i=0;i<SevenBridgeMatch.SeatCount;i++)
            {
                var r=match.Rule(i);bool human=!Spectator&&i==0,won=match.Winner==i;
                if(r!=null)
                {
                    int n=match.ActivationCount(i);
                    statistics.Record("bridge",r.CharacterId,"bridge:"+r.CharacterId,human,won,n>0,false,n>0,0,0,
                        abilityBalanceVersion,resourceGained:match.ResourceGained(i),resourceSpent:match.ResourceSpent(i),
                        recovered:match.RecoveryCount(i),activationCount:n);
                }
                foreach(var b in match.Bonds(i))
                    statistics.Record("bridge",setup.Characters[i].CharacterId,"bond:"+b.Rule.Id,human,won,b.Count>0,false,b.Count>0,0,0,
                        abilityBalanceVersion,activationCount:b.Count);
            }
            statistics.Save();
        }
        private void RefreshAbilityControls()
        {
            if(abilityButton==null)return;
            bool live=match.Phase==BridgePhase.Draw||match.Phase==BridgePhase.Play;
            bool visible=setup.BridgeAbilities&&!Spectator&&live;
            bool bondVisible=visible&&setup.BridgeBonds&&match.Bonds(0).Count>0;
            var a=(RectTransform)abilityButton.transform;
            var n=(RectTransform)next.transform;
            a.anchorMax=new Vector2(bondVisible?(n.anchorMin.x+n.anchorMax.x)*.5f-.004f:n.anchorMax.x,n.anchorMax.y);
            Set(abilityButton,visible,Human&&match.AbilityOptions(0,selected).Length>0,"能力");
            Set(bondButton,bondVisible,Human&&match.BondOptions(0,selected).Length>0,"連携");
            if(ModalOpen)
            {
                foreach(var button in new[]{back,pause,step,speed,view,next})button.interactable=false;
                if(settingsButton!=null)settingsButton.interactable=false;
            }
            for(int slot=0;slot<seats.Length;slot++)
                seats[slot].SetAbilityInfoEnabled(setup.BridgeAbilities&&!busy&&!navigating&&!ModalOpen);
        }
        private void OpenChoices(bool bond)
        {
            if(!Human)return;
            int[] ids=selected.ToArray();
            var options=bond?match.BondOptions(0,ids,true):match.AbilityOptions(0,ids,true);
            if(options.Length==0)return;
            var rule=match.Rule(0);
            // 山札情報が見えた時点で選択必須。キャンセルによる無償先読みを禁止する。
            bool committed=match.Phase==BridgePhase.Draw&&(bond||rule?.Effect=="drawChoose"||rule?.Effect=="peek");
            OpenModal(bond?"連携能力":rule?.Name??"能力",bond?"発動する連携を選択してください":rule?.Description??"",options,
                value=>{CloseModal(false);Act(()=>bond?match.ActivateBond(0,ids,value):match.ActivateAbility(0,ids,value),playSoundId);},!committed);
        }
        private void ShowAbilityInfo(int actor)
        {
            if(match==null||busy||navigating||ModalOpen||AudioSettingsPanel.IsOpen)return;
            var r=match.Rule(actor);
            string body="<b>【固有能力】</b>\n"+(r==null?"固有能力なし":r.Name+"\n"+match.AbilityStatus(actor)+"\n"+r.Description)+"\n\n<b>【連携能力】</b>";
            if(match.Bonds(actor).Count==0)body+="\n有効な連携なし";
            foreach(var b in match.Bonds(actor))
                body+="\n\n"+b.Rule.Name+" / "+Name(b.Partner)+" / 残り "+b.Remaining+"回\n"+b.Rule.Description;
            // 視点を切り替えてもCPUの非公開情報は開示しない。
            if(!Spectator&&actor==0&&!string.IsNullOrEmpty(match.PrivateIntel(actor)))
                body+="\n\n自分だけの確認情報：\n"+match.PrivateIntel(actor);
            var overlay=AbilityDetailLayout.Modal(transform,"BridgeAbilityInfo",out var panel);
            abilityModal=overlay.gameObject;
            AbilityDetailLayout.Heading(panel,roundText.font,Name(actor)+" / 能力情報");
            AbilityDetailLayout.ScrollText(panel,roundText.font,body,28,new Vector2(.035f,.145f),new Vector2(.965f,.865f),out _);
            var close=AbilityDetailLayout.Button(panel,roundText.font,"閉じる",new Vector2(.65f,.025f),new Vector2(.95f,.115f),()=>CloseModal(true));
            RefreshSelection();Canvas.ForceUpdateCanvases();AbilityDetailLayout.Focus(overlay,close);
        }
        private static RectTransform AbilityRect(string name,Transform parent,Vector2 min,Vector2 max)
        {
            var go=new GameObject(name,typeof(RectTransform));var rt=(RectTransform)go.transform;rt.SetParent(parent,false);
            rt.anchorMin=min;rt.anchorMax=max;rt.offsetMin=rt.offsetMax=Vector2.zero;return rt;
        }
        private TMP_Text AbilityLabel(Transform parent,string name,string value,Vector2 min,Vector2 max,float size)
        {
            var rt=AbilityRect(name,parent,min,max);var label=rt.gameObject.AddComponent<TextMeshProUGUI>();
            label.font=roundText.font;label.text=value;label.color=new Color32(247,233,194,255);label.alignment=TextAlignmentOptions.Center;
            label.enableAutoSizing=true;label.fontSizeMin=15;label.fontSizeMax=size;label.raycastTarget=false;return label;
        }
        private Button AbilityMenuButton(Transform parent,string caption,Vector2 min,Vector2 max,Action action)
        {
            var rt=AbilityRect("Choice",parent,min,max);var im=rt.gameObject.AddComponent<Image>();im.color=new Color32(223,193,125,255);
            var button=rt.gameObject.AddComponent<Button>();button.targetGraphic=im;
            var txt=AbilityLabel(rt,"Label",caption,new Vector2(.02f,.02f),new Vector2(.98f,.98f),29);txt.color=new Color32(28,53,42,255);
            button.onClick.AddListener(()=>action());UIButtonSound.Attach(button);return button;
        }
        private void OpenModal(string title,string text,BridgeAbilityOption[] options,Action<int> select,bool cancel)
        {
            if(ModalOpen)return;
            var root=AbilityRect("BridgeAbilityModal",transform,Vector2.zero,Vector2.one);
            abilityModal=root.gameObject;root.SetAsLastSibling();
            root.gameObject.AddComponent<Image>().color=new Color(0,0,0,.65f);
            var panel=AbilityRect("Panel",root,new Vector2(.14f,.10f),new Vector2(.86f,.90f));
            panel.gameObject.AddComponent<Image>().color=new Color32(37,70,55,255);
            AbilityLabel(panel,"Title",title,new Vector2(.04f,.86f),new Vector2(.96f,.98f),42);
            var body=AbilityLabel(panel,"Description",text,new Vector2(.05f,options.Length==0?.14f:.58f),new Vector2(.95f,.85f),32);
            body.alignment=TextAlignmentOptions.TopLeft;
            // 選択候補が多い数字縛りにも2列で対応する。
            int rows=Math.Max(1,(options.Length+1)/2);float top=.55f,bottom=cancel?.14f:.04f,h=(top-bottom)/rows;
            Button first=null;
            for(int i=0;i<options.Length;i++)
            {
                var item=options[i];int col=i%2,row=i/2;
                var button=AbilityMenuButton(panel,item.Label,new Vector2(.05f+col*.46f,top-(row+1)*h+.004f),
                    new Vector2(.49f+col*.46f,top-row*h-.004f),()=>select(item.Choice));
                if(first==null)first=button;
            }
            if(cancel)
            {
                var close=AbilityMenuButton(panel,options.Length==0?"閉じる":"キャンセル",new Vector2(.35f,.025f),new Vector2(.65f,.115f),()=>CloseModal(true));
                if(first==null)first=close;
            }
            RefreshSelection();
            if(EventSystem.current!=null&&first!=null)EventSystem.current.SetSelectedGameObject(first.gameObject);
        }
        private void CloseModal(bool refresh)
        {
            if(abilityModal!=null){abilityModal.SetActive(false);Destroy(abilityModal);abilityModal=null;}
            if(refresh){RefreshSelection();Focus();}
        }
        private AudioClip AbilityClip(string id)
        {
            var audio=AudioManager.Instance;var catalog=audio!=null?audio.Catalog:null;
            var e=catalog!=null?catalog.Find(id,AudioBus.Se):null;
            return e!=null&&e.Clips!=null?e.Clips.FirstOrDefault(c=>c!=null):null;
        }
        private IEnumerator PresentAbilityNotices()
        {
            while(match.TryTakeAbility(out var n))
            {
                var actor=setup.Characters[n.ActorSeat];var partner=n.IsBond?setup.Characters[n.PartnerSeat]:null;
                string category=n.IsBond?"連携能力":n.Kind==AbilityNotificationKind.Recovery?"能力回復":n.IsProgress?"リソース獲得":"固有能力";
                string sound=n.IsBond?bondSoundId:n.IsProgress?recoverySoundId:abilitySoundId;
                lastMessage=Name(n.ActorSeat)+"："+n.DisplayName+" / "+n.Detail;
                if(!Spectator&&n.ActorSeat==0&&!string.IsNullOrEmpty(match.PrivateIntel(0)))
                    lastMessage+=" / 確認情報："+match.PrivateIntel(0);
                messageText.text=lastMessage;
                if (logAbilityNotices)
                    Debug.Log($"Seven Bridge ability: {n.DisplayName} / {category} / Cutins={showAbilityCutins}", this);
                if(!showAbilityCutins)continue;
                if(ResolveBridgeCutin())
                {
                    cutinPlayer.Enqueue(new AbilityCutinRequest(n,Name(n.ActorSeat),actor.EquippedAppearance!=null?actor.EquippedAppearance.NormalIcon:null,
                        partner!=null?Name(n.PartnerSeat):"",partner!=null&&partner.EquippedAppearance!=null?partner.EquippedAppearance.NormalIcon:null,
                        actor.CharacterId,partner!=null?partner.CharacterId:"",categoryOverride:category,soundOverride:AbilityClip(sound),
                        holdOverride:Duration(abilityHoldSeconds),actorBlackened:match.IsBlackened(n.ActorSeat),
                        partnerBlackened:n.IsBond&&match.IsBlackened(n.PartnerSeat),actorAppearance:actor.EquippedAppearance,
                        partnerAppearance:partner!=null?partner.EquippedAppearance:null));
                    while(cutinPlayer!=null&&cutinPlayer.IsPlaying)yield return null;
                }
                else
                {
                    if (!abilityCutinWarning)
                    {
                        abilityCutinWarning = true;
                        Debug.LogWarning("Seven Bridge: 能力通知は発生しましたが共通カットインを再生できません。Apply Presentation Upgrade を実行してください。", this);
                    }
                    Sound(sound,"se.cutin.ability");
                    if(abilityHoldSeconds>0)yield return new WaitForSecondsRealtime(Duration(abilityHoldSeconds));
                }
            }
            RecordRound();
        }
    }
}
