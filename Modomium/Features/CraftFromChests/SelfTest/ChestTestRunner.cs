using System.Collections.Generic;
using Modomium.Features.CraftFromChests.Audit;
using UnityEngine;

namespace Modomium.Features.CraftFromChests.SelfTest
{
    /// <summary>
    /// Drives <c>modomium_chesttest</c> (component added to the host object for its duration): one step per frame, and
    /// everything is given back (<see cref="Stop"/>) at the end, on an error, if someone joins, the character dies or
    /// leaves, when the core unloads or when the host object is destroyed.
    /// </summary>
    internal sealed class ChestTestRunner : MonoBehaviour
    {
        private const float MaxSeconds = 60f;

        private Terminal m_terminal;
        private TestBench m_bench;
        private TestActions m_act;
        private ChestTestScenarios m_scenarios;
        private IEnumerator<object> m_steps;
        private float m_start;

        public void Begin(Terminal terminal, TestItems items)
        {
            m_terminal = terminal;
            m_start = Time.realtimeSinceStartup;
            m_bench = new TestBench(Player.m_localPlayer, items);
            m_act = new TestActions(m_bench);
            m_scenarios = new ChestTestScenarios(m_bench, m_act, Say);
            m_steps = m_scenarios.Steps().GetEnumerator();
            ChestAudit.SelfTest(null);
            Say("started, stay still and touch nothing (run the command again to cancel)");
        }

        private void Update()
        {
            if (m_bench == null) return;
            try
            {
                string fatal = Fatal();
                if (fatal != null)
                {
                    Stop(fatal);
                    return;
                }
                if (m_bench.Chests.Count == 0) m_bench.Build();
                else if (!m_steps.MoveNext()) Stop(null);
            }
            catch (TestSetupException e)
            {
                Stop(e.Message);
            }
            catch (System.Exception e)
            {
                Plugin.Log.LogError($"ChestTest: {e}");
                Stop("error: " + e.Message);
            }
        }

        private string Fatal()
        {
            Player player = Player.m_localPlayer;
            if (player == null || player != m_bench.Player) return "left the game";
            if (player.IsDead()) return "character dead";
            if (!ChestTestCommand.IsAlone()) return "someone is joining";
            if (InventoryGui.IsVisible()) return "inventory opened";
            return Time.realtimeSinceStartup - m_start > MaxSeconds ? $"not finished after {MaxSeconds} s" : null;
        }

        /// <summary>Gives everything back, then the verdict; <paramref name="reason"/>: why it stops early, null at its normal end. Idempotent.</summary>
        public void Stop(string reason)
        {
            TestBench bench = m_bench;
            if (bench == null) return;
            m_bench = null;
            bool restored = false;
            try { restored = bench.Dispose(); }
            catch (System.Exception e) { Plugin.Log.LogError($"ChestTest: cleanup: {e}"); }
            m_act.Dispose();
            string verdict = Verdict(reason, restored);
            Say("not covered: the real network (ownership and contents travelling between two games)");
            Say(verdict);
            ChestAudit.SelfTest(verdict);
            ChestTestCommand.Finished(this);
            if (this != null) Destroy(this);
        }

        private string Verdict(string reason, bool restored)
        {
            string inventory = restored ? "" : "; the inventory is NOT as it was at the start (something picked up or used meanwhile?)";
            if (reason != null) return $"INCOMPLETE: {reason}{inventory}";
            if (!m_scenarios.ControlSeen) return "FAIL: the test is invalid, it does not detect the defect it looks for" + inventory;
            string seconds = $"{Time.realtimeSinceStartup - m_start:0} s";
            return m_scenarios.Failed == 0 && restored
                ? $"PASS: {m_scenarios.Scenarios} scenarios, {seconds}"
                : $"FAIL: {m_scenarios.Failed} of {m_scenarios.Scenarios} scenarios wrong, {seconds}{inventory}";
        }

        private void Say(string text)
        {
            text = "Modomium chest test: " + text;
            Plugin.Log.LogInfo(text);
            if (m_terminal != null) m_terminal.AddString(text);
        }

        private void OnDestroy() => Stop("host object destroyed");
    }
}
