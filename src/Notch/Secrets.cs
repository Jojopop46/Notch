using System.Security.Cryptography;
using System.Text;

namespace Notch;

/// <summary>Cifra textos privados (la dirección del calendario) con DPAPI: solo este usuario de Windows en este equipo los descifra.</summary>
static class Secrets
{
    static readonly byte[] Entropy = "Notch.Secrets.v1"u8.ToArray();

    public static string Protect(string text) => text.Length == 0 ? "" :
        Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(text), Entropy, DataProtectionScope.CurrentUser));

    /// <summary>"" si no hay nada o no se puede descifrar (p. ej. ajustes copiados de otro equipo).</summary>
    public static string Unprotect(string stored)
    {
        if (string.IsNullOrEmpty(stored)) return "";
        try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(stored), Entropy, DataProtectionScope.CurrentUser)); }
        catch (Exception e) when (e is FormatException or CryptographicException) { return ""; }
    }
}
