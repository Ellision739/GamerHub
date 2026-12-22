using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace GamerHub.UI.Services;

public sealed partial class JournalStore
{
    private static string? ReadAccess(string directory)
    {
        try
        {
            var bytes = File.ReadAllBytes(Path.Combine(directory, "covers.dat"));
            return Encoding.UTF8.GetString(ProtectedData.Unprotect(bytes, null, DataProtectionScope.CurrentUser));
        }
        catch (Exception ex) when (ex is IOException or CryptographicException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    // Shared by the library scanner and the interactive search clients.
    internal string? CoverAccess { get; private set; } = ReadAccess(root);

    internal void SaveCoverAccess(string key)
    {
        var path = Path.Combine(Root, "covers.dat");
        var encrypted = ProtectedData.Protect(Encoding.UTF8.GetBytes(key), null, DataProtectionScope.CurrentUser);
        File.WriteAllBytes(path + ".tmp", encrypted);
        File.Move(path + ".tmp", path, true);
        CoverAccess = key;
    }
}
