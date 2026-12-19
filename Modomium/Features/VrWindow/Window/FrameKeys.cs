using BepInEx.Configuration;
using Modomium.I18n;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Modomium.Features.VrWindow
{
    /// <summary>
    /// Live window settings, keys held down (continuous value, saved on release): frame angle, screen distance and world
    /// scale, each one separate for the game profile and the menu profile (main menu and loading screens,
    /// <see cref="ScreenProfile"/>); plus the framing and the place of the eyes in first-person view (test), and the
    /// eye toggles on the numeric keypad (<see cref="EyeTests"/>). Inert during text input. Values read by
    /// <see cref="WorldEyes"/> every frame (<see cref="Settings"/>); the value being set is shown at the top left.
    /// </summary>
    internal static class FrameKeys
    {
        /// <summary>Factors per second of held key (on the frame width for the angle).</summary>
        private const float WidthGrowth = 1.3f, DistanceGrowth = 1.25f, ScaleGrowth = 1.25f;
        private const float MinAngle = 20f, MaxAngle = 140f, MinDistance = 0.5f, MaxDistance = 10f, MinScale = 0.25f, MaxScale = 20f;
        /// <summary>Approximate height of the character (game metres), to state the scale plainly.</summary>
        private const float CharacterHeight = 1.8f;

        private static ProfileSetting s_angle, s_distance, s_scale;
        private static FirstPersonView s_firstPerson = FirstPersonView.HeadIsEyes;

        private static ProfileSetting Angle => s_angle ?? (s_angle = new ProfileSetting(VrWindowConfig.FrameAngle, VrWindowConfig.MenuFrameAngle));
        private static ProfileSetting Distance
            => s_distance ?? (s_distance = new ProfileSetting(VrWindowConfig.FrameDistance, VrWindowConfig.MenuFrameDistance));
        private static ProfileSetting Scale => s_scale ?? (s_scale = new ProfileSetting(VrWindowConfig.WorldScale, VrWindowConfig.MenuWorldScale));

        /// <summary>Profile set by the keys.</summary>
        private static bool InMenu => ScreenProfile.Menu;

        private static string ProfileName => ScreenProfile.Label(InMenu);

        /// <summary>A setting key is held down.</summary>
        public static bool Adjusting => Angle.Active || Distance.Active || Scale.Active;

        /// <summary>Frame settings of the profile in force, held key included.</summary>
        public static WindowSettings Settings()
        {
            bool menu = InMenu;
            double distance = Distance.Get(menu);
            return new WindowSettings(VrWindowConfig.Framing.Value, s_firstPerson, distance, Angle.Get(menu),
                VrWindowConfig.FrameHeight.Value * distance / 3.0, Scale.Get(menu), VrWindowConfig.CharacterDistance.Value,
                VrWindowConfig.ReferenceCameraDistance.Value, VrWindowConfig.ScaleFollowsZoom.Value);
        }

        public static void Update()
        {
            SettingNote.Tick();
            if (TextHasFocus())
            {
                Flush();
                return;
            }
            EyeTests.Update();
            if (VrWindowMode.IsPressed(VrWindowConfig.FramingKey.Value))
                NextFraming();
            if (VrWindowMode.IsPressed(VrWindowConfig.FirstPersonViewKey.Value))
                NextFirstPersonView();
            int angle = Direction(VrWindowConfig.FrameWiderKey.Value, VrWindowConfig.FrameNarrowerKey.Value);
            if (angle == 0) Angle.Commit();
            else ChangeAngle(angle);
            int distance = Direction(VrWindowConfig.ScreenFartherKey.Value, VrWindowConfig.ScreenCloserKey.Value);
            if (distance == 0) Distance.Commit();
            else ChangeDistance(distance);
            int scale = Direction(VrWindowConfig.WorldScaleUpKey.Value, VrWindowConfig.WorldScaleDownKey.Value);
            if (scale == 0) Scale.Commit();
            else ChangeScale(scale);
        }

        private static void ChangeAngle(int direction)
        {
            if (VrWindowConfig.Framing.Value == WindowFraming.GameField)
            {
                // i18n: VR window, note at the top left; {0} is a keyboard shortcut (e.g. Shift + F7)
                SettingNote.Show(L.T("Frame fitted to the game's field of view (GameField): fixed angle, {0} to change the framing",
                    VrWindowConfig.FramingKey.Value));
                return;
            }
            bool menu = InMenu;
            double width = WindowShot.WidthForAngle(Angle.Get(menu), 1.0) * Grow(WidthGrowth, direction);
            float angle = Mathf.Clamp((float)WindowShot.AngleOf(width, 1.0), MinAngle, MaxAngle);
            Angle.Set(menu, angle);
            double distance = Distance.Get(menu);
            // i18n: VR window, note at the top left while a key is held; {0} = settings profile ("game" or "menu")
            // i18n: {1} = horizontal angle of the frame seen from the head, {2} = frame width in metres, {3} = its distance in metres
            SettingNote.Show(L.T("Frame angle ({0}): {1:0}° ({2:0.00} m at {3:0.0#} m)", ProfileName, angle,
                WindowShot.WidthForAngle(angle, distance), distance));
        }

        private static void ChangeDistance(int direction)
        {
            bool menu = InMenu;
            float distance = Mathf.Clamp(Distance.Get(menu) * Grow(DistanceGrowth, direction), MinDistance, MaxDistance);
            Distance.Set(menu, distance);
            float angle = Angle.Get(menu);
            // i18n: VR window, note at the top left while a key is held; {0} = settings profile ("game" or "menu")
            // i18n: {1} = distance of the virtual screen in metres, {2} = frame width in metres, {3} = horizontal angle of the frame
            SettingNote.Show(L.T("Screen distance ({0}): {1:0.00} m (frame {2:0.00} m wide, {3:0}°)", ProfileName, distance,
                WindowShot.WidthForAngle(angle, distance), angle));
        }

        private static void ChangeScale(int direction)
        {
            bool menu = InMenu;
            float scale = Mathf.Clamp(Scale.Get(menu) * Grow(ScaleGrowth, direction), MinScale, MaxScale);
            Scale.Set(menu, scale);
            // i18n: VR window, note at the top left while a key is held; {0} = settings profile ("game" or "menu")
            // i18n: {1} = world scale factor, {2} = apparent height of the character in metres, {3} = distance it is seen at in metres
            SettingNote.Show(L.T("World scale ({0}): ×{1:0.00} (character about {2:0.00} m tall, seen at {3:0.#} m)",
                ProfileName, scale, CharacterHeight / scale, VrWindowConfig.CharacterDistance.Value));
        }

        private static float Grow(float perSecond, int direction) => Mathf.Pow(perSecond, direction * Time.unscaledDeltaTime);

        private static void NextFraming()
        {
            var next = (WindowFraming)(((int)VrWindowConfig.Framing.Value + 1) % 3);
            VrWindowConfig.Framing.Value = next;
            SettingNote.Show(FramingNote(next));
            Plugin.Log.LogInfo("VrWindow: framing " + next);
        }

        private static void NextFirstPersonView()
        {
            s_firstPerson = s_firstPerson == FirstPersonView.HeadIsEyes ? FirstPersonView.EyesOnScreen : FirstPersonView.HeadIsEyes;
            SettingNote.Show(Describe(s_firstPerson));
            Plugin.Log.LogInfo("VrWindow: first-person view " + s_firstPerson);
        }

        /// <summary>For logs and the dump (English).</summary>
        public static string Describe(WindowFraming framing)
        {
            switch (framing)
            {
                case WindowFraming.PullBack: return "true window, eyes placed according to the scale (PullBack)";
                case WindowFraming.GameField: return "frame fitted to the game's field of view (GameField)";
                default: return "fixed frame, compressed field of view (Compress)";
            }
        }

        /// <summary>Note shown when the framing changes.</summary>
        private static string FramingNote(WindowFraming framing)
        {
            switch (framing)
            {
                // i18n: VR window, note at the top left after a key press; the word in brackets is an option value, keep it as is
                case WindowFraming.PullBack: return L.T("Framing: true window, eyes placed according to the scale (PullBack)");
                // i18n: VR window, note at the top left after a key press; the word in brackets is an option value, keep it as is
                case WindowFraming.GameField: return L.T("Framing: frame fitted to the game's field of view (GameField)");
                // i18n: VR window, note at the top left after a key press; the word in brackets is an option value, keep it as is
                default: return L.T("Framing: fixed frame, compressed field of view (Compress)");
            }
        }

        /// <summary>Note shown when the first-person view placement changes.</summary>
        public static string Describe(FirstPersonView view) => view == FirstPersonView.HeadIsEyes
            // i18n: VR window, note at the top left after a key press; A and B name the two eye placements in first-person view
            ? L.T("First-person view: A, the character's eyes = your head, screen in front")
            // i18n: VR window, note at the top left after a key press; A and B name the two eye placements in first-person view
            : L.T("First-person view: B, the character's eyes on the screen plane");

        /// <summary>+1, −1 or 0 depending on the held key (with exactly its modifiers).</summary>
        private static int Direction(KeyboardShortcut up, KeyboardShortcut down) => (IsHeld(up) ? 1 : 0) - (IsHeld(down) ? 1 : 0);

        private static bool IsHeld(KeyboardShortcut shortcut)
            => shortcut.MainKey != KeyCode.None && ZInput.GetKey(shortcut.MainKey) && VrWindowMode.ModifiersMatch(shortcut);

        /// <summary>Chat, console, game text input or selected text field (password, adding a server…).</summary>
        private static bool TextHasFocus()
        {
            if ((Chat.instance != null && Chat.instance.HasFocus()) || Console.IsVisible() || TextInput.IsVisible())
                return true;
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected == null)
                return false;
            var field = selected.GetComponent<TMP_InputField>();
            if (field != null && field.isFocused)
                return true;
            var legacy = selected.GetComponent<UnityEngine.UI.InputField>();
            return legacy != null && legacy.isFocused;
        }

        /// <summary>Current values saved (forced release: text input, end of session).</summary>
        public static void Flush()
        {
            Angle.Commit();
            Distance.Commit();
            Scale.Commit();
        }

        /// <summary>End of session: values saved, note removed.</summary>
        public static void Stop()
        {
            Flush();
            SettingNote.Destroy();
        }
    }
}
