using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnifiedFaceTools.Core;
using UnityEditor.SceneManagement;
using UnityEngine;
using VRC.SDKBase;

namespace UnifiedFaceTools.Editor.Tests
{
    /// <summary>
    /// A development tool, not a test. It renders the face of an avatar with generated blendshapes applied and writes
    /// contact sheets as PNG files, so that a result can be checked by eye with no build. It changes and saves nothing.
    /// Run it with Unity in batch mode, without -nographics:
    ///   -executeMethod UnifiedFaceTools.Editor.Tests.AvatarRender.Run -renderScene "Assets/x.unity" -renderAvatar "Name" -renderOut /tmp/out
    ///     [-renderNoNames]   make the cuts with only the avatar's own left and right and a mouth-open blendshape
    /// Each row of a sheet is: neutral, the source blendshape, then each blendshape generated from that source.
    /// The camera of a row is aimed at the vertices that its source blendshape moves.
    /// </summary>
    public static class AvatarRender
    {
        const int Tile = 384;
        const int RowsPerSheet = 4;

        public static void Run()
        {
            var args = Environment.GetCommandLineArgs();
            string Arg(string name)
            {
                var index = Array.IndexOf(args, name);
                return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
            }

            var scenePath = Arg("-renderScene");
            var avatarName = Arg("-renderAvatar");
            var outDir = Arg("-renderOut");
            if (scenePath == null || outDir == null) throw new ArgumentException("Give -renderScene and -renderOut.");
            Directory.CreateDirectory(outDir);

            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            var descriptor = Resources.FindObjectsOfTypeAll<VRC_AvatarDescriptor>()
                .Where(d => d.gameObject.scene.IsValid())
                .FirstOrDefault(d => avatarName == null || d.name == avatarName);
            if (descriptor == null) throw new ArgumentException($"No avatar '{avatarName}' in the scene.");

            var created = new List<UnityEngine.Object>();
            try
            {
                Render(descriptor.gameObject, outDir, created);
            }
            finally
            {
                foreach (var o in created) if (o != null) UnityEngine.Object.DestroyImmediate(o);
            }
        }

        static void Render(GameObject original, string outDir, List<UnityEngine.Object> created)
        {
            // Work on a copy that is never saved. Hide the original so that it is not in the picture.
            var copy = UnityEngine.Object.Instantiate(original);
            copy.hideFlags = HideFlags.HideAndDontSave;
            created.Add(copy);
            copy.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (var root in original.scene.GetRootGameObjects()) root.SetActive(false);
            copy.SetActive(true);

            var holder = new GameObject("Render converter") { hideFlags = HideFlags.HideAndDontSave };
            created.Add(holder);
            var settings = holder.AddComponent<ArkitToUnifiedConverter>();
            if (Environment.GetCommandLineArgs().Contains("-renderNoNames"))
            {
                // Make the cuts with the evidence that needs no standard name: no blendshape for each lip, no left/right pairs
                settings.upperLipReferences.Add("(none)");
                settings.lowerLipReferences.Add("(none)");
                settings.leftDirection = LeftDirection.NegativeX;
                settings.overrideCenter = true;
                settings.centerX = 0f;
            }

            var plan = AvatarConversion.Plan(copy, settings);
            // The face is the mesh with the most vertices among the planned ones
            var face = plan.Meshes.OrderByDescending(m => m.Renderer.sharedMesh.vertexCount).First();
            var renderer = face.Renderer;
            var source = renderer.sharedMesh;
            var generated = MeshConversion.Generate(face.Geometry, face.Plan, settings, out _);
            created.Add(generated);

            // Only the face mesh is drawn: hair and clothes would hide the brows and the cheeks
            foreach (var other in copy.GetComponentsInChildren<Renderer>(true)) other.enabled = other == renderer;
            renderer.gameObject.SetActive(true);
            for (var t = renderer.transform; t != null; t = t.parent) t.gameObject.SetActive(true);
            renderer.sharedMesh = generated;
            renderer.updateWhenOffscreen = true;

            // Plain lit materials with the base texture: the avatar's own shaders are not needed to judge a shape
            var shader = Shader.Find("Standard");
            var materials = renderer.sharedMaterials.Select(m =>
            {
                var plain = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                created.Add(plain);
                if (m != null && m.HasProperty("_MainTex")) plain.mainTexture = m.GetTexture("_MainTex");
                plain.SetFloat("_Glossiness", 0.1f);
                return plain;
            }).ToArray();
            renderer.sharedMaterials = materials;

            var animator = copy.GetComponent<Animator>();
            var head = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            var target = head != null ? head.position + copy.transform.up * 0.06f : renderer.bounds.center;

            var cameraObject = new GameObject("Render camera") { hideFlags = HideFlags.HideAndDontSave };
            created.Add(cameraObject);
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 0.11f;
            camera.nearClipPlane = 0.01f;
            camera.farClipPlane = 5f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.18f, 0.18f, 0.2f);
            camera.enabled = false;

            var lightObject = new GameObject("Render light") { hideFlags = HideFlags.HideAndDontSave };
            created.Add(lightObject);
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            lightObject.transform.rotation = Quaternion.LookRotation(-copy.transform.forward + Vector3.down * 0.5f + copy.transform.right * 0.4f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.45f, 0.45f);

