using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.PostProcessing;
using Object = UnityEngine.Object;

namespace Modomium.Features.VrWindow
{
    /// <summary>
    /// Image effects of an eye camera, kept up to date every frame from those of the game camera: enabled state, public
    /// fields (occlusion tint per environment, etc.), PostProcessing models (copied profile, owned by the eye); the
    /// depth of field focus is computed here like <c>CameraEffects.UpdateDOF</c> (the game only updates it on its own
    /// camera, and not when the desktop screen is cut). Each effect can be turned off in the eyes only (option
    /// <c>EyeEffectsOff</c>, command <c>modomium_vrfx</c>): keys = component name (<c>DepthOfField</c>,
    /// <c>SunShafts</c>, <c>AmplifyOcclusionEffect</c>…) or <c>PP.</c> + PostProcessing model (<c>PP.antialiasing</c>
    /// = TAA or FXAA, <c>PP.fog</c>, <c>PP.bloom</c>, <c>PP.motionBlur</c>…).
    /// </summary>
    internal sealed class EyeEffects
    {
        private const string DepthOfField = "DepthOfField", FocalField = "focalLength";
        private static readonly Dictionary<Type, FieldInfo[]> s_fields = new Dictionary<Type, FieldInfo[]>();
        private static readonly FieldInfo[] s_models = ModelFields();

        private readonly List<KeyValuePair<Behaviour, Behaviour>> m_pairs = new List<KeyValuePair<Behaviour, Behaviour>>();
        private PostProcessingProfile m_sourceProfile, m_profile;
        private float m_focal = -1f;

        public void Add(Behaviour source, Behaviour clone)
        {
            m_pairs.Add(new KeyValuePair<Behaviour, Behaviour>(source, clone));
            if (clone is PostProcessingBehaviour post && post.profile != null)
            {
                m_sourceProfile = post.profile;
                m_profile = Object.Instantiate(m_sourceProfile);  // the eye's own cuts, without touching the game
                m_profile.name = m_sourceProfile.name + " (VrWindow eye)";
                post.profile = m_profile;
            }
        }

        /// <summary>Keys of all the effects present (for the command and the dump).</summary>
        public IEnumerable<string> Keys()
        {
            foreach (var pair in m_pairs)
                yield return pair.Value.GetType().Name;
            if (m_profile != null)
                foreach (var field in s_models)
                    yield return PostPrefix + field.Name;
        }

        /// <summary>Exact key (game's case) of the effect named <paramref name="key"/>, or null if no effect can have
        /// that name: <c>PP.</c> + PostProcessing model, otherwise the name of a loaded component type (check
        /// independent of the scene: the menu camera has no effects).</summary>
        public static string KnownKey(string key)
        {
            if (key.StartsWith(PostPrefix, StringComparison.OrdinalIgnoreCase))
            {
                foreach (var field in s_models)
                    if (string.Equals(field.Name, key.Substring(PostPrefix.Length), StringComparison.OrdinalIgnoreCase))
                        return PostPrefix + field.Name;
                return null;
            }
            return BehaviourNames().TryGetValue(key, out string name) ? name : null;
        }

        private const string PostPrefix = "PP.";
        private static Dictionary<string, string> s_behaviourNames;

        /// <summary>Names of the component types (<see cref="Behaviour"/>) of the loaded assemblies, read once.</summary>
        private static Dictionary<string, string> BehaviourNames()
        {
            if (s_behaviourNames != null)
                return s_behaviourNames;
            var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
                if (!assembly.IsDynamic)
                    foreach (var type in LoadableTypes(assembly))
                        if (type != null && typeof(Behaviour).IsAssignableFrom(type) && !names.ContainsKey(type.Name))
                            names[type.Name] = type.Name;
            return s_behaviourNames = names;
        }

        private static Type[] LoadableTypes(Assembly assembly)
        {
            try
            {
                return assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException e)
            {
                return e.Types;  // loadable types only (missing dependency for the others)
            }
        }

