using System;
using System.Collections.Generic;
using UnifiedFaceTools.Core;
using Xunit;

public class SplitMaskTests
{
    static readonly float[] X = { -0.05f, -0.01f, -0.002f, 0f, 0.002f, 0.01f, 0.05f };

    [Fact]
    public void Left_and_right_weights_add_up_to_one()
    {
        var frame = SideFrame.Default;
        var left = SplitMasks.SideWeights(X, frame, FaceSide.Left, 0.005f);
        var right = SplitMasks.SideWeights(X, frame, FaceSide.Right, 0.005f);

        for (var i = 0; i < X.Length; i++) Assert.Equal(1f, left[i] + right[i], 5);
    }

    [Fact]
    public void Left_is_negative_x_by_default_and_the_centre_is_half()
    {
        var left = SplitMasks.SideWeights(X, SideFrame.Default, FaceSide.Left, 0.005f);

        Assert.Equal(1f, left[0]);
        Assert.Equal(1f, left[1]);
        Assert.InRange(left[2], 0.5f, 1f);
        Assert.Equal(0.5f, left[3], 5);
        Assert.InRange(left[4], 0f, 0.5f);
        Assert.Equal(0f, left[5]);
        Assert.Equal(0f, left[6]);
    }

    [Fact]
    public void A_zero_blend_width_is_a_hard_cut()
    {
        var right = SplitMasks.SideWeights(X, SideFrame.Default, FaceSide.Right, 0f);
        Assert.Equal(new[] { 0f, 0f, 0f, 0.5f, 1f, 1f, 1f }, right);
    }

    [Fact]
    public void Both_sides_is_all_ones()
    {
        Assert.All(SplitMasks.SideWeights(X, SideFrame.Default, FaceSide.Both, 0.005f), w => Assert.Equal(1f, w));
    }

    static readonly float[] Zero4 = { 0f, 0f, 0f, 0f };

    [Fact]
    public void Sides_are_detected_from_where_a_pair_moves_not_from_the_default()
    {
        // The Left-named shape moves vertices at positive X: this mesh is mirrored, and its centre is at X = 0.1
        var x = new[] { 0.0f, 0.05f, 0.15f, 0.2f };
        var leftNamed = new[] { 0f, 0f, 1f, 1f };
        var rightNamed = new[] { 1f, 1f, 0f, 0f };

        var frame = SplitMasks.DetectSides(x, Zero4, Zero4, new List<(float[], float[])> { (leftNamed, rightNamed) });

        Assert.True(frame.Detected);
        // The axis points to the avatar's right, which is negative X here
        Assert.Equal(-1f, frame.AxisX, 5);
        Assert.Equal(0f, frame.AxisY, 5);
        Assert.Equal(0f, frame.AxisZ, 5);
        Assert.Equal(-0.1f, frame.Center, 5);

        var along = SplitMasks.Project(x, Zero4, Zero4, frame.AxisX, frame.AxisY, frame.AxisZ);
        Assert.Equal(new[] { 0f, 0f, 1f, 1f }, SplitMasks.SideWeights(along, frame, FaceSide.Left, 0.01f));
        Assert.Equal(new[] { 1f, 1f, 0f, 0f }, SplitMasks.SideWeights(along, frame, FaceSide.Right, 0.01f));
    }

    [Fact]
    public void The_left_right_axis_can_be_any_axis_of_the_mesh()
    {
        // The sides of this mesh are along Z. X and Y have other values that must not matter.
        var x = new[] { 3f, 3f, 3f, 3f };
        var y = new[] { 1f, 2f, 1f, 2f };
        var z = new[] { -0.2f, -0.1f, 0.1f, 0.2f };
        var leftNamed = new[] { 1f, 1f, 0f, 0f };
        var rightNamed = new[] { 0f, 0f, 1f, 1f };

        var frame = SplitMasks.DetectSides(x, y, z, new List<(float[], float[])> { (leftNamed, rightNamed) });

        Assert.True(frame.Detected);
        Assert.Equal(0f, frame.AxisX, 5);
        Assert.Equal(0f, frame.AxisY, 5);
        Assert.Equal(1f, frame.AxisZ, 5);
        Assert.Equal(0f, frame.Center, 5);
        var along = SplitMasks.Project(x, y, z, frame.AxisX, frame.AxisY, frame.AxisZ);
        Assert.Equal(new[] { 1f, 1f, 0f, 0f }, SplitMasks.SideWeights(along, frame, FaceSide.Left, 0.01f));
    }

