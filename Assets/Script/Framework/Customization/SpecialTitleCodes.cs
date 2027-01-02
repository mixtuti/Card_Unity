using System;
using System.Text;
using System.Security.Cryptography;
using UnityEngine;
namespace Framework.Customization
{
    /// <summary>署名済み配布コードを検証し、ローカル所有権を付与する。</summary>
    public static class SpecialTitleCodes
    {
        public const string KeyPath = "Customization/SpecialTitleKey";
        public static bool IsSpecial(CustomizationItemData item) => item != null && item.Category == CustomizationCategory.Title && (item.Id == "title.developer.secret" || (item.Id ?? "").StartsWith("title.special.", StringComparison.Ordinal));
        public static bool Visible(CustomizationItemData item, CustomizationState state) => item == null || (!IsSpecial(item) && !item.HideTitleUntilOwned) || CustomizationService.IsOwned(state,item);
        /// <summary>署名と対象を確認する。秘密鍵は不要。</summary>
        public static bool TryVerify(string code, SpecialTitleKey key, out string id)
        {
            id = null;
            if (key == null || string.IsNullOrWhiteSpace(code) || code.Length > 4096) return false;
            try
            {
                var parts = code.Trim().Split('.');
                if (parts.Length != 3 || parts[0] != "LD1") return false;
                var payload = Convert.FromBase64String(parts[1]);
                var signature = Convert.FromBase64String(parts[2]);
                using (var rsa = RSA.Create())
                {
                    rsa.ImportParameters(new RSAParameters { Modulus = Convert.FromBase64String(key.Modulus), Exponent = Convert.FromBase64String(key.Exponent) });
                    if (!rsa.VerifyData(payload,signature,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1)) return false;
                }
                var fields = Encoding.UTF8.GetString(payload).Split('|');
                if (fields.Length != 3 || fields[0] != "LD1" || !Guid.TryParseExact(fields[2],"N",out _)) return false;
                id = fields[1];
                return true;
            }
            catch (Exception) { return false; }
        }
        /// <summary>同じ称号は再取得できない。保存失敗時は成功扱いにしない。</summary>
        public static bool Redeem(string code, out string message)
        {
            message = "コードが無効です。";
            if (!TryVerify(code,Resources.Load<SpecialTitleKey>(KeyPath),out var id)) return false;
            var item = CustomizationService.Catalog?.Find(id);
            if (!IsSpecial(item) || item.InitiallyOwned || item.GachaEligible || item.TicketEligible) return false;
            try
            {
                if (!CustomizationService.TryGrant(id)) { message = "取得済み、または付与できません。"; return false; }
                message = item.DisplayName + " を取得しました！";
                return true;
            }
            catch (Exception e) { Debug.LogException(e); message = "保存に失敗しました。"; return false; }
        }
    }
}
