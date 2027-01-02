using System;
using Mirror;

namespace Framework.Network.Integrations.Mirror
{
    /// <summary>参加時に送るバージョンと表示名。認証情報やセーブデータは送らない。</summary>
    public struct LobbyHello : NetworkMessage { public int Protocol; public string Name; public LobbyAppearance Appearance; }

    /// <summary>画像やセーブではなく、双方の同じカタログで解決する公開固定ID。</summary>
    [Serializable]
    public struct LobbyAppearance
    {
        public string CharacterId;
        public string CostumeId;
        public string TitleId;

        /// <summary>見た目の変更のみ比較し、準備状態とは独立させる。</summary>
        public bool Same(LobbyAppearance other) =>
            (CharacterId ?? "") == (other.CharacterId ?? "") &&
            (CostumeId ?? "") == (other.CostumeId ?? "") &&
            (TitleId ?? "") == (other.TitleId ?? "");
    }

    /// <summary>自分の見た目の変更要求。参加者IDは接続元から判定する。</summary>
    public struct LobbyAppearanceChange : NetworkMessage { public LobbyAppearance Appearance; }

    /// <summary>サーバーが確定した公開参加者情報。接続IDは試合内専用で永続IDではない。</summary>
    [Serializable]
    public struct LobbyMember
    {
        public int Id;
        public string Name;
        public bool Host;
        public bool Ready;
        public LobbyAppearance Appearance;
    }

    /// <summary>クライアントごとに自分の接続IDを付与した参加者一覧。</summary>
    public struct LobbyRoster : NetworkMessage { public int SelfId; public LobbyMember[] Members; public int Capacity; public LobbyRoomState Room; }

    /// <summary>準備状態の変更要求。自分の席IDはクライアントから指定させない。</summary>
    public struct LobbyReady : NetworkMessage { public bool Ready; public int Revision; }

    /// <summary>往復通信確認用。サーバーは受け取った番号を同じ接続へ返す。</summary>
    public struct LobbyPing : NetworkMessage { public int Serial; }
    public struct LobbyPong : NetworkMessage { public int Serial; }
}
