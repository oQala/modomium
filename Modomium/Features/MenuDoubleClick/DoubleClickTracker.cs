using System.Collections.Generic;
using UnityEngine;

namespace Modomium.Features.MenuDoubleClick
{
    /// <summary>
    /// Detects a double-click on the same entry: two clicks on the same key less than
    /// <see cref="MenuDoubleClickConfig.DoubleClickSeconds"/> apart. The click that completes a double-click resets the
    /// count (a third click does not count as a new double-click).
    /// </summary>
    internal sealed class DoubleClickTracker<T>
    {
        private bool m_hasLast;
        private T m_lastKey;
        private float m_lastTime;

        /// <summary>Records a click; true if it is the second of a double-click on <paramref name="key"/>.</summary>
        public bool Click(T key)
        {
            float now = Time.unscaledTime;
            bool isDouble = m_hasLast && EqualityComparer<T>.Default.Equals(m_lastKey, key)
                && now - m_lastTime <= MenuDoubleClickConfig.DoubleClickSeconds.Value;
            m_hasLast = !isDouble;
            m_lastKey = key;
            m_lastTime = now;
            return isDouble;
        }
    }
}
