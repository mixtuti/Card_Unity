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

namespace Game.Seven
{
    public sealed partial class SevenGameController
    {
        [Header("7並べ 能力・連携")]
        [SerializeField] private SevenAbilityRule[] abilityRules = Array.Empty<SevenAbilityRule>();
        [SerializeField] private SevenBondRule[] bondRules = Array.Empty<SevenBondRule>();
        [SerializeField, Min(0)] private int abilityScaleRounds=8, abilityScaleBonus=1;
        [SerializeField] private bool saveAbilityStatistics=true;
        [SerializeField] private string abilityBalanceVersion="seven-v0.2.0";
        [SerializeField] private Color lockedSlotColor=new Color32(113,78,131,255);
        [SerializeField] private Sprite goldTwinIcon,silverTwinIcon;
        [Header("7並べ サウンド ID")]
        [SerializeField] private string sevenBgm="bgm.seven",fallbackBgm="bgm.poker";
        [SerializeField] private string placeSound="se.seven.place",passSound="se.seven.pass",
            jokerSound="se.seven.joker",jokerReturnSound="se.seven.joker.return",
            recoverSound="se.seven.pass.recover",finishSound="se.seven.finish",
            eliminateSound="se.seven.eliminate",roundEndSound="se.seven.round.end";
        [Header("能力説明UI")]
        [SerializeField] private Color skillPanelColor=new Color32(35,63,48,255),skillButtonColor=new Color32(219,189,122,255);
        private RectTransform abilityOverlay;
        private bool AbilityMenuOpen=>abilityOverlay!=null&&abilityOverlay.gameObject.activeSelf;
        private AbilityStatisticsStore statistics;
        private int recordedRound;

