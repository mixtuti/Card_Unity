using System;
using Game.Cards.Design;
using Game.Table.Design;
using UnityEngine;

namespace Game.Progression
{
    /// <summary>キャラクターと外観の抽選比率・救済条件を調整する。</summary>
    [Serializable]
    public sealed class GachaSettings
    {
        /// <summary>1回の抽選に必要なゲーム内コイン数。</summary>
        [Min(1)] public int CostPerDraw = 200;
        /// <summary>キャラクター抽選の相対重み。</summary>
        [Min(0)] public int CharacterWeight = 70;
        /// <summary>追加デザイン・収集品グループの相対重み。</summary>
        [Min(0)] public int DesignWeight = 20;
        /// <summary>空振りの相対重み。</summary>
        [Min(0)] public int EmptyWeight = 10;
        /// <summary>重複・空振り何回で選択権を付与するか。</summary>
        [Min(1)] public int MissesPerTicket = 5;
        [Header("収集品グループ内の重み")]
        [Min(0)] public int NormalWeight = 100;
        [Min(0)] public int RareWeight = 40;
        [Min(0)] public int EpicWeight = 12;
        [Min(0)] public int LegendaryWeight = 3;
        /// <summary>カード表・裏・卓も選択権で交換可能にする。従来は不可。</summary>
        public bool AllowDesignTickets;
        /// <summary>実在する追加デザインのみ登録する。既定デザインは登録しない。</summary>
        public CardFaceDesign[] FaceRewards = Array.Empty<CardFaceDesign>();
        public CardBackDesign[] BackRewards = Array.Empty<CardBackDesign>();
        public BoardDesign[] BoardRewards = Array.Empty<BoardDesign>();
    }
}
