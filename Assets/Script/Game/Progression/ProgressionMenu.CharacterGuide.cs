using System;
using System.Linq;
using System.Text;
using Framework.Abilities.UI;
using Game.Characters;
using Game.Match;
using Game.Poker.Abilities;
using Game.Daifugo;
using Game.Seven;
using Game.Blackjack;
using Game.SevenBridge;
using Game.Snack;
using Game.Statistics;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Game.Progression
{
    public sealed partial class ProgressionMenu
    {
        /// <summary>図鑑で最後に選んだゲーム。キャラを切り替えても維持する。</summary>
        private MatchGameKind guideGame = MatchGameKind.Poker;
        private bool restoreGuideTabFocus;

        /// <summary>6ゲームのタブを作る。既存の解放・衣装ボタンは別の領域に残す。</summary>
        private void DrawGuideTabs(RectTransform parent)
        {
            string[] names={"ポーカー","大富豪","7並べ","BJ","7ブリッジ","おやつ"};
            for(int i=0;i<names.Length;i++)
            {
                int col=i%3,row=i/3;
                var game=(MatchGameKind)i;
                float left=.05f+col*.303f, top=.79f-row*.073f;
                var button=MakeButton(parent,names[i],new Vector2(left,top-.065f),new Vector2(left+.29f,top),()=>
                {guideGame=game;restoreGuideTabFocus=true;RenderDetails();restoreGuideTabFocus=false;});
                button.targetGraphic.color=guideGame==game?gold:new Color32(43,78,63,255);
                var label=button.GetComponentInChildren<TMPro.TMP_Text>(true);
                if(label!=null)label.color=guideGame==game?background:Color.white;
                if(restoreGuideTabFocus&&guideGame==game&&EventSystem.current!=null)EventSystem.current.SetSelectedGameObject(button.gameObject);
            }
        }

        /// <summary>全ゲームの既定能力データを参照し、図鑑の説明を作る。ポーカーは登録アセットを優先。</summary>
        private string DescribeCharacter(CharacterData character)
        {
            if(character==null)return "キャラクター情報がありません。";
            string id=character.CharacterId;
            var text=new StringBuilder();
            if(!string.IsNullOrWhiteSpace(character.Description))text.AppendLine(character.Description).AppendLine();
            var stat=progress.CharacterStats.Find(s=>s!=null&&s.CharacterId==id);
            text.AppendLine(stat==null?"全ゲーム：試合 0 / 勝利 0":$"全ゲーム：試合 {stat.Matches} / 勝利 {stat.Wins} / {stat.Rounds}局");
            if(statistics==null)statistics=new AbilityStatisticsStore(abilityStatisticsFile);
            string gameId=guideGame==MatchGameKind.Poker?"poker":guideGame==MatchGameKind.Daifugo?"daifugo":guideGame==MatchGameKind.Seven?"seven":
                guideGame==MatchGameKind.Blackjack?"blackjack":guideGame==MatchGameKind.SevenBridge?"bridge":"snack";
            if(guideGame!=MatchGameKind.Poker)text.AppendLine("標準能力設定（卓の調整値により変動）");
            text.AppendLine().AppendLine("<color=#E8CB8B><b>【固有能力】</b></color>");
            int entries=0;
            void Skill(string name,string description,string limit,string key)
            {
                entries++;
                text.Append("<b>").Append(name).AppendLine("</b>");
                if(!string.IsNullOrWhiteSpace(limit))text.AppendLine(limit);
                text.AppendLine(description).Append("累計発動：").Append(CountActivations(gameId,id,key)).AppendLine("回").AppendLine();
            }
            string Uses(int n,string scope) => n==0?"回数制限なし":scope+" "+n+"回";
            switch(guideGame)
            {
                case MatchGameKind.Poker:
                    if(character.PokerAbility!=null)
                        foreach(var r in character.PokerAbility.CreateSnapshot().Rules)
                            if(r!=null)Skill(r.DisplayName,PokerAbilityDescription.Describe(r),Uses(r.MaxUses,"試合中最大"),r.AbilityId);
                    break;
                case MatchGameKind.Daifugo:
                    foreach(var r in DaifugoAbilityRule.Defaults().Where(r=>r.CharacterId==id))
                        Skill(r.DisplayName,r.Description,Uses(r.MaxUses,r.MatchLimited?"試合中最大":"基本回数"),"df:"+r.Effect);
                    break;
                case MatchGameKind.Seven:
                    foreach(var r in SevenAbilityRule.Defaults().Where(r=>r.CharacterId==id))
                        Skill(r.DisplayName,r.Description,Uses(r.MaxUses,r.Scope==SevenScope.Match?"試合中最大":r.Scope==SevenScope.Round?"各局":"基本回数"),"seven:"+id);
                    break;
                case MatchGameKind.Blackjack:
                    foreach(var r in BlackjackAbilityRule.Defaults().Where(r=>r.CharacterId==id).OrderBy(r=>r.Dealer))
                        Skill((r.Dealer?"ディーラー：":"プレイヤー：")+r.DisplayName,(r.Implemented?"":"【実装予定】\n")+r.Description,
                            "各局 "+r.UsesPerRound+"回"+(r.MatchLimit>0?" / 試合中最大 "+r.MatchLimit+"回":""),"blackjack:"+id+(r.Dealer?":dealer":":player"));
                    break;
                case MatchGameKind.SevenBridge:
                    foreach(var r in BridgeAbilityRule.Defaults().Where(r=>r.CharacterId==id))
                        Skill(r.Name,r.Description,Uses(r.MaxUses,"基本回数"),"bridge:"+id);
                    break;
                case MatchGameKind.Snack:
                    foreach(var r in SnackAbilityRule.Defaults().Where(r=>r.CharacterId==id))
                        Skill(r.Name,r.Description,Uses(r.MaxUses,"基本回数"),"snack:"+id);
                    break;
            }
            if(entries==0)text.AppendLine("登録された固有能力はありません。");
            text.AppendLine().AppendLine("<color=#E8CB8B><b>【連携能力】</b></color>");
            int bonds=0;
            void Bond(string first,string second,string name,string desc,string key,int max,bool zeroUnlimited=false)
            {
                if(first!=id&&second!=id)return;
                bonds++;
                string partner=first==id?second:first;
                var target=catalog.GetOrderedCharacters().Find(c=>c.CharacterId==partner);
                text.Append("<b>").Append(name).Append(" / ").Append(target!=null?target.DisplayName:partner).AppendLine("</b>");
                text.AppendLine(desc);
                text.AppendLine(max==0?(zeroUnlimited?"回数制限なし":"無効"):"基本回数 "+max+"回");
                text.Append("累計発動：").Append(CountActivations(gameId,gameId=="poker"?"bond:"+key:id,"bond:"+key)).AppendLine("回").AppendLine();
            }
            switch(guideGame)
            {
                case MatchGameKind.Poker:
                    foreach(var r in bondCatalog!=null?bondCatalog.CreateSnapshot():PokerBondPresets.Create())
                        if(r!=null)Bond(r.FirstCharacterId,r.SecondCharacterId,r.DisplayName,PokerAbilityDescription.Describe(r),r.BondId,r.MaxUses,true);
                    break;
                case MatchGameKind.Daifugo:
                    foreach(var r in DaifugoBondRule.Defaults())Bond(r.FirstCharacterId,r.SecondCharacterId,r.DisplayName,r.Description,r.Id,r.MaxUses);
                    break;
                case MatchGameKind.Seven:
                    foreach(var r in SevenBondRule.Defaults())Bond(r.First,r.Second,r.DisplayName,r.Description,r.Id,r.MaxUses);
                    break;
                case MatchGameKind.SevenBridge:
                    foreach(var r in BridgeBondRule.Defaults())Bond(r.First,r.Second,r.Name,r.Description,r.Id,r.MaxUses);
                    break;
                case MatchGameKind.Snack:
                    foreach(var r in SnackBondRule.Defaults())Bond(r.First,r.Second,r.Name,r.Description,r.Id,r.MaxUses);
                    break;
            }
            if(bonds==0)text.AppendLine(guideGame==MatchGameKind.Blackjack?"ブラックジャックには連携能力の実装はありません。":"登録された連携能力はありません。");
            return text.ToString();
        }

        /// <summary>従来と同じ保存済みの実プレイヤー統計だけを集計する。</summary>
        private string CountActivations(string gameId,string characterId,string abilityId)
        {
            if(statistics==null||!statistics.IsWritable)return "--";
            long count=0;
            foreach(var e in statistics.Data.Entries)
                if(e!=null&&e.IsHuman&&e.GameId==gameId&&e.CharacterId==characterId&&e.AbilityId==abilityId)count+=e.ActivatedCount;
            return count.ToString("N0");
        }
    }
}