        /// <summary>Inspectorに未登録の定義を追加。既存の調整値は上書きしない。</summary>
        [ContextMenu("Sync Seven Ability & Bond Rules")]
        public void SyncSevenRules()
        {
#if UNITY_EDITOR
            if(!Application.isPlaying)UnityEditor.Undo.RecordObject(this,"Sync Seven Rules");
#endif
            abilityRules=SevenAbilityRule.MergeDefaults(abilityRules);
            bondRules=SevenBondRule.MergeDefaults(bondRules);
#if UNITY_EDITOR
            if(!Application.isPlaying){UnityEditor.EditorUtility.SetDirty(this);if(gameObject.scene.IsValid())UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);}
#endif
        }
        private void PlaySevenBgm()
        {var audio=AudioManager.Instance;if(audio!=null&&!audio.PlayBgm(sevenBgm))audio.PlayBgm(fallbackBgm);}
        private static AudioClip ClipFor(params string[] ids)
        {
            var cat=AudioManager.Instance?.Catalog;if(cat==null)return null;
            foreach(var id in ids)
            {if(string.IsNullOrEmpty(id))continue;var clip=cat.Find(id,AudioBus.Se)?.Clips?.FirstOrDefault(c=>c!=null);if(clip!=null)return clip;}
            return null;
        }
        private int[] SpecialPlacementCards()
        {
            var r=match.AbilityRule(0);
            if(r==null||!r.Manual||r.Effect!=SevenEffect.Bridge&&r.Effect!=SevenEffect.Lock)return Array.Empty<int>();
            return match.AbilityOptions(0).Where(o=>o.Card>=0).Select(o=>o.Card).ToArray();
        }
        /// <summary>通常出札とは独立した特殊配置候補の紫枠。操作は能力メニューから行う。</summary>
        private void MarkSpecialCard(Transform parent,bool visible)
        {
            var marker=parent.Find("SevenSpecialFrame");
            if(marker==null&&!visible)return;
            if(marker==null)
            {
                marker=Rect(parent,"SevenSpecialFrame",0,0,1,1);
                Color color=new Color32(185,124,230,255);
                foreach(var edge in new[]{Rect(marker,"Left",0,0,.055f,1),Rect(marker,"Right",.945f,0,1,1),Rect(marker,"Top",0,.955f,1,1),Rect(marker,"Bottom",0,0,1,.045f)})
                {var image=edge.gameObject.AddComponent<Image>();image.color=color;image.raycastTarget=false;}
            }
            marker.gameObject.SetActive(visible);
        }
        private Sprite TwinIcon(int seat)=>setup.SevenAbilities&&setup.Characters[seat].CharacterId=="kingin"?
            (match.Round%2==1?goldTwinIcon:silverTwinIcon):null;
        private string TwinSuffix(int seat)=>setup.SevenAbilities&&setup.Characters[seat].CharacterId=="kingin"?
            (match.Round%2==1?"（金角）":"（银角）"):"";
        private Sprite Face(int seat)
        {
            var style=setup.Characters[seat].Appearance;
            return TwinIcon(seat)??(style!=null?(match.Blackened(seat)&&style.BlackenedIcon!=null?style.BlackenedIcon:style.NormalIcon):null);
        }
        private void BeginAbilityTracking()
        {
            recordedRound=0;statistics=saveAbilityStatistics&&setup.SevenAbilities?new AbilityStatisticsStore():null;
        }
        private void CompleteRoundIfNeeded()
        {
            if(match.Phase!=SevenPhase.RoundResult)return;
            Sound(roundEndSound,"se.poker.showdown","se.poker.reveal");
            messageText.text="局終了 / "+string.Join("　",Enumerable.Range(0,5).OrderBy(i=>match.Seats[i].Rank).Select(i=>match.Seats[i].Rank+"位 "+Name(i)));
            if(spectator)
                AchievementMatchFacts.RecordSpectatedRound(rewardId,AchievementGame.Seven,match.Round,
                    match.Seats.Count(s=>s.Eliminated)>=4?"allOthersOut":null);
            if(!spectator&&enableCoinRewards)
            {
                var h=match.Seats[0];var batch=new AchievementRoundBatch(rewardId,AchievementGame.Seven,setup.Characters[0].CharacterId,match.Round,match.MaxRounds,h.Rank==1);
                batch.BeforeScores=match.RoundStartScores;
                batch.Feature("lastPlace",h.Rank==SevenMatch.SeatCount);
                batch.Feature("gateWin",h.Rank==1&&h.Cleared&&(match.HumanLastPlacementRank==6||match.HumanLastPlacementRank==8));
                batch.FeatureCount("edge",match.HumanEdgePlacements);
                batch.Feature("allOthersOut",!h.Eliminated&&match.Seats.Count(s=>s.Eliminated)==SevenMatch.SeatCount-1);
                batch.Feature("noPlaceLoss",h.Eliminated&&match.HumanPlacements==0);
                batch.Feature("oneLeftLoss",h.Eliminated&&match.HumanRemainingAtElimination==1);
                batch.Feature("gateLoss",h.Eliminated&&match.HumanGateAtElimination);
                batch.Feature("jokerLoss",h.Eliminated&&match.HumanJokerAtElimination);
                batch.FeatureCount("pass",match.HumanPassActions);
                batch.Feature("leftLast",h.Rank==SevenMatch.SeatCount&&match.Seats.Where(s=>s!=h).All(s=>s.Cleared));
                var currentRule=match.AbilityRule(0);
                if(currentRule!=null)batch.Add(AchievementEvent.CharacterAbilityEffect,currentRule.CharacterId,match.AbilityActivations(0));
                batch.FeatureCount("jokerPlace",match.HumanJokerPlacements);
                batch.FeatureCount("jokerReplace",match.HumanJokerReplacements);
                batch.FeatureCount("tunnel",match.HumanTunnelPlacements);
                batch.Feature("noPassWin",h.Rank==1&&match.HumanPassActions==0);
                batch.Feature("lastPassWin",h.Rank==1&&match.PassLimit>0&&h.Passes==match.PassLimit);
                batch.Feature("jokerReplaceWin",h.Rank==1&&match.HumanJokerReplacements>0);
                batch.Feature("tunnelWin",h.Rank==1&&match.HumanTunnelPlacements>0);
                batch.Feature("threeOut",h.Rank==1&&match.Seats.Count(s=>s.Eliminated)>=3);
                batch.Feature("selfOut",h.Eliminated);
                batch.Ability("seven",match.AbilityActivations(0),match.AbilityGained(0),match.AbilitySpent(0),match.AbilityRecovered(0));
                foreach(var b in match.BondStatuses(0))batch.Bond(b.Rule.Id,b.Activations);
                batch.Commit();
            }
            if(statistics==null||recordedRound==match.Round)return;recordedRound=match.Round;
            for(int i=0;i<SevenMatch.SeatCount;i++)
            {
                var rule=match.AbilityRule(i);bool human=!spectator&&i==0,won=match.Seats[i].Rank==1;
                if(rule!=null)
                {
                    int n=match.AbilityActivations(i);
                    statistics.Record("seven",rule.CharacterId,"seven:"+rule.CharacterId,human,won,n>0,false,n>0,0,0,
                        abilityBalanceVersion,resourceGained:match.AbilityGained(i),resourceSpent:match.AbilitySpent(i),
                        recovered:match.AbilityRecovered(i),activationCount:n);
                }
                foreach(var b in match.BondStatuses(i))
                    statistics.Record("seven",setup.Characters[i].CharacterId,"bond:"+b.Rule.Id,human,won,b.Activations>0,false,b.Activations>0,b.Points,0,
                        abilityBalanceVersion,activationCount:b.Activations);
            }
            statistics.Save();
        }

