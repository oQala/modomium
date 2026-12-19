using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Modomium.I18n;
using UnityEngine;

namespace Modomium.Features.ServerWake
{
    /// <summary>
    /// Wakes a Nodecraft server up before joining. <c>FejdStartup.JoinServer</c> (crossed by every path: Join button,
    /// double-click, AutoJoin, Continue) is postponed while the linked server is not ready: status read every 10 s (as
    /// the web page does), start requested if it is stopped (only once, including from a cancelled wait to the next one
    /// while <c>MaxWaitMinutes</c> lasts), then join as soon as Nodecraft announces <c>status=online</c> (it already
    /// tells <c>started</c>, process launched, from <c>online</c>, world loaded; the server, crossplay, does not answer
    /// Steam A2S queries). A 429 never interrupts the wait: the <see cref="NodecraftThrottle"/> pause is shown, then the
    /// wait goes on. Network on background tasks, waiting in a FejdStartup coroutine. Same wait to add an archived
    /// server (<see cref="BeginAdd"/>): only the moment it is ready (address known) and the final action
    /// (<see cref="s_onReady"/>) change.
    /// </summary>
    internal static class ServerWakeSession
    {
        private const float PollSeconds = 10f;
        private const int MaxConsecutiveErrors = 3;

        /// <summary>Time (realtimeSinceStartup) of the last start accepted by Nodecraft, per link.</summary>
        private static readonly Dictionary<string, float> s_startedAt = new Dictionary<string, float>();

        private static FejdStartup s_startup;
        /// <summary>True: join, ready at <c>online</c>, "Join" offered after a failure. False: adding a favorite.</summary>
        private static bool s_forJoin;
        /// <summary>Final action, called with the window closed, with the address of the ready server and its last status.</summary>
        private static System.Action<ServerJoinData, NodecraftStatus> s_onReady;
        /// <summary>Favorite followed (join), <c>None</c> for an add while the address is unknown.</summary>
        private static ServerJoinData s_server;
        private static string s_shareId;
        private static string s_name;
        /// <summary>Current step, declared with <see cref="L.N"/> and translated when shown.</summary>
        private static string s_phase;
        private static float s_startTime;
        private static Coroutine s_routine;
        private static PopupBase s_popup;
        private static NodecraftStatus s_result;
        /// <summary>Last (status, jit_status) pair logged: one line per change only.</summary>
        private static string s_loggedState;
        /// <summary>Server allowed through the next JoinServer (the one we start again ourselves).</summary>
        private static ServerJoinData s_bypass;

        /// <summary>Wait in progress: the badges do not read the status again (the session publishes it).</summary>
        public static bool IsRunning => s_routine != null && s_startup != null;

        /// <summary>Prefix of JoinServer: false if joining is postponed for the wake-up.</summary>
        public static bool AllowJoin(FejdStartup startup)
        {
            ServerJoinData server = startup.GetServerToJoin();
            if (s_bypass.IsValid && s_bypass == server)
            {
                s_bypass = ServerJoinData.None;
                return true;
            }
            if (!ServerWakeConfig.Enabled.Value)
                return true;
            ServerLink link = ServerLinkStore.Get(server);
            if (link == null)
                return true;
            if (!IsRunning)
            {
                Launch(startup, link.ShareId, MultiBackendMatchmaking.GetServerName(server), server, true, (ready, _) => Join(startup, ready));
                Plugin.Log.LogInfo($"ServerWake: joining {s_name} ({server}) postponed, checking Nodecraft");
            }
            return false;
        }

        /// <summary>
        /// Wakes up a server whose link gives no address yet (archived), to add it: <paramref name="add"/> is called as
        /// soon as Nodecraft gives the address (often before <c>online</c>: adding does not have to wait for the world to
        /// load, the server finishes starting on its own and a later join resumes the wait without asking for the start
        /// again; if the IP changes again, <see cref="LinkedFavorite.Sync"/> follows at <c>online</c>).
        /// </summary>
        public static void BeginAdd(FejdStartup startup, string shareId, string name, System.Action<ServerJoinData, NodecraftStatus> add)
        {
            if (IsRunning || startup == null)
                return;
            Launch(startup, shareId, name, ServerJoinData.None, false, add);
            Plugin.Log.LogInfo($"ServerWake: waking up {(name.Length > 0 ? name : NodecraftLink.LogId(shareId))} to add it to the favorites");
        }

        /// <summary>Like cancelling: without <see cref="RestoreMenu"/>, a wake-up started from the character selection
        /// would leave an empty menu after the reload.</summary>
        public static void Unload()
        {
            FejdStartup startup = s_startup;
            Stop();
            RestoreMenu(startup);
        }

        private static void Launch(FejdStartup startup, string shareId, string name, ServerJoinData server, bool forJoin,
            System.Action<ServerJoinData, NodecraftStatus> onReady)
        {
            s_startup = startup;
            s_forJoin = forJoin;
            s_onReady = onReady;
            s_server = server;
            s_shareId = shareId;
            s_name = name;
            s_phase = L.N("Checking the server status…");
            s_startTime = Time.realtimeSinceStartup;
            s_loggedState = null;
            s_popup = ServerWakePopups.ShowWaiting(Header, Body, Cancel);
            s_routine = startup.StartCoroutine(Run());
        }

