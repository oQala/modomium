using Modomium.I18n;
using UnityEngine;

namespace Modomium.Features.SharedSleep
{
    /// <summary>
    /// Message at the top left, to every player with the mod, when the sleep state changes (someone goes to bed,
    /// threshold reached, awake players without the mod holding the night back); nothing while nobody is in bed, nor
    /// when alone in game. A state must stay stable for one second before it is shown (no burst when players join and
    /// leave).
    /// </summary>
    internal static class SleepNotice
    {
        private const float StableSeconds = 1f;
        private const int MaxNames = 3;

        private static string s_pending;
        private static float s_pendingSince;
        private static string s_shown;

        public static void Reset()
        {
            s_pending = null;
            s_shown = null;
        }

        public static void Update(bool night, SleepRoster.Tally tally)
        {
            string text = night && tally.Total >= 2 && tally.Sleepers >= 1 ? Compose(tally) : null;
            float now = Time.realtimeSinceStartup;
            if (text != s_pending)
            {
                s_pending = text;
                s_pendingSince = now;
                return;
            }
            if (text == s_shown || now - s_pendingSince < StableSeconds) return;
            s_shown = text;
            if (text != null && MessageHud.instance != null)
                MessageHud.instance.ShowMessage(MessageHud.MessageType.TopLeft, text);
        }

        private static string Compose(SleepRoster.Tally tally)
        {
            if (!SleepQuorum.IsReached(tally.Sleepers, tally.Total))
                // i18n: message at the top left of the screen (this one and the next two): {0} players in bed out of {1}
                // players in game; here {2} players in bed are needed for the night to pass
                return L.T("Sleep: {0}/{1} in bed, {2} needed to skip the night",
                    tally.Sleepers, tally.Total, SleepQuorum.Required(tally.Total));
            if (tally.Blockers.Count == 0)
                return L.T("Sleep: {0}/{1} in bed, the night will pass", tally.Sleepers, tally.Total);
            // i18n: {2} is a list of player names, awake, whose game lacks the mod or has an outdated version
            return L.T("Sleep: {0}/{1} in bed, the night is waiting for {2} (without an up-to-date Modomium)",
                tally.Sleepers, tally.Total, Names(tally));
        }

        private static string Names(SleepRoster.Tally tally)
        {
            int shown = Mathf.Min(tally.Blockers.Count, MaxNames);
            string names = string.Join(", ", tally.Blockers.GetRange(0, shown));
            return tally.Blockers.Count > shown ? names + "…" : names;
        }
    }
}
