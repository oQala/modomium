using System.Collections.Generic;
using Modomium.Json;

namespace Modomium.Features.ServerWake
{
    /// <summary>State of a Nodecraft server as seen by the mod, deduced from the answer of the share API.</summary>
    internal enum WakeState
    {
        /// <summary>Not asked yet (list badge).</summary>
        Unknown,
        /// <summary>Stopped or hibernating: it can be started.</summary>
        Offline,
        /// <summary>Starting (or any unknown transient status).</summary>
        Starting,
        Online,
        /// <summary>Share locked by a password (<c>instances.jit_locked</c>).</summary>
        Locked,
        /// <summary>Archived and no longer startable from the link (<c>jit_available</c> false).</summary>
        Unavailable,
        /// <summary>Unusable answer: network error, HTML page (Cloudflare), JSON without success.</summary>
        Error,
        /// <summary>HTTP 429 or calls paused (<see cref="NodecraftThrottle"/>): transient, the previous state holds.</summary>
        RateLimited,
    }

    /// <summary>
    /// Answer of <c>GET /shared/{uuid}/status</c> (or of <c>POST …/start</c>, of which only the envelope
    /// <c>{code, message, success, data}</c> is used). Real answers seen: <c>data.status</c> ∈ offline /
    /// starting / started / online, <c>data.jit_status</c> ∈ stored / ready_to_store / ready / waking / live,
    /// <c>data.network.address</c>, <c>data.ports[]</c> with <c>purpose</c> "join" or "query". Pure logic, tested in
    /// Modomium.Tests. <see cref="Message"/> is technical English, shown inside translated messages.
    /// </summary>
    internal sealed class NodecraftStatus
    {
        public WakeState State { get; private set; }
        public bool Success { get; private set; }
        public string Code { get; private set; } = "";
        /// <summary>Readable error message (empty on success).</summary>
        public string Message { get; private set; } = "";
        public string Name { get; private set; } = "";
        public string Status { get; private set; } = "";
        public string JitStatus { get; private set; } = "";
        public string Address { get; private set; } = "";
        public int GamePort { get; private set; }
        /// <summary>Wait before the next call (state <see cref="WakeState.RateLimited"/> only).</summary>
        public int RetryAfterSeconds { get; private set; }

        public static NodecraftStatus Failure(string message)
        {
            return new NodecraftStatus { State = WakeState.Error, Message = message };
        }

        public static NodecraftStatus RateLimited(int seconds)
        {
            return new NodecraftStatus
            {
                State = WakeState.RateLimited,
                RetryAfterSeconds = seconds,
                Message = $"Nodecraft is limiting requests, next try in {seconds} s",
            };
        }

        public static NodecraftStatus Parse(string body)
        {
            string trimmed = (body ?? "").TrimStart();
            if (trimmed.Length == 0)
                return Failure("empty answer");
            if (trimmed[0] == '<')
                return Failure("web page received instead of data (Nodecraft bot protection?)");
            object root;
            try
            {
                root = MiniJson.Parse(trimmed);
            }
            catch (System.FormatException e)
            {
                return Failure(e.Message);
            }
            var result = new NodecraftStatus
            {
                Success = MiniJson.Get<object>(root, "success") is bool ok && ok,
                Code = MiniJson.Get<string>(root, "code") ?? "",
                Message = MiniJson.Get<string>(root, "message") ?? "",
            };
            result.ReadData(MiniJson.Get<Dictionary<string, object>>(root, "data"));
            result.State = result.Decide(MiniJson.Get<Dictionary<string, object>>(root, "data"));
            if (result.Success)
                result.Message = "";
            else if (result.Message.Length == 0)
                result.Message = result.Code.Length > 0 ? result.Code : "failure without a message";
            return result;
        }

        private void ReadData(Dictionary<string, object> data)
        {
            if (data == null)
                return;
            Name = MiniJson.Get<string>(data, "name") ?? "";
            Status = MiniJson.Get<string>(data, "status") ?? "";
            JitStatus = MiniJson.Get<string>(data, "jit_status") ?? "";
            Address = MiniJson.Get<string>(MiniJson.Get<object>(data, "network"), "address") ?? "";
            if (MiniJson.Get<object>(data, "default_port") is double port)
                GamePort = (int)port;
            List<object> ports = MiniJson.Get<List<object>>(data, "ports");
            if (ports == null)
                return;
            foreach (object entry in ports)
            {
                if (!(MiniJson.Get<object>(entry, "host") is double host))
                    continue;
                if (MiniJson.Get<string>(entry, "purpose") == "join" && GamePort == 0)
                    GamePort = (int)host;
            }
        }

        private WakeState Decide(Dictionary<string, object> data)
        {
            if (Code == "instances.jit_locked")
                return WakeState.Locked;
            if (!Success || data == null)
                return WakeState.Error;
            bool available = !(MiniJson.Get<object>(data, "jit_available") is bool jit) || jit;
            if (JitStatus == "stored")
                // Archived: no "status" in the answer any more; the web page then allows starting it.
                return available ? WakeState.Offline : WakeState.Unavailable;
            switch (Status)
            {
                case "online": return WakeState.Online;
                case "offline": return WakeState.Offline;
                default: return WakeState.Starting;
            }
        }
    }
}
