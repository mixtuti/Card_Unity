using System;
using UnityEngine;

namespace Game.Table.Design
{
    /// <summary>盤面デザインを置き換えず、一時的な状態色だけを適用する配色設定。</summary>
    [Serializable]
    public sealed class TableColorPalette
    {
        /// <summary>背景と各席の状態色。</summary>
        public Color BackgroundColor = new Color32(35, 52, 78, 255);
        /// <summary>各席のパネル色。</summary>
        public Color PanelColor = new Color32(55, 77, 109, 255);
        /// <summary>状態色を元の盤面色に混ぜる割合。1で完全な状態色。</summary>
        [Range(0, 1)] public float Strength = 0.9f;
        /// <summary>文字色も一時変更するか。</summary>
        public bool OverrideLabelColor = true;
        /// <summary>状態中の文字色（ユーザーが選んだ通常配色は解除時に復元）。</summary>
        public Color LabelColor = new Color32(248, 238, 211, 255);

        /// <summary>Unityのシリアライズに使用する既定コンストラクター。</summary>
        public TableColorPalette() { }

        /// <summary>異なる状態向けの初期配色を用意する。</summary>
        public TableColorPalette(Color background, Color panel)
        {
            BackgroundColor = background;
            PanelColor = panel;
        }
    }
}
