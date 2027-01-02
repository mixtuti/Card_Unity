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

namespace Game.Blackjack
{
    public sealed partial class BlackjackGameController
    {
        [Header("BJ 固有能力")]
        [SerializeField] private BlackjackAbilityRule[] abilityRules=Array.Empty<BlackjackAbilityRule>();
        [SerializeField,Min(0)] private int abilityScaleRounds=8,abilityScaleBonus=1;
        [SerializeField] private bool saveAbilityStatistics=true,showCutins=true;
        [SerializeField] private string abilityBalanceVersion="blackjack-v0.3.0";
        [SerializeField] private AbilityCutinPlayer cutinPlayer;
        [SerializeField,Min(0f)] private float cutinHoldSeconds=.65f;
        [SerializeField] private bool useSharedCutinTiming=true;
        [SerializeField] private Sprite goldTwinIcon,silverTwinIcon;
        [Header("追加操作UI（未登録時は既存ボタンから自動生成）")]
        [SerializeField] private Button doubleDown,split,surrender,ability,insurance,insuranceSkip;
        [SerializeField] private Color modalColor=new Color32(35,63,48,255),buttonColor=new Color32(219,189,122,255);
        private RectTransform modal;
        private bool ModalOpen=>modal!=null&&modal.gameObject.activeSelf;
        private AbilityStatisticsStore statistics;
        private int recordedRound;

        [ContextMenu("Sync Blackjack Ability Rules")]
        public void SyncRules()
        {
#if UNITY_EDITOR
            if(!Application.isPlaying)UnityEditor.Undo.RecordObject(this,"Sync Blackjack Ability Rules");
#endif
            abilityRules=BlackjackAbilityRule.MergeDefaults(abilityRules);
#if UNITY_EDITOR
            if(!Application.isPlaying){UnityEditor.EditorUtility.SetDirty(this);if(gameObject.scene.IsValid())UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);}
#endif
        }

        private Button[] ExtraButtons()=>new[]{doubleDown,split,surrender,ability,insurance,insuranceSkip}.Where(b=>b!=null).ToArray();
        private Sprite TwinIcon(int actor)=>match.AbilitiesEnabled&&setup.Characters[actor].CharacterId=="kingin"?Framework.Customization.CustomizationAppearance.TwinIcon("kingin",match.Round%2==1,match.Round%2==1?goldTwinIcon:silverTwinIcon):null;
        private string TwinSuffix(int actor)=>match.AbilitiesEnabled&&setup.Characters[actor].CharacterId=="kingin"?(match.Round%2==1?"（金角）":"（银角）"):"";
        private void InitializeExtraControls()
        {
            doubleDown=AddControl(doubleDown,"DoubleDown","ダブルダウン",()=>{if(HumanTurn&&match.MaxDouble(0)>0)OpenAmount("ダブルダウン・追加点",1,match.MaxDouble(0),n=>StartCoroutine(Act(()=>match.Double(0,n),"DOUBLE",hitSoundId)));});
            split=AddControl(split,"Split","スプリット",()=>{if(HumanTurn&&match.CanSplit(0))StartCoroutine(Act(()=>match.Split(0),"SPLIT",dealSoundId));});
            surrender=AddControl(surrender,"Surrender","サレンダー",()=>{if(HumanTurn&&match.CanSurrender(0))StartCoroutine(Act(()=>match.Surrender(0),"サレンダー",standSoundId));});
            ability=AddControl(ability,"Ability","能力",()=>OpenAbility(0));
            insurance=AddControl(insurance,"Insurance","保険",()=>{if(HumanTurn&&match.Phase==BlackjackPhase.Insurance&&match.MaxInsurance(0)>0)
                OpenAmount("保険料（おやつ点）",1,match.MaxInsurance(0),n=>StartCoroutine(Act(()=>match.Insure(0,n),"保険 "+n+"点",betSoundId)));});
            insuranceSkip=AddControl(insuranceSkip,"InsuranceSkip","保険なし",()=>{if(HumanTurn&&match.Phase==BlackjackPhase.Insurance)
                StartCoroutine(Act(()=>match.Insure(0,0),"保険なし",betSoundId));});
            for(int i=0;i<seats.Length;i++){int slot=i;seats[i].Initialize(()=>OpenAbility(SeatAt(slot)));}
            if(cutinPlayer==null)cutinPlayer=GetComponentInChildren<AbilityCutinPlayer>(true);
            if(cutinPlayer!=null)cutinPlayer.transform.SetAsLastSibling();
            else Debug.LogWarning("BJ: 共通カットイン未登録。Tools/Card Games/Blackjack/Apply Presentation Upgrade を実行してください。",this);
        }

