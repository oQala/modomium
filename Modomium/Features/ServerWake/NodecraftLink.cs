using System.Text.RegularExpressions;

namespace Modomium.Features.ServerWake
{
    /// <summary>
    /// Nodecraft share link (https://app.nodecraft.com/shared/&lt;uuid&gt;): the UUID is enough to read the server status
    /// and to start it, without an account (it acts as a secret). Pure logic, tested in Modomium.Tests.
    /// </summary>
    internal static class NodecraftLink
    {
        private const string SharedBase = "https://app.nodecraft.com/shared/";
        private static readonly Regex Uuid = new Regex(
            "[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}", RegexOptions.Compiled);

        /// <summary>Share UUID (lower case) found in a full link or typed alone, otherwise null.</summary>
        public static string ExtractShareId(string text)
        {
            if (string.IsNullOrEmpty(text))
                return null;
            Match match = Uuid.Match(text);
            return match.Success ? match.Value.ToLowerInvariant() : null;
        }

        /// <summary>For the log: the share id starts the server, only its first 8 characters are written.</summary>
        public static string LogId(string shareId) =>
            shareId == null || shareId.Length <= 8 ? shareId ?? "" : shareId.Substring(0, 8) + "…";

        public static string PageUrl(string shareId) => SharedBase + shareId;
        public static string StatusUrl(string shareId) => SharedBase + shareId + "/status";
        public static string StartUrl(string shareId) => SharedBase + shareId + "/start";
        /// <summary>Value of the <c>currentpage</c> header sent by the web page.</summary>
        public static string PagePath(string shareId) => "/shared/" + shareId;
    }
}
