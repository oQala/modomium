using HarmonyLib;
using UnityEngine;

namespace Modomium.Features.FocusClick
{
    /// <summary>
    /// The game does not handle window focus: the click that gives it back is read as a normal click. When the focus
    /// comes back (<see cref="FocusWatcher"/> component on the plugin object), two ignore windows of the same length:
    /// the vanilla input delay <c>PlayerController.SetTakeInputDelay</c> (attack, secondary attack, block; during this
    /// delay the controller keeps updating <c>m_attackWasPressed</c>, so no attack on release if the click is held),
    /// and <c>Player.TakeInput()</c> forced to false ("Use" interaction, placing and removing building pieces, read with
    /// <c>GetButtonDown</c> in <c>Player.Update</c>).
    /// </summary>
    internal static class FocusClickPatch
    {
        private static float s_ignoreUntil;

        private sealed class FocusWatcher : MonoBehaviour
        {
            private void OnApplicationFocus(bool hasFocus)
            {
                if (!hasFocus || !FocusClickConfig.Enabled.Value || Player.m_localPlayer == null)
                    return;
                float seconds = FocusClickConfig.IgnoreSeconds.Value;
                s_ignoreUntil = Time.unscaledTime + seconds;
                PlayerController.SetTakeInputDelay(seconds);
                Plugin.Log.LogInfo($"FocusClick: focus back, clicks ignored for {seconds:0.00} s");
            }
        }

        /// <summary>Puts the watcher on the plugin object (destroyed with it on hot reload).</summary>
        public static void Install(GameObject host)
        {
            if (host.GetComponent<FocusWatcher>() == null)
                host.AddComponent<FocusWatcher>();
        }

        [HarmonyPatch(typeof(Player), "TakeInput", new System.Type[0])]
        private static class TakeInputPatch
        {
            private static void Postfix(ref bool __result)
            {
                if (__result && Time.unscaledTime < s_ignoreUntil)
                    __result = false;
            }
        }
    }
}
