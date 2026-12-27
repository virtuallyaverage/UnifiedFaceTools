using System.Text;
using UnifiedFaceTools.Core;
using UnityEditor;
using UnityEngine;

namespace UnifiedFaceTools.Editor
{
    /// <summary>
    /// Writes the plan for the selected avatar to the Console. It changes nothing.
    /// This is a stand-in until the inspector shows the plan.
    /// </summary>
    internal static class PlanLogMenu
    {
        const string MenuPath = "Tools/Unified Face Tools/Log Conversion Plan";

        [MenuItem(MenuPath, true)]
        static bool CanLog() => Selection.activeGameObject != null;

        [MenuItem(MenuPath)]
        static void Log()
        {
            var selected = Selection.activeGameObject;
            var settings = selected.GetComponentInParent<ArkitToUnifiedConverter>(true)
                           ?? selected.GetComponentInChildren<ArkitToUnifiedConverter>(true);
            if (settings == null)
            {
                Debug.LogWarning(AvatarConversion.LogPrefix + "Select an avatar that has an 'ARKit to Unified Expressions' component.");
                return;
            }

            var root = AvatarConversion.FindAvatarRoot(settings);
            var avatarPlan = AvatarConversion.Plan(root, settings);
            foreach (var problem in AvatarConversion.MeshListProblems(avatarPlan)) Debug.LogWarning(AvatarConversion.LogPrefix + problem, settings);
            var results = avatarPlan.Meshes;
            if (results.Count == 0)
            {
                Debug.Log(AvatarConversion.LogPrefix + $"'{root.name}' has no mesh with ARKit blendshapes to cut.", root);
                return;
            }

            foreach (var result in results)
            {
                var plan = result.Plan;
                var text = new StringBuilder();
                text.AppendLine(AvatarConversion.LogPrefix + $"Plan for '{result.Renderer.name}': {plan.CoveredCount} of {TrackingKeys.Count} keys covered, {plan.Generated.Count} blendshapes to add.");
                foreach (var key in plan.Keys)
                {
                    text.Append(key.Key).Append(": ").Append(key.Status);
                    if (key.Generated != null)
                    {
                        text.Append(" from '").Append(key.Generated.Source).Append('\'');
                        if (key.Generated.Side != FaceSide.Both) text.Append(", ").Append(key.Generated.Side).Append(" side");
                        if (key.Generated.Lip != LipHalf.Both) text.Append(", ").Append(key.Generated.Lip).Append(" lip");
                    }
                    else if (key.Output != null)
                    {
                        text.Append(" -> '").Append(key.Output).Append('\'');
                    }
                    if (key.Message != null) text.Append("  [").Append(key.Severity).Append("] ").Append(key.Message);
                    text.AppendLine();
                }
                Debug.Log(text.ToString(), result.Renderer);
            }
        }
    }
}
