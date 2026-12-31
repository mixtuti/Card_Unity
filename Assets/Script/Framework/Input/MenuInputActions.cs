using InControl;

namespace Framework.Input
{
    /// <summary>
    /// キーボードとコントローラーで共通のメニュー操作を定義する。
    /// </summary>
    public sealed class MenuInputActions : PlayerActionSet
    {
        /// <summary>
        /// 選択中の項目を決定する操作。
        /// </summary>
        public PlayerAction Submit { get; private set; }

        /// <summary>
        /// 選択や画面をキャンセルする操作。
        /// </summary>
        public PlayerAction Cancel { get; private set; }

        /// <summary>
        /// 四方向のメニュー移動操作。
        /// </summary>
        public PlayerTwoAxisAction Move { get; private set; }

        /// <summary>
        /// メニュー操作を生成し、初期キー割り当てを設定する。
        /// </summary>
        public MenuInputActions()
        {
            Submit = CreatePlayerAction("Menu Submit");
            Cancel = CreatePlayerAction("Menu Cancel");

            PlayerAction left = CreatePlayerAction("Menu Left");
            PlayerAction right = CreatePlayerAction("Menu Right");
            PlayerAction down = CreatePlayerAction("Menu Down");
            PlayerAction up = CreatePlayerAction("Menu Up");

            Move = CreateTwoAxisPlayerAction(left, right, down, up);

            // 決定・キャンセル操作。
            Submit.AddDefaultBinding(Key.Return);
            Submit.AddDefaultBinding(Key.Space);
            Submit.AddDefaultBinding(InputControlType.Action1);

            Cancel.AddDefaultBinding(Key.Escape);
            Cancel.AddDefaultBinding(InputControlType.Action2);

            // 矢印キー、WASD、左スティック、方向パッドの共通操作。
            left.AddDefaultBinding(Key.LeftArrow);
            left.AddDefaultBinding(Key.A);
            left.AddDefaultBinding(InputControlType.LeftStickLeft);
            left.AddDefaultBinding(InputControlType.DPadLeft);

            right.AddDefaultBinding(Key.RightArrow);
            right.AddDefaultBinding(Key.D);
            right.AddDefaultBinding(InputControlType.LeftStickRight);
            right.AddDefaultBinding(InputControlType.DPadRight);

            down.AddDefaultBinding(Key.DownArrow);
            down.AddDefaultBinding(Key.S);
            down.AddDefaultBinding(InputControlType.LeftStickDown);
            down.AddDefaultBinding(InputControlType.DPadDown);

            up.AddDefaultBinding(Key.UpArrow);
            up.AddDefaultBinding(Key.W);
            up.AddDefaultBinding(InputControlType.LeftStickUp);
            up.AddDefaultBinding(InputControlType.DPadUp);
        }
    }
}
