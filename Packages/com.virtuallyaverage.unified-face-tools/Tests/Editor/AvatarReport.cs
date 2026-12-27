using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using UnifiedFaceTools.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDKBase;

namespace UnifiedFaceTools.Editor.Tests
{
    /// <summary>
    /// A development tool, not a test. It writes a text report about the avatars of a scene: their meshes and blendshapes,
    /// the face settings of the avatar descriptor, and the conversion plan. It changes and saves nothing.
    /// Run it with Unity in batch mode:
    ///   -executeMethod UnifiedFaceTools.Editor.Tests.AvatarReport.Run -reportScene "Assets/x.unity" -reportOut /tmp/report.md
    /// </summary>
    public static class AvatarReport
    {
        public static void Run()
        {
            var args = Environment.GetCommandLineArgs();
            string Arg(string name)
            {
                var index = Array.IndexOf(args, name);
                return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
            }

            var scenePath = Arg("-reportScene");
            var outPath = Arg("-reportOut");
            if (scenePath == null || outPath == null) throw new ArgumentException("Give -reportScene and -reportOut.");

            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            File.WriteAllText(outPath, Build(scenePath));
        }

        static string Build(string scenePath)
        {
            var text = new StringBuilder();
            text.AppendLine($"# Avatar report: {scenePath}");
            var avatars = Resources.FindObjectsOfTypeAll<VRC_AvatarDescriptor>()
                .Where(d => d.gameObject.scene.IsValid())
                .OrderBy(d => d.name).ToList();
            text.AppendLine($"Avatars in the scene: {avatars.Count}");

            foreach (var descriptor in avatars) Avatar(text, descriptor);
            return text.ToString();
        }

        static void Avatar(StringBuilder text, VRC_AvatarDescriptor descriptor)
        {
            var root = descriptor.gameObject;
            text.AppendLine();
            text.AppendLine($"## Avatar '{root.name}' (active: {root.activeInHierarchy})");

            // Components that are not Unity's own, by type
            var types = root.GetComponentsInChildren<Component>(true).Where(c => c != null)
                .Select(c => c.GetType()).Where(t => t.Namespace == null || !t.Namespace.StartsWith("UnityEngine"))
                .GroupBy(t => t.FullName).OrderBy(g => g.Key);
            text.AppendLine("Components: " + string.Join(", ", types.Select(g => $"{g.Key} x{g.Count()}")));
            var missing = root.GetComponentsInChildren<Component>(true).Count(c => c == null);
            text.AppendLine($"Missing scripts: {missing}");

            var faceObjects = root.GetComponentsInChildren<Transform>(true)
                .Where(t => t.name.IndexOf("face", StringComparison.OrdinalIgnoreCase) >= 0 || t.name.IndexOf("track", StringComparison.OrdinalIgnoreCase) >= 0
                            || t.name.IndexOf("FT", StringComparison.Ordinal) >= 0)
                .Select(t => Path(root.transform, t)).Take(30);
            text.AppendLine("Objects with 'face', 'track' or 'FT' in the name: " + string.Join(" | ", faceObjects));

            text.AppendLine();
            text.AppendLine("### Descriptor");
            text.AppendLine($"Lip sync: {descriptor.lipSync}; viseme mesh: {(descriptor.VisemeSkinnedMesh != null ? descriptor.VisemeSkinnedMesh.name : "none")}");
            if (descriptor.VisemeBlendShapes != null) text.AppendLine("Visemes: " + string.Join(", ", descriptor.VisemeBlendShapes));
            if (descriptor is VRCAvatarDescriptor avatar3)
            {
                text.AppendLine($"Eye look on: {avatar3.enableEyeLook}");
                var eyes = avatar3.customEyeLookSettings;
                text.AppendLine($"Eye bones: left {(eyes.leftEye != null ? eyes.leftEye.name : "none")}, right {(eyes.rightEye != null ? eyes.rightEye.name : "none")}");
                text.AppendLine($"Eyelid type: {eyes.eyelidType}; eyelid mesh: {(eyes.eyelidsSkinnedMesh != null ? eyes.eyelidsSkinnedMesh.name : "none")}");
                if (eyes.eyelidsSkinnedMesh != null && eyes.eyelidsSkinnedMesh.sharedMesh != null && eyes.eyelidsBlendshapes != null)
                {
                    var mesh = eyes.eyelidsSkinnedMesh.sharedMesh;
                    var labels = new[] { "blink", "looking up", "looking down" };
                    for (var i = 0; i < eyes.eyelidsBlendshapes.Length && i < labels.Length; i++)
                    {
                        var index = eyes.eyelidsBlendshapes[i];
                        text.AppendLine($"  {labels[i]}: {(index >= 0 && index < mesh.blendShapeCount ? mesh.GetBlendShapeName(index) : "none (" + index + ")")}");
                    }
                }
            }

            text.AppendLine();
            text.AppendLine("### Meshes");
            var renderers = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var renderer in renderers)
            {
                var mesh = renderer.sharedMesh;
                if (mesh == null) { text.AppendLine($"- {Path(root.transform, renderer.transform)}: no mesh"); continue; }
                text.AppendLine($"- {Path(root.transform, renderer.transform)}: mesh '{mesh.name}', {mesh.vertexCount} vertices, {mesh.blendShapeCount} blendshapes, " +
                                $"readable {mesh.isReadable}, asset '{AssetDatabase.GetAssetPath(mesh)}', active {renderer.gameObject.activeInHierarchy}");
            }

