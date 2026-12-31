using System;
using UnityEngine;

namespace Framework.SceneManagement
{
    /// <summary>
    /// ビルド対象のシーンへの参照を保持する。
    /// </summary>
    [Serializable]
    public sealed class SceneField
    {
        /// <summary>
        /// 遷移先シーンのアセットパス。
        /// </summary>
        [SerializeField]
        private string scenePath = string.Empty;

        /// <summary>
        /// 遷移先シーンのアセットパスを取得する。
        /// </summary>
        public string ScenePath => scenePath;

        /// <summary>
        /// シーンが設定されているかを取得する。
        /// </summary>
        public bool IsAssigned =>
            !string.IsNullOrWhiteSpace(scenePath);
    }
}