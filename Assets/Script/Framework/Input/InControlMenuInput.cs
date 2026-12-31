using InControl;
using UnityEngine;

namespace Framework.Input
{
    /// <summary>
    /// InControlのメニュー操作をuGUIの入力モジュールへ接続する。
    /// </summary>
    /// <remarks>
    /// 各シーンのEventSystemと同じGameObjectへ配置する。
    /// メニューのルールやボタンの処理は保持しない。
    /// </remarks>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(InControlInputModule))]
    public sealed class InControlMenuInput : MonoBehaviour
    {
        /// <summary>
        /// 接続対象のInControl入力モジュール。
        /// </summary>
        private InControlInputModule inputModule;

        /// <summary>
        /// 現在使用しているメニュー操作の定義。
        /// </summary>
        private MenuInputActions actions;

        /// <summary>
        /// 入力モジュールに割り当てている操作の定義を取得する。
        /// </summary>
        public MenuInputActions Actions => actions;

        /// <summary>
        /// 有効化された際に操作定義を登録する。
        /// </summary>
        private void OnEnable()
        {
            inputModule = GetComponent<InControlInputModule>();
            actions = new MenuInputActions();

            // EventSystemの標準ナビゲーションに接続する。
            inputModule.SubmitAction = actions.Submit;
            inputModule.CancelAction = actions.Cancel;
            inputModule.MoveAction = actions.Move;
        }

        /// <summary>
        /// 無効化された際に操作定義と入力モジュールの参照を解除する。
        /// </summary>
        private void OnDisable()
        {
            if (actions == null)
            {
                return;
            }

            if (inputModule != null)
            {
                inputModule.SubmitAction = null;
                inputModule.CancelAction = null;
                inputModule.MoveAction = null;
            }

            // シーンを往復しても操作定義が残り続けないように解放する。
            actions.Destroy();
            actions = null;
        }
    }
}
