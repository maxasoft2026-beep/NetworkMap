using System.Security.Cryptography;
using System.Text;

namespace MrezhovaKarta.Core.Security;

/// <summary>Router passwords are only ever stored encrypted with Windows DPAPI (CurrentUser scope).</summary>
public static class Secrets
{
    private static readonly byte[] Entropy = "MrezhovaKarta.v1"u8.ToArray();

    public static byte[] Protect(string plain) =>
        ProtectedData.Protect(Encoding.UTF8.GetBytes(plain), Entropy, DataProtectionScope.CurrentUser);

    public static string? Unprotect(byte[]? blob)
    {
        if (blob is null || blob.Length == 0) return null;
        try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(blob, Entropy, DataProtectionScope.CurrentUser)); }
        catch (CryptographicException) { return null; } // different user/computer → treat as missing
    }
}