        /// <summary>Effects never carried over to the eyes: motion blur follows the camera's motion vectors, wrong in the
        /// eyes (massive radial blur in the still menu), and a blur that follows the mouse and
        /// not the head makes no sense in a headset.</summary>
        private const string AlwaysOffModel = "motionBlur";

        /// <param name="behind">Pull-back of the eye behind the game camera (game metres), added to the focus distance.</param>
        public void Sync(DesktopCut cut, ICollection<string> off, float behind)
        {
            SyncBehaviours(cut, off, behind);
            if (m_profile == null || m_sourceProfile == null)
                return;
            foreach (var field in s_models)
                if (field.GetValue(m_sourceProfile) is PostProcessingModel source && field.GetValue(m_profile) is PostProcessingModel model)
                    model.enabled = source.enabled && !off.Contains(PostPrefix + field.Name) && field.Name != AlwaysOffModel;
            SyncAntialiasing();
        }

        /// <summary>The game's TAA replaced by FXAA (unless <c>EyeTaa</c>): TAA reprojects its history through the motion
        /// vectors, wrong in the eyes as for motion blur (trails, flickering edges).</summary>
        private void SyncAntialiasing()
        {
            var wanted = VrWindowConfig.EyeTaa.Value ? m_sourceProfile.antialiasing.settings.method : AntialiasingModel.Method.Fxaa;
            var settings = m_profile.antialiasing.settings;
            if (settings.method == wanted)
                return;
            settings.method = wanted;
            m_profile.antialiasing.settings = settings;
        }

        private void SyncBehaviours(DesktopCut cut, ICollection<string> off, float behind)
        {
            foreach (var pair in m_pairs)
            {
                if (pair.Key == null || pair.Value == null)
                    continue;
                string key = pair.Value.GetType().Name;
                bool wanted = (cut != null ? cut.WantsEnabled(pair.Key) : pair.Key.enabled) && !off.Contains(key);
                if (pair.Value.enabled != wanted)
                    pair.Value.enabled = wanted;
                if (wanted && !(pair.Value is PostProcessingBehaviour))
                    CopyFields(pair.Key, pair.Value, key == DepthOfField);
                if (wanted && key == DepthOfField)
                    Focus(pair.Value, behind);
            }
        }

        private static void CopyFields(Behaviour from, Behaviour to, bool skipFocal)
        {
            foreach (var field in Fields(to.GetType()))
                if (!(skipFocal && field.Name == FocalField) && field.Name != SelfSetField)
                    field.SetValue(to, field.GetValue(from));
        }

        /// <summary>Setting that AmplifyOcclusionEffect corrects itself according to the rendering path (Camera →
        /// GBuffer in deferred): the game's, off in Forward because of the cut, would rebuild its buffers every frame.</summary>
        private const string SelfSetField = "PerPixelNormals";

