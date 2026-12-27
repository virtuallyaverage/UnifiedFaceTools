using System.Collections.Generic;
using System.Linq;
using UnifiedFaceTools.Core;
using UnityEngine;
using VRC.SDKBase;

namespace UnifiedFaceTools.Editor
{
    /// <summary>The result for one mesh of an avatar.</summary>
    internal sealed class MeshResult
    {
        public SkinnedMeshRenderer Renderer;
        public ConversionPlan Plan;
        public SideFrame Sides;
        public MeshGeometry Geometry;
        public bool FromCache;
    }

    /// <summary>The plan for an avatar: one result for each mesh, and the problems with the mesh list.</summary>
    internal sealed class AvatarPlan
    {
        public readonly List<MeshResult> Meshes = new List<MeshResult>();
        public readonly List<string> UnresolvedMeshes = new List<string>();
        public readonly List<string> AmbiguousMeshes = new List<string>();
        /// <summary>Meshes of the list that have no blendshapes.</summary>
        public readonly List<string> EmptyMeshes = new List<string>();
        /// <summary>
        /// Meshes that automatic mode left alone: they have ARKit names, but their left and right blendshapes
        /// do not move a left and a right side, so they are not a face. Name one in the mesh list to convert it.
        /// </summary>
        public readonly List<string> SkippedMeshes = new List<string>();
    }

    /// <summary>Applies the converter's settings to the meshes of one avatar.</summary>
    internal static class AvatarConversion
    {
        public const string LogPrefix = "[Unified Face Tools] ";

        /// <summary>The converter that the avatar uses, or null. Converters on EditorOnly objects are not used.</summary>
        public static ArkitToUnifiedConverter FindConverter(GameObject avatarRoot)
        {
            var converters = avatarRoot.GetComponentsInChildren<ArkitToUnifiedConverter>(true)
                .Where(c => !IsEditorOnly(c.transform, avatarRoot.transform))
                .ToList();
            if (converters.Count > 1)
            {
                Debug.LogWarning(LogPrefix + $"'{avatarRoot.name}' has {converters.Count} converter components. Only the first one is used.", converters[0]);
            }
            return converters.FirstOrDefault();
        }

        /// <summary>The avatar that a converter is part of: the object with the avatar descriptor, or else the topmost object.</summary>
        public static GameObject FindAvatarRoot(Component converter)
        {
            var descriptor = converter.GetComponentInParent<VRC_AvatarDescriptor>(true);
            return descriptor != null ? descriptor.gameObject : converter.transform.root.gameObject;
        }

        /// <summary>The plan for each mesh that the converter applies to. It reads names only and changes nothing.</summary>
        public static AvatarPlan Plan(GameObject avatarRoot, ArkitToUnifiedConverter settings)
        {
            var avatarPlan = new AvatarPlan();
            var descriptor = avatarRoot.GetComponent<VRC_AvatarDescriptor>();

            List<SkinnedMeshRenderer> renderers;
            var manual = settings.meshes.Any(m => !string.IsNullOrWhiteSpace(m));
            if (manual)
            {
                var targets = MeshTargets.Resolve(avatarRoot, settings.meshes);
                renderers = targets.Renderers;
                avatarPlan.UnresolvedMeshes.AddRange(targets.Unresolved);
                avatarPlan.AmbiguousMeshes.AddRange(targets.Ambiguous);
            }
            else
            {
                renderers = avatarRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true).ToList();
            }

            foreach (var renderer in renderers)
            {
                var mesh = renderer.sharedMesh;
                if (mesh == null || mesh.blendShapeCount == 0)
                {
                    if (manual) avatarPlan.EmptyMeshes.Add(renderer.name);
                    continue;
                }
                var options = MeshConversion.OptionsFrom(settings);
                // With nothing set by hand, the avatar's own data says which blendshape opens the mouth: its 'aa' viseme.
                // The blendshape can have any name.
                if (options.MouthOpenReferences.Count == 0) options.MouthOpenReferences.AddRange(MouthOpenFromDescriptor(descriptor, renderer));

                var plan = ConversionPlanner.Plan(MeshConversion.BlendshapeNames(mesh), options);
                // In automatic mode, only meshes that get something are of interest
                if (!manual && plan.Generated.Count == 0) continue;

                var geometry = MeshGeometry.FromRenderer(renderer, avatarRoot.transform);
                var sides = plan.NeedsSideSplit ? MeshConversion.ResolveSides(geometry, plan, settings) : SideFrame.Default;
                // A mesh with left and right blendshapes by name that do not move a left and a right side is not a face.
                // The debug panel of a face tracking template is one. In automatic mode it is left alone.
                if (!manual && plan.NeedsSideSplit && plan.SidePairs.Count > 0 && !sides.Detected)
                {
                    avatarPlan.SkippedMeshes.Add(renderer.name);
                    continue;
                }
                avatarPlan.Meshes.Add(new MeshResult { Renderer = renderer, Plan = plan, Sides = sides, Geometry = geometry });
            }
            return avatarPlan;
        }

