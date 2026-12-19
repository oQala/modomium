using BepInEx.Configuration;

namespace Modomium.Features.VrWindow
{
    /// <summary>
    /// Setting changed by a held key: the live value is kept here and written to the cfg only on release (not one
    /// file write per frame). The adjusted entry may change (game or menu distance): the previous one is then saved.
    /// </summary>
    internal sealed class HeldValue
    {
        private ConfigEntry<float> m_entry;
        private float m_live;

        public bool Active => m_entry != null;

        public float Get(ConfigEntry<float> entry) => entry == m_entry ? m_live : entry.Value;

        public void Set(ConfigEntry<float> entry, float value)
        {
            if (m_entry != null && m_entry != entry)
                Commit();
            m_entry = entry;
            m_live = value;
        }

        public void Commit()
        {
            if (m_entry != null)
                m_entry.Value = m_live;
            m_entry = null;
        }
    }
}
