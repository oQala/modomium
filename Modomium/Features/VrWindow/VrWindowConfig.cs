using BepInEx.Configuration;
using UnityEngine;

namespace Modomium.Features.VrWindow
{
    /// <summary>Settings of the "window on the world" VR mode (Windows game, Proton included, without VHVR, or with the
    /// launch option <c>-modomium-vrwindow</c> that neutralises VHVR). Read when a session starts (F8 twice to read them
    /// again after editing the file, or hot reload); <c>AutoStart</c> and the way the headset is detected at game launch. No <c>SettingLabel</c>: cfg only, not translated.</summary>
    internal static class VrWindowConfig
    {
        public static ConfigEntry<bool> AutoStart { get; private set; }
        public static ConfigEntry<KeyboardShortcut> ToggleKey { get; private set; }
        public static ConfigEntry<KeyboardShortcut> RecenterKey { get; private set; }
        public static ConfigEntry<float> FrameDistance { get; private set; }
        public static ConfigEntry<float> MenuFrameDistance { get; private set; }
        public static ConfigEntry<float> FrameHeight { get; private set; }
        public static ConfigEntry<float> FrameAngle { get; private set; }
        public static ConfigEntry<float> MenuFrameAngle { get; private set; }
        public static ConfigEntry<WindowFraming> Framing { get; private set; }
        public static ConfigEntry<float> WorldScale { get; private set; }
        public static ConfigEntry<float> MenuWorldScale { get; private set; }
        public static ConfigEntry<float> CharacterDistance { get; private set; }
        public static ConfigEntry<float> ReferenceCameraDistance { get; private set; }
        public static ConfigEntry<bool> ScaleFollowsZoom { get; private set; }
        public static ConfigEntry<KeyboardShortcut> FrameWiderKey { get; private set; }
        public static ConfigEntry<KeyboardShortcut> FrameNarrowerKey { get; private set; }
        public static ConfigEntry<KeyboardShortcut> ScreenFartherKey { get; private set; }
        public static ConfigEntry<KeyboardShortcut> ScreenCloserKey { get; private set; }
        public static ConfigEntry<KeyboardShortcut> WorldScaleUpKey { get; private set; }
        public static ConfigEntry<KeyboardShortcut> WorldScaleDownKey { get; private set; }
        public static ConfigEntry<KeyboardShortcut> FramingKey { get; private set; }
        public static ConfigEntry<KeyboardShortcut> FirstPersonViewKey { get; private set; }
        public static ConfigEntry<bool> EyeTaa { get; private set; }
        public static ConfigEntry<bool> EyeAoMatrixReprojection { get; private set; }
        public static ConfigEntry<float> MaxHeadOffset { get; private set; }
        public static ConfigEntry<int> EyeWidth { get; private set; }
        public static ConfigEntry<bool> CutDesktop { get; private set; }
        public static ConfigEntry<bool> FlipVertical { get; private set; }
        public static ConfigEntry<float> StatsInterval { get; private set; }
        public static ConfigEntry<bool> PaceOnHeadset { get; private set; }
        public static ConfigEntry<KeyboardShortcut> DumpKey { get; private set; }
        public static ConfigEntry<float> DumpAfterSeconds { get; private set; }
        public static ConfigEntry<string> EyeEffectsOff { get; private set; }
        public static ConfigEntry<KeyboardShortcut> TestAoKey { get; private set; }
        public static ConfigEntry<KeyboardShortcut> TestSunShaftsKey { get; private set; }
        public static ConfigEntry<KeyboardShortcut> TestPostKey { get; private set; }
        public static ConfigEntry<KeyboardShortcut> TestHeatKey { get; private set; }
        public static ConfigEntry<KeyboardShortcut> TestStatusKey { get; private set; }
        public static ConfigEntry<KeyboardShortcut> TestResetKey { get; private set; }
        public static ConfigEntry<EyeLayerMode> EyeLayer { get; private set; }
        public static ConfigEntry<KeyboardShortcut> EyeLayerKey { get; private set; }
        public static ConfigEntry<float> EyeShadowDistance { get; private set; }
        public static ConfigEntry<int> EyeShadowCascades { get; private set; }
        public static ConfigEntry<int> EyePointLightShadows { get; private set; }
        public static ConfigEntry<KeyboardShortcut> TestShadowsKey { get; private set; }
        public static ConfigEntry<KeyboardShortcut> TestAoReprojectionKey { get; private set; }

