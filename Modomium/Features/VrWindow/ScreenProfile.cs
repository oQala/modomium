using BepInEx.Configuration;
using Modomium.I18n;

namespace Modomium.Features.VrWindow
{
    /// <summary>
    /// Screen profile in force: "menu" (main menu and its "Loading" screen, startup, scene changes, the HUD's black
    /// screen in game: connection, death, sleep, teleport, logout) or "game". Each has its own screen distance, frame
    /// angle and world scale (<see cref="ProfileSetting"/>). Switched at once, in the frame the black screen appears or
    /// goes: during a session it no longer fades (<see cref="InstantLoadingScreenPatch"/>), and every switch between
    /// game and menu goes through it (scene changes happen behind it, without a HUD).
    /// </summary>
    internal static class ScreenProfile
    {
        /// <summary>Menu profile: main menu, no game HUD (startup, scene change), or the HUD's black screen shown.</summary>
        public static bool Menu
        {
            get
            {
                if (FejdStartup.instance != null)
                    return true;
                var hud = Hud.instance;
                if (hud == null || hud.m_loadingScreen == null)
                    return true;
                var screen = hud.m_loadingScreen;
                return screen.gameObject.activeInHierarchy && screen.alpha >= 0.5f;
            }
        }

        /// <summary>Profile name for logs and dumps.</summary>
        public static string Name(bool menu) => menu ? "menu" : "game";

        /// <summary>Profile name for on-screen notes, translated.</summary>
        public static string Label(bool menu)
            // i18n: name of the VR window settings profile in force, shown in brackets after a setting name, e.g. "Frame angle (game)": "menu" = main menu and loading screens, "game" = the rest
            => menu ? L.T("menu") : L.T("game");
    }

    /// <summary>
    /// Setting with two values, game and menu, adjustable live by a held key (live value held by
    /// <see cref="HeldValue"/>, written on release). Menu value ≤ 0: the game's (default of the menu settings added
    /// later, so that they start from the values already set in game).
    /// </summary>
    internal sealed class ProfileSetting
    {
        private readonly HeldValue m_held = new HeldValue();
        private readonly ConfigEntry<float> m_game, m_menu;

        public ProfileSetting(ConfigEntry<float> game, ConfigEntry<float> menu)
        {
            m_game = game;
            m_menu = menu;
        }

        /// <summary>An adjustment key is held.</summary>
        public bool Active => m_held.Active;

        /// <summary>Value of the <paramref name="menu"/> profile, held key included.</summary>
        public float Get(bool menu)
        {
            float game = m_held.Get(m_game);
            if (!menu)
                return game;
            float value = m_held.Get(m_menu);
            return value > 0f ? value : game;
        }

        public void Set(bool menu, float value) => m_held.Set(menu ? m_menu : m_game, value);

        public void Commit() => m_held.Commit();
    }
}
