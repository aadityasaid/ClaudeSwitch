using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace ClaudeSwitch
{
    /// <summary>
    /// Stores the Kiro API key encrypted with Windows DPAPI (CurrentUser scope):
    /// only this Windows user on this PC can decrypt key.dat.
    /// </summary>
    static class KeyStore
    {
        static readonly byte[] Entropy = Encoding.UTF8.GetBytes("ClaudeSwitch.v1");

        public static bool HasKey => File.Exists(AppPaths.KeyFile);

        public static string Get()
        {
            if (!HasKey) return null;
            try
            {
                var plain = ProtectedData.Unprotect(File.ReadAllBytes(AppPaths.KeyFile), Entropy, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(plain);
            }
            catch (Exception e)
            {
                AppPaths.Log("Could not read key: " + e.Message);
                return null;
            }
        }

        public static void Set(string key)
        {
            var encrypted = ProtectedData.Protect(Encoding.UTF8.GetBytes(key), Entropy, DataProtectionScope.CurrentUser);
            File.WriteAllBytes(AppPaths.KeyFile, encrypted);
        }

        public static bool LooksValid(string key) => key != null && key.StartsWith("ksk_") && key.Length > 10;
    }
}