        public static void Bind(ConfigFile config)
        {
            const string s = "VrWindow";
            AutoStart = config.Bind(s, "AutoStart", true,
                "Windows game without VHVR: the VR window starts by itself when SteamVR runs with a headset turned on "
                + "(checked every 5 s, never launching SteamVR) and stops when the headset turns off or SteamVR closes. "
                + "Under Proton, SteamVR and the headset must be on before the game is launched.");
            ToggleKey = config.Bind(s, "ToggleKey", new KeyboardShortcut(KeyCode.F8),
                "Starts or stops the VR window (SteamVR must be running); with AutoStart, this choice holds until the "
                + "headset turns on or off.");
            RecenterKey = config.Bind(s, "RecenterKey", new KeyboardShortcut(KeyCode.F7),
                "Recenters: the frame moves back in front of the head, and the head at that spot sees the game's image.");
            BindFrame(config, s);
            BindScale(config, s);
            BindKeys(config, s);
            BindHeadset(config, s);
            BindEyeLayers(config, s);
            BindEyeShadows(config, s);
            BindDiagnostics(config, s);
            BindTestKeys(config, s);
            BindDisplayFixes(config, s);
        }

        /// <summary>Place and size of the frame, in game and in menus.</summary>
        private static void BindFrame(ConfigFile config, string s)
        {
            FrameDistance = config.Bind(s, "FrameDistance", 3f, new ConfigDescription(
                "Distance (m) of the frame in front of the head when recentering, in game (the frame's angle does not "
                + "change: it grows with the distance). In game: hold ScreenFartherKey / ScreenCloserKey.",
                new AcceptableValueRange<float>(0.5f, 10f)));
            MenuFrameDistance = config.Bind(s, "MenuFrameDistance", 3f, new ConfigDescription(
                "Like FrameDistance, in the main menu and on loading screens (startup, connection, death, sleep, "
                + "teleport; same keys).", new AcceptableValueRange<float>(0.5f, 10f)));
            FrameAngle = config.Bind(s, "FrameAngle", 65f, new ConfigDescription(
                "Angular width (°) of the frame seen from the recenter point, except with GameField framing. In game: "
                + "hold FrameWiderKey / FrameNarrowerKey.", new AcceptableValueRange<float>(20f, 140f)));
            MenuFrameAngle = config.Bind(s, "MenuFrameAngle", 0f, new ConfigDescription(
                "Like FrameAngle, in the main menu and on loading screens (same keys); 0 = the game's.",
                new AcceptableValueRange<float>(0f, 140f)));
            Framing = config.Bind(s, "Framing", WindowFraming.PullBack,
                "Framing: PullBack (true window of FrameAngle, eyes placed to see the character at CharacterDistance; "
                + "in menus, the game's field of view compressed into the frame), GameField (the frame takes the game's "
                + "whole field of view, ~98°, very large) or Compress (frame of FrameAngle, the game's field of view "
                + "compressed into it, depth stretched). In game: FramingKey.");
            FrameHeight = config.Bind(s, "FrameHeight", 0f, new ConfigDescription(
                "Height (m) of the frame's centre above the eyes, for a frame at 3 m (proportional to the frame's "
                + "distance).", new AcceptableValueRange<float>(-2f, 2f)));
        }

