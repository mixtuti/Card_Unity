using Framework.Customization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace Game.Progression
{
    public sealed partial class ProgressionMenu
    {
        /// <summary>配布コードの貼り付けと取得結果を表示する。</summary>
        private void RenderSpecialCode()
        {
            Label(Rect("CodeTitle",body,new Vector2(.05f,.75f),new Vector2(.95f,.95f)),"特別配布コード",42,gold);
            Label(Rect("Help",body,new Vector2(.05f,.60f),new Vector2(.95f,.74f)),"受け取ったコードを貼り付けてください。",28,Color.white);
            var field=Rect("CodeInput",body,new Vector2(.08f,.38f),new Vector2(.92f,.57f));
            var image=field.gameObject.AddComponent<Image>(); image.color=surface;
            var viewport=Rect("Viewport",field,new Vector2(.02f,.05f),new Vector2(.98f,.95f));
            viewport.gameObject.AddComponent<RectMask2D>();
            var input=field.gameObject.AddComponent<TMP_InputField>();
            var value=Label(Rect("Text",viewport,Vector2.zero,Vector2.one),"",26,Color.white);
            value.alignment=TextAlignmentOptions.MidlineLeft; value.enableAutoSizing=false; value.overflowMode=TextOverflowModes.Overflow;
            input.targetGraphic=image; input.textViewport=viewport; input.textComponent=value; input.characterLimit=4096;
            input.lineType=TMP_InputField.LineType.SingleLine;
            MakeButton(body,"貼り付け",new Vector2(.08f,.22f),new Vector2(.32f,.34f),()=>input.text=GUIUtility.systemCopyBuffer);
            MakeButton(body,"解放",new Vector2(.38f,.22f),new Vector2(.62f,.34f),()=>{SpecialTitleCodes.Redeem(input.text,out var message);Render(message);});
            MakeButton(body,"戻る",new Vector2(.68f,.22f),new Vector2(.92f,.34f),()=>Open(Page.Customization));
        }
    }
}
