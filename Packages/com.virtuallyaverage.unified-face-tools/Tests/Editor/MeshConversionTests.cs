using System.Linq;
using NUnit.Framework;
using UnifiedFaceTools.Core;
using UnityEngine;

namespace UnifiedFaceTools.Editor.Tests
{
    public class MeshConversionTests
    {
        GameObject holder;
        ArkitToUnifiedConverter settings;

        [SetUp]
        public void SetUp()
        {
            holder = new GameObject("Converter");
            settings = holder.AddComponent<ArkitToUnifiedConverter>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(holder);
        }

        Mesh Generate(Mesh source, out ConversionPlan plan, out SideFrame frame)
        {
            plan = ConversionPlanner.Plan(MeshConversion.BlendshapeNames(source), MeshConversion.OptionsFrom(settings));
            return MeshConversion.Generate(source, plan, settings, out frame);
        }

        static void AssertSum(Mesh generated, string source, params string[] parts)
        {
            var expected = TestFace.Deltas(generated, source);
            var total = new Vector3[expected.Length];
            foreach (var part in parts)
            {
                var deltas = TestFace.Deltas(generated, part);
                for (var i = 0; i < total.Length; i++) total[i] += deltas[i];
            }
            for (var i = 0; i < total.Length; i++)
            {
                Assert.That((total[i] - expected[i]).magnitude, Is.LessThan(1e-6f), $"vertex {i} of {source}");
            }
        }

        [Test]
        public void The_generated_blendshapes_are_added_at_the_end_and_the_source_is_not_changed()
        {
            var source = TestFace.Build();
            var sourceNames = MeshConversion.BlendshapeNames(source);

            var generated = Generate(source, out var plan, out _);

            Assert.That(plan.Generated.Select(g => g.Name), Is.EquivalentTo(new[]
            {
                "CheekPuffRight", "CheekPuffLeft",
                "LipFunnelUpperRight", "LipFunnelUpperLeft", "LipFunnelLowerRight", "LipFunnelLowerLeft",
            }));
            Assert.That(MeshConversion.BlendshapeNames(source), Is.EqualTo(sourceNames), "source mesh");
            var names = MeshConversion.BlendshapeNames(generated);
            Assert.That(names.Take(sourceNames.Length), Is.EqualTo(sourceNames), "indexes of the source blendshapes");
            Assert.That(names.Skip(sourceNames.Length), Is.EquivalentTo(plan.Generated.Select(g => g.Name)));
            Assert.That(generated.vertexCount, Is.EqualTo(source.vertexCount));
        }

        [Test]
        public void The_left_and_right_parts_add_up_to_the_source()
        {
            var generated = Generate(TestFace.Build(), out _, out _);
            AssertSum(generated, "cheekPuff", "CheekPuffLeft", "CheekPuffRight");
        }

        [Test]
        public void The_four_lip_parts_add_up_to_the_source()
        {
            var generated = Generate(TestFace.Build(), out _, out _);
            AssertSum(generated, "mouthFunnel", "LipFunnelUpperLeft", "LipFunnelUpperRight", "LipFunnelLowerLeft", "LipFunnelLowerRight");
        }

        [Test]
        public void Each_side_moves_only_its_own_side_with_a_soft_edge_at_the_centre()
        {
            var generated = Generate(TestFace.Build(), out _, out var frame);
            var left = TestFace.Deltas(generated, "CheekPuffLeft");
            var right = TestFace.Deltas(generated, "CheekPuffRight");

            Assert.That(frame.Detected, Is.True);
            Assert.That(frame.AxisX, Is.EqualTo(1f).Within(1e-5f), "the avatar's right is at positive X");
            Assert.That(frame.Center, Is.EqualTo(0f).Within(1e-5f));

            // The avatar's left is at negative X
            Assert.That(left[TestFace.Index(-3, 0)].z, Is.EqualTo(0.01f).Within(1e-6f));
            Assert.That(left[TestFace.Index(3, 0)].z, Is.EqualTo(0f).Within(1e-6f));
            Assert.That(right[TestFace.Index(3, 0)].z, Is.EqualTo(0.01f).Within(1e-6f));
            Assert.That(right[TestFace.Index(-3, 0)].z, Is.EqualTo(0f).Within(1e-6f));
            // On the centre line each side has half
            Assert.That(left[TestFace.Index(0, 0)].z, Is.EqualTo(0.005f).Within(1e-6f));
            Assert.That(right[TestFace.Index(0, 0)].z, Is.EqualTo(0.005f).Within(1e-6f));
        }

