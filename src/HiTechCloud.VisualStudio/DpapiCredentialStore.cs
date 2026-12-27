namespace HiTechCloud.VisualStudio;

using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using HiTechCloud.Core;

/// <summary>
/// Stores credentials encrypted with Windows DPAPI (current user scope) in
/// <c>%LOCALAPPDATA%\HiTechCloud\VisualStudio\credentials.bin</c>. Only the signed-in Windows user can decrypt it.
/// </summary>
internal sealed class DpapiCredentialStore : ICredentialStore
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("hitechcloud-visualstudio/credentials/v1");

    private readonly string path;

    public DpapiCredentialStore()
        : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HiTechCloud", "VisualStudio", "credentials.bin"))
    {
    }

    internal DpapiCredentialStore(string path)
    {
        this.path = path;
    }

    public Credentials? Load()
    {
        try
        {
            if (!File.Exists(this.path))
            {
                return null;
            }

            byte[] plain = ProtectedData.Unprotect(File.ReadAllBytes(this.path), Entropy, DataProtectionScope.CurrentUser);
            return Credentials.Deserialize(Encoding.UTF8.GetString(plain));
        }
        catch (Exception ex) when (ex is CryptographicException || ex is IOException || ex is UnauthorizedAccessException)
        {
            return null;
        }
    }

    public void Save(Credentials credentials)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(this.path)!);
        byte[] cipher = ProtectedData.Protect(Encoding.UTF8.GetBytes(credentials.Serialize()), Entropy, DataProtectionScope.CurrentUser);
        string temp = this.path + ".tmp";
        File.WriteAllBytes(temp, cipher);
        File.Move(temp, this.path, overwrite: true);
    }

    public void Clear()
    {
        if (File.Exists(this.path))
        {
            File.Delete(this.path);
        }
    }
}
