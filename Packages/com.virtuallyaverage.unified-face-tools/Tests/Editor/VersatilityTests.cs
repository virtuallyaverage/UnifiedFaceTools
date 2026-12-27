using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnifiedFaceTools.Core;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDKBase;

namespace UnifiedFaceTools.Editor.Tests
{
    /// <summary>
    /// The tool must not depend on names or conventions that an avatar is free not to have:
    /// no standard blendshape name, any mesh axes, any place in the scene.
    /// </summary>
    public class VersatilityTests
    {
        readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created) if (o != null) Object.DestroyImmediate(o);
            created.Clear();
        }

        /// <summary>
        /// The test face with blendshapes that have no standard name: "Puff" (both cheeks), "Kiss" (both lips) and "Ah" (mouth open).
        /// The mesh is stored turned by <paramref name="meshTurn"/>, as a model with other axes is. One bone turns it upright on the avatar.
        /// </summary>
        Mesh CustomFace(Quaternion meshTurn)
        {
            var vertices = new List<Vector3>();
            for (var iy = 0; iy < TestFace.Size; iy++)
            {
                for (var ix = 0; ix < TestFace.Size; ix++)
                {
                    vertices.Add(new Vector3((ix - TestFace.Size / 2) * TestFace.Step, (iy - TestFace.Size / 2) * TestFace.Step, 0f));
                }
            }
            var triangles = new List<int>();
            for (var iy = 0; iy < TestFace.Size - 1; iy++)
            {
                for (var ix = 0; ix < TestFace.Size - 1; ix++)
                {
                    var a = iy * TestFace.Size + ix;
                    triangles.AddRange(new[] { a, a + TestFace.Size, a + 1, a + 1, a + TestFace.Size, a + TestFace.Size + 1 });
                }
            }

            var mesh = new Mesh { name = "CustomFace" };
            created.Add(mesh);
            mesh.SetVertices(vertices.Select(v => meshTurn * v).ToList());
            mesh.SetTriangles(triangles, 0);

            void Add(string name, System.Func<Vector3, Vector3> delta)
            {
                mesh.AddBlendShapeFrame(name, 100f, vertices.Select(v => meshTurn * delta(v)).ToArray(), null, null);
            }
            Add("Puff", v => new Vector3(0f, 0f, 0.01f));
            Add("Kiss", v => Mathf.Abs(v.y) <= 0.03f + 1e-6f ? new Vector3(0f, 0f, 0.006f) : Vector3.zero);
            // Mouth open: the rows below the lip line go down, the row on the line a little, the rows above not at all
            Add("Ah", v => v.y < -1e-6f && v.y >= -0.03f - 1e-6f ? new Vector3(0f, -0.01f, 0f)
                : Mathf.Abs(v.y) <= 1e-6f ? new Vector3(0f, -0.001f, 0f) : Vector3.zero);

            var weights = new BoneWeight[vertices.Count];
            for (var i = 0; i < weights.Length; i++) weights[i] = new BoneWeight { boneIndex0 = 0, weight0 = 1f };
            mesh.boneWeights = weights;
            // The bone turns the stored mesh back upright
            mesh.bindposes = new[] { Matrix4x4.Rotate(Quaternion.Inverse(meshTurn)) };
            return mesh;
        }

        GameObject BuildAvatar(Mesh mesh, out SkinnedMeshRenderer renderer, out ArkitToUnifiedConverter converter, bool withDescriptor = false)
        {
            var root = new GameObject("Avatar");
            created.Add(root);
            var head = new GameObject("Head");
            head.transform.SetParent(root.transform, false);
            var body = new GameObject("Whatever the author called it");
            body.transform.SetParent(root.transform, false);
            // The renderer's own object is somewhere else and turned: with bones, that must not matter
            body.transform.localPosition = new Vector3(0.4f, -0.2f, 0.1f);
            body.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            renderer = body.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh = mesh;
            renderer.bones = new[] { head.transform };
            renderer.rootBone = head.transform;

            var tool = new GameObject("Unified Face Tools");
            tool.transform.SetParent(root.transform, false);
            converter = tool.AddComponent<ArkitToUnifiedConverter>();
            foreach (var key in new[] { "CheekPuffLeft", "CheekPuffRight" }) converter.overrides.Add(new KeyOverrideEntry { key = key, source = "Puff" });
            foreach (var key in new[] { "LipFunnelUpperLeft", "LipFunnelUpperRight", "LipFunnelLowerLeft", "LipFunnelLowerRight" })
            {
                converter.overrides.Add(new KeyOverrideEntry { key = key, source = "Kiss" });
            }

            if (withDescriptor)
            {
                var descriptor = root.AddComponent<VRCAvatarDescriptor>();
                descriptor.lipSync = VRC_AvatarDescriptor.LipSyncStyle.VisemeBlendShape;
                descriptor.VisemeSkinnedMesh = renderer;
                descriptor.VisemeBlendShapes = Enumerable.Repeat("", (int)VRC_AvatarDescriptor.Viseme.Count).ToArray();
                descriptor.VisemeBlendShapes[(int)VRC_AvatarDescriptor.Viseme.aa] = "Ah";
            }
            return root;
        }

        static Dictionary<string, Vector3[]> Generate(GameObject root, ArkitToUnifiedConverter converter, out MeshResult result, List<Object> created)
        {
            var plan = AvatarConversion.Plan(root, converter);
            Assert.That(plan.Meshes, Has.Count.EqualTo(1));
            result = plan.Meshes[0];
            var generated = MeshConversion.Generate(result.Geometry, result.Plan, converter, out _);
            created.Add(generated);
            return result.Plan.Generated.ToDictionary(g => g.Name, g => TestFace.Deltas(generated, g.Name));
        }

        // A turn that leaves no axis of the mesh where the avatar's is
        static readonly Quaternion OddAxes = Quaternion.Euler(70f, 25f, 110f);

        [Test]
        public void A_face_with_no_standard_name_is_cut_from_overrides_and_the_avatars_own_left_and_right()
        {
            var root = BuildAvatar(CustomFace(OddAxes), out _, out var converter);
            converter.mouthOpenReferences.Add("Ah");

            var shapes = Generate(root, converter, out var result, created);

            Assert.That(shapes.Keys, Is.EquivalentTo(new[]
            {
                "CheekPuffLeft", "CheekPuffRight", "LipFunnelUpperLeft", "LipFunnelUpperRight", "LipFunnelLowerLeft", "LipFunnelLowerRight",
            }));
            // No left and right blendshapes exist: the avatar's own axes are used, and the centre is the avatar's centre
            Assert.That(result.Plan.SidePairs, Is.Empty);
            Assert.That(result.Sides.Detected, Is.False);
            Assert.That(result.Sides.AxisX, Is.EqualTo(1f));
            Assert.That(result.Sides.Center, Is.EqualTo(0f));

            // The avatar's left is the left half of the grid, whatever the mesh's axes are
            Assert.That(shapes["CheekPuffLeft"][TestFace.Index(-3, 0)].magnitude, Is.EqualTo(0.01f).Within(1e-6f));
            Assert.That(shapes["CheekPuffLeft"][TestFace.Index(3, 0)].magnitude, Is.EqualTo(0f).Within(1e-6f));
            Assert.That(shapes["CheekPuffRight"][TestFace.Index(3, 0)].magnitude, Is.EqualTo(0.01f).Within(1e-6f));
            Assert.That(shapes["CheekPuffLeft"][TestFace.Index(0, 0)].magnitude, Is.EqualTo(0.005f).Within(1e-6f), "centre line");

            // The lips come from the mouth-open blendshape
            Assert.That(shapes["LipFunnelUpperLeft"][TestFace.Index(-2, 1)].magnitude, Is.EqualTo(0.006f).Within(1e-6f), "upper left");
            Assert.That(shapes["LipFunnelUpperLeft"][TestFace.Index(-2, -1)].magnitude, Is.EqualTo(0f).Within(1e-6f), "lower left");
            Assert.That(shapes["LipFunnelUpperLeft"][TestFace.Index(2, 1)].magnitude, Is.EqualTo(0f).Within(1e-6f), "upper right");
            Assert.That(shapes["LipFunnelLowerRight"][TestFace.Index(2, -2)].magnitude, Is.EqualTo(0.006f).Within(1e-6f), "lower right");
            Assert.That(shapes["LipFunnelLowerRight"][TestFace.Index(2, 2)].magnitude, Is.EqualTo(0f).Within(1e-6f), "upper right");
        }

        [Test]
        public void The_parts_add_up_to_the_source_on_a_face_with_no_standard_name()
        {
            var root = BuildAvatar(CustomFace(OddAxes), out var renderer, out var converter);
            converter.mouthOpenReferences.Add("Ah");

            var shapes = Generate(root, converter, out _, created);

            var kiss = TestFace.Deltas(renderer.sharedMesh, "Kiss");
            var puff = TestFace.Deltas(renderer.sharedMesh, "Puff");
            for (var i = 0; i < kiss.Length; i++)
            {
                var lips = shapes["LipFunnelUpperLeft"][i] + shapes["LipFunnelUpperRight"][i] + shapes["LipFunnelLowerLeft"][i] + shapes["LipFunnelLowerRight"][i];
                Assert.That((lips - kiss[i]).magnitude, Is.LessThan(1e-6f), $"Kiss, vertex {i}");
                Assert.That((shapes["CheekPuffLeft"][i] + shapes["CheekPuffRight"][i] - puff[i]).magnitude, Is.LessThan(1e-6f), $"Puff, vertex {i}");
            }
        }

        [Test]
        public void The_mouth_open_blendshape_comes_from_the_avatar_descriptor_when_none_is_set()
        {
            var root = BuildAvatar(CustomFace(OddAxes), out _, out var converter, withDescriptor: true);

            var shapes = Generate(root, converter, out var result, created);

            Assert.That(result.Plan.Lips.MouthOpen, Is.EqualTo(new[] { "Ah" }));
            Assert.That(shapes["LipFunnelUpperLeft"][TestFace.Index(-2, 1)].magnitude, Is.EqualTo(0.006f).Within(1e-6f), "upper left");
            Assert.That(shapes["LipFunnelUpperLeft"][TestFace.Index(-2, -1)].magnitude, Is.EqualTo(0f).Within(1e-6f), "lower left");
        }

        [Test]
        public void With_no_way_to_tell_the_lips_apart_the_lip_keys_get_the_full_side_and_the_plan_says_so()
        {
            var root = BuildAvatar(CustomFace(OddAxes), out _, out var converter);

            var plan = AvatarConversion.Plan(root, converter).Meshes[0].Plan;

            Assert.That(plan.Lips.Available, Is.False);
            // An override source is still used, cut left/right only
            var key = plan[TrackingKey.LipFunnelUpperLeft];
            Assert.That(key.Status, Is.EqualTo(KeyStatus.Generated));
            Assert.That(key.Generated.Side, Is.EqualTo(FaceSide.Left));
            Assert.That(key.Generated.Lip, Is.EqualTo(LipHalf.Both));
        }

        [Test]
        public void The_result_is_the_same_when_the_avatar_is_moved_turned_scaled_and_put_under_another_object()
        {
            var still = BuildAvatar(CustomFace(OddAxes), out _, out var stillConverter);
            stillConverter.mouthOpenReferences.Add("Ah");
            var expected = Generate(still, stillConverter, out var stillResult, created);

            var moved = BuildAvatar(CustomFace(OddAxes), out _, out var movedConverter);
            movedConverter.mouthOpenReferences.Add("Ah");
            var parent = new GameObject("Group");
            created.Add(parent);
            parent.transform.SetPositionAndRotation(new Vector3(12f, -3f, 40f), Quaternion.Euler(15f, 200f, -8f));
            parent.transform.localScale = new Vector3(2.5f, 2.5f, 2.5f);
            moved.transform.SetParent(parent.transform, false);
            moved.transform.localPosition = new Vector3(-4f, 1f, 2f);
            moved.transform.localRotation = Quaternion.Euler(0f, 77f, 0f);
            moved.transform.localScale = new Vector3(0.4f, 0.4f, 0.4f);

            var actual = Generate(moved, movedConverter, out var movedResult, created);

            Assert.That(actual.Keys, Is.EquivalentTo(expected.Keys));
            foreach (var name in expected.Keys)
            {
                // Exactly the same, not only close: the cache key is made from these numbers
                Assert.That(actual[name], Is.EqualTo(expected[name]), name);
            }
            Assert.That(movedResult.Geometry.X, Is.EqualTo(stillResult.Geometry.X));
            Assert.That(movedResult.Geometry.Y, Is.EqualTo(stillResult.Geometry.Y));
            Assert.That(movedResult.Geometry.Z, Is.EqualTo(stillResult.Geometry.Z));
            // The same cache entry serves both: nothing in the key depends on where the avatar is
            Assert.That(MeshConversion.SettingsKey(movedResult.Plan, movedConverter, movedResult.Geometry),
                Is.EqualTo(MeshConversion.SettingsKey(stillResult.Plan, stillConverter, stillResult.Geometry)));
        }

        [Test]
        public void Positions_are_measured_on_the_avatar_not_in_the_meshs_own_axes()
        {
            var root = BuildAvatar(CustomFace(OddAxes), out var renderer, out _);
            root.transform.SetPositionAndRotation(new Vector3(5f, 6f, 7f), Quaternion.Euler(0f, 90f, 0f));

            var geometry = MeshGeometry.FromRenderer(renderer, root.transform);

            // The vertex two steps to the avatar's left and three up
            var i = TestFace.Index(-2, 3);
            Assert.That(geometry.OnAvatar, Is.True);
            Assert.That(geometry.X[i], Is.EqualTo(-0.02f).Within(1e-5f));
            Assert.That(geometry.Y[i], Is.EqualTo(0.03f).Within(1e-5f));
            Assert.That(geometry.Z[i], Is.EqualTo(0f).Within(1e-5f));

            // "Ah" goes down on the avatar, whatever direction that is in the mesh
            geometry.VerticalMovement(new[] { "Ah" }, out var up, out var down);
            Assert.That(down[TestFace.Index(0, -2)], Is.EqualTo(0.01f).Within(1e-6f));
            Assert.That(up.Max(), Is.EqualTo(0f).Within(1e-6f));
        }

        [Test]
        public void A_mesh_with_no_bones_is_measured_through_its_own_object()
        {
            var mesh = CustomFace(Quaternion.identity);
            mesh.boneWeights = new BoneWeight[0];
            mesh.bindposes = new Matrix4x4[0];
            var root = new GameObject("Avatar");
            created.Add(root);
            root.transform.position = new Vector3(9f, 0f, 0f);
            var body = new GameObject("Face");
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, 1.5f, 0f);
            var renderer = body.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh = mesh;

            var geometry = MeshGeometry.FromRenderer(renderer, root.transform);

            var i = TestFace.Index(3, 0);
            Assert.That(geometry.X[i], Is.EqualTo(0.03f).Within(1e-5f));
            Assert.That(geometry.Y[i], Is.EqualTo(1.5f).Within(1e-5f));
        }
    }
}
