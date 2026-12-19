using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;

namespace Modomium.Features.ServerWake
{
    /// <summary>
    /// HTTP calls to the API of the Nodecraft share page, as the web page makes them (path relative to
    /// app.nodecraft.com, headers <c>oauth: false</c> and <c>currentpage</c>, no cookie). Blocking: call them off the
    /// main thread. The body is read whatever the HTTP code (Nodecraft errors are JSON <c>success:false</c>). A 429
    /// suspends all calls (<see cref="NodecraftThrottle"/>); during the pause, no call goes out.
    /// </summary>
    internal static class NodecraftClient
    {
        // Cloudflare is in front of the site: a browser User-Agent avoids being taken for a bot.
        private const string BrowserUserAgent =
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/128.0 Safari/537.36";

        public static NodecraftStatus GetStatus(string shareId)
        {
            return Send(HttpMethod.Get, NodecraftLink.StatusUrl(shareId), shareId, null);
        }

        /// <summary>Same as the page's "Start Server" button (share without a password).</summary>
        public static NodecraftStatus Start(string shareId)
        {
            return Send(HttpMethod.Post, NodecraftLink.StartUrl(shareId), shareId, "{\"password\":\"\"}");
        }

        private static NodecraftStatus Send(HttpMethod method, string url, string shareId, string jsonBody)
        {
            int paused = NodecraftThrottle.SecondsLeft;
            if (paused > 0)
                return NodecraftStatus.RateLimited(paused);
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; // old Mono: TLS 1.0 by default
                using (var client = new HttpClient())
                using (HttpRequestMessage request = BuildRequest(method, url, shareId, jsonBody))
                {
                    client.Timeout = System.TimeSpan.FromSeconds(20);
                    using (HttpResponseMessage response = client.SendAsync(request).GetAwaiter().GetResult())
                        return Read(method, response);
                }
            }
            catch (System.Exception e)
            {
                System.Exception root = e.GetBaseException();
                return NodecraftStatus.Failure($"network: {root.Message}");
            }
        }

        private static HttpRequestMessage BuildRequest(HttpMethod method, string url, string shareId, string jsonBody)
        {
            var request = new HttpRequestMessage(method, url);
            request.Headers.UserAgent.ParseAdd(BrowserUserAgent);
            request.Headers.Accept.ParseAdd("application/json");
            request.Headers.TryAddWithoutValidation("oauth", "false");
            request.Headers.TryAddWithoutValidation("currentpage", NodecraftLink.PagePath(shareId));
            if (jsonBody != null)
                request.Content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
            return request;
        }

        /// <summary>Response → status; logs the answer to a start and any unexpected answer; 429 → global pause.</summary>
        private static NodecraftStatus Read(HttpMethod method, HttpResponseMessage response)
        {
            string body = response.Content.ReadAsStringAsync().GetAwaiter().GetResult() ?? "";
            int code = (int)response.StatusCode;
            string call = method == HttpMethod.Post ? "start" : "status";
            NodecraftStatus status = NodecraftStatus.Parse(body);
            if (method == HttpMethod.Post)
                Plugin.Log.LogInfo($"ServerWake: answer to the start: HTTP {code}, {Summary(status)}");
            if (!response.IsSuccessStatusCode || !body.TrimStart().StartsWith("{", System.StringComparison.Ordinal))
                Plugin.Log.LogWarning($"ServerWake: unexpected answer from Nodecraft ({call}): " + NodecraftHttp.Describe(code,
                    Header(response, "Retry-After"), Header(response, "cf-ray"), Header(response, "Server"), body));
            if (code == 429)
            {
                int seconds = NodecraftHttp.RetryAfterSeconds(Header(response, "Retry-After"), System.DateTime.UtcNow);
                NodecraftThrottle.Pause(seconds);
                Plugin.Log.LogWarning($"ServerWake: Nodecraft is limiting requests, calls suspended for {seconds} s");
                return NodecraftStatus.RateLimited(seconds);
            }
            if (status.State == WakeState.Error && !response.IsSuccessStatusCode && status.Code.Length == 0)
                return NodecraftStatus.Failure($"HTTP {code} ({status.Message})");
            return status;
        }

        /// <summary>What diagnoses a start, without the body: it carries identifiers (server ids, address).</summary>
        private static string Summary(NodecraftStatus status)
        {
            string text = $"success={status.Success}, state={status.State}, status={status.Status}, jit_status={status.JitStatus}";
            if (status.Code.Length > 0)
                text += $", code={status.Code}";
            return status.Message.Length > 0 ? text + $", message \"{status.Message}\"" : text;
        }

        private static string Header(HttpResponseMessage response, string name)
        {
            return response.Headers.TryGetValues(name, out IEnumerable<string> values) ? string.Join(", ", values) : "";
        }
    }
}