        /// <summary>共通カットインを順番に再生。演出中はCPU進行と操作を停止する。</summary>
        private IEnumerator PresentAbilityNotices()
        {
            foreach(var n in match.Notices.ToArray())
            {
                if(n.Id=="seven:finish"){yield return Notice(n.Seat,n.Title,n.Detail,true);continue;}
                var actor=setup.Characters[n.Seat];var partner=n.Partner>=0?setup.Characters[n.Partner]:null;
                messageText.text=Name(n.Seat)+"："+n.Title+" / "+n.Detail;
                string category=n.Partner>=0?"連携能力":n.Recovery?"能力回復":n.Progress?"能力状態":"固有能力";
                string sound=n.Partner>=0?"se.cutin.bond":n.Recovery||n.Detail.Contains("回復")?recoverSound:"se.cutin.ability";
                if(!showCutins)continue;
                if(cutinPlayer!=null&&cutinPlayer.CanPlay)
                {
                    cutinPlayer.Enqueue(new AbilityCutinRequest(new AbilityActivation(match.Round,n.Id,n.Title,n.Seat,n.Detail,n.Partner),
                        Name(n.Seat)+TwinSuffix(n.Seat),Face(n.Seat),partner!=null?Name(n.Partner):"",partner!=null?Face(n.Partner):null,
                        actor.CharacterId,partner!=null?partner.CharacterId:"",categoryOverride:category,
                        soundOverride:ClipFor(sound,n.Partner>=0?"se.cutin.bond":"se.cutin.ability"),holdOverride:cutinHoldSeconds,
                        actorBlackened:match.Blackened(n.Seat),partnerBlackened:partner!=null&&match.Blackened(n.Partner),
                        actorAppearance:actor.Appearance,partnerAppearance:partner!=null?partner.Appearance:null));
                    while(cutinPlayer.IsPlaying)yield return null;
                }
                else {Sound(sound,"se.cutin.ability");if(cutinHoldSeconds>0)yield return new WaitForSecondsRealtime(cutinHoldSeconds);}
            }
        }
        private IEnumerator ResolveAbility(int actor,SevenAbilityOption option)
        {
            if(busy||navigating||!match.TryAbility(actor,option))yield break;
            busy=true;selected=-1;RefreshButtons();
            RefreshBoard();DrawHands();RefreshLabels();
            Sound(placeSound,"se.card.select");
            yield return PresentAbilityNotices();
            if(match.LastCleared)yield return Notice(actor,match.Seats[actor].Rank+"位・上がり！","手札を出し切りました",true);
            CompleteRoundIfNeeded();FinishAnimation();
            if(!spectator&&actor==0&&option.Command=="peek"&&match.Phase==SevenPhase.Playing)OpenAbilityMenu(0);
        }

