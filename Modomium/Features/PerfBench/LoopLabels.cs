using System.Collections.Generic;

namespace Modomium.Features.PerfBench
{
    /// <summary>
    /// Labels of the PlayerLoop intervals (<c>Phase.Subsystem</c>, type names of <c>UnityEngine.PlayerLoop</c>), their
    /// plain-language gloss and the notable intervals: wait for the previous present (render thread or GPU late), camera
    /// rendering. Pure logic.
    /// </summary>
    internal static class LoopLabels
    {
        public const string Wait = "TimeUpdate.WaitForLastPresentationAndUpdateTime";
        public const string Render = "PostLateUpdate.FinishFrameRendering";
        public const string BetweenFrames = "(between frames)";
        public const string AfterPrefix = "after ";

        private static readonly Dictionary<string, string> s_gloss = new Dictionary<string, string>
        {
            ["WaitForLastPresentationAndUpdateTime"] = "wait for the previous present (render thread or GPU)",
            ["ScriptRunBehaviourFixedUpdate"] = "FixedUpdate scripts (including MonoUpdaters, AI)",
            ["PhysicsFixedUpdate"] = "physics (simulation)",
            ["ScriptRunDelayedFixedFrameRate"] = "WaitForFixedUpdate coroutines",
            ["LegacyFixedAnimationUpdate"] = "Legacy animations (physics)",
            ["DirectorFixedUpdate"] = "Animator in physics mode",
            ["PhysicsUpdate"] = "physics: transform sync",
            ["ScriptRunBehaviourUpdate"] = "Update scripts",
            ["ScriptRunDelayedDynamicFrameRate"] = "coroutines (yield null, WaitForSeconds)",
            ["ScriptRunDelayedTasks"] = "deferred tasks (async)",
            ["DirectorUpdate"] = "Director (Timeline)",
            ["DirectorUpdateAnimationBegin"] = "animation (Animator): begin",
            ["DirectorUpdateAnimationEnd"] = "animation (Animator): end",
            ["LegacyAnimationUpdate"] = "Legacy animations",
            ["ParticleSystemBeginUpdateAll"] = "particles: simulation start",
            ["ParticleSystemEndUpdateAll"] = "particles: simulation end",
            ["ScriptRunBehaviourLateUpdate"] = "LateUpdate scripts",
            ["ConstraintManagerUpdate"] = "constraints",
            ["UpdateAllRenderers"] = "renderers: update",
            ["UpdateAllSkinnedMeshes"] = "mesh skinning",
            ["UpdateAudio"] = "audio",
            ["UpdateRectTransform"] = "UI: RectTransform",
            ["PlayerUpdateCanvases"] = "UI: canvas update (layout, rebuild)",
            ["PlayerEmitCanvasGeometry"] = "UI: canvas geometry",
            ["FinishFrameRendering"] = "camera rendering (culling, submit, image effects, overlay UI)",
            ["PresentAfterDraw"] = "present",
            ["TriggerEndOfFrameCallbacks"] = "WaitForEndOfFrame coroutines",
            ["UpdateInputManager"] = "input (legacy system)",
            ["NewInputUpdate"] = "input (Input System)",
            ["IMGUISendQueuedEvents"] = "IMGUI: events",
            ["UpdateCustomRenderTextures"] = "custom render textures",
            ["UpdateTextureStreamingManager"] = "texture streaming",
            ["UpdatePreloading"] = "asynchronous loading",
            ["ExecuteMainThreadJobs"] = "main thread jobs",
            ["UpdateStreamingManager"] = "streaming",
            ["RendererNotifyInvisible"] = "renderers: OnBecameInvisible",
            ["PresentBeforeUpdate"] = "present (before Update)",
            ["EndGraphicsJobsAfterScriptUpdate"] = "graphics jobs (after Update)",
            ["EndGraphicsJobsAfterScriptLateUpdate"] = "graphics jobs (after LateUpdate)",
            ["UpdateVideo"] = "video",
            ["MemoryFrameMaintenance"] = "memory maintenance",
            ["GraphicsWarmupPreloadedShaders"] = "shader warm-up",
        };

        /// <summary>Gloss of a <c>Phase.Subsystem</c> label, or an empty string.</summary>
        public static string Gloss(string label)
        {
            if (label == BetweenFrames) return "outside the PlayerLoop, between the end of a frame and the start of the next";
            if (label.StartsWith(AfterPrefix, System.StringComparison.Ordinal)) return "move to the next phase";
            int dot = label.IndexOf('.');
            string child = dot < 0 ? label : label.Substring(dot + 1);
            return s_gloss.TryGetValue(child, out var text) ? text : "";
        }

        /// <summary>Phase of a label (<c>TimeUpdate</c>, <c>Update</c>, etc.), or the whole label.</summary>
        public static string Phase(string label)
        {
            if (label.StartsWith(AfterPrefix, System.StringComparison.Ordinal)) return label.Substring(AfterPrefix.Length);
            int dot = label.IndexOf('.');
            return dot < 0 ? label : label.Substring(0, dot);
        }

        public static int IndexOf(IReadOnlyList<string> labels, string label)
        {
            for (int i = 0; i < labels.Count; i++)
                if (labels[i] == label) return i;
            return -1;
        }
    }
}