        private Button AddControl(Button assigned,string id,string label,Action onClick)
        {
            var b=assigned;
            if(b==null){b=Instantiate(hit,hit.transform.parent,false);b.name=id;b.onClick=new Button.ButtonClickedEvent();}
            var t=b.GetComponentInChildren<TMP_Text>(true);if(t!=null)t.text=label;
            b.onClick.AddListener(()=>onClick());UIButtonSound.Attach(b);b.gameObject.SetActive(false);return b;
        }
        private void RefreshExtraControls(bool playing)
        {
            if(doubleDown==null)return;
            bool show=!spectator&&playing;
            Set(doubleDown,show&&match.DoubleEnabled,HumanTurn&&match.MaxDouble(0)>0,"ダブルダウン");
            Set(split,show&&match.SplitEnabled,HumanTurn&&match.CanSplit(0),"スプリット");
            Set(surrender,show&&match.SurrenderEnabled,HumanTurn&&match.CanSurrender(0),"サレンダー");
            Set(ability,show&&match.AbilitiesEnabled,!busy&&!navigating&&!ModalOpen,"能力"+(match.AbilitiesEnabled?" "+match.RemainingAbility(0)+"回":""));
            bool ins=!spectator&&match.Phase==BlackjackPhase.Insurance;
            Set(insurance,ins,HumanTurn&&match.MaxInsurance(0)>0,"保険を選ぶ");
            Set(insuranceSkip,ins,HumanTurn,"保険なし");
            var controls=new[]{hit,stand,doubleDown,split,surrender,ability,insurance,insuranceSkip}.Where(b=>b.gameObject.activeSelf).ToArray();
            if(controls.Length>0)
            {
                float width=.96f/controls.Length;
                for(int i=0;i<controls.Length;i++)
                {
                    var r=(RectTransform)controls[i].transform;
                    r.anchorMin=new Vector2(.02f+i*width+.003f,.025f);r.anchorMax=new Vector2(.02f+(i+1)*width-.003f,.084f);
                    r.offsetMin=r.offsetMax=Vector2.zero;
                }
            }
        }
        private void BeginStatistics()
        {
            recordedRound=0;
            if(abilityBalanceVersion=="blackjack-v0.2.0")abilityBalanceVersion="blackjack-v0.3.0";
            statistics=null;
            if(saveAbilityStatistics&&setup.BlackjackAbilities)
                try{statistics=new AbilityStatisticsStore();}catch(Exception e){Debug.LogException(e,this);}
        }
        private void RecordRound()
        {
            if(spectator&&match.Phase==BlackjackPhase.RoundResult)
                AchievementMatchFacts.RecordSpectatedRound(rewardId,AchievementGame.Blackjack,match.Round,
                    match.Seats.Any(s=>s.Hands.Count>1&&s.Hands.All(h=>h.Total==21))?"split21":null,
                    match.Seats.Any(s=>s.Hands.Any(h=>h.Hand.Count>=5&&h.Total==21))?"five21":null);
            if(!spectator&&enableCoinRewards&&match.Phase==BlackjackPhase.RoundResult&&(match.Dealer==0||match.Participants.Contains(0)))
            {
                var h=match.Seats[0]; bool dealer=match.Dealer==0;
                var batch=new AchievementRoundBatch(rewardId,AchievementGame.Blackjack,setup.Characters[0].CharacterId,match.Round,match.MaxRounds,h.Delta>0);
                batch.BeforeScores=match.RoundStartScores;batch.Lost=h.Delta<0;
                batch.Feature("lowStandWin",!dealer&&h.Hands.Any(x=>x.StoodBelow17&&x.Outcome==BlackjackOutcome.Win));
                batch.Feature("bustRescue",h.Hands.Any(x=>x.RecoveredFromBust));
                batch.Feature("bustRescueWin",h.Hands.Any(x=>x.RecoveredFromBust&&x.Outcome==BlackjackOutcome.Win));
                batch.Feature("riskyHit",!dealer&&h.Hands.Any(x=>x.HitFrom18Safely));
                batch.Feature("three21",h.Hands.Any(x=>x.Hand.Count>=3&&x.Total==21));
                batch.Feature("dealerBustWin",!dealer&&match.Seats[match.Dealer].State==BlackjackHandState.Bust&&h.Hands.Any(x=>x.Outcome==BlackjackOutcome.Win));
                batch.Feature("bust22",h.Hands.Any(x=>x.State==BlackjackHandState.Bust&&x.Total==22));
                batch.Feature("splitBust",!dealer&&h.Hands.Count>1&&h.Hands.All(x=>x.State==BlackjackHandState.Bust));
                batch.Feature("doubleLoss",!dealer&&h.Hands.Any(x=>x.Doubled&&x.Outcome==BlackjackOutcome.Lose));
                batch.Feature("insuranceLoss",!dealer&&h.InsuranceDelta<0);
                batch.Feature("dealerAllLose",dealer&&match.Participants.Count>0&&match.Participants.All(i=>match.Seats[i].Delta>0));
                batch.Feature("lastPlace",match.Seats.All(s=>s==h||s.Points>h.Points));
                batch.Feature("lowBalance",match.RoundStartScores[0]>0&&match.RoundStartScores[0]<=Math.Max(1,setup.BlackjackInitialPoints*AchievementService.Catalog.ComebackLowPointsPercent/100));
                var currentRule=match.AbilityRule(0);
                if(currentRule!=null&&currentRule.Implemented)
                {
                    batch.Add(AchievementEvent.CharacterAbilityEffect,currentRule.CharacterId+(dealer?":dealer":":player"),match.AbilityActivations(0));
                    int resource=currentRule.CharacterId=="liuxing"&&dealer?h.Stars:currentRule.CharacterId=="mu"&&!dealer?h.Offerings:currentRule.CharacterId=="huangwu"&&!dealer?h.Training:0;
                    if(match.ResourceGain(0)>0&&currentRule.ResourceMax>0&&resource>=currentRule.ResourceMax)
                        batch.Add(AchievementEvent.CharacterResourcePeak,"full");
                }
                batch.Feature("naturalWin",h.Hands.Any(x=>x.Natural)&&h.Delta>0);
                batch.Feature("exact21",h.Hands.Any(x=>x.Total==21&&!x.Natural));
                batch.Feature("five21",h.Hands.Any(x=>x.Hand.Count>=5&&x.Total==21));
                batch.Feature("fiveSafe",h.Hands.Any(x=>x.Hand.Count>=5&&x.Total<=21));
                batch.Feature("doubleWin",!dealer&&h.Hands.Any(x=>x.Doubled&&x.Outcome==BlackjackOutcome.Win));
                batch.Feature("split",!dealer&&h.Hands.Count>1);
                batch.Feature("splitBoth",!dealer&&h.Hands.Count>1&&h.Hands.All(x=>x.Outcome==BlackjackOutcome.Win));
                batch.Feature("split21",!dealer&&h.Hands.Count>1&&h.Hands.All(x=>x.Total==21));
                batch.Feature("insuranceWin",!dealer&&h.InsuranceDelta>0);
                batch.Feature("surrender",!dealer&&h.Hands.Any(x=>x.State==BlackjackHandState.Surrender));
                batch.Feature("dealerNatural",dealer&&h.Natural);
                batch.Feature("dealerWin",dealer&&h.Delta>0);
                batch.Feature("dealerSweep",dealer&&match.Participants.Count>0&&match.Participants.All(i=>match.Seats[i].Delta<0));
                batch.Feature("lowWin",!dealer&&h.Hands.Any(x=>x.Outcome==BlackjackOutcome.Win&&x.Total<=12));
                batch.Feature("push21",!dealer&&h.Hands.Any(x=>x.Outcome==BlackjackOutcome.Push&&x.Total==21));
                batch.Feature("bust",h.Hands.Any(x=>x.State==BlackjackHandState.Bust));
                batch.Ability("blackjack",match.AbilityActivations(0),match.ResourceGain(0),match.ResourceSpend(0));
                batch.Commit();
            }
            if(statistics==null||recordedRound==match.Round||match.Phase!=BlackjackPhase.RoundResult)return;
            recordedRound=match.Round;
            try
            {
            for(int i=0;i<BlackjackMatch.SeatCount;i++)
            {
                var r=match.AbilityRule(i);if(r==null||!r.Implemented||match.Seats[i].State==BlackjackHandState.Out)continue;
                int n=match.AbilityActivations(i);
                statistics.Record("blackjack",r.CharacterId,"blackjack:"+r.CharacterId+(r.Dealer?":dealer":":player"),
                    !spectator&&i==0,match.Seats[i].Delta>0,n>0,false,n>0,0,0,abilityBalanceVersion,
                    resourceGained:match.ResourceGain(i),resourceSpent:match.ResourceSpend(i),activationCount:n);
            }
            statistics.Save();
            }
            catch(Exception e){Debug.LogException(e,this);}
        }
        private IEnumerator PresentAbilityNotices()
        {
            foreach(var n in match.Notices.ToArray())
            {
                messageText.text=Name(n.Seat)+" / "+n.Title+"："+n.Detail;
                if(!showCutins)continue;
                string category=n.Resource?"リソース獲得":"固有能力 発動";
                string sound=n.Resource?"se.cutin.resource":"se.cutin.ability";
                yield return PlaySharedCutin(n.Seat,"blackjack:"+setup.Characters[n.Seat].CharacterId,n.Title,n.Detail,
                    category,sound,null,useSharedCutinTiming?(float?)null:cutinHoldSeconds);
            }
        }

