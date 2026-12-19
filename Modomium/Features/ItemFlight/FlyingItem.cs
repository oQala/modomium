using UnityEngine;

namespace Modomium.Features.ItemFlight
{
    /// <summary>
    /// An item in flight: a cubic Bezier whose first two points lie on the line chest → 50 cm above the target and the
    /// third at that height above the target (almost straight line that curves at the end to arrive from above),
    /// decreasing speed, slight vertical and lateral wobble that is zero at both ends, slow spin of the mesh (the root
    /// does not turn: the trail is emitted in world space), growing at departure and shrinking at arrival over
    /// <see cref="ScaleSeconds"/>. On arrival, the trail is detached and dies out by itself; on cancel, everything vanishes.
    /// </summary>
    internal sealed class FlyingItem : MonoBehaviour
    {
        private const float DiveHeight = 0.5f;
        private const int ArcSamples = 48;
        /// <summary>The item grows from nothing at departure, and shrinks until it vanishes at arrival, over this duration.</summary>
        private const float ScaleSeconds = 0.3f;

        private Vector3 m_p0, m_p1, m_p2, m_p3;
        /// <summary>Cumulative length of the curve at each sample, to move by constant distance.</summary>
        private readonly float[] m_arc = new float[ArcSamples + 1];
        private Vector3 m_side;
        private float m_duration, m_delay, m_elapsed, m_wobble, m_phase;
        private Vector3 m_spinAxis;
        private float m_spinSpeed;
        private Transform m_mesh;
        private Vector3 m_meshScale;
        private GameObject m_trail;
        private bool m_released;

        /// <summary>True while the craft that started this flight has not consumed its ingredients (cancellable).</summary>
        public bool FromCraft { get; set; }

        /// <summary><paramref name="phase"/> shifts the wobble: identical for several copies of the same ingredient,
        /// they follow exactly the same path, in a line.</summary>
        public void Setup(Vector3 from, Vector3 to, float duration, float delay, Transform mesh, GameObject trail, float phase)
        {
            if (!FlightLimits.IsFinite(from.x, from.y, from.z) || !FlightLimits.IsFinite(to.x, to.y, to.z)
                || !FlightLimits.EndsInTime(duration, delay))
            {
                Cancel();  // it would never end (NaN or infinite parameter)
                return;
            }
            float distance = Vector3.Distance(from, to);
            Vector3 dir = to - from;
            dir.y = 0f;
            dir = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward;
            Vector3 above = to + Vector3.up * DiveHeight;
            m_p0 = from;
            m_p1 = Vector3.Lerp(from, above, 0.75f);
            m_p2 = above;
            m_p3 = to;
            for (int i = 1; i <= ArcSamples; i++)
                m_arc[i] = m_arc[i - 1] + Vector3.Distance(Bezier((i - 1f) / ArcSamples), Bezier((float)i / ArcSamples));
            m_side = Vector3.Cross(dir, Vector3.up);
            m_wobble = Mathf.Clamp(distance * 0.01f, 0.05f, 0.25f);
            m_phase = phase;
            m_spinAxis = Random.onUnitSphere;
            m_spinSpeed = Random.Range(60f, 180f);
            m_duration = duration;
            m_delay = delay;
            m_mesh = mesh;
            m_meshScale = mesh != null ? mesh.localScale : Vector3.one;
            if (mesh != null) mesh.localScale = Vector3.zero;  // invisible until departure
            m_trail = trail;
            transform.position = from;
        }

        private void Update()
        {
            if (m_released) return;
            m_elapsed += Time.deltaTime;
            float t = (m_elapsed - m_delay) / m_duration;
            if (t < 0f) return;
            if (t >= 1f) { Release(); return; }
            transform.position = PositionAt(t);
            if (m_mesh != null)
            {
                m_mesh.Rotate(m_spinAxis, m_spinSpeed * Time.deltaTime, Space.World);
                float grow = t * m_duration / ScaleSeconds;
                float shrink = (1f - t) * m_duration / ScaleSeconds;
                m_mesh.localScale = m_meshScale * Mathf.Clamp01(Mathf.Min(grow, shrink));
            }
        }

        /// <summary>
        /// Distance travelled with ease-out (fast at departure, 30 % residual speed at arrival, no stalling), converted
        /// to a curve parameter through the length table, plus the wobble.
        /// </summary>
        private Vector3 PositionAt(float t)
        {
            float eased = 0.7f * (1f - (1f - t) * (1f - t)) + 0.3f * t;
            float s = ParameterAtDistance(eased * m_arc[ArcSamples]);
            Vector3 pos = Bezier(s);
            float envelope = Mathf.Sin(Mathf.PI * s);
            pos += Vector3.up * (m_wobble * envelope * Mathf.Sin(s * 6f * Mathf.PI + m_phase));
            pos += m_side * (m_wobble * 0.6f * envelope * Mathf.Sin(s * 4f * Mathf.PI + m_phase * 0.5f));
            return pos;
        }

        private Vector3 Bezier(float s)
        {
            float u = 1f - s;
            return u * u * u * m_p0 + 3f * u * u * s * m_p1 + 3f * u * s * s * m_p2 + s * s * s * m_p3;
        }

        private float ParameterAtDistance(float distance)
        {
            for (int i = 1; i <= ArcSamples; i++)
            {
                if (distance > m_arc[i]) continue;
                float segment = m_arc[i] - m_arc[i - 1];
                float within = segment > 0f ? (distance - m_arc[i - 1]) / segment : 0f;
                return (i - 1 + within) / ArcSamples;
            }
            return 1f;
        }

        /// <summary>Craft interrupted: item and trail vanish at once.</summary>
        public void Cancel()
        {
            if (m_released) return;
            m_released = true;
            Destroy(gameObject);
        }

        /// <summary>End of flight: the item vanishes, the trail lingers then destroys itself.</summary>
        public void Release()
        {
            if (m_released) return;
            m_released = true;
            if (m_trail != null)
            {
                m_trail.transform.SetParent(null, true);
                FlightVisuals.StopEmission(m_trail);
                ItemFlight.Linger(m_trail, ItemFlightConfig.TrailLinger.Value);
            }
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            ItemFlight.Forget(this);
        }
    }
}