        /// <summary>Head tracking, eye resolution, desktop screen and pacing during a session.</summary>
        private static void BindHeadset(ConfigFile config, string s)
        {
            MaxHeadOffset = config.Bind(s, "MaxHeadOffset", 0.5f, new ConfigDescription(
                "The head is tracked up to this distance (m) from the recenter point, sideways, up and down, and backwards.",
                new AcceptableValueRange<float>(0f, 2f)));
            EyeWidth = config.Bind(s, "EyeWidth", 1920, new ConfigDescription(
                "Fallback only: the eyes' resolution follows live the game's \"3D resolution limit\" setting in the "
                + "Graphics menu (height of each eye's image, capped at the screen's; native = screen height; width "
                + "from the screen's proportions; lower = faster). This width (pixels) is only used if that setting "
                + "cannot be read.",
                new AcceptableValueRange<int>(640, 4096)));
            CutDesktop = config.Bind(s, "CutDesktop", true,
                "While the mode runs, the desktop screen no longer draws the world (black, HUD only): the graphics card "
                + "renders only the two eyes. Restored when the mode stops (F8).");
            PaceOnHeadset = config.Bind(s, "PaceOnHeadset", true,
                "OpenXR: the headset paces the game (vertical sync off, no frame rate limit, not even the menu's 60 "
                + "frames/s; restored on stop).");
        }

        /// <summary>Eye toggles on the numeric keypad (no game binding there, checked in <c>ZInput</c>; HotbarSlots may
        /// take one if set to). All saved (EyeEffectsOff, EyeLayer).</summary>
        private static void BindTestKeys(ConfigFile config, string s)
        {
            TestAoKey = config.Bind(s, "TestAoKey", new KeyboardShortcut(KeyCode.Keypad5),
                "Turns the ambient occlusion (soft shadows in corners) off or on in the eyes, saved in EyeEffectsOff "
                + "(AmplifyOcclusionEffect).");
            TestSunShaftsKey = config.Bind(s, "TestSunShaftsKey", new KeyboardShortcut(KeyCode.Keypad6),
                "Turns the sun shafts off or on in the eyes, saved in EyeEffectsOff (SunShafts).");
            TestPostKey = config.Bind(s, "TestPostKey", new KeyboardShortcut(KeyCode.Keypad7),
                "Turns the whole post-processing (fog, bloom, colours, FXAA) off or on in the eyes, saved in "
                + "EyeEffectsOff (PostProcessingBehaviour).");
            TestHeatKey = config.Bind(s, "TestHeatKey", new KeyboardShortcut(KeyCode.Keypad8),
                "Turns the heat distortion off or on in the eyes, saved in EyeEffectsOff (HeatDistortImageEffect).");
            TestStatusKey = config.Bind(s, "TestStatusKey", new KeyboardShortcut(KeyCode.Keypad9),
                "Shows the state of the eye toggles without changing anything.");
            TestResetKey = config.Bind(s, "TestResetKey", new KeyboardShortcut(KeyCode.Keypad0),
                "Turns the effects cut by the four keys above back on in the eyes.");
            // Keypad + and − avoided: common map zoom keys (MinimapSize uses them with Shift).
            EyeLayerKey = config.Bind(s, "EyeLayerKey", new KeyboardShortcut(KeyCode.KeypadDivide),
                "Toggles EyeLayer (Projection ↔ Quads), saved.");
            TestShadowsKey = config.Bind(s, "TestShadowsKey", new KeyboardShortcut(KeyCode.Keypad4),
                "Switches the eye shadows to the next preset (the game's → 80 m, 2 cascades, 1 shadowed light → 40 m, "
                + "1 cascade, no shadowed light → no shadows), saved in EyeShadowDistance, EyeShadowCascades and "
                + "EyePointLightShadows.");
            TestAoReprojectionKey = config.Bind(s, "TestAoReprojectionKey", new KeyboardShortcut(KeyCode.Keypad1),
                "Toggles EyeAoMatrixReprojection (smoothing of the ambient occlusion in the eyes), saved.");
        }

        /// <summary>Sending of the eyes to the headset (OpenXR backend), switchable live.</summary>
        private static void BindEyeLayers(ConfigFile config, string s)
        {
            EyeLayer = config.Bind(s, "EyeLayer", EyeLayerMode.Projection,
                "OpenXR: how both eyes are sent to the headset. Projection = one projection layer (the compositor shows "
                + "both eyes at once, each at the pose it was rendered from, and compensates head movements; eyes in "
                + "sync); Quads = one quad per eye in place of the frame, as a fallback if the projection displays "
                + "badly. In game: EyeLayerKey (keypad /).");
        }