        [Test]
        public void Each_lip_part_moves_only_its_own_lip()
        {
            var generated = Generate(TestFace.Build(), out _, out _);
            var upperLeft = TestFace.Deltas(generated, "LipFunnelUpperLeft");
            var lowerRight = TestFace.Deltas(generated, "LipFunnelLowerRight");

            Assert.That(upperLeft[TestFace.Index(-2, 1)].z, Is.EqualTo(0.006f).Within(1e-6f), "upper left vertex");
            Assert.That(upperLeft[TestFace.Index(-2, -1)].z, Is.EqualTo(0f).Within(1e-6f), "lower left vertex");
            Assert.That(upperLeft[TestFace.Index(2, 1)].z, Is.EqualTo(0f).Within(1e-6f), "upper right vertex");
            Assert.That(lowerRight[TestFace.Index(2, -2)].z, Is.EqualTo(0.006f).Within(1e-6f), "lower right vertex");
            Assert.That(lowerRight[TestFace.Index(2, 2)].z, Is.EqualTo(0f).Within(1e-6f), "upper right vertex");
            // Vertices that the funnel moves and the references do not: they get their lip from their height
            Assert.That(upperLeft[TestFace.Index(-2, 3)].z, Is.EqualTo(0.006f).Within(1e-6f), "above the upper lip, left");
            Assert.That(lowerRight[TestFace.Index(2, -3)].z, Is.EqualTo(0.006f).Within(1e-6f), "below the lower lip, right");
        }

        [Test]
        public void A_mirrored_mesh_is_found_from_its_left_right_pair()
        {
            var generated = Generate(TestFace.Build(mirrored: true), out _, out var frame);
            var left = TestFace.Deltas(generated, "CheekPuffLeft");

            Assert.That(frame.Detected, Is.True);
            Assert.That(frame.AxisX, Is.EqualTo(-1f).Within(1e-5f), "the avatar's right is at negative X");
            Assert.That(left[TestFace.Index(3, 0)].z, Is.EqualTo(0.01f).Within(1e-6f));
            Assert.That(left[TestFace.Index(-3, 0)].z, Is.EqualTo(0f).Within(1e-6f));
        }

        [Test]
        public void The_left_direction_and_the_centre_can_be_set_by_hand()
        {
            settings.leftDirection = LeftDirection.PositiveX;
            settings.overrideCenter = true;
            settings.centerX = 0.02f;

            var generated = Generate(TestFace.Build(), out _, out var frame);
            var left = TestFace.Deltas(generated, "CheekPuffLeft");

            Assert.That(frame.AxisX, Is.EqualTo(-1f), "the avatar's right is at negative X");
            // The centre line is at X = 0.02. The axis points to negative X, so its position along the axis is -0.02.
            Assert.That(frame.Center, Is.EqualTo(-0.02f));
            Assert.That(left[TestFace.Index(4, 0)].z, Is.EqualTo(0.01f).Within(1e-6f));
            Assert.That(left[TestFace.Index(2, 0)].z, Is.EqualTo(0.005f).Within(1e-6f), "the new centre line");
            Assert.That(left[TestFace.Index(0, 0)].z, Is.EqualTo(0f).Within(1e-6f));
        }

