using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace UnifiedFaceTools.Editor.Tests
{
    public class MeshTargetTests
    {
        GameObject root;
        ArkitToUnifiedConverter converter;
        readonly List<Mesh> meshes = new List<Mesh>();

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("Avatar");
            var tool = new GameObject("Unified Face Tools");
            tool.transform.SetParent(root.transform);
            converter = tool.AddComponent<ArkitToUnifiedConverter>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(root);
            foreach (var mesh in meshes) Object.DestroyImmediate(mesh);
            meshes.Clear();
        }

        SkinnedMeshRenderer AddMesh(string path, bool withFace = true)
        {
            var parent = root.transform;
            foreach (var part in path.Split('/'))
            {
                var child = new GameObject(part);
                child.transform.SetParent(parent);
                parent = child.transform;
            }
            var renderer = parent.gameObject.AddComponent<SkinnedMeshRenderer>();
            if (withFace)
            {
                var mesh = TestFace.Build();
                meshes.Add(mesh);
                renderer.sharedMesh = mesh;
            }
            return renderer;
        }

        [Test]
        public void A_mesh_is_found_by_the_name_of_its_object_anywhere_in_the_avatar()
        {
            var body = AddMesh("Body");
            var face = AddMesh("Armature/Head/Face");

            var result = MeshTargets.Resolve(root, new[] { "Face", " Body " });

            Assert.That(result.Renderers, Is.EqualTo(new[] { face, body }));
            Assert.That(result.Unresolved, Is.Empty);
            Assert.That(result.Ambiguous, Is.Empty);
        }

        [Test]
        public void A_path_from_the_avatar_root_picks_one_of_two_meshes_with_the_same_name()
        {
            var first = AddMesh("Outfit A/Body");
            var second = AddMesh("Outfit B/Body");

            var byName = MeshTargets.Resolve(root, new[] { "Body" });
            var byPath = MeshTargets.Resolve(root, new[] { "Outfit B/Body" });

            Assert.That(byName.Renderers, Is.EqualTo(new[] { first }));
            Assert.That(byName.Ambiguous, Is.EqualTo(new[] { "Body" }));
            Assert.That(byPath.Renderers, Is.EqualTo(new[] { second }));
            Assert.That(byPath.Ambiguous, Is.Empty);
        }

        [Test]
        public void A_name_that_the_avatar_does_not_have_is_reported_and_empty_names_are_ignored()
        {
            var body = AddMesh("Body");

            var result = MeshTargets.Resolve(root, new[] { "Body", "Head", "", null, "Body" });

            Assert.That(result.Renderers, Is.EqualTo(new[] { body }));
            Assert.That(result.Unresolved, Is.EqualTo(new[] { "Head" }));
        }

        [Test]
        public void The_name_to_save_is_the_object_name_or_the_path_when_the_name_is_not_unique()
        {
            var face = AddMesh("Armature/Head/Face");
            var first = AddMesh("Outfit A/Body");
            AddMesh("Outfit B/Body");

            Assert.That(MeshTargets.NameFor(root, face), Is.EqualTo("Face"));
            Assert.That(MeshTargets.NameFor(root, first), Is.EqualTo("Outfit A/Body"));
            // A saved name finds the same mesh again
            Assert.That(MeshTargets.Resolve(root, new[] { MeshTargets.NameFor(root, first) }).Renderers, Is.EqualTo(new[] { first }));
        }

        [Test]
        public void With_a_mesh_list_only_those_meshes_are_planned()
        {
            AddMesh("Body");
            var face = AddMesh("Face");
            converter.meshes.Add("Face");

            var plan = AvatarConversion.Plan(root, converter);

            Assert.That(plan.Meshes.Select(m => m.Renderer), Is.EqualTo(new[] { face }));
            Assert.That(AvatarConversion.MeshListProblems(plan), Is.Empty);
        }

        [Test]
        public void With_no_mesh_list_each_mesh_that_gets_blendshapes_is_planned()
        {
            var body = AddMesh("Body");
            var face = AddMesh("Face");
            AddMesh("Hair", withFace: false);

            var plan = AvatarConversion.Plan(root, converter);

            Assert.That(plan.Meshes.Select(m => m.Renderer), Is.EquivalentTo(new[] { body, face }));
        }

        /// <summary>A mesh like the debug panel of a face tracking template: ARKit names on bars, with no left and right side.</summary>
        SkinnedMeshRenderer AddPanel(string path)
        {
            var renderer = AddMesh(path, withFace: false);
            var mesh = new Mesh { name = "Panel" };
            meshes.Add(mesh);
            // Two bars side by side for each pair, in a column: some pairs point right, some point left
            mesh.SetVertices(new[] { new Vector3(0f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(0f, 1f, 0f), new Vector3(1f, 1f, 0f) });
            mesh.SetTriangles(new[] { 0, 1, 2, 1, 3, 2 }, 0);
            void Bar(string name, int vertex)
            {
                var deltas = new Vector3[4];
                deltas[vertex] = Vector3.forward;
                mesh.AddBlendShapeFrame(name, 100f, deltas, null, null);
            }
            Bar("eyeBlinkLeft", 0);
            Bar("eyeBlinkRight", 1);
            Bar("cheekSquintLeft", 3);
            Bar("cheekSquintRight", 2);
            Bar("cheekPuff", 0);
            renderer.sharedMesh = mesh;
            return renderer;
        }

        [Test]
        public void In_automatic_mode_a_mesh_with_arkit_names_that_is_not_a_face_is_left_alone()
        {
            var body = AddMesh("Body");
            AddPanel("Face Tracking Debug/FT_Debug");

            var plan = AvatarConversion.Plan(root, converter);

            Assert.That(plan.Meshes.Select(m => m.Renderer), Is.EqualTo(new[] { body }));
            Assert.That(plan.Meshes[0].Sides.Detected, Is.True);
            Assert.That(plan.SkippedMeshes, Is.EqualTo(new[] { "FT_Debug" }));
        }

        [Test]
        public void A_mesh_that_is_not_a_face_is_still_converted_when_the_mesh_list_names_it()
        {
            var panel = AddPanel("Face Tracking Debug/FT_Debug");
            converter.meshes.Add("FT_Debug");

            var plan = AvatarConversion.Plan(root, converter);

            Assert.That(plan.Meshes.Select(m => m.Renderer), Is.EqualTo(new[] { panel }));
            Assert.That(plan.Meshes[0].Sides.Detected, Is.False);
            Assert.That(plan.SkippedMeshes, Is.Empty);
        }

        [Test]
        public void A_mesh_list_that_does_not_fit_the_avatar_gives_problems_and_no_fallback_to_automatic()
        {
            AddMesh("Body");
            AddMesh("Hair", withFace: false);
            converter.meshes.Add("Face");
            converter.meshes.Add("Hair");

            var plan = AvatarConversion.Plan(root, converter);
            var problems = AvatarConversion.MeshListProblems(plan);

            Assert.That(plan.Meshes, Is.Empty);
            Assert.That(problems, Has.Count.EqualTo(2));
            Assert.That(problems, Has.Some.Contains("no mesh named 'Face'"));
            Assert.That(problems, Has.Some.Contains("'Hair' has no blendshapes"));
        }

        [Test]
        public void After_an_import_names_that_the_avatar_does_not_have_are_listed()
        {
            AddMesh("Body");
            var read = ProfileIO.Read("{ \"type\": \"" + ConverterProfile.TypeId + "\", \"format\": 1, \"meshes\": [\"Body\", \"Face\"], " +
                                      "\"overrides\": [ { \"key\": \"CheekSuckLeft\", \"source\": \"not_on_this_avatar\" } ] }");
            ProfileIO.Apply(read.Profile, converter);

            var problems = ProfileMenu.ProblemsOnAvatar(converter);

            Assert.That(problems, Has.Some.Contains("no mesh named 'Face'"));
            Assert.That(problems, Has.Some.Contains("not_on_this_avatar"));
        }
    }
}
