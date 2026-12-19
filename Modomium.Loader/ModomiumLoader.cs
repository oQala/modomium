using System.IO;
using BepInEx;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Modomium.Loader
{
    /// <summary>
    /// The only plugin BepInEx sees: starts Modomium.Core.dll (<see cref="CoreInstance"/>) and hot-replaces it, always
    /// synchronously (old version fully unloaded before the new one starts), on the frame after the request:
    /// - update: the core calls <c>requestReload(path)</c> (Updater, from <c>update/</c>);
    /// - dev mode (file <see cref="DevMarker"/> put by <c>tools/deploy.sh --dev</c>): when the date of
    ///   Modomium.Core.dll changes (polled every second) or on F6.
    /// If the new version fails to start, the old one (bytes kept in memory) is started again; at launch, with nothing
    /// in memory, <see cref="PreviousCoreFile"/> if it is there.
    /// The core reads the result in the AppDomain (<see cref="CorePathKey"/>, <see cref="LastErrorKey"/>, strings).
    /// </summary>
    [BepInPlugin("oqala.modomium", "Modomium", "1.0.0")]
    public sealed class ModomiumLoader : BaseUnityPlugin
    {
        public const string CoreFile = "Modomium.Core.dll";
        /// <summary>Core that ran before the last update, dropped by the core's Updater (UpdateFloor.PreviousCoreFile).</summary>
        public const string PreviousCoreFile = "Modomium.Core.previous.dll";
        public const string DevMarker = "dev-reload";
        public const string CorePathKey = "Modomium.Loader.CorePath";
        public const string LastErrorKey = "Modomium.Loader.LastError";
        private const float DevPollSeconds = 1f;

        internal static ManualLogSource Log;

        private string m_folder;
        private CoreInstance m_current;
        private string m_pending;
        private float m_nextPoll;
        private System.DateTime m_devStamp;

        private string DefaultCorePath => Path.Combine(m_folder, CoreFile);

        private void Awake()
        {
            Log = Logger;
            m_folder = Path.GetDirectoryName(Info.Location);
            m_devStamp = WriteTime(DefaultCorePath);
            Reload(DefaultCorePath);
            if (m_current == null)
                StartPrevious();
        }

        /// <summary>
        /// Rollback at launch: the installed core cannot be read or started, and there is no version in memory to fall
        /// back on; the Updater kept the core that was running when it downloaded this one (<see cref="PreviousCoreFile"/>).
        /// </summary>
        private void StartPrevious()
        {
            string path = Path.Combine(m_folder, PreviousCoreFile);
            if (!File.Exists(path))
                return;
            Log.LogError($"{CoreFile} failed to start: starting the previous version kept by the updater ({path})");
            CoreAssembly previous;
            try { previous = CoreAssembly.Read(path); }
            catch (System.Exception e)
            {
                Log.LogError($"Cannot read {path}: {e.Message}");
                return;  // LastError keeps the failure of the installed core
            }
            StartCore(previous);
        }

        private void Update()
        {
            if (m_pending != null)
            {
                string path = m_pending;
                m_pending = null;
                Reload(path);
                return;
            }
            // Input System: KeyboardShortcut.IsDown (legacy input) sees nothing in Valheim 1.0
            bool key = Keyboard.current != null && Keyboard.current.f6Key.wasPressedThisFrame;
            if (!key && Time.unscaledTime < m_nextPoll)
                return;
            m_nextPoll = Time.unscaledTime + DevPollSeconds;
            if (!File.Exists(Path.Combine(m_folder, DevMarker)))
                return;
            System.DateTime stamp = WriteTime(DefaultCorePath);
            if (!key && stamp == m_devStamp)
                return;
            m_devStamp = stamp;
            Log.LogInfo("Dev mode: reloading Modomium.Core.dll");
            Reload(DefaultCorePath);
        }

        private void OnDestroy()
        {
            m_current?.Stop();
            m_current = null;
        }

        /// <summary>Called by the core (main thread): the reload happens on the next frame, outside its stack.</summary>
        private void RequestReload(string path)
        {
            m_pending = path;
        }

        private void Reload(string path)
        {
            System.AppDomain.CurrentDomain.SetData(LastErrorKey, "");
            CoreAssembly next;
            try { next = CoreAssembly.Read(path); }
            catch (System.Exception e)
            {
                Fail($"Cannot read {path}: {e.Message}");
                return;  // current version kept, nothing was unloaded
            }
            CoreAssembly previous = m_current?.Source;
            m_current?.Stop();
            m_current = null;
            if (StartCore(next) || previous == null)
                return;
            if (StartCore(previous))
                Log.LogWarning($"Previous version started again ({previous.Path})");
        }

        // Not "Start": Unity refuses a Start with parameters on a MonoBehaviour (error in the log)
        private bool StartCore(CoreAssembly source)
        {
            m_current = CoreInstance.Start(source, transform, RequestReload, out string error);
            if (m_current == null)
            {
                Fail($"Cannot load {source.Path}: {error}");
                return false;
            }
            System.AppDomain.CurrentDomain.SetData(CorePathKey, source.Path);
            return true;
        }

        private static void Fail(string error)
        {
            Log.LogError(error);
            System.AppDomain.CurrentDomain.SetData(LastErrorKey, error);
        }

        private static System.DateTime WriteTime(string path)
        {
            return File.Exists(path) ? File.GetLastWriteTimeUtc(path) : System.DateTime.MinValue;
        }
    }
}