        private static string Header()
        {
            if (s_name.Length == 0)
                return L.T("Waking up the server");
            // i18n: title of the window shown while a hibernating Nodecraft server starts; {0} is the server name
            return L.T("Waking up {0}", s_name);
        }

        private static string Body()
        {
            int seconds = (int)(Time.realtimeSinceStartup - s_startTime);
            int paused = NodecraftThrottle.SecondsLeft;
            string phase = paused > 0 ? L.T("Nodecraft is limiting requests, trying again in {0} s", paused) : L.Lookup(s_phase);
            return $"{phase}\n\n{seconds / 60}:{seconds % 60:00}";
        }

        private static int Elapsed => (int)(Time.realtimeSinceStartup - s_startTime);

        private static float StartMemorySeconds => ServerWakeConfig.MaxWaitMinutes.Value * 60f;

        private static IEnumerator Run()
        {
            float deadline = Time.realtimeSinceStartup + StartMemorySeconds;
            bool waiting = false, startSent = StartedRecently();
            int errors = 0;
            while (true)
            {
                while (NodecraftThrottle.IsPaused && Time.realtimeSinceStartup <= deadline)
                    yield return new WaitForSecondsRealtime(0.5f);
                yield return Fetch(() => NodecraftClient.GetStatus(s_shareId));
                NodecraftStatus status = s_result;
                if (status.State != WakeState.RateLimited)
                    Observe(status);
                if (IsReady(status))
                {
                    Finish(status);
                    yield break;
                }
                if (status.State == WakeState.Offline && !startSent)
                {
                    yield return RequestStart();
                    if (s_result.State != WakeState.RateLimited && !s_result.Success)
                    {
                        Fail($"Nodecraft refused the start: {s_result.Message}",
                            L.T("Nodecraft refused to start the server: {0}", s_result.Message));
                        yield break;
                    }
                    startSent = s_result.Success;
                }
                if (status.State != WakeState.RateLimited)
                    errors = status.State == WakeState.Error ? errors + 1 : 0;
                if (GiveUp(status, waiting || startSent, errors, deadline))
                    yield break;
                waiting = true;
                if (status.Status == "started")
                    s_phase = L.N("Server started, loading the world…");
                else if (startSent || status.State == WakeState.Starting)
                    s_phase = L.N("Starting the server…");
                if (!NodecraftThrottle.IsPaused)
                    yield return new WaitForSecondsRealtime(PollSeconds);
            }
        }

        /// <summary>Calls <see cref="Fail"/> and returns true if the wait must stop.</summary>
        private static bool GiveUp(NodecraftStatus status, bool waiting, int errors, float deadline)
        {
            string shown = FailureOf(status, waiting, errors);
            if (shown != null)
            {
                Fail($"gave up, Nodecraft state {status.State}" + (status.Message.Length > 0 ? $" ({status.Message})" : ""), shown);
                return true;
            }
            if (Time.realtimeSinceStartup <= deadline)
                return false;
            int minutes = ServerWakeConfig.MaxWaitMinutes.Value;
            Fail($"server still not ready after {minutes} min", L.T("The server is still not ready after {0} min.", minutes));
            return true;
        }

        /// <summary>Join: world loaded (<c>online</c>). Add: address known, however far the start has gone.</summary>
        private static bool IsReady(NodecraftStatus status)
        {
            if (s_forJoin)
                return status.State == WakeState.Online;
            bool awake = status.State == WakeState.Online || status.State == WakeState.Starting || status.State == WakeState.Offline;
            return awake && LinkedFavorite.FromStatus(status).IsValid;
        }

        /// <summary>Start already accepted for this link during a recent (cancelled) wait: do not ask again.</summary>
        private static bool StartedRecently()
        {
            if (!s_startedAt.TryGetValue(s_shareId, out float at) || Time.realtimeSinceStartup - at > StartMemorySeconds)
                return false;
            Plugin.Log.LogInfo($"ServerWake: start already requested {(int)(Time.realtimeSinceStartup - at)} s ago, no new request");
            return true;
        }

        /// <summary>POST start; result in <see cref="s_result"/> (429: nothing sent to Nodecraft, it will be tried again).</summary>
        private static IEnumerator RequestStart()
        {
            s_phase = L.N("Server hibernating: start requested…");
            yield return Fetch(() => NodecraftClient.Start(s_shareId));
            if (!s_result.Success)
                yield break;
            s_startedAt[s_shareId] = Time.realtimeSinceStartup;
            Plugin.Log.LogInfo($"ServerWake: start requested from Nodecraft after {Elapsed} s");
        }