    [Fact]
    public void Pairs_that_do_not_agree_on_a_direction_are_not_a_face()
    {
        // One pair says right is +X, one says right is +Y, one says right is -X: a display panel, not a face
        var x = new[] { -1f, 1f, 0f, 0f };
        var y = new[] { 0f, 0f, -1f, 1f };
        var first = (new[] { 1f, 0f, 0f, 0f }, new[] { 0f, 1f, 0f, 0f });
        var second = (new[] { 0f, 0f, 1f, 0f }, new[] { 0f, 0f, 0f, 1f });
        var third = (new[] { 0f, 1f, 0f, 0f }, new[] { 1f, 0f, 0f, 0f });

        var frame = SplitMasks.DetectSides(x, y, Zero4, new List<(float[], float[])> { first, second, third });

        Assert.False(frame.Detected);
        Assert.Equal(1f, frame.AxisX);
    }

    [Fact]
    public void One_pair_with_swapped_names_does_not_change_the_direction_of_many()
    {
        var x = new[] { -1f, 1f, 0f, 0f };
        var good = (new[] { 1f, 0f, 0f, 0f }, new[] { 0f, 1f, 0f, 0f });
        var swapped = (new[] { 0f, 1f, 0f, 0f }, new[] { 1f, 0f, 0f, 0f });
        var pairs = new List<(float[], float[])>();
        for (var i = 0; i < 15; i++) pairs.Add(good);
        pairs.Add(swapped);

        var frame = SplitMasks.DetectSides(x, Zero4, Zero4, pairs);

        Assert.True(frame.Detected);
        Assert.Equal(1f, frame.AxisX, 5);
    }

    [Fact]
    public void With_no_usable_pair_the_default_frame_is_used_and_marked_not_detected()
    {
        var x = new[] { -1f, 1f };
        var zero = new[] { 0f, 0f };
        var still = new[] { 0f, 0f };

        Assert.False(SplitMasks.DetectSides(x, zero, zero, new List<(float[], float[])>()).Detected);
        Assert.False(SplitMasks.DetectSides(x, zero, zero, new List<(float[], float[])> { (still, still) }).Detected);
        Assert.False(SplitMasks.DetectSides(x, zero, zero, null).Detected);
        // The default: the avatar's right is at positive X, the centre line is at 0
        Assert.Equal(1f, SideFrame.Default.AxisX);
        Assert.Equal(0f, SideFrame.Default.Center);
    }

    [Fact]
    public void The_centre_along_a_given_direction_is_between_the_two_shapes_of_a_pair()
    {
        var along = new[] { 0.0f, 0.05f, 0.15f, 0.2f };
        var left = new[] { 1f, 1f, 0f, 0f };
        var right = new[] { 0f, 0f, 1f, 1f };

        Assert.True(SplitMasks.CenterAlong(along, new List<(float[], float[])> { (left, right) }, out var center));
        Assert.Equal(0.1f, center, 5);
        Assert.False(SplitMasks.CenterAlong(along, new List<(float[], float[])>(), out _));
    }

    [Fact]
    public void Lip_heights_use_the_direction_between_the_lips_whatever_the_up_axis_is()
    {
        // The up axis of this mesh is Z: the upper lip is at higher Z. Y is depth and must not decide.
        var x = new[] { 0f, 0f, 0f, 0f };
        var y = new[] { 5f, -5f, 5f, -5f };
        var z = new[] { 0.02f, 0.02f, -0.02f, -0.02f };
        var upper = new[] { 1f, 1f, 0f, 0f };
        var lower = new[] { 0f, 0f, 1f, 1f };

        var heights = SplitMasks.LipHeights(x, y, z, upper, lower);

        Assert.Equal(new[] { 0.02f, 0.02f, -0.02f, -0.02f }, heights);
        Assert.Null(SplitMasks.LipHeights(x, y, z, new float[4], lower));
        Assert.Equal(new[] { 1f, 1f, 0f, 0f }, SplitMasks.UpperLipWeights(heights, upper, lower));
    }

    [Fact]
    public void Lip_weights_follow_the_reference_shapes_where_they_move()
    {
        // 0,1: upper lip. 2,3: lower lip. 4: a corner that both move.
        var y = new[] { 0.02f, 0.015f, -0.015f, -0.02f, 0f };
        var upper = new[] { 1f, 0.8f, 0f, 0f, 0.3f };
        var lower = new[] { 0f, 0f, 0.8f, 1f, 0.3f };

        var weights = SplitMasks.UpperLipWeights(y, upper, lower);

        Assert.Equal(1f, weights[0], 5);
        Assert.Equal(1f, weights[1], 5);
        Assert.Equal(0f, weights[2], 5);
        Assert.Equal(0f, weights[3], 5);
        Assert.Equal(0.5f, weights[4], 5);
    }