            foreach (var renderer in renderers)
            {
                var mesh = renderer.sharedMesh;
                if (mesh == null || mesh.blendShapeCount == 0) continue;
                var names = MeshConversion.BlendshapeNames(mesh);
                var arkit = names.Count(n => ArkitShapes.Contains(n));
                var arkitAnyCase = names.Count(n => ArkitShapes.Names.Any(a => string.Equals(a, n, StringComparison.OrdinalIgnoreCase)));
                var keys = names.Count(n => TrackingKeys.TryParse(n, out _));
                if (arkitAnyCase == 0 && keys == 0 && mesh.blendShapeCount < 20) continue;

                text.AppendLine();
                text.AppendLine($"### Blendshapes of '{renderer.name}' ({names.Length})");
                text.AppendLine($"ARKit names: {arkit} exact, {arkitAnyCase} with no regard to case. Tracking key names: {keys}.");
                var missingArkit = ArkitShapes.Names.Where(a => !names.Any(n => string.Equals(a, n, StringComparison.OrdinalIgnoreCase))).ToList();
                text.AppendLine($"ARKit shapes not on the mesh ({missingArkit.Count}): {string.Join(", ", missingArkit)}");
                text.AppendLine("All names, in order:");
                text.AppendLine(string.Join(" | ", names));
            }

            Plan(text, root);
        }