        /// <summary>既存のCanvas内にその場で能力と連携の説明・選択ボタンを作成する。</summary>
        private void OpenAbilityMenu(int seat)
        {
            if(busy||navigating||match==null||AbilityMenuOpen||AudioSettingsPanel.IsOpen||!setup.SevenAbilities)return;
            var canvas=messageText.GetComponentInParent<Canvas>();if(canvas==null)return;
            abilityOverlay=Rect(canvas.transform,"SevenAbilityOverlay",0,0,1,1);
            abilityOverlay.SetAsLastSibling();abilityOverlay.gameObject.AddComponent<Image>().color=new Color(0,0,0,.67f);
            var panel=Rect(abilityOverlay,"Panel",.12f,.12f,.88f,.88f);panel.gameObject.AddComponent<Image>().color=skillPanelColor;
            var r=match.AbilityRule(seat);
            Text(panel,"Title",Name(seat)+TwinSuffix(seat)+" / "+(r!=null?r.DisplayName:"能力なし"),.035f,.865f,.965f,.98f,38);
            Text(panel,"Status",match.AbilityStatus(seat),.035f,.78f,.965f,.86f,27);
            Text(panel,"Description",r!=null?r.Description:"固有能力はありません。",.05f,.62f,.95f,.78f,29);
            var bonds=match.BondStatuses(seat);
            string bondText=bonds.Length==0?"有効な連携なし":string.Join("\n",bonds.Select(b=>b.Rule.DisplayName+" / "+Name(b.Partner)+" / 残り "+b.Remaining+"回\n"+b.Rule.Description));
            Text(panel,"Bonds",bondText,.04f,.365f,.96f,.62f,25);
            // 人間の手札確認は本人のみ。観戦ではCPUの確認内容を公開しない。
            bool own=!spectator&&seat==0;string intel=own?match.PrivateReport(0):"";
            var options=own&&match.Turn==seat?match.AbilityOptions(seat):Array.Empty<SevenAbilityOption>();
            if(!string.IsNullOrEmpty(intel))Text(panel,"PrivateIntel","自分だけの確認結果："+intel,.035f,.295f,.965f,.365f,26);
            if(options.Count==0)Text(panel,"Guide",own?"現在任意発動できる能力はありません。":"",.06f,.12f,.94f,.28f,26);
            Button first=null;int cols=options.Count>6?4:options.Count>1?2:1,rows=Mathf.Max(1,Mathf.CeilToInt(options.Count/(float)cols));
            for(int i=0;i<options.Count;i++)
            {
                var o=options[i];int col=i%cols,row=i/cols;float w=.92f/cols,h=.20f/rows;
                var b=ButtonAt(panel,"Option"+i,o.Target>=0?Name(o.Target)+" を確認":o.Label,.04f+col*w+.003f,.09f+(rows-row-1)*h+.004f,.04f+(col+1)*w-.003f,.09f+(rows-row)*h-.004f,
                    ()=>{CloseAbilityMenu(false);StartCoroutine(ResolveAbility(seat,o));});
                if(first==null)first=b;
            }
            var close=ButtonAt(panel,"Close","閉じる",.35f,.015f,.65f,.075f,()=>CloseAbilityMenu(true));
            RefreshButtons();EventSystem.current?.SetSelectedGameObject((first??close).gameObject);
        }
        private void CloseAbilityMenu(bool refresh)
        {
            if(abilityOverlay!=null){abilityOverlay.gameObject.SetActive(false);Destroy(abilityOverlay.gameObject);abilityOverlay=null;}
            if(refresh){RefreshButtons();Delay();EventSystem.current?.SetSelectedGameObject(spectator?play.gameObject:allHands.gameObject);}
        }
        private static RectTransform Rect(Transform parent,string name,float l,float b,float r,float t)
        {
            var go=new GameObject(name,typeof(RectTransform));var rect=(RectTransform)go.transform;
            rect.SetParent(parent,false);rect.anchorMin=new Vector2(l,b);rect.anchorMax=new Vector2(r,t);rect.offsetMin=rect.offsetMax=Vector2.zero;return rect;
        }
        private TMP_Text Text(Transform parent,string name,string value,float l,float b,float r,float t,float size,bool dark=false)
        {
            var label=Rect(parent,name,l,b,r,t).gameObject.AddComponent<TextMeshProUGUI>();
            label.font=messageText.font;label.fontSize=size;label.enableAutoSizing=true;label.fontSizeMin=15;label.fontSizeMax=size;
            label.color=dark?new Color32(35,49,39,255):new Color32(250,239,212,255);label.alignment=TextAlignmentOptions.Center;
            label.raycastTarget=false;label.text=value;return label;
        }
        private Button ButtonAt(Transform parent,string name,string value,float l,float b,float r,float t,Action action)
        {
            var rect=Rect(parent,name,l,b,r,t);var image=rect.gameObject.AddComponent<Image>();image.color=skillButtonColor;
            var button=rect.gameObject.AddComponent<Button>();button.targetGraphic=image;
            Text(rect,"Label",value,.02f,.02f,.98f,.98f,26,true);button.onClick.AddListener(()=>action());UIButtonSound.Attach(button);return button;
        }
    }
}
