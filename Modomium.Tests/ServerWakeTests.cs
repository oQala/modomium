using System;
using Modomium.Features.ServerWake;

namespace Modomium.Tests
{
    /// <summary>Nodecraft link, reading the Nodecraft status, stored form of a link, HTTP answers (Retry-After, Cloudflare page), pause after a 429.</summary>
    internal static class ServerWakeTests
    {
        private const string Id = "0f8e2a4c-1b3d-4e5f-8a9b-0c1d2e3f4a5b";
        private const string Name = "Example Server";
        private const string Address = "203.0.113.10";
        // Shape of a real answer, shortened, "game" block removed, fictitious values.
        private const string RealStatus = "{\"code\":\"instances.jit_found\",\"message\":\"Successfully found Nodecraft Lite instance by given share URL.\",\"success\":true,"
            + "\"data\":{\"jit_status\":\"live\",\"jit_share_password_enabled\":false,\"name\":\"" + Name + "\",\"module\":\"valheim\","
            + "\"network\":{\"address\":\"" + Address + "\",\"hostname\":\"example-server\",\"domain\":\"example.net\"},"
            + "\"ports\":[{\"container\":2456,\"default\":true,\"host\":2456,\"name\":\"Game Port\",\"purpose\":\"join\",\"type\":\"udp\"},"
            + "{\"container\":2457,\"host\":2457,\"name\":\"Steam Query\",\"purpose\":\"query\",\"type\":\"udp\"}],"
            + "\"default_port\":2456,\"jit_available\":true,\"status\":\"offline\"}}";

        private static int s_failures;

        public static int Run()
        {
            LinkTests();
            StatusTests();
            ServerLinkTests();
            HttpTests();
            ThrottleTests();
            Console.WriteLine(s_failures == 0 ? "ServerWake: all tests pass" : $"ServerWake: {s_failures} failure(s)");
            return s_failures;
        }

        private static void LinkTests()
        {
            Check("full link", NodecraftLink.ExtractShareId("https://app.nodecraft.com/shared/" + Id), Id);
            Check("no https, spaces, final slash", NodecraftLink.ExtractShareId("  app.nodecraft.com/shared/" + Id + "/ "), Id);
            Check("upper case normalized", NodecraftLink.ExtractShareId(Id.ToUpperInvariant()), Id);
            Check("ordinary address", NodecraftLink.ExtractShareId(Address + ":2456"), null);
            Check("empty", NodecraftLink.ExtractShareId(""), null);
            Check("log: first 8 characters only", NodecraftLink.LogId(Id), Id.Substring(0, 8) + "…");
            Check("log: short or null id", NodecraftLink.LogId("abc") + NodecraftLink.LogId(null), "abc");
            Check("status URL", NodecraftLink.StatusUrl(Id), "https://app.nodecraft.com/shared/" + Id + "/status");
        }

        private static void StatusTests()
        {
            NodecraftStatus real = NodecraftStatus.Parse(RealStatus);
            Check("real: state", real.State, WakeState.Offline);
            Check("real: success", real.Success, true);
            Check("real: name", real.Name, Name);
            Check("real: address", real.Address, Address);
            Check("real: game port", real.GamePort, 2456);
            Check("online", NodecraftStatus.Parse(RealStatus.Replace("\"offline\"", "\"online\"")).State, WakeState.Online);
            Check("starting", NodecraftStatus.Parse(RealStatus.Replace("\"offline\"", "\"starting\"")).State, WakeState.Starting);
            Check("unknown status = transient", NodecraftStatus.Parse(RealStatus.Replace("\"offline\"", "\"stopping\"")).State, WakeState.Starting);
            string archived = RealStatus.Replace("\"jit_available\":true", "\"jit_available\":false").Replace("\"live\"", "\"stored\"");
            Check("archived", NodecraftStatus.Parse(archived).State, WakeState.Unavailable);
            string storedAvailable = RealStatus.Replace("\"live\"", "\"stored\"").Replace(",\"status\":\"offline\"", "");
            Check("archived startable, no status", NodecraftStatus.Parse(storedAvailable).State, WakeState.Offline);
            // Usual case when adding: archived without a network block → wake-up offered (startable, empty address).
            string storedNoNetwork = storedAvailable.Replace("\"network\":{\"address\":\"" + Address + "\",\"hostname\":\"example-server\",\"domain\":\"example.net\"},", "");
            NodecraftStatus sleeping = NodecraftStatus.Parse(storedNoNetwork);
            Check("archived without network: state", sleeping.State, WakeState.Offline);
            Check("archived without network: address", sleeping.Address, "");
            Check("archived without network: name", sleeping.Name, Name);
            NodecraftStatus locked = NodecraftStatus.Parse("{\"code\":\"instances.jit_locked\",\"message\":\"Locked\",\"success\":false}");
            Check("locked", locked.State, WakeState.Locked);
            Check("locked: message", locked.Message, "Locked");
            Check("HTML page", NodecraftStatus.Parse("<!DOCTYPE html><title>Just a moment...</title>").State, WakeState.Error);
            Check("broken JSON", NodecraftStatus.Parse("{\"success\":").State, WakeState.Error);
            Check("failure without data", NodecraftStatus.Parse("{\"success\":false,\"code\":\"x.y\"}").State, WakeState.Error);
            Check("failure: message = code", NodecraftStatus.Parse("{\"success\":false,\"code\":\"x.y\"}").Message, "x.y");
        }

