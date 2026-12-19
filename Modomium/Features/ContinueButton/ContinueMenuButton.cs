using System.Collections;
using Modomium.Features.AutoJoin;
using Modomium.I18n;
using Modomium.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Modomium.Features.ContinueButton
{
    /// <summary>
    /// "Continue: &lt;game&gt;" button cloned from the Start button of the main menu, placed just before it. Missing if
    /// no game is remembered. Server: AutoJoin path (remembered password submitted); local world: OnCharacterStart()
    /// (character selection + worlds panel, which restores the last world) then OnWorldStart() as soon as the vanilla
    /// Start button is interactable (its state is set by FejdStartup.Update).
    /// </summary>
    internal static class ContinueMenuButton
    {
        /// <summary>Name of the cloned GameObject: the only reliable key across a hot reload.</summary>
        public const string ButtonName = "ModomiumContinueButton";
        private const int MaxNameLength = 22;
        private const float StartTimeoutSeconds = 2f;

        /// <summary>Session shown by the button, kept to label it again when the language changes.</summary>
        private static LastSession s_session;

        /// <summary>Hot reload: the menu is already in the scene, its Start will not run again.</summary>
        public static void Install()
        {
            if (!ContinueButtonConfig.Enabled.Value)
                return;
            LastSession.RememberCurrent();
            if (FejdStartup.instance != null)
                AddToMainMenu(FejdStartup.instance);
        }

        /// <summary>Plugin unload: the button's listener points to the dying assembly.</summary>
        internal static void Unload()
        {
            L.Changed -= Relabel;
            s_session = null;
            if (FejdStartup.instance != null && FejdStartup.instance.m_menuList != null)
                MenuButtons.DestroyNamed(FejdStartup.instance.m_menuList.transform, ButtonName);
        }

        public static void AddToMainMenu(FejdStartup startup)
        {
            var startButton = FindStartButton(startup);
            if (startButton == null)
            {
                Plugin.Log.LogWarning("ContinueButton: Start button not found in FejdStartup.m_menuList");
                return;
            }
            MenuButtons.DestroyNamed(startButton.transform.parent, ButtonName);
            LastSession session = LastSession.Find();
            if (session == null)
            {
                Plugin.Log.LogInfo("ContinueButton: no game to continue, no button");
                return;
            }
            s_session = session;
            Clone(startButton, () => Continue(startup, session));
            L.Changed -= Relabel;
            L.Changed += Relabel;
        }

        /// <summary>The kind of game small and dimmed: icons of the game were tried and found less clear.</summary>
        private static string Label(LastSession session)
        {
            string name = session.Name.Length > MaxNameLength ? session.Name.Substring(0, MaxNameLength - 1) + "…" : session.Name;
            if (session.IsServer)
            {
                // i18n: main menu button that joins the last server again; {0} is the server name; keep the tags
                return L.T("Continue: <color=#E8D5A8>{0}</color> <size=65%><color=#FFFFFF99>server</color></size>", name);
            }
            // i18n: main menu button that starts the last local world again; {0} is the world name; keep the tags
            return L.T("Continue: <color=#E8D5A8>{0}</color> <size=65%><color=#FFFFFF99>local</color></size>", name);
        }

        private static void Continue(FejdStartup startup, LastSession session)
        {
            if (startup.m_profiles == null || startup.m_profileIndex < 0 || startup.m_profileIndex >= startup.m_profiles.Count)
            {
                Plugin.Log.LogInfo("ContinueButton: no character selected by default, vanilla menu");
                startup.OnStartGame();
                return;
            }
            if (session.IsServer)
            {
                AutoJoinPatch.Join(startup, startup.m_profileIndex, session.Server, "ContinueButton");
                return;
            }
            Plugin.Log.LogInfo($"ContinueButton: local world \"{session.Name}\", character "
                + $"{startup.m_profiles[startup.m_profileIndex].GetName()}");
            startup.m_instantStart = true;
            startup.OnCharacterStart();
            startup.StartCoroutine(StartWorldWhenReady(startup, session.World));
        }

        /// <summary>The worlds panel stays shown (vanilla path) if the restored world cannot be started.</summary>
        private static IEnumerator StartWorldWhenReady(FejdStartup startup, World world)
        {
            float deadline = Time.unscaledTime + StartTimeoutSeconds;
            while (Time.unscaledTime < deadline)
            {
                yield return null;
                if (startup.m_world == null || startup.m_world.m_name != world.m_name || !startup.m_startGamePanel.activeInHierarchy)
                    continue;
                if (startup.m_worldStart != null && startup.m_worldStart.interactable)
                {
                    startup.OnWorldStart();
                    Plugin.Log.LogInfo("ContinueButton: world started");
                    yield break;
                }
            }
            Plugin.Log.LogInfo("ContinueButton: the world cannot be started, worlds panel left open");
        }

        /// <summary>The button whose persistent listener (wired in the prefab) calls <c>OnStartGame</c>.</summary>
        private static Button FindStartButton(FejdStartup startup) => startup.m_menuList == null ? null
            : MenuButtons.FindByPersistentListener(startup.m_menuList.transform, nameof(FejdStartup.OnStartGame));

        private static void Clone(Button template, UnityEngine.Events.UnityAction onClick)
        {
            var button = Object.Instantiate(template, template.transform.parent);
            button.name = ButtonName;
            button.transform.SetSiblingIndex(template.transform.GetSiblingIndex());
            button.gameObject.SetActive(true);
            ClonedControls.NewOnClick(button).AddListener(onClick);
            if (button.GetComponentsInChildren<TMP_Text>(true).Length == 0)
                Plugin.Log.LogWarning($"ContinueButton: no TMP_Text in the \"{template.name}\" button, label not set");
            SetLabel(button.transform);
        }

        /// <summary>Language changed: labels the button again.</summary>
        private static void Relabel()
        {
            if (FejdStartup.instance == null || FejdStartup.instance.m_menuList == null)
                return;
            foreach (var t in FejdStartup.instance.m_menuList.GetComponentsInChildren<Transform>(true))
                if (t.name == ButtonName)
                    SetLabel(t);
        }

        /// <summary>
        /// The clone may carry the vanilla Start label in the Localization cache, which a re-localization would write
        /// back over ours: each text leaves the cache.
        /// </summary>
        private static void SetLabel(Transform button)
        {
            if (s_session == null)
                return;
            string label = Label(s_session);
            foreach (var text in button.GetComponentsInChildren<TMP_Text>(true))
            {
                text.text = label;
                if (Localization.instance != null)
                    Localization.instance.RemoveTextFromCache(text);
            }
        }
    }
}