        /// <summary>金額用モーダル。候補が多くてもUIを増やさず、確定時にモデルで再検証する。</summary>
        private void OpenAmount(string title,int minimum,int maximum,Action<int> confirm)
        {
            if(!CanProgress()||!HumanTurn||maximum<minimum)return;
            var panel=OpenModal("Amount");
            int value=maximum;Text(panel,"Title",title,.04f,.79f,.96f,.97f,40);
            var text=Text(panel,"Value",value+"点",.20f,.45f,.80f,.72f,58);
            void UpdateValue(int n){value=Mathf.Clamp(n,minimum,maximum);text.text=value+"点";}
            var minus=ButtonAt(panel,"Minus","−",.06f,.44f,.20f,.72f,()=>UpdateValue(value-1));
            ButtonAt(panel,"Plus","＋",.80f,.44f,.94f,.72f,()=>UpdateValue(value+1));
            ButtonAt(panel,"Min","最小",.10f,.29f,.45f,.40f,()=>UpdateValue(minimum));
            ButtonAt(panel,"Max","最大",.55f,.29f,.90f,.40f,()=>UpdateValue(maximum));
            var ok=ButtonAt(panel,"OK","確定",.53f,.06f,.94f,.20f,()=>{CloseModal(false);confirm(value);});
            ButtonAt(panel,"Cancel","戻る",.06f,.06f,.47f,.20f,()=>CloseModal(true));
            EventSystem.current?.SetSelectedGameObject(ok.gameObject);
        }

