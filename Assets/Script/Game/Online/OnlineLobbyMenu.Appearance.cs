using System;
using System.Collections.Generic;
using System.Linq;
using Framework.Abilities.UI;
using Framework.Customization;
using Framework.Match;
using Framework.Network.Integrations.Mirror;
using Game.Characters;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Online
{
    public sealed partial class OnlineLobbyMenu
    {
        private const int CharacterPageSize = 6;
        private OnlineAppearanceCatalog appearanceCatalog;
        private PlayerProgress localProgress = new PlayerProgress();
        private List<CharacterData> selectableCharacters;
        private string selectedCharacterId;
        private GameObject connectionPanel;
        private RectTransform characterPanel;
        private TMP_Text characterPageLabel;
        private Button characterPrev, characterNext;
        private int characterPage;
        private readonly List<CharacterTile> characterTiles = new List<CharacterTile>();
        private readonly List<RosterRow> rosterRows = new List<RosterRow>();
        private RectTransform rosterArea;
        private TMP_Text emptyRoster;

        /// <summary>ロビーに入る前からお気に入り、または先頭の解放済みキャラを初期選択する。</summary>
        private void InitLocalSelection()
        {
            selectableCharacters = appearanceCatalog.Selectable(localProgress);
            var preferred = selectableCharacters.Find(c => c.CharacterId == localProgress.Profile.FavoriteCharacterId);
            selectedCharacterId = (preferred ?? selectableCharacters.FirstOrDefault())?.CharacterId ?? "";
            int index = selectableCharacters.FindIndex(c => c.CharacterId == selectedCharacterId);
            characterPage = Mathf.Max(0,index) / CharacterPageSize;
        }

        private LobbyAppearance CurrentLocalAppearance()
            => appearanceCatalog.Local(selectableCharacters.Find(c => c.CharacterId == selectedCharacterId),localProgress);

        private sealed class CharacterTile
        {
            public Button Button;
            public Image Surface;
            public TMP_Text Name;
            public CircularCutinPortrait Portrait;
            public CharacterData Character;
        }

        /// <summary>解放済みキャラの6件ページ式選択。通常アイコン・衣装は既存の素材を使用。</summary>
        private void BuildCharacterPanel(RectTransform window)
        {
            characterPanel = Rect(window,"Characters",.035f,.19f,.465f,.855f);
            Image(characterPanel,Panel);
            Label(Rect(characterPanel,"Title",.04f,.885f,.96f,.98f),"キャラクター選択",30,Primary);
            for (int i=0; i<CharacterPageSize; i++)
            {
                int col=i%3, row=i/3;
                float x=.035f+col*.312f, top=.86f-row*.345f;
                var tileRect=Rect(characterPanel,"Character"+i,x,top-.32f,x+.295f,top);
                var image=Image(tileRect,Background,true);
                var button=tileRect.gameObject.AddComponent<Button>();
                button.targetGraphic=image;
                var colors=button.colors;
                colors.highlightedColor=new Color32(232,220,185,255);
                colors.selectedColor=colors.highlightedColor;
                button.colors=colors;
                var icon=Image(Rect(tileRect,"Icon",.12f,.22f,.88f,.96f),Color.white);
                var name=Label(Rect(tileRect,"Name",.04f,.015f,.96f,.24f),"",23,TextColor);
                name.alignment=TextAlignmentOptions.Center;
                name.overflowMode=TextOverflowModes.Ellipsis;
                var tile=new CharacterTile { Button=button,Surface=image,Name=name,Portrait=CircularCutinPortrait.Create(icon) };
                characterTiles.Add(tile);
                button.onClick.AddListener(() => SelectCharacter(tile.Character));
            }
            characterPrev=ButtonAt(characterPanel,"Prev","前へ",.035f,.035f,.29f,.145f,() => ChangeCharacterPage(-1),out _);
            characterNext=ButtonAt(characterPanel,"Next","次へ",.71f,.035f,.965f,.145f,() => ChangeCharacterPage(1),out _);
            characterPageLabel=Label(Rect(characterPanel,"Page",.30f,.035f,.70f,.145f),"",23,TextColor);
            characterPageLabel.alignment=TextAlignmentOptions.Center;
            RenderCharacterPage();
            characterPanel.gameObject.SetActive(false);
        }

        private void ChangeCharacterPage(int delta)
        {
            int pages=Mathf.Max(1,Mathf.CeilToInt(selectableCharacters.Count/(float)CharacterPageSize));
            characterPage=Mathf.Clamp(characterPage+delta,0,pages-1);
            RenderCharacterPage();
        }

        private void RenderCharacterPage()
        {
            int pages=Mathf.Max(1,Mathf.CeilToInt(selectableCharacters.Count/(float)CharacterPageSize));
            characterPage=Mathf.Clamp(characterPage,0,pages-1);
            for(int i=0;i<characterTiles.Count;i++)
            {
                var tile=characterTiles[i];
                int index=characterPage*CharacterPageSize+i;
                tile.Character=index<selectableCharacters.Count?selectableCharacters[index]:null;
                tile.Button.gameObject.SetActive(tile.Character!=null);
                if(tile.Character==null)continue;
                var data=appearanceCatalog.Local(tile.Character,localProgress);
                var style=appearanceCatalog.ResolveAppearance(data);
                tile.Portrait.Apply(style!=null?style.NormalIcon:null,style!=null?style.AccentColor:Primary,3f,style);
                tile.Name.text=tile.Character.DisplayName;
            }
            characterPrev.interactable=characterPage>0;
            characterNext.interactable=characterPage+1<pages;
            SetText(characterPageLabel,selectableCharacters.Count==0?"候補なし":(characterPage+1)+" / "+pages);
            UpdateCharacterColors(selectedCharacterId);
        }

        private void SelectCharacter(CharacterData character)
        {
            if(!network.Joined||network.Room.Phase!=LobbyRoomPhase.Ready||character==null||!selectableCharacters.Contains(character))return;
            selectedCharacterId=character.CharacterId;
            network.SetAppearance(CurrentLocalAppearance());
        }

        private void UpdateCharacterColors(string confirmedId)
        {
            foreach(var tile in characterTiles)
                if(tile.Character!=null)
                    tile.Surface.color=tile.Character.CharacterId==confirmedId?Color.Lerp(Primary,Background,.62f):Background;
        }

        private sealed class RosterRow
        {
            public RectTransform Root, TitleRoot;
            public CircularCutinPortrait Portrait;
            public Image Surface, Frame, Decoration;
            public TMP_Text Name, Character, Title, Status, Placeholder;
            public int Id = int.MinValue;
            public LobbyAppearance Appearance;
            public bool Bound;
        }

        private void BuildRoster(RectTransform right)
        {
            rosterArea=Rect(right,"RosterRows",.035f,.19f,.965f,.875f);
            emptyRoster=Label(Rect(rosterArea,"Empty",.03f,.60f,.97f,.92f),"ホスト作成またはルーム参加",25,TextColor);
            emptyRoster.alignment=TextAlignmentOptions.Center;
            // 参加者は最大5人が既定。必要に応じて受信件数分を生成する。
        }

        private RosterRow CreateRosterRow(int index)
        {
            var root=Rect(rosterArea,"Member"+index,0,0,1,1);
            var bg=Image(root,Background);
            var iconRect=Rect(root,"Icon",.015f,.06f,.185f,.94f);
            var placeholder=Label(Rect(iconRect,"Missing",0,0,1,1),"?",30,Primary);
            placeholder.alignment=TextAlignmentOptions.Center;
            var icon=Image(iconRect,Color.white);
            var name=Label(Rect(root,"Name",.20f,.55f,.77f,.98f),"",25,TextColor);
            name.overflowMode=TextOverflowModes.Ellipsis;
            var ch=Label(Rect(root,"Character",.20f,.05f,.45f,.49f),"",19,TextColor);
            ch.overflowMode=TextOverflowModes.Ellipsis;
            var badge=Rect(root,"TitleBadge",.46f,.055f,.80f,.49f);
            var frame=Image(badge,new Color32(38,53,43,255));
            var decoration=Image(Rect(badge,"Decoration",.02f,.08f,.19f,.92f),Color.white);
            decoration.preserveAspect=true;
            var title=Label(Rect(badge,"Title",.03f,.04f,.97f,.96f),"",19,Primary);
            title.alignment=TextAlignmentOptions.Center;
            title.fontSizeMin=9;
            title.overflowMode=TextOverflowModes.Ellipsis;
            var state=Label(Rect(root,"State",.80f,.08f,.99f,.92f),"",21,TextColor);
            state.alignment=TextAlignmentOptions.Center;
            return new RosterRow { Root=root,TitleRoot=badge,Portrait=CircularCutinPortrait.Create(icon),Surface=bg,
                Frame=frame,Decoration=decoration,Name=name,Character=ch,Title=title,Status=state,Placeholder=placeholder };
        }

        /// <summary>受信した見た目だけ使い、ローカル装備を他人に反映しない。称号演出は変更時だけ再設定。</summary>
        private void BindRoster(RosterRow row,LobbyMember member,int selfId)
        {
            bool own=member.Id==selfId;
            SetText(row.Name,(member.Host?"[HOST] ":"")+member.Name+(own?" (YOU)":""));
            SetText(row.Status,member.Ready?"準備完了":"準備中");
            row.Status.color=member.Ready?new Color32(161,225,161,255):TextColor;
            if(row.Bound&&row.Id==member.Id&&row.Appearance.Same(member.Appearance))return;
            row.Bound=true;row.Id=member.Id;row.Appearance=member.Appearance;
            var style=appearanceCatalog.ResolveAppearance(member.Appearance);
            var ch=appearanceCatalog.FindCharacter(member.Appearance.CharacterId);
            row.Surface.color=style!=null?Color.Lerp(Background,style.PrimaryColor,.18f):Background;
            var sprite=style!=null?style.NormalIcon:null;
            row.Placeholder.gameObject.SetActive(sprite==null);
            row.Portrait.Apply(sprite,style!=null?style.AccentColor:Primary,3f,style);
            row.Placeholder.transform.SetAsLastSibling();
            SetText(row.Character,ch!=null?ch.DisplayName:"キャラ未選択");
            var title=appearanceCatalog.FindTitle(member.Appearance.TitleId);
            row.TitleRoot.gameObject.SetActive(title!=null);
            CustomizationTitleView.ApplyText(row.Title,title);
            row.Frame.sprite=title!=null?title.TitleFrame:null;
            row.Frame.color=row.Frame.sprite!=null?Color.white:new Color32(38,53,43,255);
            row.Frame.type=row.Frame.sprite!=null&&row.Frame.sprite.border.sqrMagnitude>0?UnityEngine.UI.Image.Type.Sliced:UnityEngine.UI.Image.Type.Simple;
            row.Decoration.sprite=title!=null?title.TitleDecoration:null;
            row.Decoration.enabled=row.Decoration.sprite!=null;
            row.Title.rectTransform.anchorMin=new Vector2(row.Decoration.enabled ? .20f : .03f,.04f);
        }

        private void RefreshAppearanceUI(bool joined,LobbyMember[] members)
        {
            if(connectionPanel.activeSelf==joined)connectionPanel.SetActive(!joined);
            // キャラ選択の表示はロビーの進行段階で切り替える。
            emptyRoster.gameObject.SetActive(!joined||members.Length==0);
            int count=joined?members.Length:0;
            while(rosterRows.Count<count)rosterRows.Add(CreateRosterRow(rosterRows.Count));
            int slots=Mathf.Max(5,count);
            for(int i=0;i<rosterRows.Count;i++)
            {
                var row=rosterRows[i];
                bool visible=i<count;
                row.Root.gameObject.SetActive(visible);
                if(!visible){row.Bound=false;continue;}
                row.Root.anchorMin=new Vector2(0,1-(i+1f)/slots+.004f);
                row.Root.anchorMax=new Vector2(1,1-i/(float)slots-.004f);
                BindRoster(row,members[i],network.SelfId);
            }
            if(joined)
            {
                var own=members.FirstOrDefault(m=>m.Id==network.SelfId);
                UpdateCharacterColors(own.Appearance.CharacterId);
            }
        }
    }
}
