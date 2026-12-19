using HarmonyLib;
using TMPro;

namespace Modomium.Features.PasswordReveal
{
    /// <summary>
    /// The server password dialog is ZNet.m_passwordDialog, opened by RPC_ClientHandshake when the server asks for one
    /// (the field is a GuiInputField, derived from TMP_InputField, found by GetComponentInChildren as the game does).
    /// After it opens, the Show / Hide button, the Remember box and the OK button are added (rebuilt, labels included,
    /// on every opening: the language cannot change while the dialog is up), the field is put back in the remembered
    /// state and filled in if a password is remembered for this server (identified by ZNet.GetServerString: backend +
    /// host:port, PlayFab id or SteamID). If a password is given on the command line, the game submits and closes at
    /// once: nothing to do. On submission (OnInputSubmit → ZNet.OnPasswordEntered, which closes the dialog if the
    /// password is not empty), box unchecked: password forgotten; checked: remembered only when the server accepts
    /// (RPC_PeerInfo), and a remembered password that is refused (RPC_Error ErrorPassword) is forgotten
    /// (<see cref="PasswordAttempt"/>, <see cref="PasswordStore"/>). The dialog lives with ZNet (destroyed on return to
    /// the menu): <see cref="Unload"/> cleans the one of the current game, shown or not.
    /// </summary>
    internal static class PasswordRevealPatch
    {
        private static string s_serverId;
        private static readonly PasswordAttempt s_attempt = new PasswordAttempt();

        /// <summary>Hot reload: removes the buttons and the box from the dialog and gives the field its vanilla state back.</summary>
        internal static void Unload()
        {
            s_serverId = null;
            s_attempt.Clear();
            ZNet znet = ZNet.instance;
            if (znet == null || znet.m_passwordDialog == null)
                return;
            TMP_InputField field = znet.m_passwordDialog.GetComponentInChildren<TMP_InputField>(true);
            if (field == null)
                return;
            PasswordRevealToggle.Remove(field);
            PasswordRememberToggle.Remove(field);
            PasswordOkButton.Remove(field);
        }

        [HarmonyPatch(typeof(ZNet), "RPC_ClientHandshake", typeof(ZRpc), typeof(bool), typeof(string))]
        private static class ClientHandshakePatch
        {
            private static void Postfix(ZNet __instance, bool needPassword)
            {
                s_serverId = null;
                if (!PasswordRevealConfig.Enabled.Value || !needPassword || __instance.m_passwordDialog == null
                    || !__instance.m_passwordDialog.gameObject.activeSelf)
                    return;
                TMP_InputField field = __instance.m_passwordDialog.GetComponentInChildren<TMP_InputField>(true);
                if (field == null)
                {
                    Plugin.Log.LogWarning("PasswordReveal: no TMP_InputField in ZNet.m_passwordDialog");
                    return;
                }
                PasswordRevealToggle.Setup(field);

                s_serverId = ZNet.GetServerString(true);
                string remembered = PasswordStore.Get(s_serverId);
                Plugin.Log.LogInfo($"PasswordReveal: server {s_serverId}, password remembered: {(remembered != null ? "yes" : "no")}");
                field.text = remembered ?? "";
                field.MoveTextEnd(false);
                PasswordRememberToggle.Setup(field, remembered != null);
                PasswordOkButton.Setup(field);
            }
        }

        [HarmonyPatch(typeof(ZNet), "OnPasswordEntered", typeof(string))]
        private static class PasswordEnteredPatch
        {
            private static void Postfix(ZNet __instance, string pwd)
            {
                if (s_serverId == null || string.IsNullOrEmpty(pwd) || __instance.m_passwordDialog.gameObject.activeSelf)
                    return;
                if (s_attempt.Submit(s_serverId, pwd, PasswordRememberToggle.Checked) == PasswordAttempt.Outcome.Forget)
                    PasswordStore.Remove(s_serverId);
                s_serverId = null;
            }
        }

        /// <summary>On the client, the server's <c>RPC_PeerInfo</c> = connection accepted (status <c>Connected</c>).</summary>
        [HarmonyPatch(typeof(ZNet), "RPC_PeerInfo", typeof(ZRpc), typeof(ZPackage))]
        private static class PeerInfoPatch
        {
            private static void Postfix()
            {
                string server = s_attempt.Server;
                if (server == null || ZNet.GetConnectionStatus() != ZNet.ConnectionStatus.Connected)
                    return;
                if (s_attempt.Accepted(out string password) == PasswordAttempt.Outcome.Store)
                {
                    PasswordStore.Set(server, password);
                    Plugin.Log.LogInfo($"PasswordReveal: password accepted by {server}, remembered");
                }
            }
        }

        /// <summary>Connection error sent by the server; <c>ErrorPassword</c>: password refused.</summary>
        [HarmonyPatch(typeof(ZNet), "RPC_Error", typeof(ZRpc), typeof(int))]
        private static class ErrorPatch
        {
            private static void Postfix(int error)
            {
                string server = s_attempt.Server;
                if (server == null)
                    return;
                if (error != (int)ZNet.ConnectionStatus.ErrorPassword)
                {
                    s_attempt.Clear();
                    return;
                }
                if (s_attempt.Refused(PasswordStore.Get(server)) == PasswordAttempt.Outcome.Forget)
                {
                    PasswordStore.Remove(server);
                    Plugin.Log.LogInfo($"PasswordReveal: password refused by {server}, forgotten");
                }
                else
                    Plugin.Log.LogInfo($"PasswordReveal: password refused by {server} (nothing remembered to forget)");
            }
        }
    }
}
