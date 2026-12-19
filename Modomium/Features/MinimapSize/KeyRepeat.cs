using UnityEngine;

namespace Modomium.Features.MinimapSize
{
    /// <summary>
    /// Repeat of a held ZInput action: first step on GetButtonDown (responsiveness), then, as long as the key stays down
    /// and the condition is true, one step after an initial delay then at a fixed interval. A key already down when the
    /// condition becomes true does not repeat (a new press is needed).
    /// </summary>
    internal sealed class KeyRepeat
    {
        private const float InitialDelay = 0.4f;
        private const float Interval = 0.08f;

        private readonly string m_button;
        private float m_nextRepeat = float.PositiveInfinity;

        public KeyRepeat(string button)
        {
            m_button = button;
        }

        /// <summary>True on the frame of the initial press (GetButtonDown).</summary>
        public bool PressedThisFrame => ZInput.GetButtonDown(m_button);

        /// <summary>True if a step must run this frame. <paramref name="allowed"/> false resets the repeat.</summary>
        public bool Step(bool allowed)
        {
            if (!allowed || !ZInput.GetButton(m_button))
            {
                m_nextRepeat = float.PositiveInfinity;
                return false;
            }
            float now = Time.unscaledTime;
            if (ZInput.GetButtonDown(m_button))
            {
                m_nextRepeat = now + InitialDelay;
                return true;
            }
            if (now < m_nextRepeat)
                return false;
            m_nextRepeat = now + Interval;
            return true;
        }
    }
}
