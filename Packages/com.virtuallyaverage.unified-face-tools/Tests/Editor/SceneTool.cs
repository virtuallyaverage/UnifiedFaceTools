using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnifiedFaceTools.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDKBase;
using VRC.SDKBase.Editor.BuildPipeline;

namespace UnifiedFaceTools.Editor.Tests
{
    /// <summary>
    /// Development tools, not tests, for work on a real avatar in batch mode.
    ///
    /// Swap: makes a copy of a scene where one avatar has an object removed and a prefab added, and gets a converter.
    ///   -executeMethod UnifiedFaceTools.Editor.Tests.SceneTool.Swap -toolScene "Assets/a.unity" -toolOut "Assets/b.unity"
    ///     -toolAvatar "Name" -toolRemove "Object to remove" -toolPrefab "Packages/x/Prefab.prefab"
    ///
    /// BuildCheck: runs the SDK's build steps on a copy of an avatar, as an upload does, and writes what happened.
    ///   -executeMethod UnifiedFaceTools.Editor.Tests.SceneTool.BuildCheck -toolScene "Assets/b.unity" -toolAvatar "Name" -toolOut /tmp/build.md
    ///     [-toolMove]   also does the build with the avatar moved, turned, scaled and put under a parent object
    /// The scene is not saved by BuildCheck.
    /// </summary>
    public static class SceneTool
    {
        static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            var index = Array.IndexOf(args, name);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        }

        static bool Flag(string name) => Environment.GetCommandLineArgs().Contains(name);

        static VRC_AvatarDescriptor FindAvatar(string name)
        {
            var avatar = Resources.FindObjectsOfTypeAll<VRC_AvatarDescriptor>()
                .Where(d => d.gameObject.scene.IsValid())
                .FirstOrDefault(d => name == null || d.name == name);
            if (avatar == null) throw new ArgumentException($"No avatar '{name}' in the scene.");
            return avatar;
        }

        public static void Swap()
        {
            var scene = EditorSceneManager.OpenScene(Arg("-toolScene"), OpenSceneMode.Single);
            var root = FindAvatar(Arg("-toolAvatar")).gameObject;

            var removeName = Arg("-toolRemove");
            if (removeName != null)
            {
                var remove = root.transform.Find(removeName);
                if (remove == null) throw new ArgumentException($"'{root.name}' has no object '{removeName}'.");
                UnityEngine.Object.DestroyImmediate(remove.gameObject);
            }

            var prefabPath = Arg("-toolPrefab");
            if (prefabPath != null)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                if (prefab == null) throw new ArgumentException($"No prefab at '{prefabPath}'.");
                PrefabUtility.InstantiatePrefab(prefab, root.transform);
            }

            if (root.GetComponentInChildren<ArkitToUnifiedConverter>(true) == null)
            {
                var tool = new GameObject("Unified Face Tools");
                tool.transform.SetParent(root.transform, false);
                tool.AddComponent<ArkitToUnifiedConverter>();
            }