        /// <summary>Lighter shadows in the eyes only (<see cref="EyeShadows"/>), read again every frame.</summary>
        private static void BindEyeShadows(ConfigFile config, string s)
        {
            EyeShadowDistance = config.Bind(s, "EyeShadowDistance", 0f, new ConfigDescription(
                "Distance (m) up to which shadows are drawn in the eyes, to relieve the CPU (the game: 80, 120 or 150 m "
                + "depending on shadow quality). 0 = the game's; −1 = no shadows in the eyes (sun and lights). The "
                + "desktop screen keeps the game's. In game: TestShadowsKey.",
                new AcceptableValueRange<float>(-1f, 500f)));
            EyeShadowCascades = config.Bind(s, "EyeShadowCascades", 0, new ConfigDescription(
                "Sun shadow cascades in the eyes (1, 2 or 4; fewer = fewer shadow renders, blurrier shadows in the "
                + "distance). 0 = the game's (2, 3 or 4 depending on shadow quality).",
                new AcceptableValueList<int>(0, 1, 2, 4)));
            EyePointLightShadows = config.Bind(s, "EyePointLightShadows", -1, new ConfigDescription(
                "Maximum number of lights (fires, torches, sconces…) casting a shadow in the eyes: the closest to the "
                + "camera keep theirs (each costs six shadow renders per eye). −1 = like the game; 0 = none.",
                new AcceptableValueRange<int>(-1, 16)));
        }

        private static void BindScale(ConfigFile config, string s)
        {
            WorldScale = config.Bind(s, "WorldScale", 2.4f, new ConfigDescription(
                "World scale (game m per real m, = eye spacing in the game / real spacing): 2.4 = world as a 1/2.4 "
                + "model (character about 0.75 m tall). Changes neither the screen distance nor the one at which the "
                + "character is seen (CharacterDistance): larger = smaller character, at the same spot. In game: hold "
                + "WorldScaleUpKey / WorldScaleDownKey.", new AcceptableValueRange<float>(0.25f, 20f)));
            MenuWorldScale = config.Bind(s, "MenuWorldScale", 0f, new ConfigDescription(
                "Like WorldScale, in the main menu and on loading screens (same keys); 0 = the game's.",
                new AcceptableValueRange<float>(0f, 20f)));
            CharacterDistance = config.Bind(s, "CharacterDistance", 3f, new ConfigDescription(
                "Distance (m) at which the character is seen when the game camera is at ReferenceCameraDistance "
                + "(PullBack framing). Independent of the world scale and of the screen distance.",
                new AcceptableValueRange<float>(0.5f, 20f)));
            ReferenceCameraDistance = config.Bind(s, "ReferenceCameraDistance", 4f, new ConfigDescription(
                "Camera–character distance (game m) at which the character is seen at CharacterDistance (4 = the "
                + "game's default zoom). The scale does not change with the mouse wheel: zooming out moves the "
                + "character away.",
                new AcceptableValueRange<float>(1f, 20f)));
            ScaleFollowsZoom = config.Bind(s, "ScaleFollowsZoom", false,
                "On: the world scale follows the mouse wheel (character always seen at CharacterDistance, the world "
                + "shrinks when zooming out). Off: fixed scale, zooming out moves the character away.");
        }

