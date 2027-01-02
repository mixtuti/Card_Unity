using System;
using System.Linq;
using Framework.Abilities.UI;
using Framework.Network.Integrations.Mirror;
using Game.Cards.UI;
using Game.Table.Design;
using Game.Daifugo;
using Game.Seven;
using Game.Blackjack;
using Game.SevenBridge;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Online
{
    /// <summary>ソロ用のシーン参照をオンライン表示に渡す。試合モデルや入力処理は実行しない。</summary>
    internal sealed class OnlineTurnSceneView
    {
        internal TMP_Text Heading,Status,Message,FieldText,HandText;
        internal MonoBehaviour[] Seats;
        internal CardHandView Hand,Field;
        internal CardHandView[] Board;
        internal Button[] Slots,Controls;
        internal TMP_Text[] Placeholders;
        internal Button Back;
        internal RectTransform Origin;
        internal AbilityCutinPlayer Cutin;
        internal Action Layout;
        internal float DealSeconds=.16f,DealInterval=.035f,PlaySeconds=.18f;
        internal TableColorPalette RevolutionPalette,BackPalette,CombinedPalette;
        internal GameObject SetupPanel;

        private void Common(TMP_Text heading,TMP_Text status,TMP_Text message,MonoBehaviour[] seats,
            Button[] buttons,Button back,AbilityCutinPlayer cutin)
        {Heading=heading;Status=status;Message=message;Seats=seats;Controls=buttons;Back=back;Cutin=cutin;}
        internal OnlineTurnSceneView(TMP_Text heading,TMP_Text status,TMP_Text message,DaifugoSeatView[] seats,
            CardHandView hand,CardHandView field,TMP_Text fieldText,RectTransform origin,Button[] buttons,
            AbilityCutinPlayer cutin,float deal,float interval,float play)
        {Common(heading,status,message,seats,buttons,null,cutin);Hand=hand;Field=field;FieldText=fieldText;Origin=origin;DealSeconds=deal;DealInterval=interval;PlaySeconds=play;}
        internal OnlineTurnSceneView(TMP_Text heading,TMP_Text status,TMP_Text message,SevenSeatView[] seats,
            CardHandView hand,CardHandView[] board,Button[] slots,TMP_Text[] placeholders,Button[] buttons,
            Button back,AbilityCutinPlayer cutin,float deal,float interval,float play,Action layout)
        {Common(heading,status,message,seats,buttons,back,cutin);Hand=hand;Board=board;Slots=slots;Placeholders=placeholders;DealSeconds=deal;DealInterval=interval;PlaySeconds=play;Layout=layout;}
        internal OnlineTurnSceneView(TMP_Text heading,TMP_Text status,TMP_Text message,BlackjackSeatView[] seats,
            RectTransform origin,Button[] buttons,Button back,AbilityCutinPlayer cutin,float deal)
        {Common(heading,status,message,seats,buttons,back,cutin);Origin=origin;DealSeconds=deal;}
        internal OnlineTurnSceneView(TMP_Text heading,TMP_Text status,TMP_Text message,SevenBridgeSeatView[] seats,
            CardHandView hand,CardHandView field,TMP_Text stock,TMP_Text handText,Button[] buttons,Button back,AbilityCutinPlayer cutin)
        {Common(heading,status,message,seats,buttons,back,cutin);Hand=hand;Field=field;FieldText=stock;HandText=handText;Origin=stock!=null?stock.rectTransform:null;}
        internal bool Valid(int count)=>Heading!=null&&Status!=null&&Message!=null&&Seats!=null&&Seats.Length==count&&Seats.All(s=>s!=null);

        /// <summary>既存のソロ入力を停止し、座席ごとの詳細操作をオンラインへ接続する。</summary>
        internal void Initialize(OnlineTurnTable table,Canvas canvas)
        {
            Layout?.Invoke();
            if(SetupPanel!=null)SetupPanel.SetActive(false);
            foreach(var b in Controls??Array.Empty<Button>())if(b!=null)b.gameObject.SetActive(false);
            if(Back==null)Back=canvas.GetComponentsInChildren<Button>(true).FirstOrDefault(b=>b.name=="Back");
            if(Back!=null){Back.onClick=new Button.ButtonClickedEvent();Back.onClick.AddListener(table.ReturnToRoom);}
            for(int i=0;i<Seats.Length;i++)
            {
                int slot=i;
                Action info=()=>table.ShowSeatInfo(slot);
                if(Seats[i] is DaifugoSeatView d)d.BindAbilityDetails(info);
                if(Seats[i] is SevenSeatView s)s.BindAbilityInfo(info);
                if(Seats[i] is BlackjackSeatView b)b.Initialize(info);
                if(Seats[i] is SevenBridgeSeatView m)m.BindAbilityInfo(info);
            }
            if(Slots!=null)for(int i=0;i<Slots.Length;i++)
            {
                int slot=i;
                Slots[i].onClick=new Button.ButtonClickedEvent();Slots[i].onClick.AddListener(()=>table.ChooseJoker(slot));
            }
        }

        internal void Render(OnlineTurnTable table,OnlinePokerSnapshot snapshot)
        {
            for(int i=0;i<Seats.Length;i++)
            {
                int actor=(snapshot.Viewer+i)%Seats.Length;
                if(Seats[i] is DaifugoSeatView d)d.PresentOnline(table,actor);
                if(Seats[i] is SevenSeatView s)s.PresentOnline(table,actor);
                if(Seats[i] is BlackjackSeatView b)b.PresentOnline(table,actor);
                if(Seats[i] is SevenBridgeSeatView m)m.PresentOnline(table,actor);
            }
            if(Hand!=null)table.PresentHand(Hand,snapshot.Seats[snapshot.Viewer].Cards,snapshot.CanAct,table.DealOrigin);
            if(Field!=null)table.PresentHand(Field,snapshot.Field,false,table.ActorOrigin(table.PreviousActor));
            if(FieldText!=null)FieldText.text=snapshot.Game==LobbyGameKind.SevenBridge?"山札 "+snapshot.Stock+"枚":
                (snapshot.Field?.Length??0)==0?"場札なし":"場札 "+snapshot.Field.Length+"枚";
            if(HandText!=null)HandText.text=table.SeatName(snapshot.Viewer)+" の手札 / "+snapshot.Seats[snapshot.Viewer].CardCount+"枚";
            if(Board!=null&&snapshot.Board!=null&&snapshot.Board.Length==52)
            {
                for(int i=0;i<52;i++)
                {
                    int id=snapshot.Board[i];
                    Placeholders[i].gameObject.SetActive(id<0);
                    table.PresentHand(Board[i],id<0?Array.Empty<int>():new[]{id},false,table.ActorOrigin(table.PreviousActor));
                    Slots[i].interactable=table.JokerOption(i)>=0;
                }
            }
        }
    }
}
