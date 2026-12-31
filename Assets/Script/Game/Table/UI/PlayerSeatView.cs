using Game.Cards.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Table.UI
{
    /// <summary>
    /// 卓上の1席分の名前、アイコン、得点、手札を表示する。
    /// ポーカー固有のルールは担当しない。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerSeatView : MonoBehaviour
    {
        /// <summary>表示名。Inspectorで変更できる。</summary>
        [Header("プレイヤー情報")]
        [SerializeField]
        private string playerName = "Player";

        /// <summary>使用するアイコン画像（任意）。</summary>
        [SerializeField]
        private Sprite playerIcon;

        /// <summary>名前を表示するラベル。</summary>
        [Header("UI参照")]
        [SerializeField]
        private TMP_Text nameLabel;

        /// <summary>アイコン画像を表示するImage。</summary>
        [SerializeField]
        private Image iconImage;

        /// <summary>点数を表示するラベル。</summary>
        [SerializeField]
        private TMP_Text pointsLabel;

        /// <summary>役名やその局の状態を表示するラベル。</summary>
        [SerializeField]
        private TMP_Text detailLabel;

        /// <summary>この席の手札UI。</summary>
        [SerializeField]
        private CardHandView handView;

        /// <summary>席の演出コンポーネント。未設定なら実行時に生成する。</summary>
        [Header("演出（任意）")]
        [SerializeField]
        private PlayerSeatEffects effects;

        /// <summary>表示名を取得する。</summary>
        public string PlayerName => string.IsNullOrWhiteSpace(playerName) ? "Player" : playerName;

        /// <summary>現在のプレイヤーアイコン。カットインなど別UIの表示にも使用できる。</summary>
        public Sprite PlayerIcon => playerIcon;

        /// <summary>手札UIを取得する。</summary>
        public CardHandView HandView => handView;

        /// <summary>必要な参照が揃っているかを取得する。</summary>
        public bool IsConfigured => handView != null && handView.IsConfigured &&
            nameLabel != null && iconImage != null && pointsLabel != null && detailLabel != null;

        /// <summary>外部のキャラクター選択等から名前とアイコンを変更する。</summary>
        /// <param name="displayName">プレイヤー表示名</param>
        /// <param name="icon">アイコンSprite。nullならアイコンを表示しない</param>
        public void SetIdentity(string displayName, Sprite icon)
        {
            playerName = displayName;
            playerIcon = icon;
            RefreshIdentity();
        }

        /// <summary>Inspectorの名前とアイコンを表示に反映する。</summary>
        private void Awake()
        {
            RefreshIdentity();
        }

        /// <summary>名前・アイコンを更新する。</summary>
        [ContextMenu("名前・アイコンを反映")]
        public void RefreshIdentity()
        {
            if (nameLabel != null) nameLabel.text = PlayerName;
            if (iconImage != null)
            {
                iconImage.sprite = playerIcon;
                iconImage.preserveAspect = true;
                iconImage.enabled = playerIcon != null;
            }
        }

        /// <summary>局勝利または総合優勝の枠を反映する。</summary>
        /// <param name="won">局勝者か</param>
        /// <param name="champion">総合優勝者か</param>
        public void PresentWinner(bool won, bool champion)
        {
            if (won || champion) EnsureEffects();
            if (effects != null) effects.SetWinner(won, champion);
        }

        /// <summary>役成立演出を開始する。</summary>
        /// <param name="role">表示する役名</param>
        public void ShowStrongHand(string role)
        {
            EnsureEffects();
            effects.PlayStrongHand(role, detailLabel);
        }

        /// <summary>役名演出を解除する。</summary>
        public void HideStrongHand()
        {
            if (effects != null) effects.HideRole();
        }

        /// <summary>席の装飾をすべて解除する。</summary>
        public void ClearEffects()
        {
            if (effects != null) effects.Clear();
        }

        /// <summary>設定済みの演出コンポーネントを利用し、なければ追加する。</summary>
        private void EnsureEffects()
        {
            if (effects == null) effects = GetComponent<PlayerSeatEffects>();
            if (effects == null) effects = gameObject.AddComponent<PlayerSeatEffects>();
        }

        /// <summary>Play Mode中、点数や役を変えずに勝利と大役の演出を確認する。</summary>
        [ContextMenu("勝利・大役演出をプレビュー（Play Mode）")]
        private void PreviewEffects()
        {
            if (!Application.isPlaying) return;
            PresentWinner(true, false);
            ShowStrongHand("STRAIGHT FLUSH");
        }

        /// <summary>Play Mode中の演出プレビューを解除する。</summary>
        [ContextMenu("演出プレビューを解除（Play Mode）")]
        private void ClearPreview()
        {
            if (Application.isPlaying) ClearEffects();
        }

        /// <summary>得点と役などの状態を更新する。</summary>
        /// <param name="points">表示用の点数文字列</param>
        /// <param name="detail">役名または席の状態</param>
        public void Present(string points, string detail)
        {
            RefreshIdentity();
            if (pointsLabel != null) pointsLabel.text = points;
            if (detailLabel != null) detailLabel.text = detail;
        }
    }
}