        /// <summary>
        /// The blendshape that the avatar descriptor uses for the 'aa' viseme on this mesh, if lip sync uses blendshapes.
        /// It opens the mouth, and it is declared by the avatar's author, so no name has to match.
        /// </summary>
        static IEnumerable<string> MouthOpenFromDescriptor(VRC_AvatarDescriptor descriptor, SkinnedMeshRenderer renderer)
        {
            if (descriptor == null || descriptor.VisemeSkinnedMesh != renderer || descriptor.VisemeBlendShapes == null) yield break;
            if (descriptor.lipSync != VRC_AvatarDescriptor.LipSyncStyle.VisemeBlendShape
                && descriptor.lipSync != VRC_AvatarDescriptor.LipSyncStyle.VisemeBlendShapeFaceTracking) yield break;

            const int aa = (int)VRC_AvatarDescriptor.Viseme.aa;
            if (aa >= descriptor.VisemeBlendShapes.Length) yield break;
            var name = descriptor.VisemeBlendShapes[aa];
            if (!string.IsNullOrEmpty(name) && renderer.sharedMesh.GetBlendShapeIndex(name) >= 0) yield return name;
        }

        /// <summary>Problems with the mesh list, as text for the user. Empty when there are none.</summary>
        public static List<string> MeshListProblems(AvatarPlan plan)
        {
            var problems = new List<string>();
            foreach (var name in plan.UnresolvedMeshes) problems.Add($"The avatar has no mesh named '{name}'. It is not converted.");
            foreach (var name in plan.AmbiguousMeshes) problems.Add($"The avatar has more than one mesh named '{name}'. The first one is used. Give the path from the avatar root to pick one.");
            foreach (var name in plan.EmptyMeshes) problems.Add($"The mesh '{name}' has no blendshapes. It is not converted.");
            return problems;
        }

        /// <summary>
        /// Puts the generated meshes on the renderers of this avatar. Call it only on a copy of the avatar
        /// (the build copy or a preview copy): it changes which mesh each renderer uses.
        /// </summary>
        public static List<MeshResult> ApplyToCopy(GameObject avatarRoot)
        {
            var settings = FindConverter(avatarRoot);
            if (settings == null) return new List<MeshResult>();

            foreach (var unknown in MeshConversion.UnknownOverrideKeys(settings))
            {
                Debug.LogWarning(LogPrefix + $"An override names '{unknown}', which is not a tracking key. It has no effect.", settings);
            }

            var avatarPlan = Plan(avatarRoot, settings);
            foreach (var problem in MeshListProblems(avatarPlan)) Debug.LogWarning(LogPrefix + problem, settings);
            foreach (var skipped in avatarPlan.SkippedMeshes)
            {
                Debug.Log(LogPrefix + $"'{skipped}' is not converted: it has ARKit names, but it is not a face. Name it in the converter's mesh list to convert it.", settings);
            }

            var results = avatarPlan.Meshes;
            foreach (var result in results)
            {
                if (result.Plan.Generated.Count == 0) continue;

                var source = result.Renderer.sharedMesh;
                var plan = result.Plan;
                var geometry = result.Geometry;
                var generated = GeneratedMeshStore.GetOrCreate(source, MeshConversion.SettingsKey(plan, settings, geometry),
                    () => MeshConversion.Generate(geometry, plan, settings, out _), out result.FromCache);
                result.Renderer.sharedMesh = generated;

                Debug.Log(LogPrefix + $"'{result.Renderer.name}': {plan.Generated.Count} blendshapes added" +
                          (result.FromCache ? " (from cache). " : ". ") +
                          $"{plan.CoveredCount} of {TrackingKeys.Count} tracking keys have a blendshape.", result.Renderer);

                if (plan.NeedsSideSplit && !result.Sides.Detected && settings.leftDirection == LeftDirection.Automatic && !settings.overrideCenter)
                {
                    // Not a problem: the avatar's own left and right are known with no blendshape. It is said so that a wrong cut can be traced.
                    Debug.Log(LogPrefix + $"'{result.Renderer.name}' has no left and right blendshapes that show the face centre line. " +
                              "The avatar's own centre (X = 0 from the avatar root) is used. Set the centre in the converter if the face is not there.", settings);
                }

                foreach (var key in plan.Keys)
                {
                    if (key.Severity == PlanSeverity.Error) Debug.LogError(LogPrefix + $"'{result.Renderer.name}', {key.Key}: {key.Message}", settings);
                    else if (key.Severity == PlanSeverity.Warning) Debug.LogWarning(LogPrefix + $"'{result.Renderer.name}', {key.Key}: {key.Message}", settings);
                }
            }
            return results;
        }

        static bool IsEditorOnly(Transform transform, Transform root)
        {
            for (var current = transform; current != null; current = current.parent)
            {
                if (current.CompareTag("EditorOnly")) return true;
                if (current == root) break;
            }
            return false;
        }
    }
}
