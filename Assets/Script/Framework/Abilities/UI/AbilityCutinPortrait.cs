using System;
using UnityEngine;

namespace Framework.Abilities.UI
{
    /// <summary>カットイン専用イラストの任意設定。キャラクターIDで紐付ける。</summary>
    [Serializable]
    public sealed class AbilityCutinPortrait
    {
        /// <summary>ゲーム側のキャラクターID。</summary>
        public string CharacterId;
        /// <summary>専用の透過イラストまたはアイコン。</summary>
        public Sprite Sprite;
    }
}
