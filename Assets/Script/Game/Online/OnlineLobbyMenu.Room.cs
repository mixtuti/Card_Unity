using System;
using System.Linq;
using Framework.Network.Integrations.Mirror;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Online
{
    public sealed partial class OnlineLobbyMenu
    {
        private RectTransform gamesPanel,rulesPanel;
        private Button pokerChoice,confirmRules,ruleBack,roomBack,startMatch;
        private TMP_Text gameDescription, rulesHeader;
        private Button[] ruleControls, gameChoices;
        private TMP_Text[] ruleLabels;
        private LobbyRoomPhase lastPhase=(LobbyRoomPhase)255;
        private static readonly int[] RoundOptions={4,8,12,16,24};
        private static readonly int[] PointOptions={10,20,30,50,60,100};
        private sealed class RuleEntry
        {
            public string Label;
            public Func<LobbyPokerRules,LobbyPokerRules> Edit;
        }
        private RuleEntry[] Entries()
        {
            var game=network.Room.Game;var r=network.Room.Rules;var list=new System.Collections.Generic.List<RuleEntry>();
            void Add(string label,Func<LobbyPokerRules,LobbyPokerRules> edit)=>list.Add(new RuleEntry{Label=label,Edit=edit});
            void Toggle(string label,bool enabled,Func<LobbyPokerRules,LobbyPokerRules> edit)=>Add(label+" "+OnOff(enabled),edit);
            Add("局数 "+r.Rounds+"局",v=>{v.Rounds=NextValue(game==LobbyGameKind.Snack?new[]{4,7,10,13}:RoundOptions,v.Rounds);return v;});
            Toggle("固有能力",r.Abilities,v=>{v.Abilities=!v.Abilities;v.Bonds=v.Abilities&&game!=LobbyGameKind.Blackjack;return v;});
            if(game!=LobbyGameKind.Blackjack)Toggle("連携能力",r.Bonds,v=>{if(v.Abilities)v.Bonds=!v.Bonds;return v;});
            if(game!=LobbyGameKind.Blackjack&&game!=LobbyGameKind.Snack)Toggle("ジョーカー",r.Joker,v=>{v.Joker=!v.Joker;return v;});
            if(game==LobbyGameKind.Poker||game==LobbyGameKind.Blackjack)Add("初期点 "+r.InitialPoints,v=>{v.InitialPoints=NextValue(PointOptions,v.InitialPoints);return v;});
            if(game==LobbyGameKind.Poker){
                Toggle("レイズ",r.Raise,v=>{v.Raise=!v.Raise;return v;});Toggle("役倍率",r.Multiplier,v=>{v.Multiplier=!v.Multiplier;return v;});
            }
            if(game==LobbyGameKind.Daifugo){
                Toggle("革命",r.Revolution,v=>{v.Revolution=!v.Revolution;return v;});
                Toggle("8切り",r.EightCut,v=>{v.EightCut=!v.EightCut;return v;});
                Toggle("スペ3返し",r.SpadeThree,v=>{v.SpadeThree=!v.SpadeThree;return v;});
                Toggle("階段",r.Run,v=>{v.Run=!v.Run;return v;});
                Toggle("マーク縛り",r.SuitLock,v=>{v.SuitLock=!v.SuitLock;return v;});
                Toggle("数字縛り",r.RankLock,v=>{v.RankLock=!v.RankLock;return v;});
                Toggle("11バック",r.ElevenBack,v=>{v.ElevenBack=!v.ElevenBack;return v;});
                Toggle("7渡し",r.SevenGive,v=>{v.SevenGive=!v.SevenGive;return v;});
                Toggle("10捨て",r.TenDiscard,v=>{v.TenDiscard=!v.TenDiscard;return v;});
                Toggle("階級交換",r.Exchange,v=>{v.Exchange=!v.Exchange;return v;});
                Toggle("都落ち",r.Fall,v=>{v.Fall=!v.Fall;return v;});
            }
            if(game==LobbyGameKind.Seven){
                Add("パス上限 "+r.PassLimit,v=>{v.PassLimit=NextValue(new[]{1,2,3,4,5},v.PassLimit);return v;});
                Toggle("トンネル",r.Tunnel,v=>{v.Tunnel=!v.Tunnel;return v;});
            }
            if(game==LobbyGameKind.Blackjack){
                Toggle("DOUBLE",r.Double,v=>{v.Double=!v.Double;return v;});Toggle("SPLIT",r.Split,v=>{v.Split=!v.Split;return v;});
                Toggle("SURRENDER",r.Surrender,v=>{v.Surrender=!v.Surrender;return v;});Toggle("保険",r.Insurance,v=>{v.Insurance=!v.Insurance;return v;});
                Toggle("ランダム親",r.RandomDealer,v=>{v.RandomDealer=!v.RandomDealer;return v;});
            }
            return list.ToArray();
        }
        private void BuildRoomPanels(RectTransform window)
        {
            gamesPanel=Rect(window,"GameSelection",.035f,.19f,.465f,.855f);
            Image(gamesPanel,Panel);
            Label(Rect(gamesPanel,"Header",.04f,.88f,.96f,.98f),"ゲーム選択",30,Primary);
            gameChoices=new Button[6];
            for(int i=0;i<6;i++)
            {
                var kind=(LobbyGameKind)(i+1);
                var action=i==0?LobbyRoomAction.ChoosePoker:(LobbyRoomAction)((int)LobbyRoomAction.ChooseDaifugo+i-1);
                float x=.04f+(i%2)*.47f,y=.65f-(i/2)*.20f;
                gameChoices[i]=ButtonAt(gamesPanel,kind.ToString(),LobbyRoomPolicy.GameName(kind)+" / "+LobbyRoomPolicy.SeatCount(kind)+"人",x,y,x+.45f,y+.17f,()=>network.RequestRoom(action),out _);
            }
            pokerChoice=gameChoices[0];
            gameDescription=Label(Rect(gamesPanel,"Description",.04f,.04f,.96f,.22f),"空席はCPUで補充",25,TextColor);
            gameDescription.alignment=TextAlignmentOptions.Center;
            rulesPanel=Rect(window,"Rules",.035f,.19f,.465f,.855f);Image(rulesPanel,Panel);
            rulesHeader=Label(Rect(rulesPanel,"Header",.04f,.88f,.96f,.98f),"ルール設定",30,Primary);
            ruleControls=new Button[15];ruleLabels=new TMP_Text[15];
            for(int i=0;i<ruleControls.Length;i++){
                int index=i;float x=.035f+(i%2)*.47f,y=.785f-(i/2)*.085f;
                ruleControls[i]=ButtonAt(rulesPanel,"Rule"+i,"",x,y,x+.45f,y+.077f,()=>{
                    var entries=Entries();if(index<entries.Length)network.RequestRoom(LobbyRoomAction.ChangeRules,entries[index].Edit(network.Room.Rules));
                },out ruleLabels[i]);ruleLabels[i].enableAutoSizing=true;ruleLabels[i].fontSizeMin=14;ruleLabels[i].fontSizeMax=24;
            }
            ruleBack=ButtonAt(rulesPanel,"Back","戻る",.04f,.025f,.36f,.15f,()=>network.RequestRoom(LobbyRoomAction.Back),out _);
            confirmRules=ButtonAt(rulesPanel,"Confirm","ルール確定",.38f,.025f,.96f,.15f,()=>network.RequestRoom(LobbyRoomAction.ConfirmRules),out _);
            gamesPanel.gameObject.SetActive(false);rulesPanel.gameObject.SetActive(false);
            roomBack=ButtonAt(window,"ChangeRules","ルール変更",.565f,.105f,.745f,.175f,()=>network.RequestRoom(LobbyRoomAction.Back),out _);
            startMatch=ButtonAt(window,"StartMatch","ゲーム開始",.36f,.105f,.555f,.175f,StartOnlineMatch,out _);
            roomBack.gameObject.SetActive(false);startMatch.gameObject.SetActive(false);
        }

        private static int NextValue(int[] values,int current)
        {
            int index=Array.IndexOf(values,current);
            return values[(index+1)%values.Length];
        }
        private static string OnOff(bool b)=>b?"ON":"OFF";

        private void StartOnlineMatch()
        {
            var flow=OnlineMatchFlow.For(network);
            if(!network.CanStart)return;
            if(flow==null || !flow.CanLoadGame(network.Room.Game))
            {validationMessage="対戦シーンをBuild Profilesに登録してください。";return;}
            validationMessage="";
            network.RequestRoom(LobbyRoomAction.Start);
        }

        /// <summary>ゲストはホストから確定済みデータを受信し、表示のみ行う。</summary>
        private void RefreshRoomPanels(bool joined)
        {
            var phase=network.Room.Phase;
            bool isHost=network.Hosting;
            bool game=joined&&phase==LobbyRoomPhase.ChooseGame;
            bool rules=joined&&phase==LobbyRoomPhase.Rules;
            bool character=joined&&phase==LobbyRoomPhase.Ready;
            gamesPanel.gameObject.SetActive(game);
            rulesPanel.gameObject.SetActive(rules);
            characterPanel.gameObject.SetActive(character);
            status.rectTransform.anchorMax=new Vector2(character && isHost ? .35f : .745f,.185f);
            roomBack.gameObject.SetActive(character&&isHost);
            startMatch.gameObject.SetActive(character&&isHost);
            roomBack.interactable=character&&isHost;
            startMatch.interactable=character&&network.CanStart;
            for(int i=0;i<gameChoices.Length;i++)gameChoices[i].interactable=game&&isHost&&network.Members.Length<=LobbyRoomPolicy.SeatCount((LobbyGameKind)(i+1));
            ruleBack.interactable=confirmRules.interactable=rules&&isHost;
            var r=network.Room.Rules;var entries=Entries();
            SetText(rulesHeader,"ルール設定 / "+LobbyRoomPolicy.GameName(network.Room.Game));
            for(int i=0;i<ruleControls.Length;i++){
                bool active=i<entries.Length;ruleControls[i].gameObject.SetActive(active);
                if(active){SetText(ruleLabels[i],entries[i].Label);ruleControls[i].interactable=rules&&isHost;}
            }
            if(game)SetText(gameDescription,isHost?"空席はCPUで補充 / 定員以上のルームは開始不可":"ホストのゲーム選択を待っています。");
            if(joined)
            {
                string stage=game?"ゲームを選択":rules?"ルール設定":character?
                    LobbyRoomPolicy.GameName(network.Room.Game)+" / "+r.Rounds+"局 / 能力 "+OnOff(r.Abilities)+"\n準備 "+network.Members.Count(m=>m.Ready)+"/"+network.Members.Length:
                    "ロード待機 "+network.Room.LoadedCount+"/"+network.Members.Length;
                if(!string.IsNullOrEmpty(network.Room.Notice))stage=network.Room.Notice;
                if(!string.IsNullOrEmpty(validationMessage))stage=validationMessage;
                SetText(status,stage);
            }
            if(joined && phase!=lastPhase)
            {
                validationMessage="";
                var own=network.Members.FirstOrDefault(m=>m.Id==network.SelfId);
                int index=selectableCharacters.FindIndex(c=>c.CharacterId==own.Appearance.CharacterId);
                if(character && index>=0)
                {selectedCharacterId=own.Appearance.CharacterId;characterPage=index/CharacterPageSize;RenderCharacterPage();}
                var es=UnityEngine.EventSystems.EventSystem.current;
                if(es!=null)
                {
                    Button target=game&&isHost?pokerChoice:rules&&isHost?ruleControls[0]:character&&ready.interactable?ready:leave;
                    es.SetSelectedGameObject(target.gameObject);
                }
            }
            lastPhase=joined?phase:(LobbyRoomPhase)255;
        }
    }
}