        /// <summary>他席の能力は説明だけ。CPUの先読み・伏せ札は表示しない。</summary>
        private void OpenAbility(int actor,int page=0)
        {
            if(!ready||busy||navigating||match==null||ModalOpen||AudioSettingsPanel.IsOpen||
                match.Phase==BlackjackPhase.Finished||!match.AbilitiesEnabled)return;
            bool own=!spectator&&actor==0;
            var r=match.AbilityRule(actor);var other=match.AbilityRule(actor,actor!=match.Dealer);
            var options=own&&match.Turn==actor?match.AbilityOptions(actor,true):Array.Empty<BlackjackAbilityOption>();
            modal=AbilityDetailLayout.Modal(transform,"AbilityOverlay",out var panel);
            Refresh();
            AbilityDetailLayout.Heading(panel,messageText.font,Name(actor)+TwinSuffix(actor)+" / 能力情報");
            string body="<b>【現在の役割："+(actor==match.Dealer?"ディーラー":"プレイヤー")+"】</b>\n"+
                (r!=null?r.DisplayName+"　"+match.AbilityStatus(actor)+"\n"+(r.Implemented?"":"【実装予定】")+r.Description:"固有能力なし");
            if(other!=null)body+="\n\n<b>【"+(other.Dealer?"ディーラー":"プレイヤー")+"時】</b>\n"+other.DisplayName+"\n"+(other.Implemented?"":"【実装予定】")+other.Description;
            body+="\n\n【連携能力】\nブラックジャックには連携能力の実装はありません。";
            string report=own?match.PrivateReport(0):"";
            if(report.Length>0)body+="\n\n自分だけの確認結果："+report;
            else if(own&&options.Length==0)body+="\n\n現在任意発動できる能力はありません。";
            AbilityDetailLayout.ScrollText(panel,messageText.font,body,28,new Vector2(.035f,options.Length==0?.145f:.41f),new Vector2(.965f,.865f),out _);
            const int perPage=8;int pages=Mathf.Max(1,Mathf.CeilToInt(options.Length/(float)perPage));
            page=Mathf.Clamp(page,0,pages-1);Button first=null;
            for(int i=0;i<Math.Min(perPage,options.Length-page*perPage);i++)
            {
                var option=options[page*perPage+i];int col=i%2,row=i/2;
                float l=.045f+col*.46f,top=.39f-row*.078f;
                var b=ButtonAt(panel,"Option"+i,option.Label,l,top-.072f,l+.45f,top,
                    ()=>{CloseModal(false);StartCoroutine(Act(()=>match.TryAbility(actor,option),"能力発動",null));});
                if(first==null)first=b;
            }
            if(pages>1)
            {
                ButtonAt(panel,"Prev","前",.04f,.015f,.22f,.065f,()=>{CloseModal(false);OpenAbility(actor,(page+pages-1)%pages);});
                Text(panel,"Page",(page+1)+"/"+pages,.225f,.015f,.345f,.065f,24);
                ButtonAt(panel,"Next","次",.35f,.015f,.53f,.065f,()=>{CloseModal(false);OpenAbility(actor,(page+1)%pages);});
            }
            var close=AbilityDetailLayout.Button(panel,messageText.font,"閉じる",new Vector2(.65f,.015f),new Vector2(.95f,.075f),()=>CloseModal(true));
            Canvas.ForceUpdateCanvases();AbilityDetailLayout.Focus(modal,first??close);
        }
        private RectTransform OpenModal(string name)
        {
            modal=Rect(transform,name+"Overlay",0,0,1,1);modal.SetAsLastSibling();
            modal.gameObject.AddComponent<Image>().color=new Color(0,0,0,.68f);
            var panel=Rect(modal,"Panel",.10f,.08f,.90f,.92f);
            panel.gameObject.AddComponent<Image>().color=modalColor;
            Refresh();return panel;
        }
        private void CloseModal(bool refresh)
        {
            if(modal!=null){modal.gameObject.SetActive(false);Destroy(modal.gameObject);modal=null;}
            if(refresh){Refresh();Delay();FocusAction();}
        }
        private static RectTransform Rect(Transform parent,string name,float l,float b,float r,float t)
        {
            var obj=new GameObject(name,typeof(RectTransform));var x=(RectTransform)obj.transform;
            x.SetParent(parent,false);x.anchorMin=new Vector2(l,b);x.anchorMax=new Vector2(r,t);x.offsetMin=x.offsetMax=Vector2.zero;return x;
        }
        private TMP_Text Text(Transform parent,string name,string value,float l,float b,float r,float t,float size,bool dark=false)
        {
            var label=Rect(parent,name,l,b,r,t).gameObject.AddComponent<TextMeshProUGUI>();label.font=messageText.font;label.text=value;
            label.fontSize=size;label.enableAutoSizing=true;label.fontSizeMin=14;label.fontSizeMax=size;label.alignment=TextAlignmentOptions.Center;
            label.color=dark?new Color32(35,49,39,255):new Color32(250,239,212,255);label.raycastTarget=false;return label;
        }
        private Button ButtonAt(Transform parent,string name,string caption,float l,float b,float r,float t,Action click)
        {
            var rect=Rect(parent,name,l,b,r,t);var image=rect.gameObject.AddComponent<Image>();image.color=buttonColor;
            var button=rect.gameObject.AddComponent<Button>();button.targetGraphic=image;Text(rect,"Label",caption,.02f,.02f,.98f,.98f,26,true);
            button.onClick.AddListener(()=>click());UIButtonSound.Attach(button);return button;
        }
    }
}