            var texture = new RenderTexture(Tile, Tile, 24);
            created.Add(texture);
            camera.targetTexture = texture;

            // Where each vertex is in the scene with no blendshape applied, to aim the camera at what a blendshape moves
            for (var i = 0; i < generated.blendShapeCount; i++) renderer.SetBlendShapeWeight(i, 0f);
            var baked = new Mesh();
            created.Add(baked);
            renderer.BakeMesh(baked, true);
            var world = baked.vertices.Select(v => renderer.transform.TransformPoint(v)).ToArray();

            // Two views: from the front, and from the avatar's front-left so that depth shows
            var views = new (string Name, Vector3 Direction)[]
            {
                ("front", copy.transform.forward),
                ("side", (copy.transform.forward + copy.transform.right * 1.2f).normalized),
            };

            var groups = face.Plan.Generated.GroupBy(g => g.Source).ToList();
            var columns = 2 + groups.Max(g => g.Count());
            var deltas = new Vector3[generated.vertexCount];
            foreach (var view in views)
            {
                var lines = new List<string>();
                for (var first = 0; first < groups.Count; first += RowsPerSheet)
                {
                    var rows = Math.Min(RowsPerSheet, groups.Count - first);
                    var sheet = new Texture2D(columns * Tile, rows * Tile, TextureFormat.RGB24, false);
                    created.Add(sheet);
                    sheet.SetPixels(Enumerable.Repeat(new Color(0.05f, 0.05f, 0.05f), sheet.width * sheet.height).ToArray());
                    var sheetNumber = first / RowsPerSheet + 1;

                    for (var row = 0; row < rows; row++)
                    {
                        var group = groups[first + row];
                        var shapes = new List<string> { null, group.Key };
                        shapes.AddRange(group.Select(g => g.Name));
                        lines.Add($"sheet {sheetNumber}, row {row + 1}: neutral | {group.Key} | {string.Join(" | ", group.Select(g => g.Name))}");

                        // Aim at the vertices that the source blendshape moves, and zoom to fit them
                        var sourceIndex = generated.GetBlendShapeIndex(group.Key);
                        generated.GetBlendShapeFrameVertices(sourceIndex, generated.GetBlendShapeFrameCount(sourceIndex) - 1, deltas, null, null);
                        var largest = deltas.Max(d => d.magnitude);
                        var moved = Enumerable.Range(0, deltas.Length).Where(i => deltas[i].magnitude > largest * 0.25f).ToList();
                        var up = copy.transform.up;
                        var across = Vector3.Cross(up, view.Direction).normalized;
                        // The middle 80% of the moved vertices: a few far vertices (teeth, tongue, neck) must not set the frame
                        var heights = moved.Select(i => Vector3.Dot(world[i], up)).OrderBy(v => v).ToList();
                        var widths = moved.Select(i => Vector3.Dot(world[i], across)).OrderBy(v => v).ToList();
                        var depths = moved.Select(i => Vector3.Dot(world[i], view.Direction)).OrderBy(v => v).ToList();
                        float Low(List<float> values) => values[(int)(values.Count * 0.1f)];
                        float High(List<float> values) => values[Mathf.Min(values.Count - 1, (int)(values.Count * 0.9f))];
                        var focus = up * ((Low(heights) + High(heights)) * 0.5f) + across * ((Low(widths) + High(widths)) * 0.5f)
                                    + view.Direction * ((Low(depths) + High(depths)) * 0.5f);
                        var reach = Mathf.Max(High(heights) - Low(heights), High(widths) - Low(widths)) * 0.5f;
                        camera.orthographicSize = Mathf.Clamp(reach * 1.8f, 0.03f, 0.09f);
                        lines.Add($"   frame: centre height {Vector3.Dot(focus, up):0.000}, size {camera.orthographicSize:0.000}, moved vertices {moved.Count}, " +
                                  $"height range {heights.First():0.000}..{heights.Last():0.000}");
                        cameraObject.transform.position = focus + view.Direction * 1f;
                        cameraObject.transform.rotation = Quaternion.LookRotation(-view.Direction, up);

                        for (var column = 0; column < shapes.Count; column++)
                        {
                            for (var i = 0; i < generated.blendShapeCount; i++) renderer.SetBlendShapeWeight(i, 0f);
                            if (shapes[column] != null) renderer.SetBlendShapeWeight(generated.GetBlendShapeIndex(shapes[column]), 100f);
                            camera.Render();

                            RenderTexture.active = texture;
                            var tile = new Texture2D(Tile, Tile, TextureFormat.RGB24, false);
                            tile.ReadPixels(new Rect(0, 0, Tile, Tile), 0, 0);
                            RenderTexture.active = null;
                            // Rows go from the top of the sheet down
                            sheet.SetPixels(column * Tile, (rows - 1 - row) * Tile, Tile, Tile, tile.GetPixels());
                            UnityEngine.Object.DestroyImmediate(tile);
                        }
                    }
                    sheet.Apply();
                    File.WriteAllBytes(Path.Combine(outDir, $"sheet-{view.Name}-{sheetNumber}.png"), sheet.EncodeToPNG());
                }
                File.WriteAllLines(Path.Combine(outDir, $"sheet-{view.Name}.txt"), lines);
            }
        }
    }
}