            var outPath = Arg("-toolOut");
            Directory.CreateDirectory(Path.GetDirectoryName(outPath));
            AssetDatabase.Refresh();
            if (!EditorSceneManager.SaveScene(scene, outPath, true)) throw new InvalidOperationException($"The scene was not saved to '{outPath}'.");
        }

        public static void BuildCheck()
        {
            EditorSceneManager.OpenScene(Arg("-toolScene"), OpenSceneMode.Single);
            var original = FindAvatar(Arg("-toolAvatar")).gameObject;
            var text = new StringBuilder();
            text.AppendLine($"# Build check: '{original.name}' in {Arg("-toolScene")}");

            var first = Build(text, original, "as it is in the scene");
            if (Flag("-toolMove"))
            {
                // What users do with avatars in a scene: put them somewhere else, turn them, scale them, group them
                var parent = new GameObject("Group");
                parent.transform.SetPositionAndRotation(new Vector3(3.5f, 0.25f, -7f), Quaternion.Euler(0f, 137f, 0f));
                parent.transform.localScale = new Vector3(1.3f, 1.3f, 1.3f);
                original.transform.SetParent(parent.transform, true);
                original.transform.localPosition += new Vector3(-1.2f, 0f, 2f);
                original.transform.localRotation = Quaternion.Euler(0f, -52f, 0f) * original.transform.localRotation;
                original.transform.localScale *= 0.8f;

                var moved = Build(text, original, "moved, turned, scaled and under a parent object");
                text.AppendLine();
                text.AppendLine("## Moved against not moved");
                text.AppendLine($"Same face tracking rows: {first.Rows.SequenceEqual(moved.Rows)}");
                text.AppendLine($"Same generated blendshape movement: {SameMovement(first, moved, out var worst)} (largest difference {worst * 1000f:0.0000} mm)");
                text.AppendLine($"Same number of errors: {first.Errors == moved.Errors} ({first.Errors} and {moved.Errors})");
            }

            File.WriteAllText(Arg("-toolOut"), text.ToString());
        }

        sealed class BuildResult
        {
            public List<string> Rows = new List<string>();
            public Dictionary<string, Vector3[]> Movement = new Dictionary<string, Vector3[]>();
            public int Errors;
        }

        static BuildResult Build(StringBuilder text, GameObject original, string label)
        {
            var result = new BuildResult();
            text.AppendLine();
            text.AppendLine($"## Build with the avatar {label}");
            text.AppendLine($"Avatar position {original.transform.position}, rotation {original.transform.eulerAngles}, scale {original.transform.lossyScale}");

            var messages = new List<(LogType Type, string Text)>();
            Application.LogCallback capture = (message, stack, type) => messages.Add((type, message));

            var copy = UnityEngine.Object.Instantiate(original, original.transform.parent);
            copy.name = original.name + "(Clone)";
            var succeeded = false;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Application.logMessageReceived += capture;
            try
            {
                succeeded = VRCBuildPipelineCallbacks.OnPreprocessAvatar(copy);
            }
            catch (Exception e)
            {
                messages.Add((LogType.Exception, e.ToString()));
            }
            finally
            {
                Application.logMessageReceived -= capture;
            }
            watch.Stop();

            result.Errors = messages.Count(m => m.Type == LogType.Error || m.Type == LogType.Exception || m.Type == LogType.Assert);
            text.AppendLine($"Build steps succeeded: {succeeded}, in {watch.Elapsed.TotalSeconds:0.0} s. Errors: {result.Errors}, warnings: {messages.Count(m => m.Type == LogType.Warning)}");
            foreach (var m in messages.Where(m => m.Type != LogType.Log).GroupBy(m => m.Type + ": " + Short(m.Text)).Take(40))
            {
                text.AppendLine($"- {m.Key}{(m.Count() > 1 ? $"  (x{m.Count()})" : "")}");
            }
            text.AppendLine("Our messages:");
            foreach (var m in messages.Where(m => m.Text.StartsWith(AvatarConversion.LogPrefix))) text.AppendLine($"- {m.Type}: {Short(m.Text)}");

            // Find the copy again: a build tool can replace the object
            var descriptor = copy != null ? copy.GetComponent<VRCAvatarDescriptor>() : null;
            if (descriptor == null)
            {
                text.AppendLine("The copy has no avatar descriptor after the build.");
                return result;
            }

            text.AppendLine();
            text.AppendLine($"Face tracking on: {descriptor.enableFaceTracking}, all keys: {descriptor.useAllTrackingKeys}, lip sync: {descriptor.lipSync}, " +
                            $"eyelids: {descriptor.customEyeLookSettings.eyelidType}");
            var meshes = descriptor.faceTrackingMeshes ?? new List<SkinnedMeshRenderer>();
            text.AppendLine("Face tracking meshes: " + string.Join(", ", meshes.Where(m => m != null).Select(m => $"{m.name} ({(m.sharedMesh != null ? m.sharedMesh.blendShapeCount : 0)} blendshapes, mesh '{(m.sharedMesh != null ? m.sharedMesh.name : "none")}')")));
            text.AppendLine("Converter components left on the copy: " + copy.GetComponentsInChildren<ArkitToUnifiedConverter>(true).Length);

            var sets = descriptor.faceTrackingBlendshapesSetList ?? new List<VRCAvatarDescriptor.FaceTrackingBlendshapesSet>();
            foreach (var set in sets)
            {
                text.AppendLine();
                text.AppendLine($"### Blendshapes set '{set.setName}' (weight {set.setWeight})");
                var names = set.faceTrackingBlendshapeNames ?? new string[0];
                var multipliers = set.faceTrackingBlendshapeMultipliers ?? new float[0];
                var mapped = 0;
                for (var key = 0; key < names.Length && key < TrackingKeys.Count; key++)
                {
                    var name = names[key];
                    if (string.IsNullOrEmpty(name)) continue;
                    mapped++;
                    var onMesh = meshes.Any(m => m != null && m.sharedMesh != null && m.sharedMesh.GetBlendShapeIndex(name) >= 0);
                    var row = $"{(TrackingKey)key} -> '{name}' x{(key < multipliers.Length ? multipliers[key] : 1f):0.##}{(onMesh ? "" : "  NOT ON A FACE TRACKING MESH")}";
                    result.Rows.Add(row);
                }
                text.AppendLine($"Keys with a blendshape: {mapped} of {TrackingKeys.Count}");

                // The keys that this tool makes blendshapes for are the ones of interest
                var ours = new HashSet<string>(ArkitConversion.Rules.Where(r => r.Category == CoverageCategory.Split).Select(r => r.Key.ToString()));
                text.AppendLine("Rows of the keys that need a cut:");
                foreach (var row in result.Rows.Where(r => ours.Contains(r.Split(' ')[0]))) text.AppendLine("  " + row);
                text.AppendLine("Other rows:");
                text.AppendLine("  " + string.Join(" | ", result.Rows.Where(r => !ours.Contains(r.Split(' ')[0]))));
            }

            var behaviors = descriptor.faceTrackingParameterBehaviors;
            text.AppendLine();
            text.AppendLine($"Parameter behaviors: {(behaviors != null ? behaviors.Count : 0)}");
            foreach (var behavior in behaviors ?? new List<VRCAvatarDescriptor.FaceTrackingParameterBehavior>())
            {
                var target = !string.IsNullOrEmpty(behavior.targetBlendshapeName) ? $"blendshape '{behavior.targetBlendshapeName}'" : $"parameter '{behavior.outputParameterName}'";
                var onMesh = string.IsNullOrEmpty(behavior.targetBlendshapeName)
                             || meshes.Any(m => m != null && m.sharedMesh != null && m.sharedMesh.GetBlendShapeIndex(behavior.targetBlendshapeName) >= 0);
                var row = $"{behavior.targetMode} {target} = {behavior.customExpression}{(onMesh ? "" : "  NOT ON A FACE TRACKING MESH")}";
                result.Rows.Add(row);
                text.AppendLine("  " + row);
            }

            // The movement of each generated blendshape, to compare two builds
            var body = meshes.Where(m => m != null && m.sharedMesh != null).OrderByDescending(m => m.sharedMesh.vertexCount).FirstOrDefault();
            if (body != null)
            {
                var mesh = body.sharedMesh;
                text.AppendLine($"Largest face tracking mesh: '{body.name}', asset '{AssetDatabase.GetAssetPath(mesh)}'");
                foreach (var rule in ArkitConversion.Rules.Where(r => r.Category == CoverageCategory.Split))
                {
                    var index = mesh.GetBlendShapeIndex(rule.Key.ToString());
                    if (index < 0) continue;
                    var deltas = new Vector3[mesh.vertexCount];
                    mesh.GetBlendShapeFrameVertices(index, mesh.GetBlendShapeFrameCount(index) - 1, deltas, null, null);
                    result.Movement[rule.Key.ToString()] = deltas;
                }
                text.AppendLine($"Generated blendshapes on it: {result.Movement.Count}");
            }

            UnityEngine.Object.DestroyImmediate(copy);
            return result;
        }

        static bool SameMovement(BuildResult a, BuildResult b, out float worst)
        {
            worst = 0f;
            if (a.Movement.Count != b.Movement.Count) return false;
            foreach (var pair in a.Movement)
            {
                if (!b.Movement.TryGetValue(pair.Key, out var other) || other.Length != pair.Value.Length) return false;
                for (var i = 0; i < other.Length; i++) worst = Mathf.Max(worst, (other[i] - pair.Value[i]).magnitude);
            }
            return worst < 1e-6f;
        }

        static string Short(string message)
        {
            var line = message.Split('\n')[0];
            return line.Length > 230 ? line.Substring(0, 230) + "…" : line;
        }
    }
}
