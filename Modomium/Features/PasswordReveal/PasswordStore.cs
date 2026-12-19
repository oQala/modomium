using Modomium.Storage;

namespace Modomium.Features.PasswordReveal
{
    /// <summary>
    /// Remembered server passwords: file BepInEx/config/oqala.modomium.passwords.txt, encrypted by
    /// <see cref="SecretFile"/>, key = <c>ZNet.GetServerString(true)</c>.
    /// </summary>
    internal static class PasswordStore
    {
        private static readonly SecretFile s_file = new SecretFile("oqala.modomium.passwords.txt", "PasswordReveal");

        /// <summary>Password remembered for this server, or null (missing or unreadable).</summary>
        internal static string Get(string serverId) => s_file.Get(serverId);

        internal static void Set(string serverId, string password) => s_file.Set(serverId, password);

        internal static void Remove(string serverId) => s_file.Remove(serverId);
    }
}
