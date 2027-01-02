using System;
using System.Linq;
using Framework.Abilities.UI;
using Framework.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.Match
{
    /// <summary>既存GameSelectionの6つの遷移ボタンをカード形式で表示する。
    /// 保存済みシーンや既存のOnClick・SceneFieldは書き換えない。</summary>
    internal static class GameSelectionCards
    {
        private static readonly string[] Names={"ポーカー","大富豪","7並べ","ブラックジャック","セブンブリッジ","おやつ取り合い"};
        private static readonly string[] Symbols={"♠","K","7","21","7","♥"};
        private static readonly string[] Notes={"手札交換で役を揃える","手札を出し切って上がる","7から数字をつなげる","21を目指して勝負","組を作り、付け札で上がる","目標の札に近づける"};
        private static readonly string[] Seats={"4人","5人","5人","5人","4人","4人"};
        private static readonly Color32[] Accents={
            new Color32(218,184,119,255),new Color32(218,151,111,255),new Color32(128,199,185,255),
            new Color32(159,181,228,255),new Color32(203,164,218,255),new Color32(229,157,170,255)};

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            SceneManager.sceneLoaded-=OnScene;
            SceneManager.sceneLoaded+=OnScene;
        }

        /// <summary>登録済みの6ゲームと既存の戻るボタンが確認できた場合だけ生成する。</summary>
        private static void OnScene(Scene scene, LoadSceneMode mode)
        {
            if(scene.name!="GameSelection")return;
            var roots=scene.GetRootGameObjects();
            var buttons=roots.SelectMany(x=>x.GetComponentsInChildren<Button>(false)).Where(b=>b.gameObject.activeInHierarchy).ToArray();
            var games=buttons.Where(b=>b.GetComponent<MatchSetupGameLink>()!=null).ToArray();
            if(games.Length!=Names.Length||games.Select(b=>b.GetComponent<MatchSetupGameLink>().Game).Distinct().Count()!=Names.Length||
                games.Any(b=>(int)b.GetComponent<MatchSetupGameLink>().Game<0||(int)b.GetComponent<MatchSetupGameLink>().Game>=Names.Length))
            {Debug.LogWarning("GameSelection：6種類のMatchSetupGameLinkが揃っていないため既存UIを維持します。");return;}
            var back=buttons.FirstOrDefault(b=>b.name=="Back"||b.GetComponentInChildren<TMP_Text>()?.text=="タイトルへ"||b.GetComponentInChildren<TMP_Text>()?.text=="戻る");
            var canvas=games[0].GetComponentInParent<Canvas>();
            if(canvas==null||back==null||games.Any(b=>b.GetComponentInParent<Canvas>()!=canvas))return;
            if(canvas.transform.Find("GeneratedGameCards")!=null)return;
            var font=games[0].GetComponentInChildren<TMP_Text>()?.font;
            var page=AbilityDetailLayout.Rect("GeneratedGameCards",canvas.transform,Vector2.zero,Vector2.one);
            page.gameObject.AddComponent<Image>().color=new Color32(19,39,32,255);
            page.SetAsLastSibling();
            // 専用の画像が未登録でも、トランプの文字・色・枠で視覚的に区別できる。
            AbilityDetailLayout.Label(page,"Title",font,"ゲームを選ぶ",64,new Vector2(.06f,.87f),new Vector2(.94f,.99f),AbilityDetailLayout.Gold);
            var line=AbilityDetailLayout.Rect("Divider",page,new Vector2(.06f,.855f),new Vector2(.94f,.858f));
            line.gameObject.AddComponent<Image>().color=AbilityDetailLayout.Gold;
            Button first=null;
            foreach(var old in games.OrderBy(b=>b.GetComponent<MatchSetupGameLink>().Game))
            {
                var captured=old;
                int index=(int)old.GetComponent<MatchSetupGameLink>().Game;
                int col=index%3,row=index/3;
                float l=.06f+col*.30f, top=.82f-row*.335f;
                var card=AbilityDetailLayout.Rect(old.name+"Card",page,new Vector2(l,top-.30f),new Vector2(l+.28f,top));
                var image=card.gameObject.AddComponent<Image>();image.color=AbilityDetailLayout.Surface;
                var outline=card.gameObject.AddComponent<Outline>();outline.effectColor=Accents[index];outline.effectDistance=new Vector2(2,-2);
                var button=card.gameObject.AddComponent<Button>();button.targetGraphic=image;
                var colors=button.colors;colors.highlightedColor=Color.white;colors.selectedColor=new Color(1.18f,1.18f,1.18f,1);colors.colorMultiplier=1.15f;button.colors=colors;
                button.onClick.AddListener(()=>captured.onClick.Invoke());
                if(old.GetComponent<UIButtonSound>()==null)UIButtonSound.Attach(button);
                var strip=AbilityDetailLayout.Rect("Accent",card,new Vector2(0,.975f),Vector2.one);
                strip.gameObject.AddComponent<Image>().color=Accents[index];strip.GetComponent<Image>().raycastTarget=false;
                DrawMotif(card,font,index);
                var title=AbilityDetailLayout.Label(card,"Name",font,Names[index],43,new Vector2(.045f,.25f),new Vector2(.955f,.46f),AbilityDetailLayout.Foreground);
                title.fontStyle=FontStyles.Bold;
                AbilityDetailLayout.Label(card,"Description",font,Notes[index],26,new Vector2(.03f,.09f),new Vector2(.97f,.25f),AbilityDetailLayout.Foreground);
                AbilityDetailLayout.Label(card,"Players",font,Seats[index]+"対戦 / CPU観戦可",20,new Vector2(.04f,.015f),new Vector2(.96f,.09f),Accents[index]);
                if(first==null)first=button;
            }
            // 戻る操作も元のイベントを呼ぶ。既存の登録先やロード処理はそのまま。
            var returnButton=AbilityDetailLayout.Button(page,font,"タイトルへ",new Vector2(.36f,.035f),new Vector2(.64f,.115f),()=>back.onClick.Invoke(),back.GetComponent<UIButtonSound>()==null);
            // 旧ボタンをキーボード等の選択候補から外す。ただしイベントとコンポーネントは保持する。
            foreach(var old in games)old.interactable=false;
            back.interactable=false;
            Canvas.ForceUpdateCanvases();
            foreach(var es in roots.SelectMany(x=>x.GetComponentsInChildren<EventSystem>(false)))
                es.firstSelectedGameObject=(first??returnButton).gameObject;
            AbilityDetailLayout.Focus(page,first??returnButton);
        }


        /// <summary>カードらしい小さなモチーフをuGUIで組む。画像素材は不要。</summary>
        private static void DrawMotif(RectTransform parent,TMP_FontAsset font,int index)
        {
            var rear=AbilityDetailLayout.Rect("RearCard",parent,new Vector2(.385f,.49f),new Vector2(.57f,.91f));
            rear.localRotation=Quaternion.Euler(0,0,14);
            var rearImage=rear.gameObject.AddComponent<Image>();rearImage.color=Accents[index];rearImage.raycastTarget=false;
            var rearInset=AbilityDetailLayout.Rect("Inset",rear,new Vector2(.08f,.06f),new Vector2(.92f,.94f));
            var insetImage=rearInset.gameObject.AddComponent<Image>();insetImage.color=AbilityDetailLayout.Background;insetImage.raycastTarget=false;
            var front=AbilityDetailLayout.Rect("FaceCard",parent,new Vector2(.48f,.49f),new Vector2(.665f,.91f));
            front.localRotation=Quaternion.Euler(0,0,-10);
            var face=front.gameObject.AddComponent<Image>();face.color=new Color32(255,246,224,255);face.raycastTarget=false;
            var border=front.gameObject.AddComponent<Outline>();border.effectColor=Accents[index];border.effectDistance=new Vector2(2,-2);
            var color=index==5?new Color32(159,66,78,255):new Color32(30,53,43,255);
            AbilityDetailLayout.Label(front,"Symbol",font,Symbols[index],66,new Vector2(.06f,.15f),new Vector2(.94f,.85f),color).fontStyle=FontStyles.Bold;
        }
    }
}
