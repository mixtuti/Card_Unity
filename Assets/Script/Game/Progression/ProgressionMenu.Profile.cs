using System;
using System.Linq;
using Framework.Achievements;
using Framework.Abilities.UI;
using Framework.Customization;
using Framework.Match;
using Game.Characters;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Progression
{
    public sealed partial class ProgressionMenu
    {
        private int profileTab, profileCharacterPage;
        private string characterTitleFilter="";
        private bool characterSortWins, titleOwnedOnly, profileOnlineRecords;
        private static readonly AchievementGame[] ProfileGames = {
            AchievementGame.Poker,AchievementGame.Daifugo,AchievementGame.Seven,
            AchievementGame.Blackjack,AchievementGame.SevenBridge,AchievementGame.Snack
        };

        private string CharacterName(string id)
        {
            var character=catalog.GetOrderedCharacters().Find(c=>c.CharacterId==id);
            return character!=null?character.DisplayName:"未設定";
        }

        /// <summary>共通進行メニューのテーマ・入力・フォーカス管理をそのまま使用。</summary>
        private void RenderProfile()
        {
            string[] tabs={"プロフィール","ゲーム別戦績","キャラクター戦績","収集・オンライン"};
            for(int i=0;i<tabs.Length;i++)
            {
                int choice=i;
                MakeButton(body,tabs[i],new Vector2(i*.25f,.91f),new Vector2(i*.25f+.24f,1),()=>{
                    profileTab=choice;Render();
                }).interactable=profileTab!=i;
            }
            switch(profileTab)
            {
                case 1: RenderGameRecords();break;
                case 2: RenderCharacterRecords();break;
                case 3: RenderCollectionRecords();break;
                default: RenderProfileSummary();break;
            }
        }

        private RectTransform ProfilePanel(string name,Vector2 min,Vector2 max)
        {
            var rect=Rect(name,body,min,max);
            var panelImage=rect.gameObject.AddComponent<Image>();panelImage.color=surface;panelImage.raycastTarget=false;
            return rect;
        }

        private TMP_Text ProfileText(Transform parent,string name,string value,Vector2 min,Vector2 max,float size=28,bool left=false)
        {
            var label=Label(Rect(name,parent,min,max),value,size,Color.white);
            if(left)label.alignment=TextAlignmentOptions.MidlineLeft;
            return label;
        }

        private void ProfilePortrait(Transform parent,CharacterData character,Vector2 min,Vector2 max)
        {
            var style=character!=null?character.EquippedAppearance:null;
            if(style==null||style.NormalIcon==null)return;
            var image=Rect("Portrait",parent,min,max).gameObject.AddComponent<Image>();
            image.sprite=style.NormalIcon;image.preserveAspect=true;image.raycastTarget=false;
            CircularCutinPortrait.Create(image).Apply(style.NormalIcon,style.AccentColor,3f,style);
        }

        /// <summary>表示名は明示的に保存する。保存せずにタブを移動した場合は破棄する。</summary>
        private TMP_InputField ProfileNameInput(Transform parent)
        {
            var fieldRect=Rect("ProfileNameInput",parent,new Vector2(.05f,.79f),new Vector2(.72f,.89f));
            var bg=fieldRect.gameObject.AddComponent<Image>();bg.color=background;
            var viewport=Rect("Viewport",fieldRect,new Vector2(.035f,0),new Vector2(.965f,1));
            viewport.gameObject.AddComponent<RectMask2D>();
            var input=fieldRect.gameObject.AddComponent<TMP_InputField>();
            var value=Label(Rect("Text",viewport,Vector2.zero,Vector2.one),"",32,Color.white);
            value.alignment=TextAlignmentOptions.MidlineLeft;value.enableAutoSizing=false;
            value.overflowMode=TextOverflowModes.Overflow;
            input.targetGraphic=bg;input.textViewport=viewport;input.textComponent=value;
            input.lineType=TMP_InputField.LineType.SingleLine;
            input.characterLimit=PlayerProfileData.MaxNameLength;
            input.text=progress.Profile.DisplayName;
            return input;
        }

        private void RenderProfileSummary()
        {
            var p=progress;
            var record=PlayerProfileService.ForGame(p,AchievementGame.Any);
            var chars=catalog.GetOrderedCharacters();
            var favorite=chars.Find(c=>c.CharacterId==p.Profile.FavoriteCharacterId&&PlayerProfileService.CanFavorite(catalog,p,c.CharacterId));
            var most=chars.Select(c=>new { Character=c, Record=PlayerProfileService.ForCharacter(p,c.CharacterId) })
                .Where(x=>x.Record.Matches>0).OrderByDescending(x=>x.Record.Matches).FirstOrDefault();
            var left=ProfilePanel("PlayerCard",new Vector2(0,.02f),new Vector2(.38f,.88f));
            Label(Rect("PlayerNameLabel",left,new Vector2(.05f,.90f),new Vector2(.95f,.98f)),"プレイヤー名",28,gold);
            var input=ProfileNameInput(left);
            MakeButton(left,"保存",new Vector2(.74f,.79f),new Vector2(.95f,.89f),()=>SaveProfileName(input.text));
            var title=CustomizationService.Resolve(CustomizationCategory.Title);
            var titleLabel=ProfileText(left,"Title",title==null?"称号未装備":title.DisplayName,new Vector2(.05f,.68f),new Vector2(.95f,.77f),29);
            if(title!=null)CustomizationTitleView.ApplyText(titleLabel,title);
            Label(Rect("FavoriteLabel",left,new Vector2(.05f,.58f),new Vector2(.95f,.67f)),"お気に入りキャラクター",26,gold);
            ProfilePortrait(left,favorite,new Vector2(.27f,.28f),new Vector2(.73f,.58f));
            ProfileText(left,"FavoriteName",favorite==null?"未設定":favorite.DisplayName,new Vector2(.05f,.19f),new Vector2(.95f,.28f),32);
            MakeButton(left,"選択",new Vector2(.05f,.07f),new Vector2(.48f,.17f),()=>{profileTab=2;Render();});
            MakeButton(left,"解除",new Vector2(.52f,.07f),new Vector2(.95f,.17f),()=>SaveFavorite("")).interactable=favorite!=null;

            var right=ProfilePanel("Career",new Vector2(.40f,.02f),new Vector2(1,.88f));
            Label(Rect("CareerTitle",right,new Vector2(.03f,.89f),new Vector2(.97f,.98f)),"ソロ戦績",32,gold);
            string[] labels={"完了試合","優勝","優勝率","最高連勝","能力発動","CPU観戦"};
            string[] numbers={record.Matches.ToString("N0"),record.Wins.ToString("N0"),record.WinRate,record.BestStreak.ToString("N0"),record.Abilities.ToString("N0"),record.Spectated.ToString("N0")};
            for(int i=0;i<labels.Length;i++)
            {
                int col=i%3,row=i/3;float x=.035f+col*.315f,top=.87f-row*.24f;
                var tile=Rect("Stat"+i,right,new Vector2(x,top-.21f),new Vector2(x+.30f,top));
                tile.gameObject.AddComponent<Image>().color=background;
                ProfileText(tile,"Metric",labels[i],new Vector2(.04f,.61f),new Vector2(.96f,.94f),24);
                Label(Rect("Value",tile,new Vector2(.04f,.09f),new Vector2(.96f,.61f)),numbers[i],48,gold);
            }
            var definitions=AchievementService.Catalog.ValidDefinitions().Where(d=>AchievementService.IsAvailable(d,AchievementService.Catalog)).ToArray();
            int achieved=definitions.Count(d=>p.Achievements.Unlocks.Any(u=>u!=null&&u.Id==d.Id));
            ProfileText(right,"Achievements","実績 "+achieved+" / "+definitions.Length+
                (definitions.Length>0?"  ("+(100.0*achieved/definitions.Length).ToString("0.0")+"%)":""),
                new Vector2(.05f,.28f),new Vector2(.95f,.37f),29,true);
            ProfileText(right,"MostUsed","最多使用："+(most==null?"記録なし":most.Character.DisplayName+"  "+most.Record.Matches+"試合"),
                new Vector2(.05f,.16f),new Vector2(.95f,.26f),29,true);
            ProfileText(right,"Days","プレイ日数："+p.Achievements.PlayDays.Where(d=>d!=null&&!string.IsNullOrEmpty(d.Day)).Select(d=>d.Day).Distinct().Count()+"日",
                new Vector2(.05f,.05f),new Vector2(.95f,.15f),27,true);
        }

        private void SaveProfileName(string name)
        {
            if(!PlayerProfileData.TryName(name,out _)){notice.text="表示名は1〜"+PlayerProfileData.MaxNameLength+"文字。改行・制御文字・山括弧は使用できません。";return;}
            try { Render(PlayerProfileService.SetName(name)?"表示名を保存しました。":"変更なし"); }
            catch(Exception e){Debug.LogException(e,this);notice.text="表示名の保存に失敗しました。";}
        }

        private void SaveFavorite(string id)
        {
            try { Render(PlayerProfileService.SetFavorite(catalog,id)?"お気に入りを保存しました。":"変更なし / 所持状態を確認してください。"); }
            catch(Exception e){Debug.LogException(e,this);notice.text="お気に入りの保存に失敗しました。";}
        }

        private void RenderGameRecords()
        {
            var table=ProfilePanel("GameRecords",new Vector2(0,.09f),new Vector2(1,.88f));
            string[] names={"ゲーム","試合","優勝","優勝率","最高連勝","局数","能力",profileOnlineRecords?"連携":"観戦"};
            float[] bounds={.02f,.25f,.35f,.45f,.56f,.67f,.77f,.87f,.98f};
            for(int j=0;j<names.Length;j++) Label(Rect("Head"+j,table,new Vector2(bounds[j],.88f),new Vector2(bounds[j+1],.99f)),names[j],26,gold);
            for(int i=0;i<ProfileGames.Length;i++)
            {
                var r=profileOnlineRecords?PlayerProfileService.ForOnline(progress,ProfileGames[i]):PlayerProfileService.ForGame(progress,ProfileGames[i]);
                var texts=new[]{AchievementCatalog.GameName(ProfileGames[i]),r.Matches.ToString("N0"),r.Wins.ToString("N0"),r.WinRate,r.BestStreak.ToString("N0"),r.Rounds.ToString("N0"),r.Abilities.ToString("N0"),(profileOnlineRecords?r.Bonds:r.Spectated).ToString("N0")};
                float top=.87f-i*.142f;
                var row=Rect("Game"+i,table,new Vector2(0,top-.132f),new Vector2(1,top));
                row.gameObject.AddComponent<Image>().color=i%2==0?background:surface;
                for(int j=0;j<texts.Length;j++)ProfileText(row,"Value"+j,texts[j],new Vector2(bounds[j],0),new Vector2(bounds[j+1],1),29,j==0);
            }
            MakeButton(body,profileOnlineRecords?"オンライン戦績":"通常戦績",new Vector2(.01f,.005f),new Vector2(.25f,.075f),
                ()=>{profileOnlineRecords=!profileOnlineRecords;Render();});
            var totals=PlayerProfileService.ForOnline(progress);
            ProfileText(body,"Scope",profileOnlineRecords?"現在連勝 "+totals.CurrentStreak+" / 最高 "+totals.BestStreak+"　人間2人以上の完了試合のみ":"優勝率＝総合1位 / 完了試合。観戦を除く。",
                new Vector2(.27f,0),new Vector2(.99f,.075f),24);
        }

        private void OpenCharacterTitles(string id)
        {
            characterTitleFilter=id;titleOwnedOnly=false;customizationCategory=CustomizationCategory.Title;customizationPage=0;chosenItemId=null;
            Open(Page.Customization);
        }

        private void RenderCharacterRecords()
        {
            var chars=catalog.GetOrderedCharacters().Select(c=>new { Character=c,Record=profileOnlineRecords?PlayerProfileService.ForOnline(progress,character:c.CharacterId):PlayerProfileService.ForCharacter(progress,c.CharacterId) });
            var ordered=(characterSortWins?chars.OrderByDescending(x=>x.Record.Wins).ThenByDescending(x=>x.Record.Matches):
                chars.OrderByDescending(x=>x.Record.Matches).ThenByDescending(x=>x.Record.Wins)).ToArray();
            const int size=6;int pages=Mathf.Max(1,(ordered.Length+size-1)/size);
            profileCharacterPage=Mathf.Clamp(profileCharacterPage,0,pages-1);
            MakeButton(body,characterSortWins?"並び：優勝数":"並び：使用数",new Vector2(.72f,.80f),new Vector2(.99f,.89f),()=>{characterSortWins=!characterSortWins;profileCharacterPage=0;Render();});
            ProfileText(body,"Head","キャラクター      試合 / 優勝 / 優勝率      能力",new Vector2(.01f,.80f),new Vector2(.51f,.89f),25,true);
            MakeButton(body,profileOnlineRecords?"オンライン":"通常",new Vector2(.52f,.80f),new Vector2(.70f,.89f),()=>{profileOnlineRecords=!profileOnlineRecords;profileCharacterPage=0;Render();});
            var custom=CustomizationService.Catalog;
            var items=custom?.Items??Array.Empty<CustomizationItemData>();
            foreach(var entry in ordered.Skip(profileCharacterPage*size).Take(size).Select((x,i)=>new { Item=x,Index=i }))
            {
                var character=entry.Item.Character;var r=entry.Item.Record;string id=character.CharacterId;
                float top=.79f-entry.Index*.114f;
                var row=ProfilePanel("Char_"+id,new Vector2(0,top-.103f),new Vector2(1,top));
                ProfilePortrait(row,character,new Vector2(.012f,.06f),new Vector2(.075f,.94f));
                ProfileText(row,"Character",character.DisplayName,new Vector2(.085f,0),new Vector2(.31f,1),29,true);
                ProfileText(row,"Results",r.Matches+" / "+r.Wins+" / "+r.WinRate,new Vector2(.32f,0),new Vector2(.55f,1),27);
                ProfileText(row,"Ability",r.Abilities.ToString("N0"),new Vector2(.56f,0),new Vector2(.65f,1),27);
                bool owned=PlayerProfileService.CanFavorite(catalog,progress,id);
                bool favorite=owned&&progress.Profile.FavoriteCharacterId==id;
                MakeButton(row,favorite?"お気に入り":owned?"設定":"未解放",new Vector2(.66f,.12f),new Vector2(.815f,.88f),()=>SaveFavorite(id)).interactable=owned&&!favorite;
                var titles=items.Where(x=>x!=null&&x.Category==CustomizationCategory.Title&&x.RelatedCharacterId==id&&custom.Find(x.Id)==x).ToArray();
                MakeButton(row,"称号 "+titles.Count(x=>CustomizationService.IsOwned(progress.Customization,x))+"/"+titles.Length,
                    new Vector2(.825f,.12f),new Vector2(.99f,.88f),()=>OpenCharacterTitles(id)).interactable=titles.Length>0;
            }
            MakeButton(body,"前へ",new Vector2(.02f,.015f),new Vector2(.21f,.095f),()=>{profileCharacterPage--;Render();}).interactable=profileCharacterPage>0;
            ProfileText(body,"Page",(profileCharacterPage+1)+" / "+pages,new Vector2(.25f,.015f),new Vector2(.75f,.095f),26);
            MakeButton(body,"次へ",new Vector2(.79f,.015f),new Vector2(.98f,.095f),()=>{profileCharacterPage++;Render();}).interactable=profileCharacterPage+1<pages;
        }

        private void RenderCollectionRecords()
        {
            var a=ProfilePanel("Collection",new Vector2(0,.02f),new Vector2(.49f,.88f));
            var b=ProfilePanel("Economy",new Vector2(.51f,.02f),new Vector2(1,.88f));
            Label(Rect("Heading",a,new Vector2(.03f,.88f),new Vector2(.97f,1)),"コレクション",32,gold);
            Label(Rect("Heading",b,new Vector2(.03f,.88f),new Vector2(.97f,1)),"コイン・通信戦績",32,gold);
            var prizes=GachaService.GetPrizes(catalog);
            var custom=CustomizationService.Catalog;
            var items=(custom?.Items??Array.Empty<CustomizationItemData>()).Where(x=>x!=null&&custom.Find(x.Id)==x).ToArray();
            var values=new System.Collections.Generic.List<string>();
            foreach(var kind in new[]{PrizeKind.Character,PrizeKind.Face,PrizeKind.Back,PrizeKind.Board})
            {
                var set=prizes.Where(x=>x.Kind==kind).ToArray();
                string name=kind==PrizeKind.Character?"キャラクター":kind==PrizeKind.Face?"カード表面":kind==PrizeKind.Back?"カード裏面":"卓上";
                values.Add(name+"    "+set.Count(x=>GachaService.IsOwned(catalog,progress,x))+" / "+set.Length);
            }
            foreach(CustomizationCategory category in Enum.GetValues(typeof(CustomizationCategory)))
            {
                var set=items.Where(x=>x.Category==category && !SpecialTitleCodes.IsSpecial(x)).ToArray();
                values.Add(CustomizationService.CategoryName(category)+"    "+set.Count(x=>CustomizationService.IsOwned(progress.Customization,x))+" / "+set.Length);
            }
            for(int i=0;i<values.Count;i++)ProfileText(a,"Owned"+i,values[i],new Vector2(.06f,.78f-i*.097f),new Vector2(.94f,.87f-i*.097f),28,true);
            var all=PlayerProfileService.ForGame(progress,AchievementGame.Any);
            string[] stats={"所持コイン   "+balance.ToString("N0"),
                "対戦報酬累計   "+PlayerProfileService.Count(progress,AchievementEvent.CoinsEarned).ToString("N0"),
                "累計消費   "+Math.Max(progress.CoinsSpent,PlayerProfileService.Count(progress,AchievementEvent.CoinsSpent)).ToString("N0"),
                "ガチャ   "+progress.Draws+"回 / 選択権使用 "+progress.TicketsUsed+"回",
                "新規収集品（ガチャ）   "+progress.NewCustomizations,
                "スタンプ使用   "+progress.Customization.StampUses,
                "連携発動   "+all.Bonds,
                "オンライン   "+all.OnlineMatches+"試合 / "+all.OnlineWins+"勝"};
            for(int i=0;i<stats.Length;i++)ProfileText(b,"Stat"+i,stats[i],new Vector2(.05f,.78f-i*.093f),new Vector2(.95f,.87f-i*.093f),27,true);
            ProfileText(b,"OnlineStatus","友人対戦 / ポーカー",new Vector2(.05f,.025f),new Vector2(.52f,.12f),24);
            bool hide=progress.Customization.HideStamps;
            MakeButton(b,hide?"相手スタンプ：非表示":"相手スタンプ：表示",new Vector2(.53f,.025f),new Vector2(.97f,.12f),
                ()=>{try{CustomizationService.SetHideStamps(!hide);Render();}catch(Exception e){Debug.LogException(e,this);notice.text="設定の保存に失敗しました。";}});
        }
    }
}
