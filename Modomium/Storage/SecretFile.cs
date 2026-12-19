using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using BepInEx;

namespace Modomium.Storage
{
    /// <summary>
    /// Small per-server secret store in BepInEx/config: one line per entry, "id TAB base64(IV + AES-CBC(value))". Key
    /// derived (PBKDF2) from the machine name and the user name with a fixed salt: only local obfuscation, no protection
    /// against someone with access to the session (they can start the game, or derive the key with this code). Shared by
    /// the remembered passwords (PasswordReveal) and the Nodecraft links (ServerWake).
    /// </summary>
    internal sealed class SecretFile
    {
        private const int KeyBytes = 32;
        private const int Iterations = 10000;
        // Changing the salt would make the passwords already remembered unreadable.
        private static readonly byte[] s_salt = Encoding.UTF8.GetBytes("Modomium.Secrets.v1");

        private readonly string m_fileName;
        private readonly string m_logPrefix;

        public SecretFile(string fileName, string logPrefix)
        {
            m_fileName = fileName;
            m_logPrefix = logPrefix;
        }

        private string FilePath => Path.Combine(Paths.ConfigPath, m_fileName);

        /// <summary>Value stored for this id, or null (missing or unreadable).</summary>
        public string Get(string id)
        {
            if (!Load().TryGetValue(id, out string encrypted))
                return null;
            try
            {
                return Decrypt(encrypted);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"{m_logPrefix}: unreadable value for {id} ({e.GetType().Name})");
                return null;
            }
        }

        /// <summary>All readable entries, decrypted (unreadable ones are skipped).</summary>
        public Dictionary<string, string> GetAll()
        {
            var result = new Dictionary<string, string>();
            foreach (KeyValuePair<string, string> entry in Load())
            {
                try
                {
                    result[entry.Key] = Decrypt(entry.Value);
                }
                catch (Exception e)
                {
                    Plugin.Log.LogWarning($"{m_logPrefix}: unreadable value for {entry.Key} ({e.GetType().Name})");
                }
            }
            return result;
        }

        public void Set(string id, string value)
        {
            Dictionary<string, string> entries = Load();
            entries[id] = Encrypt(value);
            Save(entries);
        }

        public void Remove(string id)
        {
            Dictionary<string, string> entries = Load();
            if (entries.Remove(id))
                Save(entries);
        }

        private Dictionary<string, string> Load()
        {
            Dictionary<string, string> entries = new Dictionary<string, string>();
            if (!File.Exists(FilePath))
                return entries;
            try
            {
                foreach (string line in File.ReadAllLines(FilePath))
                {
                    int tab = line.IndexOf('\t');
                    if (tab > 0)
                        entries[line.Substring(0, tab)] = line.Substring(tab + 1);
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"{m_logPrefix}: cannot read {FilePath} ({e.Message})");
            }
            return entries;
        }

        private void Save(Dictionary<string, string> entries)
        {
            List<string> lines = new List<string>(entries.Count);
            foreach (KeyValuePair<string, string> entry in entries)
                lines.Add(entry.Key + "\t" + entry.Value);
            try
            {
                File.WriteAllLines(FilePath, lines);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"{m_logPrefix}: cannot write {FilePath} ({e.Message})");
            }
        }

        private static byte[] DeriveKey()
        {
            string secret = Environment.MachineName + "|" + Environment.UserName;
            using (Rfc2898DeriveBytes kdf = new Rfc2898DeriveBytes(secret, s_salt, Iterations))
                return kdf.GetBytes(KeyBytes);
        }

        private static string Encrypt(string value)
        {
            using (Aes aes = Aes.Create())
            {
                aes.Key = DeriveKey();
                aes.GenerateIV();
                byte[] plain = Encoding.UTF8.GetBytes(value);
                byte[] cipher;
                using (ICryptoTransform encryptor = aes.CreateEncryptor())
                    cipher = encryptor.TransformFinalBlock(plain, 0, plain.Length);
                byte[] blob = new byte[aes.IV.Length + cipher.Length];
                Buffer.BlockCopy(aes.IV, 0, blob, 0, aes.IV.Length);
                Buffer.BlockCopy(cipher, 0, blob, aes.IV.Length, cipher.Length);
                return Convert.ToBase64String(blob);
            }
        }

        private static string Decrypt(string encoded)
        {
            byte[] blob = Convert.FromBase64String(encoded);
            using (Aes aes = Aes.Create())
            {
                aes.Key = DeriveKey();
                int ivLength = aes.BlockSize / 8;
                byte[] iv = new byte[ivLength];
                Buffer.BlockCopy(blob, 0, iv, 0, ivLength);
                aes.IV = iv;
                using (ICryptoTransform decryptor = aes.CreateDecryptor())
                {
                    byte[] plain = decryptor.TransformFinalBlock(blob, ivLength, blob.Length - ivLength);
                    return Encoding.UTF8.GetString(plain);
                }
            }
        }
    }
}