        /// <summary>Status read: published to the badges, favorite and name followed, one log line per change of state.</summary>
        private static void Observe(NodecraftStatus status)
        {
            ServerWakeBadges.Remember(s_shareId, status);
            if (s_server.IsValid)
            {
                s_server = LinkedFavorite.Sync(s_server, status);
                s_name = MultiBackendMatchmaking.GetServerName(s_server);
            }
            else if (status.Name.Length > 0)
                s_name = status.Name;
            string state = status.State == WakeState.Error
                ? $"error ({status.Message})"
                : $"status={status.Status}, jit_status={status.JitStatus}";
            if (state == s_loggedState)
                return;
            s_loggedState = state;
            Plugin.Log.LogInfo($"ServerWake: Nodecraft state {state} after {Elapsed} s");
        }

        /// <summary>Network call on a background task; result in <see cref="s_result"/>.</summary>
        private static IEnumerator Fetch(System.Func<NodecraftStatus> call)
        {
            Task<NodecraftStatus> task = Task.Run(call);
            do
                yield return null; // at least one frame: a loop on immediate refusals (pause) does not freeze the game
            while (!task.IsCompleted);
            // NodecraftClient calls do not throw, but an exception here would leave the window frozen.
            s_result = task.IsFaulted ? NodecraftStatus.Failure(task.Exception.GetBaseException().Message) : task.Result;
        }

        /// <summary>Message shown when giving up, or null to keep waiting. Network errors tolerated once the wait has started.</summary>
        private static string FailureOf(NodecraftStatus status, bool waiting, int errors)
        {
            switch (status.State)
            {
                case WakeState.Locked:
                    return L.T("The Nodecraft share link is protected by a password: start the server from its page.");
                case WakeState.Unavailable:
                    return L.T("The server is archived: it can no longer be started from the share link.");
                case WakeState.Error:
                    // i18n: {0} is a technical error message in English
                    return waiting && errors < MaxConsecutiveErrors
                        ? null : L.T("Nodecraft is not responding properly ({0}).", status.Message);
                default:
                    return null;
            }
        }

        private static void Finish(NodecraftStatus status)
        {
            Plugin.Log.LogInfo($"ServerWake: server ready after {Elapsed} s" + (s_forJoin ? ", joining" : ", adding to the favorites"));
            ServerJoinData server = s_server.IsValid ? s_server : LinkedFavorite.FromStatus(status);
            System.Action<ServerJoinData, NodecraftStatus> onReady = s_onReady;
            Stop();
            onReady(server, status);
        }

        private static void Join(FejdStartup startup, ServerJoinData server)
        {
            if (startup == null)
                return;
            s_bypass = server;
            startup.SetServerToJoin(server);
            startup.JoinServer();
        }

        /// <summary>Logs <paramref name="log"/> (English) and offers a choice under <paramref name="shown"/> (translated).</summary>
        private static void Fail(string log, string shown)
        {
            Plugin.Log.LogWarning($"ServerWake: {log}");
            FejdStartup startup = s_startup;
            ServerJoinData server = s_server;
            string page = NodecraftLink.PageUrl(s_shareId);
            Stop();
            PopupBase choice = null;
            System.Action openPage = () => { ServerWakePopups.Close(choice); Application.OpenURL(page); RestoreMenu(startup); };
            // i18n: button opening the server's Nodecraft web page in the browser
            string seePage = L.T("See the page");
            if (s_forJoin)
                choice = ServerWakePopups.ShowChoice(Header(),
                    // i18n: {0} is the reason the wake-up failed; "Join" and "See the page" are the two buttons below
                    L.T("{0}\n\nJoin: try to connect anyway.\nSee the page: open the server's Nodecraft page.", shown),
                    // i18n: button that joins the server anyway after the wake-up failed
                    L.T("Join"), () => { ServerWakePopups.Close(choice); Join(startup, server); }, seePage, openPage);
            else
                choice = ServerWakePopups.ShowChoice(Header(),
                    // i18n: {0} is the reason the wake-up failed; "See the page" is a button below
                    L.T("{0}\n\nThe server was not added to favorites: paste its link again once it has started.\n"
                        + "See the page: open the server's Nodecraft page.", shown),
                    seePage, openPage, Localization.instance.Localize("$menu_close"),
                    () => { ServerWakePopups.Close(choice); RestoreMenu(startup); });
            if (choice == null)
                RestoreMenu(startup);
        }

        private static void Cancel()
        {
            Plugin.Log.LogInfo("ServerWake: wait cancelled");
            FejdStartup startup = s_startup;
            Stop();
            RestoreMenu(startup);
        }

        private static void Stop()
        {
            if (s_routine != null && s_startup != null)
                s_startup.StopCoroutine(s_routine);
            s_routine = null;
            s_onReady = null;
            ServerWakePopups.Close(s_popup);
            s_popup = null;
        }

        /// <summary>
        /// Coming from OnCharacterStart (AutoJoin, Continue, character selection with a queued server), the character
        /// screen is already hidden: without this, cancelling would leave an empty menu.
        /// </summary>
        private static void RestoreMenu(FejdStartup startup)
        {
            if (startup == null || startup.m_mainMenu.activeSelf || startup.m_characterSelectScreen.activeSelf
                || startup.m_startGamePanel.activeSelf)
                return;
            startup.ShowCharacterSelection();
        }
    }
}
