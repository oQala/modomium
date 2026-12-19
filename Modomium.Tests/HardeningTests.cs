using System;
using Modomium.Features.ItemFlight;
using Modomium.Features.LoadingArt;
using Modomium.Features.Updater;

namespace Modomium.Tests
{
    /// <summary>
    /// Guards against bad input: update rollback (<see cref="UpdateFloor"/>), packets of flights
    /// (<see cref="FlightLimits"/>), entries of the artworks archive (<see cref="LoadingArtImages"/>).
    /// </summary>
    internal static class HardeningTests
    {
        private static int s_failures;

        public static int Run()
        {
            UpdateFloorTests();
            FlightLimitsTests();
            ArtworkEntryTests();
            Console.WriteLine(s_failures == 0 ? "Hardening: all tests pass" : $"Hardening: {s_failures} failure(s)");
            return s_failures;
        }

        private static void UpdateFloorTests()
        {
            const string previous = "C:\\Game\\BepInEx\\plugins\\Modomium\\Modomium.Core.previous.dll";
            const string installed = "/game/BepInEx/plugins/Modomium/Modomium.Core.dll";
            Expect("floor: normal core, running version", UpdateFloor.Of("1.2.0", "1.3.0", installed) == new Version(1, 2, 0));
            Expect("floor: previous core, failed version", UpdateFloor.Of("1.2.0", "1.3.0\n", previous) == new Version(1, 3, 0));
            Expect("floor: previous core, Linux path", UpdateFloor.Of("1.2.0", "1.3.0", "/g/Modomium.Core.previous.dll") == new Version(1, 3, 0));
            Expect("floor: previous core, older version.txt", UpdateFloor.Of("1.2.0", "1.1.0", previous) == new Version(1, 2, 0));
            Expect("floor: previous core, unreadable version.txt", UpdateFloor.Of("1.2.0", "?", previous) == new Version(1, 2, 0));
            Expect("floor: no version.txt", UpdateFloor.Of("1.2.0", null, previous) == new Version(1, 2, 0));
            Expect("floor: hot-installed core", UpdateFloor.Of("1.2.0", "1.3.0", "/p/update/Modomium.Core.dll") == new Version(1, 2, 0));
            Expect("floor: no core path", UpdateFloor.Of("1.2.0", "1.3.0", null) == new Version(1, 2, 0));
        }

        private static void FlightLimitsTests()
        {
            Expect("flight: finite point", FlightLimits.IsFinite(1f, -2f, 3f));
            Expect("flight: NaN point", !FlightLimits.IsFinite(1f, float.NaN, 3f));
            Expect("flight: infinite point", !FlightLimits.IsFinite(float.PositiveInfinity, 0f, 0f));
            Expect("flight: chest at 150 m", FlightLimits.WithinReach(150f, 10f, 0f));
            Expect("flight: chest too far", !FlightLimits.WithinReach(0f, 0f, FlightLimits.MaxDistance + 1f));
            Expect("flight: offset overflowing to infinity", !FlightLimits.WithinReach(3e38f, 3e38f, 0f));
            Expect("flight: entries kept", FlightLimits.EntriesToRead(12) == 12);
            Expect("flight: entries capped", FlightLimits.EntriesToRead(int.MaxValue) == FlightLimits.MaxEntries);
            Expect("flight: negative count", FlightLimits.EntriesToRead(-1) < 0);
            Expect("flight: normal duration", FlightLimits.EndsInTime(1.5f, 0.3f));
            Expect("flight: zero duration", !FlightLimits.EndsInTime(0f, 0f));
            Expect("flight: NaN duration", !FlightLimits.EndsInTime(float.NaN, 0f));
            Expect("flight: infinite duration", !FlightLimits.EndsInTime(float.PositiveInfinity, 0f));
            Expect("flight: infinite delay", !FlightLimits.EndsInTime(1f, float.PositiveInfinity));
        }

        private static void ArtworkEntryTests()
        {
            Expect("art: image in loading/", LoadingArtImages.EntryFileName("loading/Meadows 01.JPG") == "Meadows 01.JPG");
            Expect("art: image at the root", LoadingArtImages.EntryFileName("a.png") == "a.png");
            Expect("art: jpeg", LoadingArtImages.EntryFileName("x/y/z.jpeg") == "z.jpeg");
            Expect("art: flattened traversal", LoadingArtImages.EntryFileName("../../plugins/evil.png") == "evil.png");
            Expect("art: backslash path", LoadingArtImages.EntryFileName("..\\..\\evil.png") == "evil.png");
            Expect("art: DLL skipped", LoadingArtImages.EntryFileName("loading/evil.dll") == null);
            Expect("art: double extension skipped", LoadingArtImages.EntryFileName("evil.png.dll") == null);
            Expect("art: stream name skipped", LoadingArtImages.EntryFileName("evil.dll:x.png") == null);
            Expect("art: folder skipped", LoadingArtImages.EntryFileName("loading/") == null);
            Expect("art: hidden file skipped", LoadingArtImages.EntryFileName("loading/.png") == null);
            Expect("art: library reads png", LoadingArtImages.IsImage("B.PNG") && !LoadingArtImages.IsImage("readme.txt"));
        }

        private static void Expect(string label, bool ok)
        {
            if (ok)
                return;
            s_failures++;
            Console.WriteLine($"FAILED Hardening {label}");
        }
    }
}