    [Fact]
    public void Lip_weights_use_height_for_vertices_the_reference_shapes_do_not_move()
    {
        // 0: upper lip, 1: lower lip, 2: above the lips and still, 3: below and still, 4: on the line and still
        var y = new[] { 0.02f, -0.02f, 0.05f, -0.05f, 0f };
        var upper = new[] { 1f, 0f, 0f, 0f, 0f };
        var lower = new[] { 0f, 1f, 0f, 0f, 0f };

        var weights = SplitMasks.UpperLipWeights(y, upper, lower);

        Assert.Equal(1f, weights[2], 5);
        Assert.Equal(0f, weights[3], 5);
        Assert.Equal(0.5f, weights[4], 5);
    }

    [Fact]
    public void Lip_weights_work_on_a_mesh_that_is_upside_down()
    {
        var y = new[] { -0.02f, 0.02f, -0.05f };
        var upper = new[] { 1f, 0f, 0f };
        var lower = new[] { 0f, 1f, 0f };

        var weights = SplitMasks.UpperLipWeights(y, upper, lower);

        Assert.Equal(1f, weights[0], 5);
        Assert.Equal(0f, weights[1], 5);
        Assert.Equal(1f, weights[2], 5);   // still, and on the upper lip's side of the line
    }

    [Fact]
    public void Without_a_usable_reference_each_lip_gets_half()
    {
        var y = new[] { 0.02f, -0.02f };
        var none = new[] { 0f, 0f };
        var some = new[] { 1f, 0f };

        Assert.All(SplitMasks.UpperLipWeights(y, none, some), w => Assert.Equal(0.5f, w));
    }

    [Fact]
    public void A_mouth_open_shape_gives_the_lips_from_what_goes_down()
    {
        // chin, lower lip, mouth corner, upper lip, nose
        var height = new[] { -0.04f, -0.01f, 0f, 0.01f, 0.04f };
        var down = new[] { 0.010f, 0.008f, 0.002f, 0f, 0f };

        var weights = SplitMasks.UpperLipWeightsFromMouthOpen(height, down);

        Assert.Equal(0f, weights[0], 5);          // chin: lower
        Assert.Equal(0f, weights[1], 5);          // lower lip: lower
        Assert.InRange(weights[2], 0.3f, 0.6f);   // corner: shared
        Assert.Equal(1f, weights[3], 5);          // upper lip: upper
        Assert.Equal(1f, weights[4], 5);          // nose: upper
    }

    [Fact]
    public void A_vertex_below_the_lower_lip_is_on_the_lower_side_when_the_shape_does_not_move_it()
    {
        // A viseme that moves only the lips: the chin and the jaw line stay where they are
        // jaw line, chin, lower lip, lower lip, upper lip
        var height = new[] { -0.06f, -0.04f, -0.012f, -0.008f, 0.01f };
        var down = new[] { 0f, 0f, 0.008f, 0.008f, 0f };

        var weights = SplitMasks.UpperLipWeightsFromMouthOpen(height, down);

        Assert.Equal(0f, weights[0], 5);
        Assert.Equal(0f, weights[1], 5);
        Assert.Equal(0f, weights[2], 5);
        Assert.Equal(0f, weights[3], 5);
        Assert.Equal(1f, weights[4], 5);
    }

    [Fact]
    public void A_shape_that_does_not_open_the_mouth_gives_each_lip_half()
    {
        var height = new[] { -0.01f, 0.01f };
        Assert.All(SplitMasks.UpperLipWeightsFromMouthOpen(height, new float[2]), w => Assert.Equal(0.5f, w));
    }

    [Fact]
    public void The_four_parts_of_a_shape_add_up_to_the_source()
    {
        var x = new[] { -0.02f, -0.001f, 0.001f, 0.02f, 0f };
        var y = new[] { 0.01f, 0.012f, -0.011f, -0.01f, 0f };
        var upper = new[] { 1f, 1f, 0f, 0f, 0.2f };
        var lower = new[] { 0f, 0f, 1f, 1f, 0.2f };
        var lip = SplitMasks.UpperLipWeights(y, upper, lower);

        var total = new float[x.Length];
        foreach (var side in new[] { FaceSide.Left, FaceSide.Right })
        {
            var sideWeights = SplitMasks.SideWeights(x, SideFrame.Default, side, 0.005f);
            foreach (var half in new[] { LipHalf.Upper, LipHalf.Lower })
            {
                var part = SplitMasks.Combine(sideWeights, lip, half);
                for (var i = 0; i < total.Length; i++) total[i] += part[i];
            }
        }

        Assert.All(total, t => Assert.Equal(1f, t, 5));
    }

    [Fact]
    public void Combine_applies_the_multiplier_and_needs_lip_weights_only_for_a_lip_cut()
    {
        var side = new[] { 1f, 0.5f };

        Assert.Equal(new[] { 0.8f, 0.4f }, SplitMasks.Combine(side, null, LipHalf.Both, 0.8f));
        Assert.Throws<ArgumentNullException>(() => SplitMasks.Combine(side, null, LipHalf.Upper));
    }
}