        /// <summary>Public setting fields (no delegates, no read-only fields).</summary>
        private static FieldInfo[] Fields(Type type)
        {
            if (s_fields.TryGetValue(type, out var fields))
                return fields;
            var list = new List<FieldInfo>();
            foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public))
                if (!field.IsInitOnly && !typeof(Delegate).IsAssignableFrom(field.FieldType))
                    list.Add(field);
            return s_fields[type] = list.ToArray();
        }

        /// <summary>Depth of field focus, after <c>CameraEffects.UpdateDOF</c> (ray along the game camera's axis, the
        /// game's bounds, smoothing 0.2 per frame), plus the eye's pull-back: the sharp plane stays in place in the
        /// world (on the character).</summary>
        private void Focus(Behaviour dof, float behind)
        {
            var effects = CameraEffects.instance;
            var field = dof.GetType().GetField(FocalField);
            if (effects == null || field == null || !effects.m_dofAutoFocus)
                return;
            var t = effects.transform;
            float target = effects.m_dofMaxDistance;
            if (Physics.Raycast(t.position, t.forward, out var hit, effects.m_dofMaxDistance, effects.m_dofRayMask))
                target = hit.distance;
            if (effects.ControllingShip() && target < effects.m_dofMinDistanceShip)
                target = effects.m_dofMinDistanceShip;
            if (target < effects.m_dofMinDistance)
                target = effects.m_dofMinDistance;
            m_focal = m_focal < 0f ? target : Mathf.Lerp(m_focal, target, 0.2f);
            field.SetValue(dof, Mathf.Max(effects.m_dofMinDistance, m_focal + behind));
        }

        private static FieldInfo[] ModelFields()
        {
            var list = new List<FieldInfo>();
            foreach (var field in typeof(PostProcessingProfile).GetFields(BindingFlags.Instance | BindingFlags.Public))
                if (typeof(PostProcessingModel).IsAssignableFrom(field.FieldType))
                    list.Add(field);
            return list.ToArray();
        }

        /// <summary>State of each effect (game → eye) and settings useful for diagnosis.</summary>
        public void Describe(StringBuilder text)
        {
            foreach (var pair in m_pairs)
            {
                if (pair.Key == null || pair.Value == null)
                    continue;
                text.Append($"  {pair.Value.GetType().Name}: game {On(pair.Key.enabled)}, eye {On(pair.Value.enabled)}");
                if (pair.Value.GetType().Name == DepthOfField)
                    text.Append($", focus game {Field(pair.Key, FocalField)} / eye {Field(pair.Value, FocalField)}");
                text.AppendLine();
            }
            if (m_profile == null)
                return;
            foreach (var field in s_models)
                if (field.GetValue(m_sourceProfile) is PostProcessingModel source && field.GetValue(m_profile) is PostProcessingModel model)
                    text.AppendLine($"  PP.{field.Name}: game {On(source.enabled)}, eye {On(model.enabled)}{ModelDetail(model)}");
        }

        private static string ModelDetail(PostProcessingModel model)
        {
            if (model is AntialiasingModel aa)
                return $" ({aa.settings.method})";
            if (model is FogModel fog)
                return $" (excludeSkybox {fog.settings.excludeSkybox}, RenderSettings {RenderSettings.fogMode} density {RenderSettings.fogDensity})";
            return "";
        }

        private static string On(bool on) => on ? "on" : "off";

        private static string Field(Behaviour b, string name) => b.GetType().GetField(name)?.GetValue(b)?.ToString() ?? "?";

        public void Destroy()
        {
            foreach (var pair in m_pairs)
                ReleaseClone(pair.Key, pair.Value);
            if (m_profile != null)
                Object.Destroy(m_profile);
        }

        /// <summary>
        /// Resources these game effects create without ever releasing them (made to live as long as the game camera,
        /// decompiled 1.0.21): material of <c>HeatDistortImageEffect</c>, gradient texture and ComputeBuffer of
        /// <c>ShieldDomeImageEffect</c>; destroyed with the clone, otherwise each session or recreated camera leaked
        /// some. <c>ShieldGenerator.Awake</c> keeps in a static the first dome effect found, maybe this clone: its domes
        /// then go back to the game's effect (otherwise domes lost on the desktop and calls on a destroyed object).
        /// </summary>
        private static void ReleaseClone(Behaviour source, Behaviour clone)
        {
            if (clone is HeatDistortImageEffect heat && heat.m_material != null)
                Object.Destroy(heat.m_material);
            if (!(clone is ShieldDomeImageEffect dome))
                return;
            if (dome.m_gradientTex != null)
                Object.Destroy(dome.m_gradientTex);
            dome.m_shieldDomeBuffer?.Release();
            dome.m_shieldDomeBuffer = null;
            if (!ReferenceEquals(ShieldGenerator.m_shieldDomeEffect, dome))
                return;
            var game = source as ShieldDomeImageEffect;
            ShieldGenerator.m_shieldDomeEffect = game;
            if (game == null)
                return;
            foreach (var shield in dome.m_shieldDomeData)
                if (shield.Key != null)
                    game.SetShieldData(shield.Key, shield.Value.position, shield.Value.radius, shield.Value.fuelFactor, shield.Value.lastHitTime);
            Plugin.Log.LogInfo($"VrWindow: {dome.m_shieldDomeData.Count} shield domes given back to the game effect");
        }
    }
}
