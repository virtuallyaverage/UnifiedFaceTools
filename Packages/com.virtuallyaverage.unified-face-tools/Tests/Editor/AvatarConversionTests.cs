using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace UnifiedFaceTools.Editor.Tests
{
    public class AvatarConversionTests
    {
        const string TempFolder = "Assets/UnifiedFaceToolsTestTemp";

        readonly List<GameObject> objects = new List<GameObject>();
        readonly List<string> generatedPaths = new List<string>();
        Mesh sourceAsset;
        bool hadGeneratedFolder, hadToolFolder;

        static string ToolFolder => System.IO.Path.GetDirectoryName(GeneratedMeshStore.Folder).Replace('\\', '/');

        [SetUp]
        public void SetUp()
        {
            hadGeneratedFolder = AssetDatabase.IsValidFolder(GeneratedMeshStore.Folder);
            hadToolFolder = AssetDatabase.IsValidFolder(ToolFolder);
            if (!AssetDatabase.IsValidFolder(TempFolder)) AssetDatabase.CreateFolder("Assets", "UnifiedFaceToolsTestTemp");
            sourceAsset = TestFace.Build();
            AssetDatabase.CreateAsset(sourceAsset, TempFolder + "/TestFace.asset");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in objects) Object.DestroyImmediate(o);
            objects.Clear();
            // Only the meshes that these tests made
            foreach (var path in generatedPaths.Distinct()) AssetDatabase.DeleteAsset(path);
            generatedPaths.Clear();
            AssetDatabase.DeleteAsset(TempFolder);
            // Folders that were not there before the test are removed again
            if (!hadGeneratedFolder) AssetDatabase.DeleteAsset(GeneratedMeshStore.Folder);
            if (!hadToolFolder) AssetDatabase.DeleteAsset(ToolFolder);
        }

        GameObject BuildAvatar(out SkinnedMeshRenderer renderer, out ArkitToUnifiedConverter settings)
        {
            var root = new GameObject("Avatar");
            objects.Add(root);
            var body = new GameObject("Body");
            body.transform.SetParent(root.transform);
            renderer = body.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh = sourceAsset;
            var tool = new GameObject("Unified Face Tools");
            tool.transform.SetParent(root.transform);
            settings = tool.AddComponent<ArkitToUnifiedConverter>();
            return root;
        }

        List<MeshResult> Apply(GameObject root)
        {
            var results = AvatarConversion.ApplyToCopy(root);
            foreach (var result in results)
            {
                var path = AssetDatabase.GetAssetPath(result.Renderer.sharedMesh);
                if (path.StartsWith(GeneratedMeshStore.Folder)) generatedPaths.Add(path);
            }
            return results;
        }

        [Test]
        public void The_copy_gets_a_generated_mesh_asset_and_the_source_asset_is_not_changed()
        {
            var root = BuildAvatar(out var renderer, out _);
            var sourceCount = sourceAsset.blendShapeCount;

            var results = Apply(root);

            Assert.That(results, Has.Count.EqualTo(1));
            Assert.That(renderer.sharedMesh, Is.Not.SameAs(sourceAsset));
            Assert.That(AssetDatabase.GetAssetPath(renderer.sharedMesh), Does.StartWith(GeneratedMeshStore.Folder));
            Assert.That(renderer.sharedMesh.GetBlendShapeIndex("CheekPuffLeft"), Is.GreaterThanOrEqualTo(sourceCount));
            Assert.That(renderer.sharedMesh.GetBlendShapeIndex("LipFunnelLowerRight"), Is.GreaterThanOrEqualTo(sourceCount));
            Assert.That(sourceAsset.blendShapeCount, Is.EqualTo(sourceCount));
            Assert.That(sourceAsset.GetBlendShapeIndex("CheekPuffLeft"), Is.EqualTo(-1));
        }

        [Test]
        public void A_second_build_with_no_change_uses_the_cached_mesh()
        {
            var first = Apply(BuildAvatar(out var firstRenderer, out _));
            var second = Apply(BuildAvatar(out var secondRenderer, out _));

            Assert.That(first[0].FromCache, Is.False);
            Assert.That(second[0].FromCache, Is.True);
            Assert.That(secondRenderer.sharedMesh, Is.SameAs(firstRenderer.sharedMesh));
        }

        [Test]
        public void A_changed_setting_makes_a_new_mesh()
        {
            Apply(BuildAvatar(out var firstRenderer, out _));

            var root = BuildAvatar(out var secondRenderer, out var settings);
            settings.blendWidth = 0.02f;
            var second = Apply(root);

            Assert.That(second[0].FromCache, Is.False);
            Assert.That(secondRenderer.sharedMesh, Is.Not.SameAs(firstRenderer.sharedMesh));
        }

        [Test]
        public void An_avatar_with_no_converter_is_not_changed()
        {
            var root = BuildAvatar(out var renderer, out var settings);
            Object.DestroyImmediate(settings);

            var results = Apply(root);

            Assert.That(results, Is.Empty);
            Assert.That(renderer.sharedMesh, Is.SameAs(sourceAsset));
        }

        [Test]
        public void A_converter_on_an_editor_only_object_is_not_used()
        {
            var root = BuildAvatar(out var renderer, out var settings);
            settings.gameObject.tag = "EditorOnly";

            Assert.That(Apply(root), Is.Empty);
            Assert.That(renderer.sharedMesh, Is.SameAs(sourceAsset));
        }

        [Test]
        public void A_mesh_with_nothing_to_cut_is_left_alone()
        {
            var root = BuildAvatar(out _, out _);
            var other = new GameObject("Hair");
            other.transform.SetParent(root.transform);
            var plain = new Mesh { name = "Plain" };
            plain.SetVertices(new[] { Vector3.zero, Vector3.up, Vector3.right });
            plain.SetTriangles(new[] { 0, 1, 2 }, 0);
            plain.AddBlendShapeFrame("jawOpen", 100f, new[] { Vector3.down, Vector3.zero, Vector3.zero }, null, null);
            var otherRenderer = other.AddComponent<SkinnedMeshRenderer>();
            otherRenderer.sharedMesh = plain;

            var results = Apply(root);

            Assert.That(results, Has.Count.EqualTo(1));
            Assert.That(otherRenderer.sharedMesh, Is.SameAs(plain));
            Object.DestroyImmediate(plain);
        }

        [Test]
        public void The_build_hook_runs_before_pawlygon_ndmf_and_vrcfury()
        {
            Assert.That(new ConversionBuildHook().callbackOrder, Is.LessThan(-11500));
        }
    }
}
