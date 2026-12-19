using UnityEngine;

namespace Modomium.Features.VrWindow
{
    /// <summary>
    /// Eye pull-back limited by the scenery, as <c>GameCamera</c>'s collision does for the game camera: eyes pulled
    /// back behind it must not enter a wall, a rock, or go under the ground or the water (their near plane being
    /// counted from them, the scenery would be seen from inside). Sphere cast backwards on the layers that block the
    /// game camera (<c>m_blockCameraMask</c>), then visible ground (snow included, game margin × 1.6) and water level
    /// sampled along the pull-back. An obstacle brings the eyes closer at once; the pull-back comes back smoothly
    /// (avoids pumping when moving along trees and walls).
    /// </summary>
    internal sealed class PullBackLimit
    {
        private const float Radius = 0.3f, Margin = 0.2f, Clearance = 0.3f, RecoverSeconds = 0.35f;
        private const int GroundSamples = 8;

        private float m_current = -1f;

        /// <summary>Pull-back wanted and applied in the last frame (game metres).</summary>
        public double Wanted { get; private set; }
        public double Applied { get; private set; }

        /// <summary>Pull-back applied for a wanted pull-back <paramref name="wanted"/> behind <paramref name="camera"/>.</summary>
        public double Apply(Transform camera, double wanted)
        {
            Wanted = wanted;
            if (wanted <= 0.0)
            {
                m_current = -1f;
                return Applied = wanted;
            }
            float free = FreeDistance(camera.position, -camera.forward, (float)wanted);
            if (m_current < 0f || free <= m_current)
                m_current = free;
            else
                m_current = Mathf.Lerp(m_current, free, 1f - Mathf.Exp(-Time.unscaledDeltaTime / RecoverSeconds));
            if (free - m_current < 0.01f)
                m_current = free;
            return Applied = m_current;
        }

        private static float FreeDistance(Vector3 origin, Vector3 back, float wanted)
        {
            var game = GameCamera.instance;
            int mask = game != null ? game.m_blockCameraMask.value : Physics.DefaultRaycastLayers;
            float free = wanted;
            if (Physics.SphereCast(origin, Radius, back, out RaycastHit hit, wanted + Margin, mask, QueryTriggerInteraction.Ignore))
                free = Mathf.Max(0f, hit.distance - Margin);
            return GroundLimit(origin, back, free);
        }

        /// <summary>Last point of the pull-back still above the visible ground and the water.</summary>
        private static float GroundLimit(Vector3 origin, Vector3 back, float max)
        {
            var zones = ZoneSystem.instance;
            if (zones == null || max <= 0f)
                return max;
            for (int i = 1; i <= GroundSamples; i++)
            {
                float distance = max * i / GroundSamples;
                Vector3 point = origin + back * distance;
                if (Buried(zones, point))
                    return max * (i - 1) / GroundSamples;
            }
            return max;
        }

        private static bool Buried(ZoneSystem zones, Vector3 point)
        {
            float offset = zones.GetGroundOffset(point, out Heightmap.Biome _, out float ground);
            if (ground != 0f && point.y < ground + Mathf.Max(0f, offset) * 1.6f + Clearance)
                return true;
            return point.y < Floating.GetLiquidLevel(point, 1f, LiquidType.All) + Clearance;
        }
    }
}
