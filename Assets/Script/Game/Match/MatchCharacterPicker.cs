using Framework.Audio;
using System.Collections.Generic;
using Game.Characters;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Match
{
    /// <summary>既存の参加者選択値を画像付き一覧から編集する。</summary>
    public sealed class MatchCharacterPicker : MonoBehaviour
    {
        private IReadOnlyList<CharacterData> choices;
        private TMP_Dropdown[] seats;
        private TMP_Text errorText;
        private readonly List<Image> tiles = new List<Image>();
        private readonly List<TMP_Text> seatLabels = new List<TMP_Text>();
        private readonly List<Image> seatImages = new List<Image>();
        private readonly List<Image> seatBackgrounds = new List<Image>();
        private readonly List<Button> buttons = new List<Button>();
        private int activeSeat;
        private System.Func<int, CharacterData, bool> canSelect;
        private TMP_FontAsset font;
        private readonly List<TMP_Text> tileLabels = new List<TMP_Text>();
        private bool spectator;
        private Sprite circle;
        private Texture2D circleTexture;
        private static readonly Color Gold = new Color32(220,190,124,255);
        private static readonly Color Dark = new Color32(28,49,40,255);

        /// <summary>既存の選択肢と同期する一覧を構築する。</summary>
        public void Initialize(IReadOnlyList<CharacterData> characters, TMP_Dropdown[] dropdowns, TMP_Text error,
            System.Func<int, CharacterData, bool> availability = null, TMP_FontAsset selectionFont = null)
        {
            choices = characters;
            seats = dropdowns;
            errorText = error;
            canSelect = availability;
            font = selectionFont;
            circleTexture = new Texture2D(128,128,TextureFormat.RGBA32,false);
            var pixels = new Color32[128*128];
            for (int y=0;y<128;y++) for(int x=0;x<128;x++)
            {
                float distance = Vector2.Distance(new Vector2(x+.5f,y+.5f),new Vector2(64,64));
                pixels[y*128+x] = new Color32(255,255,255,(byte)Mathf.RoundToInt(255*Mathf.Clamp01(63.5f-distance)));
            }
            circleTexture.SetPixels32(pixels);
            circleTexture.Apply();
            circle = Sprite.Create(circleTexture,new Rect(0,0,128,128),new Vector2(.5f,.5f));
            for(int i=0;i<seats.Length;i++)
            {
                seats[i].gameObject.SetActive(false);
                var oldLabel = transform.Find("SeatLabel"+i);
                if(oldLabel != null) oldLabel.gameObject.SetActive(false);
            }
            var root = Rect("ImageSelection",transform,new Vector2(.04f,.14f),new Vector2(.96f,.88f));
            for(int i=0;i<seats.Length;i++)
            {
                int seat = i;
                var cell = Rect("Seat"+i,root,new Vector2((float)i/seats.Length,.76f),new Vector2((float)(i+1)/seats.Length,1));
                var button = ButtonAt(cell,()=>{activeSeat=seat;Refresh(spectator);});
                seatBackgrounds.Add(button.targetGraphic as Image);
                seatImages.Add(Portrait(cell,new Vector2(.04f,.15f),new Vector2(.43f,.85f)));
                seatLabels.Add(Label(Rect("Name",cell,new Vector2(.45f,0),Vector2.one),"",25));
            }
            var scrollRect = Rect("CharacterScroll",root,Vector2.zero,new Vector2(1,.72f));
            var scroll = scrollRect.gameObject.AddComponent<ScrollRect>();
            var viewport = Rect("Viewport",scrollRect,Vector2.zero,Vector2.one);
            viewport.gameObject.AddComponent<Image>().color = Dark;
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Rect("Content",viewport,new Vector2(0,1),Vector2.one);
            content.pivot = new Vector2(.5f,1);
            var grid = content.gameObject.AddComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 6;
            grid.spacing = new Vector2(6,6);
            grid.padding = new RectOffset(6,6,6,6);
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            // 非表示パネルでも基準解像度からセル幅を確保する。
            float width = viewport.rect.width;
            grid.cellSize = new Vector2(Mathf.Max(65,(width-42)/6),112);
            for(int i=0;i<=choices.Count;i++)
            {
                int index = i;
                var cell = Rect("Character"+i,content,Vector2.zero,Vector2.one);
                var button = ButtonAt(cell,()=>Select(index));
                buttons.Add(button);
                tiles.Add(button.targetGraphic as Image);
                var character = i==0?null:choices[i-1];
                var image = Portrait(cell,new Vector2(.12f,.25f),new Vector2(.88f,.97f));
                SetPortrait(image,character);
                tileLabels.Add(Label(Rect("Name",cell,Vector2.zero,new Vector2(1,.27f)),character==null?"ランダム":character.DisplayName,24));
            }
            Refresh(false);
        }

        /// <summary>選択中の席と重複禁止状態を更新する。</summary>
        public void Refresh(bool isSpectator)
        {
            spectator = isSpectator;
            for(int i=0;i<seats.Length;i++)
            {
                int index = seats[i].value;
                var character = index<=0 || index>choices.Count ? null : choices[index-1];
                seatLabels[i].text = (spectator?"CPU "+(i+1):i==0?"PLAYER":"CPU "+i)+"\n"+(character==null?"ランダム":character.DisplayName);
                seatBackgrounds[i].color = i==activeSeat?Gold:Dark;
                seatLabels[i].color = i==activeSeat?Dark:Color.white;
                SetPortrait(seatImages[i],character);
            }
            for(int i=0;i<tiles.Count;i++)
            {
                bool used = false;
                for(int j=0;j<seats.Length;j++) if(i>0 && j!=activeSeat && seats[j].value==i) used=true;
                bool locked = i > 0 && canSelect != null && !canSelect(activeSeat, choices[i-1]);
                buttons[i].interactable = !used && !locked;
                if (i > 0) tileLabels[i].text = choices[i-1].DisplayName + (locked ? " [未解放]" : "");
                tiles[i].color = seats[activeSeat].value==i?Gold:i>0 && choices[i-1].EquippedAppearance!=null?Color.Lerp(Dark,choices[i-1].EquippedAppearance.PrimaryColor,.35f):Dark;
            }
        }
        private void Select(int index)
        {
            if (index > 0 && canSelect != null && !canSelect(activeSeat, choices[index-1])) return;
            seats[activeSeat].value=index;
            if(errorText!=null) errorText.text="";
            Refresh(spectator);
        }
        private void SetPortrait(Image image,CharacterData character)
        {
            var appearance=character==null?null:character.EquippedAppearance;
            image.sprite=appearance==null?null:appearance.NormalIcon;
            image.enabled=image.sprite!=null;
            image.transform.parent.parent.GetComponent<Image>().color=appearance==null?Gold:appearance.AccentColor;
        }
        private Image Portrait(Transform parent,Vector2 min,Vector2 max)
        {
            var area=Rect("PortraitArea",parent,min,max);
            var frame=Rect("Frame",area,Vector2.zero,Vector2.one);
            var aspect=frame.gameObject.AddComponent<AspectRatioFitter>();
            aspect.aspectMode=AspectRatioFitter.AspectMode.FitInParent;
            aspect.aspectRatio=1;
            // 外側の円をフレーム、内側の円をマスクにする。
            var border=frame.gameObject.AddComponent<Image>();border.sprite=circle;border.raycastTarget=false;
            var mask=Rect("Mask",frame,new Vector2(.045f,.045f),new Vector2(.955f,.955f));
            var maskImage=mask.gameObject.AddComponent<Image>();maskImage.sprite=circle;maskImage.raycastTarget=false;
            mask.gameObject.AddComponent<Mask>().showMaskGraphic=false;
            var image=Rect("Portrait",mask,Vector2.zero,Vector2.one).gameObject.AddComponent<Image>();
            image.preserveAspect=true;image.raycastTarget=false;
            return image;
        }
        private static RectTransform Rect(string name,Transform parent,Vector2 min,Vector2 max)
        {
            var go=new GameObject(name,typeof(RectTransform));go.layer=parent.gameObject.layer;
            var rect=(RectTransform)go.transform;rect.SetParent(parent,false);rect.anchorMin=min;rect.anchorMax=max;rect.offsetMin=Vector2.zero;rect.offsetMax=Vector2.zero;return rect;
        }
        private static Button ButtonAt(RectTransform rect,UnityEngine.Events.UnityAction action)
        {
            var image=rect.gameObject.AddComponent<Image>();image.color=Dark;
            var button=rect.gameObject.AddComponent<Button>();button.targetGraphic=image;UIButtonSound.Attach(button);button.onClick.AddListener(action);return button;
        }
        private TMP_Text Label(RectTransform rect,string text,float size)
        {
            var label=rect.gameObject.AddComponent<TextMeshProUGUI>();if(font!=null)label.font=font;label.text=text;label.fontSize=size;label.enableAutoSizing=true;label.fontSizeMin=12;label.fontSizeMax=size;label.alignment=TextAlignmentOptions.Center;label.raycastTarget=false;return label;
        }
        private void OnDestroy()
        {
            if(circle!=null) Destroy(circle);
            if(circleTexture!=null) Destroy(circleTexture);
        }
    }
}
