using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace UnifiedFaceTools.Editor.Tests
{
    /// <summary>
    /// What stays the same on a renderer when its mesh is replaced by the generated copy.
    /// These are the things that other tools and the avatar's own setup depend on.
    /// </summary>
    public class MeshSwapTests
    {
        const string TempFolder = "Assets/UnifiedFaceToolsSwapTestTemp";

        readonly List<GameObject> objects = new List<GameObject>();
        readonly List<string> generatedPaths = new List<string>();
        bool hadGeneratedFolder, hadToolFolder;

        static string ToolFolder => Path.GetDirectoryName(GeneratedMeshStore.Folder).Replace('\\', '/');

        [SetUp]
        public void SetUp()
        {
            hadGeneratedFolder = AssetDatabase.IsValidFolder(GeneratedMeshStore.Folder);
            hadToolFolder = AssetDatabase.IsValidFolder(ToolFolder);
            if (!AssetDatabase.IsValidFolder(TempFolder)) AssetDatabase.CreateFolder("Assets", Path.GetFileName(TempFolder));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in objects) Object.DestroyImmediate(o);
            objects.Clear();
            foreach (var path in generatedPaths.Distinct()) AssetDatabase.DeleteAsset(path);
            generatedPaths.Clear();
            AssetDatabase.DeleteAsset(TempFolder);
            if (!hadGeneratedFolder) AssetDatabase.DeleteAsset(GeneratedMeshStore.Folder);
            if (!hadToolFolder) AssetDatabase.DeleteAsset(ToolFolder);
        }

        Mesh SaveAsAsset(Mesh mesh)
        {
            AssetDatabase.CreateAsset(mesh, TempFolder + "/" + mesh.name + ".asset");
            return mesh;
        }

        /// <summary>The test face with one bone, so that it has skinning data.</summary>
        static Mesh SkinnedFace()
        {
            var mesh = TestFace.Build();
            var weights = new BoneWeight[mesh.vertexCount];
            for (var i = 0; i < weights.Length; i++) weights[i] = new BoneWeight { boneIndex0 = 0, weight0 = 1f };
            mesh.boneWeights = weights;
            mesh.bindposes = new[] { Matrix4x4.Translate(new Vector3(0f, -1.5f, 0f)) };
            return mesh;
        }

        GameObject BuildAvatar(Mesh mesh, out SkinnedMeshRenderer renderer)
        {
            var root = new GameObject("Avatar");
            objects.Add(root);
            var head = new GameObject("Head");
            head.transform.SetParent(root.transform);
            head.transform.localPosition = new Vector3(0f, 1.5f, 0f);
            var body = new GameObject("Body");
            body.transform.SetParent(root.transform);
            renderer = body.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh = mesh;
            renderer.bones = new[] { head.transform };
            renderer.rootBone = head.transform;
            var tool = new GameObject("Unified Face Tools");
            tool.transform.SetParent(root.transform);
            tool.AddComponent<ArkitToUnifiedConverter>();
            return root;
        }

        void Apply(GameObject root)
        {
            foreach (var result in AvatarConversion.ApplyToCopy(root))
            {
                var path = AssetDatabase.GetAssetPath(result.Renderer.sharedMesh);
                if (path.StartsWith(GeneratedMeshStore.Folder)) generatedPaths.Add(path);
            }
        }

        [Test]
        public void The_blendshape_weights_set_on_the_renderer_are_kept()
        {
            var source = SaveAsAsset(SkinnedFace());
            var root = BuildAvatar(source, out var renderer);
            var puff = source.GetBlendShapeIndex("cheekPuff");
            var funnel = source.GetBlendShapeIndex("mouthFunnel");
            renderer.SetBlendShapeWeight(puff, 40f);
            renderer.SetBlendShapeWeight(funnel, 75f);

            Apply(root);

            Assert.That(renderer.sharedMesh, Is.Not.SameAs(source));
            Assert.That(renderer.GetBlendShapeWeight(puff), Is.EqualTo(40f));
            Assert.That(renderer.GetBlendShapeWeight(funnel), Is.EqualTo(75f));
            for (var i = 0; i < source.blendShapeCount; i++)
            {
                if (i != puff && i != funnel) Assert.That(renderer.GetBlendShapeWeight(i), Is.EqualTo(0f), source.GetBlendShapeName(i));
            }
            // The new blendshapes start at zero
            for (var i = source.blendShapeCount; i < renderer.sharedMesh.blendShapeCount; i++)
            {
                Assert.That(renderer.GetBlendShapeWeight(i), Is.EqualTo(0f), renderer.sharedMesh.GetBlendShapeName(i));
            }
        }

        [Test]
        public void The_bounds_set_on_the_renderer_are_kept()
        {
            var source = SaveAsAsset(SkinnedFace());
            var root = BuildAvatar(source, out var renderer);
            var bounds = new Bounds(new Vector3(0.1f, 0.2f, 0.3f), new Vector3(3f, 4f, 5f));
            renderer.updateWhenOffscreen = false;
            renderer.localBounds = bounds;

            Apply(root);

            Assert.That(renderer.sharedMesh, Is.Not.SameAs(source));
            Assert.That(renderer.localBounds, Is.EqualTo(bounds));
            Assert.That(renderer.updateWhenOffscreen, Is.False);
        }

        [Test]
        public void The_skinning_and_the_mesh_data_are_the_same_as_in_the_source()
        {
            var source = SaveAsAsset(SkinnedFace());
            var root = BuildAvatar(source, out var renderer);
            var bones = renderer.bones;
            var rootBone = renderer.rootBone;
            var materials = renderer.sharedMaterials;

            Apply(root);

            var generated = renderer.sharedMesh;
            Assert.That(generated, Is.Not.SameAs(source));
            Assert.That(renderer.bones, Is.EqualTo(bones));
            Assert.That(renderer.rootBone, Is.SameAs(rootBone));
            Assert.That(renderer.sharedMaterials, Is.EqualTo(materials));

            Assert.That(generated.vertices, Is.EqualTo(source.vertices), "vertex order");
            Assert.That(generated.normals, Is.EqualTo(source.normals));
            Assert.That(generated.triangles, Is.EqualTo(source.triangles));
            Assert.That(generated.subMeshCount, Is.EqualTo(source.subMeshCount));
            Assert.That(generated.bindposes, Is.EqualTo(source.bindposes));
            Assert.That(generated.boneWeights.Select(w => (w.boneIndex0, w.weight0)), Is.EqualTo(source.boneWeights.Select(w => (w.boneIndex0, w.weight0))));
            Assert.That(generated.bounds, Is.EqualTo(source.bounds));
        }

        [Test]
        public void A_source_blendshape_looks_the_same_after_the_swap()
        {
            var source = SaveAsAsset(SkinnedFace());
            var root = BuildAvatar(source, out var renderer);

            Apply(root);

            foreach (var name in MeshConversion.BlendshapeNames(source))
            {
                Assert.That(renderer.sharedMesh.GetBlendShapeIndex(name), Is.EqualTo(source.GetBlendShapeIndex(name)), name);
                Assert.That(TestFace.Deltas(renderer.sharedMesh, name), Is.EqualTo(TestFace.Deltas(source, name)), name);
            }
        }

        [Test]
        public void A_mesh_that_is_not_readable_is_converted()
        {
            var source = SaveAsAsset(SkinnedFace());
            source.UploadMeshData(true);
            Assert.That(source.isReadable, Is.False, "test setup");
            var root = BuildAvatar(source, out var renderer);

            Apply(root);

            Assert.That(renderer.sharedMesh, Is.Not.SameAs(source));
            Assert.That(renderer.sharedMesh.GetBlendShapeIndex("CheekPuffLeft"), Is.GreaterThanOrEqualTo(0));
        }

        [Test]
        public void An_imported_model_with_read_write_off_can_be_read_and_copied()
        {
            var path = TempFolder + "/Quad.obj";
            File.WriteAllText(path, "v 0 0 0\nv 1 0 0\nv 1 1 0\nv 0 1 0\nf 1 2 3\nf 1 3 4\n");
            AssetDatabase.ImportAsset(path);
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            importer.isReadable = false;
            importer.SaveAndReimport();
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            Assert.That(mesh, Is.Not.Null, "test setup");
            Assert.That(mesh.isReadable, Is.False, "test setup");

            var vertices = mesh.vertices;
            var copy = Object.Instantiate(mesh);
            copy.AddBlendShapeFrame("Test", 100f, new Vector3[copy.vertexCount], null, null);

            Assert.That(vertices.Length, Is.GreaterThan(0));
            Assert.That(copy.vertexCount, Is.EqualTo(mesh.vertexCount));
            Assert.That(copy.blendShapeCount, Is.EqualTo(1));
            Object.DestroyImmediate(copy);
        }
    }
}
