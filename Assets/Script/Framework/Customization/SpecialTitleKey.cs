using UnityEngine;
namespace Framework.Customization
{
    /// <summary>配布コード検証用の公開鍵。秘密鍵は含めない。</summary>
    public sealed class SpecialTitleKey : ScriptableObject
    {
        public string Modulus;
        public string Exponent;
    }
}