        static void Plan(StringBuilder text, GameObject root)
        {
            // Default settings, on an object that is not part of the avatar and is not saved
            var holder = new GameObject("Report converter") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var settings = holder.AddComponent<ArkitToUnifiedConverter>();
                var avatarPlan = AvatarConversion.Plan(root, settings);
                text.AppendLine();
                text.AppendLine($"### Conversion plan with default settings: {avatarPlan.Meshes.Count} mesh(es)");
                text.AppendLine($"Left alone in automatic mode (ARKit names, but not a face): {string.Join(", ", avatarPlan.SkippedMeshes)}");

                foreach (var result in avatarPlan.Meshes)
                {
                    var plan = result.Plan;
                    var source = result.Renderer.sharedMesh;
                    text.AppendLine();
                    text.AppendLine($"#### '{result.Renderer.name}': {plan.CoveredCount} of {TrackingKeys.Count} keys covered, {plan.Generated.Count} blendshapes to add");
                    text.AppendLine(string.Join(", ", Enum.GetValues(typeof(KeyStatus)).Cast<KeyStatus>().Select(s => $"{s}: {plan.Count(s)}")));
                    text.AppendLine($"Lip references: upper [{string.Join(", ", plan.Lips.Upper)}], lower [{string.Join(", ", plan.Lips.Lower)}], mouth open [{string.Join(", ", plan.Lips.MouthOpen)}]");
                    text.AppendLine($"Left/right pairs found: {plan.SidePairs.Count}");

                    var watch = Stopwatch.StartNew();
                    var generated = MeshConversion.Generate(result.Geometry, plan, settings, out var sides);
                    watch.Stop();
                    text.AppendLine($"Generation: {watch.Elapsed.TotalMilliseconds:0} ms for {source.vertexCount} vertices and {source.blendShapeCount} source blendshapes " +
                                    $"-> {generated.blendShapeCount} blendshapes");
                    text.AppendLine($"Sides: detected {sides.Detected}, axis to the avatar's right ({sides.AxisX:0.000}, {sides.AxisY:0.000}, {sides.AxisZ:0.000}), centre along the axis {sides.Center:0.000000}");
                    var bounds = source.bounds;
                    text.AppendLine($"Mesh bounds: centre {bounds.center}, size {bounds.size}");
                    Movement(text, source, generated, plan);
                    Evidence(text, root, result, settings);
                    UnityEngine.Object.DestroyImmediate(generated);

                    text.AppendLine("Keys:");
                    foreach (var key in plan.Keys)
                    {
                        var line = $"  {key.Key}: {key.Status}";
                        if (key.Generated != null) line += $" from '{key.Generated.Source}' ({key.Generated.Side}, {key.Generated.Lip})";
                        else if (key.Output != null) line += $" -> '{key.Output}'";
                        if (key.Message != null) line += $"  [{key.Severity}] {key.Message}";
                        text.AppendLine(line);
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(holder);
            }
        }

        /// <summary>
        /// How much the result depends on names. The cuts are made again with the weaker evidence that needs no standard name
        /// (the avatar's own left and right, and one mouth-open blendshape), and compared with the normal result.
        /// </summary>
        static void Evidence(StringBuilder text, GameObject root, MeshResult result, ArkitToUnifiedConverter settings)
        {
            var geometry = result.Geometry;
            var plan = result.Plan;
            text.AppendLine("Evidence that needs no standard name, against the normal result:");

            // Left/right: the avatar's own axes
            var normalSides = MeshConversion.ResolveSides(geometry, plan, settings);
            var plain = SideFrame.Default;
            var alongNormal = SplitMasks.Project(geometry.X, geometry.Y, geometry.Z, normalSides.AxisX, normalSides.AxisY, normalSides.AxisZ);
            var alongPlain = SplitMasks.Project(geometry.X, geometry.Y, geometry.Z, plain.AxisX, plain.AxisY, plain.AxisZ);
            var leftNormal = SplitMasks.SideWeights(alongNormal, normalSides, FaceSide.Left, settings.blendWidth);
            var leftPlain = SplitMasks.SideWeights(alongPlain, plain, FaceSide.Left, settings.blendWidth);
            text.AppendLine($"  Sides from blendshape pairs: axis ({normalSides.AxisX:0.000}, {normalSides.AxisY:0.000}, {normalSides.AxisZ:0.000}), centre {normalSides.Center * 1000f:0.00} mm. " +
                            "From the avatar alone: axis (1, 0, 0), centre 0 mm.");

            // Lips: only a mouth-open blendshape
            float[] lipsNormal = plan.Lips.Available ? MeshConversion.ResolveLips(geometry, plan) : null;
            float[] lipsOpen = null;
            if (plan.Lips.MouthOpen.Count > 0)
            {
                geometry.VerticalMovement(plan.Lips.MouthOpen, out _, out var down);
                lipsOpen = SplitMasks.UpperLipWeightsFromMouthOpen(geometry.Y, down);
            }
            if (plan.Lips.MouthOpen.Count > 0)
            {
                geometry.VerticalMovement(plan.Lips.MouthOpen, out var u, out var d);
                var moved = d.Where(v => v > d.Max() * 0.05f).OrderBy(v => v).ToList();
                float P(float q) => moved.Count == 0 ? 0f : moved[Mathf.Min(moved.Count - 1, (int)(moved.Count * q))];
                text.AppendLine($"  Mouth-open blendshape: largest down {d.Max() * 1000f:0.00} mm, largest up {u.Max() * 1000f:0.00} mm; " +
                                $"down movement of the {moved.Count} moved vertices: 25% {P(0.25f) * 1000f:0.00}, 50% {P(0.5f) * 1000f:0.00}, 75% {P(0.75f) * 1000f:0.00}, 90% {P(0.9f) * 1000f:0.00} mm");
                // How far the named lip references' own vertices go down in the mouth-open blendshape
                foreach (var (label, names) in new[] { ("upper lip reference", plan.Lips.Upper), ("lower lip reference", plan.Lips.Lower) })
                {
                    if (names.Count == 0) continue;
                    var reference = geometry.Movement(names);
                    var top = reference.Max();
                    var lip = Enumerable.Range(0, reference.Length).Where(i => reference[i] > top * 0.5f).ToList();
                    if (lip.Count == 0) continue;
                    text.AppendLine($"    on the {lip.Count} main vertices of the {label}: down {lip.Average(i => d[i]) * 1000f:0.00} mm, up {lip.Average(i => u[i]) * 1000f:0.00} mm on average");
                }
            }
            text.AppendLine($"  Lips: normal evidence is {(plan.Lips.HasBothLips ? "a blendshape for each lip" : plan.Lips.MouthOpen.Count > 0 ? "a mouth-open blendshape" : "none")}; " +
                            $"mouth-open blendshapes: [{string.Join(", ", plan.Lips.MouthOpen)}]");

            foreach (var group in plan.Generated.GroupBy(g => g.Source))
            {
                var movement = geometry.Movement(new[] { group.Key });
                var total = movement.Sum();
                if (total <= 0f) continue;
                var line = $"  {group.Key}:";
                if (group.Any(g => g.Side != FaceSide.Both))
                {
                    double difference = 0;
                    for (var i = 0; i < movement.Length; i++) difference += movement[i] * Mathf.Abs(leftNormal[i] - leftPlain[i]);
                    line += $" sides differ by {difference / total * 100:0.0}% of the movement;";
                }
                if (group.Any(g => g.Lip != LipHalf.Both) && lipsNormal != null && lipsOpen != null)
                {
                    double difference = 0, far = 0;
                    for (var i = 0; i < movement.Length; i++)
                    {
                        var d = Mathf.Abs(lipsNormal[i] - lipsOpen[i]);
                        difference += movement[i] * d;
                        if (d > 0.5f) far += movement[i];
                    }
                    double upperNormal = 0, upperOpen = 0;
                    for (var i = 0; i < movement.Length; i++)
                    {
                        upperNormal += movement[i] * lipsNormal[i];
                        upperOpen += movement[i] * lipsOpen[i];
                    }
                    line += $" lips differ by {difference / total * 100:0.0}% of the movement ({far / total * 100:0.0}% of it is on the other lip); " +
                            $"upper lip share: normal {upperNormal / total * 100:0}%, mouth-open {upperOpen / total * 100:0}%";
                }
                text.AppendLine(line);
            }
        }

        /// <summary>For each generated blendshape: how many vertices it moves and how far, against its source.</summary>
        static void Movement(StringBuilder text, Mesh source, Mesh generated, ConversionPlan plan)
        {
            text.AppendLine("Generated blendshapes (vertices that move more than 0.01 mm, largest movement in mm, part of the source's total movement):");
            var count = source.vertexCount;
            var deltas = new Vector3[count];
            var sourceDeltas = new Vector3[count];
            foreach (var shape in plan.Generated)
            {
                var index = generated.GetBlendShapeIndex(shape.Name);
                generated.GetBlendShapeFrameVertices(index, generated.GetBlendShapeFrameCount(index) - 1, deltas, null, null);
                var sourceIndex = source.GetBlendShapeIndex(shape.Source);
                source.GetBlendShapeFrameVertices(sourceIndex, source.GetBlendShapeFrameCount(sourceIndex) - 1, sourceDeltas, null, null);

                int moved = 0, sourceMoved = 0;
                float largest = 0f;
                double total = 0, sourceTotal = 0;
                for (var i = 0; i < count; i++)
                {
                    var m = deltas[i].magnitude;
                    var sm = sourceDeltas[i].magnitude;
                    if (m > 0.00001f) moved++;
                    if (sm > 0.00001f) sourceMoved++;
                    largest = Mathf.Max(largest, m);
                    total += m;
                    sourceTotal += sm;
                }
                text.AppendLine($"  {shape.Name}: {moved} of {sourceMoved} vertices, {largest * 1000f:0.00} mm, {(sourceTotal > 0 ? total / sourceTotal * 100 : 0):0}% of '{shape.Source}'");
            }
        }

        static string Path(Transform root, Transform transform)
        {
            var path = transform.name;
            for (var current = transform.parent; current != null && current != root; current = current.parent) path = current.name + "/" + path;
            return transform == root ? "(root)" : path;
        }
    }
}