        /// <summary>Six adjustment keys with Shift: Page Up/Down are already taken by the game (chat scrolling,
        /// ScrollChatUp / ScrollChatDown), and all six share the same modifier.</summary>
        private static void BindKeys(ConfigFile config, string s)
        {
            FrameWiderKey = config.Bind(s, "FrameWiderKey", new KeyboardShortcut(KeyCode.PageUp, KeyCode.LeftShift),
                "Held: widens the frame's angle (FrameAngle, saved on release).");
            FrameNarrowerKey = config.Bind(s, "FrameNarrowerKey", new KeyboardShortcut(KeyCode.PageDown, KeyCode.LeftShift),
                "Held: narrows the frame's angle.");
            ScreenFartherKey = config.Bind(s, "ScreenFartherKey", new KeyboardShortcut(KeyCode.Home, KeyCode.LeftShift),
                "Held: moves the screen away, same angle (FrameDistance in game, MenuFrameDistance in the main menu and "
                + "on loading screens; likewise for the angle and the scale).");
            ScreenCloserKey = config.Bind(s, "ScreenCloserKey", new KeyboardShortcut(KeyCode.End, KeyCode.LeftShift),
                "Held: brings the screen closer.");
            WorldScaleUpKey = config.Bind(s, "WorldScaleUpKey", new KeyboardShortcut(KeyCode.Insert, KeyCode.LeftShift),
                "Held: increases the world scale (WorldScale): smaller world, smaller character at the same spot.");
            WorldScaleDownKey = config.Bind(s, "WorldScaleDownKey", new KeyboardShortcut(KeyCode.Delete, KeyCode.LeftShift),
                "Held: decreases the world scale: larger world.");
            FramingKey = config.Bind(s, "FramingKey", new KeyboardShortcut(KeyCode.F7, KeyCode.LeftShift),
                "Switches to the next framing (PullBack → GameField → Compress), saved.");
            FirstPersonViewKey = config.Bind(s, "FirstPersonViewKey", new KeyboardShortcut(KeyCode.F8, KeyCode.LeftShift),
                "In first-person view, switches between two placements of the eyes: A, the character's eyes are your "
                + "head, the screen in front of you; B, the character's eyes are on the screen plane. Not saved: A at "
                + "each launch.");
        }

        private static void BindDiagnostics(ConfigFile config, string s)
        {
            DumpKey = config.Bind(s, "DumpKey", new KeyboardShortcut(KeyCode.F7, KeyCode.LeftControl),
                "Diagnostics: dumps as PNG the images of both eyes, of their ambient occlusion, of the HUD and of the "
                + "game at the same moment, with a summary (BepInEx/vrwindow-dumps/<date>/). Also works without a "
                + "headset. Console command: modomium_vrdump.");
            DumpAfterSeconds = config.Bind(s, "DumpAfterSeconds", 0f, new ConfigDescription(
                "Diagnostics: automatic dump N seconds after the game is launched (0 = never).",
                new AcceptableValueRange<float>(0f, 3600f)));
            EyeEffectsOff = config.Bind(s, "EyeEffectsOff", "",
                "Diagnostics: image effects cut in the eyes only, separated by commas (e.g. DepthOfField, "
                + "AmplifyOcclusionEffect, SunShafts, PP.antialiasing, PP.fog, PP.bloom, PP.motionBlur…); value "
                + "reformatted on load, unknown name reported in the log and ignored. In game: console command "
                + "modomium_vrfx [key] (without argument: the list of effects present; none: all back on). Motion "
                + "blur (PP.motionBlur) is always cut in the eyes.");
            EyeTaa = config.Bind(s, "EyeTaa", false,
                "Keeps the game's temporal anti-aliasing (TAA) in the eyes. Off by default: FXAA instead (TAA relies on "
                + "motion vectors, wrong in the eyes: trails, flicker).");
            EyeAoMatrixReprojection = config.Bind(s, "EyeAoMatrixReprojection", true,
                "Ambient occlusion in the eyes: its smoothing from one image to the next follows the exact position of "
                + "each eye. Off: it follows the motion vectors as in the game, wrong in the eyes (occlusion that "
                + "crawls and differs from one eye to the other), for comparison. In game: TestAoReprojectionKey "
                + "(keypad 1).");
        }

        private static void BindDisplayFixes(ConfigFile config, string s)
        {
            FlipVertical = config.Bind(s, "FlipVertical", true,
                "Display fix: flips the images vertically (Direct3D); untick if the image is upside down.");
            StatsInterval = config.Bind(s, "StatsInterval", 30f, new ConfigDescription(
                "Summary in the log every N seconds (eye rendering time, head), 0 = none.",
                new AcceptableValueRange<float>(0f, 600f)));
        }
    }
}
