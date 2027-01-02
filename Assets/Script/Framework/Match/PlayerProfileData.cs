using System;

namespace Framework.Match
{
    /// <summary>将来の通信プロフィールでも使用できる、ローカルの表示設定。</summary>
    [Serializable]
    public sealed class PlayerProfileData
    {
        public const string DefaultName = "プレイヤー";
        public const int MaxNameLength = 20;
        /// <summary>表示名。認証IDやアカウントIDとしては使用しない。</summary>
        public string DisplayName = DefaultName;
        /// <summary>お気に入りの固定キャラID。空欄は未設定。</summary>
        public string FavoriteCharacterId = "";

        public static bool TryName(string input, out string value)
        {
            value=(input??"").Trim();
            if(value.Length==0||value.Length>MaxNameLength) return false;
            foreach(char c in value)
                if(char.IsControl(c)||c=='<'||c=='>') return false;
            // UTF-16の途中で切れた文字は保存しない。
            for(int i=0;i<value.Length;i++)
                if(char.IsHighSurrogate(value[i]))
                {
                    if(i+1>=value.Length||!char.IsLowSurrogate(value[++i]))return false;
                }
                else if(char.IsLowSurrogate(value[i]))return false;
            return true;
        }

        internal void Normalize()
        {
            DisplayName=TryName(DisplayName,out string name)?name:DefaultName;
            FavoriteCharacterId=FavoriteCharacterId??"";
        }
    }
}