        [Test]
        public void A_mesh_with_z_as_its_up_axis_is_cut_the_same_way()
        {
            // Models from Blender often have Z as the up axis of the mesh. The real avatar that showed this bug has.
            var generated = Generate(TestFace.Build(zUp: true), out var plan, out var frame);

            Assert.That(frame.Detected, Is.True);
            Assert.That(plan.Generated, Has.Count.EqualTo(6));
            AssertSum(generated, "mouthFunnel", "LipFunnelUpperLeft", "LipFunnelUpperRight", "LipFunnelLowerLeft", "LipFunnelLowerRight");

            // On this mesh the funnel moves vertices along Y, and "up" is Z
            var upperLeft = TestFace.Deltas(generated, "LipFunnelUpperLeft");
            var lowerRight = TestFace.Deltas(generated, "LipFunnelLowerRight");
            Assert.That(upperLeft[TestFace.Index(-2, 1)].magnitude, Is.EqualTo(0.006f).Within(1e-6f), "upper left vertex");
            Assert.That(upperLeft[TestFace.Index(-2, -1)].magnitude, Is.EqualTo(0f).Within(1e-6f), "lower left vertex");
            Assert.That(upperLeft[TestFace.Index(2, 1)].magnitude, Is.EqualTo(0f).Within(1e-6f), "upper right vertex");
            Assert.That(lowerRight[TestFace.Index(2, -2)].magnitude, Is.EqualTo(0.006f).Within(1e-6f), "lower right vertex");
            Assert.That(lowerRight[TestFace.Index(2, 2)].magnitude, Is.EqualTo(0f).Within(1e-6f), "upper right vertex");
            // Vertices that the funnel moves and the references do not: they get their lip from their height, which is Z here
            Assert.That(upperLeft[TestFace.Index(-2, 3)].magnitude, Is.EqualTo(0.006f).Within(1e-6f), "above the upper lip, left");
            Assert.That(upperLeft[TestFace.Index(-2, -3)].magnitude, Is.EqualTo(0f).Within(1e-6f), "below the lower lip, left");
            Assert.That(lowerRight[TestFace.Index(2, -3)].magnitude, Is.EqualTo(0.006f).Within(1e-6f), "below the lower lip, right");
        }

        [Test]
        public void A_multiplier_scales_the_generated_blendshape()
        {
            settings.overrides.Add(new KeyOverrideEntry { key = "CheekPuffLeft", multiplier = 0.5f });

            var generated = Generate(TestFace.Build(), out _, out _);

            Assert.That(TestFace.Deltas(generated, "CheekPuffLeft")[TestFace.Index(-3, 0)].z, Is.EqualTo(0.005f).Within(1e-6f));
            Assert.That(TestFace.Deltas(generated, "CheekPuffRight")[TestFace.Index(3, 0)].z, Is.EqualTo(0.01f).Within(1e-6f));
        }

        [Test]
        public void The_cache_key_changes_with_the_settings_that_change_the_result()
        {
            var source = TestFace.Build();
            string Key()
            {
                var plan = ConversionPlanner.Plan(MeshConversion.BlendshapeNames(source), MeshConversion.OptionsFrom(settings));
                return MeshConversion.SettingsKey(plan, settings, MeshGeometry.FromMesh(source));
            }

            var first = Key();
            Assert.That(Key(), Is.EqualTo(first));

            settings.blendWidth = 0.01f;
            var second = Key();
            Assert.That(second, Is.Not.EqualTo(first));

            settings.overrides.Add(new KeyOverrideEntry { key = "CheekPuffLeft", multiplier = 0.5f });
            Assert.That(Key(), Is.Not.EqualTo(second));
        }

        [Test]
        public void An_override_with_an_unknown_key_is_reported()
        {
            settings.overrides.Add(new KeyOverrideEntry { key = "NotAKey" });
            settings.overrides.Add(new KeyOverrideEntry { key = "JawOpen", skip = true });

            Assert.That(MeshConversion.UnknownOverrideKeys(settings), Is.EqualTo(new[] { "NotAKey" }));
            Assert.That(MeshConversion.OptionsFrom(settings).Overrides.Keys, Is.EqualTo(new[] { TrackingKey.JawOpen }));
        }
    }
}
