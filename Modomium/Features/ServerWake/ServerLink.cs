namespace Modomium.Features.ServerWake
{
    /// <summary>Nodecraft link of a favorite: share UUID and server name (shown instead of the IP).</summary>
    internal sealed class ServerLink
    {
        public readonly string ShareId;
        public readonly string Name;

        public ServerLink(string shareId, string name)
        {
            ShareId = shareId;
            Name = name ?? "";
        }

        public string Serialize() => ShareId + "\n" + Name;

        public static ServerLink Deserialize(string value)
        {
            int newline = value.IndexOf('\n');
            return newline < 0 ? new ServerLink(value, "") : new ServerLink(value.Substring(0, newline), value.Substring(newline + 1));
        }
    }
}
