using Modomium.I18n;
using UnityEngine;

namespace Modomium.Features.SpiritCaller
{
    /// <summary>
    /// Dismisses the hovered summon with the sit key: the summoning animation alone, then the game's own dismissal
    /// (<c>Tameable.UnSummon</c>, understood by players without the mod).
    /// </summary>
    internal static class SpiritDismiss
    {
        private const string Key = "Sit", PadKey = "JoySit", Animation = "staff_summon";

        /// <summary>Networked prefabs of the game, seen and heard by everyone: the four summons have no effect of their own.</summary>
        private static readonly string[] s_effects = { "vfx_ghost_death", "sfx_staffspiritcaller_summon" };

        /// <summary>The animation's "Hit" event comes after 0.17 s; past this delay it is no longer expected.</summary>
        private const float HitTimeout = 1f;

        /// <summary>Delay before asking again for the same summon (its owner may be slow to answer, or gone).</summary>
        private const float RetryDelay = 3f;

        private static float s_hitDeadline;
        private static ZDOID s_lastDismissed;
        private static float s_lastDismissTime;

        /// <summary>Animation started, its "Hit" event still to come: no attack may start, it would receive that event.</summary>
        public static bool HitPending => Time.time < s_hitDeadline;

        /// <summary>Takes the "Hit" event of the dismissal animation. False: it belongs to a real attack.</summary>
        public static bool ConsumeHit()
        {
            if (!HitPending)
                return false;
            s_hitDeadline = 0f;
            return true;
        }

        /// <summary>
        /// Before the game reads its keys (<c>Player.Update</c>): on a summon of hers, the press is taken away, even when
        /// she is too busy to dismiss it, so that she never sits. Sitting already: the key stands her up, as in the game.
        /// </summary>
        public static void HandleKey(Player player)
        {
            if (!SpiritCallerConfig.Dismiss.Value || player.m_hovering == null || !KeyPressed(out string button)
                || !player.TakeInput() || Hud.InRadial() || (player.InEmote() && player.IsSitting()))
                return;
            Tameable summon = player.m_hovering.GetComponentInParent<Tameable>();
            if (summon == null || !SpiritSummons.StaffInHand(player) || !SpiritSummons.IsSummonOf(summon.m_nview, player))
                return;
            ZInput.ResetButtonStatus(button);
            if (!CanDismiss(summon))
                return;
            if (!player.IsAttached())
            {
                if (IsBusy(player))
                    return;
                PlayAnimation(player);
            }
            Dismiss(summon);
        }

        /// <summary>Same presses as the game's sitting: key down, or pad button released without the alternate one.</summary>
        private static bool KeyPressed(out string button)
        {
            button = ZInput.GetButtonDown(Key) ? Key : PadKey;
            return button == Key || (ZInput.GetButtonUp(PadKey) && !ZInput.GetButton("JoyAltKeys"));
        }

        /// <summary>The hint under the crosshair, in the format of the game's keys.</summary>
        public static string Hint(Tameable summon)
        {
            Player player = Player.m_localPlayer;
            if (!SpiritCallerConfig.Dismiss.Value || player == null || !SpiritSummons.IsSummonOf(summon.m_nview, player)
                || !SpiritSummons.StaffInHand(player) || !CanDismiss(summon))
                return "";
            // i18n: hover text of a creature you summoned with a staff, after the key, like the game's "[E] Pet": send the
            // creature away, it vanishes
            return Localization.instance.Localize("\n[<color=yellow><b>$KEY_Sit</b></color>] ") + L.T("Dismiss");
        }

        private static bool CanDismiss(Tameable summon) =>
            !summon.m_character.IsDead()
            && (summon.m_nview.GetZDO().m_uid != s_lastDismissed || Time.time - s_lastDismissTime > RetryDelay);

        /// <summary>Conditions of <c>Humanoid.StartAttack</c>, plus an attack started but not yet visible in the animator.</summary>
        private static bool IsBusy(Player player)
        {
            if (HitPending || player.InAttack() || player.InDodge() || !player.CanMove() || player.IsKnockedBack()
                || player.IsStaggering() || player.InMinorAction())
                return true;
            Attack attack = player.m_currentAttack;
            return attack != null && !attack.IsDone() && (attack.m_wasInAttack || attack.m_time < HitTimeout);
        }

        /// <summary>
        /// The trigger alone costs nothing (the attack pays, not the animation), but its "Hit" event goes to
        /// <c>m_currentAttack</c>, which still holds the last summoning after its end: cleared as <c>StartAttack</c> does,
        /// otherwise it would summon again for free.
        /// </summary>
        private static void PlayAnimation(Player player)
        {
            if (player.m_currentAttack != null)
            {
                player.m_currentAttack.Stop();
                player.m_previousAttack = player.m_currentAttack;
                player.m_currentAttack = null;
            }
            player.StopEmote();
            player.transform.rotation = player.GetLookYaw();
            player.m_body.rotation = player.transform.rotation;
            s_hitDeadline = Time.time + HitTimeout;
            player.m_zanim.SetTrigger(Animation);
        }

        private static void Dismiss(Tameable summon)
        {
            ZNetView view = summon.m_nview;
            ZDOID id = view.GetZDO().m_uid;
            if (id != s_lastDismissed)
                CreateEffects(summon.transform.position);
            s_lastDismissed = id;
            s_lastDismissTime = Time.time;
            // Only the owner destroys the creature: without one, nobody would.
            if (!view.HasOwner())
                view.ClaimOwnership();
            summon.UnSummon();
        }

        private static void CreateEffects(Vector3 position)
        {
            foreach (string name in s_effects)
            {
                GameObject prefab = ZNetScene.instance.GetPrefab(name);
                if (prefab != null)
                    Object.Instantiate(prefab, position, Quaternion.identity);
                else
                    Plugin.Log.LogWarning($"SpiritCaller: effect {name} not found");
            }
        }
    }
}
