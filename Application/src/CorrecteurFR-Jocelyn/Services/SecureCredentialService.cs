using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace CorrecteurFRJocelyn.Services;

/// <summary>
/// Stockage sécurisé Windows (DPAPI - CurrentUser) pour la clé API OmniRoute.
/// Aucune clé n'est jamais écrite en clair dans settings.json, dans les journaux ni dans les erreurs.
/// </summary>
public sealed class SecureCredentialService
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("CorrecteurFR-Jocelyn::OmniRoute::v1");

    public string SecretFilePath { get; }

    public SecureCredentialService(string? customFilePath = null)
    {
        if (!string.IsNullOrWhiteSpace(customFilePath))
        {
            SecretFilePath = customFilePath;
        }
        else
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            SecretFilePath = Path.Combine(appData, "CorrecteurFR-Jocelyn", "omniroute.secret");
        }
    }

    public bool HasApiKey()
    {
        string? key = LoadApiKey();
        return !string.IsNullOrWhiteSpace(key);
    }

    public string? LoadApiKey()
    {
        try
        {
            if (!File.Exists(SecretFilePath))
            {
                return null;
            }

            byte[] protectedBytes = File.ReadAllBytes(SecretFilePath);
            if (protectedBytes.Length == 0)
            {
                return null;
            }

            byte[] clearBytes = ProtectedData.Unprotect(protectedBytes, Entropy, DataProtectionScope.CurrentUser);
            string key = Encoding.UTF8.GetString(clearBytes).Trim();
            Array.Clear(clearBytes, 0, clearBytes.Length);
            return string.IsNullOrWhiteSpace(key) ? null : key;
        }
        catch
        {
            return null;
        }
    }

    public void SaveApiKey(string? apiKey)
    {
        string trimmed = apiKey?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(trimmed))
        {
            DeleteApiKey();
            return;
        }

        string? directory = Path.GetDirectoryName(SecretFilePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        byte[] clearBytes = Encoding.UTF8.GetBytes(trimmed);
        try
        {
            byte[] protectedBytes = ProtectedData.Protect(clearBytes, Entropy, DataProtectionScope.CurrentUser);
            File.WriteAllBytes(SecretFilePath, protectedBytes);
        }
        finally
        {
            Array.Clear(clearBytes, 0, clearBytes.Length);
        }
    }

    public void DeleteApiKey()
    {
        try
        {
            if (File.Exists(SecretFilePath))
            {
                File.Delete(SecretFilePath);
            }
        }
        catch
        {
            // Ignorer l'échec de suppression silencieusement
        }
    }

    public static string Redact(string text, string? secret)
    {
        if (string.IsNullOrEmpty(text) || string.IsNullOrWhiteSpace(secret))
        {
            return text;
        }

        string trimmed = secret.Trim();
        return trimmed.Length < 4 ? text : text.Replace(trimmed, "[clé masquée]", StringComparison.Ordinal);
    }
}