        private static void ServerLinkTests()
        {
            ServerLink link = ServerLink.Deserialize(new ServerLink(Id, Name).Serialize());
            Check("round trip: UUID", link.ShareId, Id);
            Check("round trip: name", link.Name, Name);
            Check("no name", ServerLink.Deserialize(Id).Name, "");
        }

        private static void HttpTests()
        {
            var now = new DateTime(2026, 9, 24, 12, 0, 0, DateTimeKind.Utc);
            Check("Retry-After: seconds", NodecraftHttp.RetryAfterSeconds("45", now), 45);
            Check("Retry-After: missing = 30 s", NodecraftHttp.RetryAfterSeconds(null, now), 30);
            Check("Retry-After: unreadable = 30 s", NodecraftHttp.RetryAfterSeconds("soon", now), 30);
            Check("Retry-After: ceiling", NodecraftHttp.RetryAfterSeconds("3600", now), 120);
            Check("Retry-After: zero = 1 s", NodecraftHttp.RetryAfterSeconds("0", now), 1);
            Check("Retry-After: date", NodecraftHttp.RetryAfterSeconds("Thu, 24 Sep 2026 12:01:00 GMT", now), 60);
            Check("Retry-After: past date", NodecraftHttp.RetryAfterSeconds("Thu, 24 Sep 2026 11:00:00 GMT", now), 1);
            const string page = "<!DOCTYPE html><html><head><title>Access denied | app.nodecraft.com used Cloudflare to restrict access</title>"
                + "<style>body{color:red}</style><script>var x = '<b>';</script></head><body><h1>Error 1015</h1>\n  <p>You are being "
                + "<b>rate limited</b> &amp; blocked.</p></body></html>";
            Check("title", NodecraftHttp.PageTitle(page), "Access denied | app.nodecraft.com used Cloudflare to restrict access");
            Check("no title", NodecraftHttp.PageTitle("<p>x</p>"), "");
            Check("useful text", NodecraftHttp.TextSnippet(page, 200), "Error 1015 You are being rate limited & blocked.");
            Check("truncated text", NodecraftHttp.TextSnippet(page, 10), "Error 1015…");
            Check("page summary", NodecraftHttp.Describe(429, "30", "8c1f-CDG", "cloudflare", page),
                "HTTP 429, Retry-After 30, cf-ray 8c1f-CDG, server cloudflare, title \"Access denied | app.nodecraft.com used "
                + "Cloudflare to restrict access\", text \"Error 1015 You are being rate limited & blocked.\"");
            Check("JSON summary", NodecraftHttp.Describe(500, "", null, "", "{\"success\": false}"),
                "HTTP 500, body \"{\"success\": false}\"");
            Check("paused state", NodecraftStatus.RateLimited(30).State, WakeState.RateLimited);
        }

        private static void ThrottleTests()
        {
            Check("no pause at first", NodecraftThrottle.IsPaused, false);
            NodecraftThrottle.Pause(30);
            Check("pause set", NodecraftThrottle.SecondsLeft, 30);
            NodecraftThrottle.Pause(5);
            Check("longer pause kept", NodecraftThrottle.SecondsLeft, 30);
        }

        private static void Check<T>(string label, T actual, T expected)
        {
            if (Equals(actual, expected))
                return;
            s_failures++;
            Console.WriteLine($"FAILED {label}: expected \"{expected}\", got \"{actual}\"");
        }
    }
}
