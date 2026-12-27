using System.Linq;
using UnifiedFaceTools.Core;
using Xunit;

public class RuleTests
{
    [Fact]
    public void There_are_102_keys_in_sdk_order()
    {
        Assert.Equal(102, TrackingKeys.Count);
        Assert.Equal(102, TrackingKeys.All.Count);
        // Indexes from VRChat's OSC face tracking docs
        Assert.Equal(0, (int)TrackingKey.EyeLookOutRight);
        Assert.Equal(8, (int)TrackingKey.EyeClosedRight);
        Assert.Equal(36, (int)TrackingKey.JawOpen);
        Assert.Equal(43, (int)TrackingKey.MouthClosed);
        Assert.Equal(62, (int)TrackingKey.NoseSneerRight);
        Assert.Equal(86, (int)TrackingKey.TongueOut);
        Assert.Equal(101, (int)TrackingKey.NeckFlexLeft);
    }

    [Fact]
    public void There_are_52_arkit_shapes()
    {
        Assert.Equal(52, ArkitShapes.Names.Count);
        Assert.Equal(52, ArkitShapes.Names.Distinct().Count());
    }

    [Fact]
    public void Categories_match_the_coverage_map()
    {
        int Count(CoverageCategory c) => ArkitConversion.Rules.Count(r => r.Category == c);
        Assert.Equal(40, Count(CoverageCategory.Direct));
        Assert.Equal(20, Count(CoverageCategory.Split));
        Assert.Equal(8, Count(CoverageCategory.Shared));
        Assert.Equal(34, Count(CoverageCategory.None));
    }

    [Fact]
    public void Every_arkit_shape_is_used_and_every_source_is_an_arkit_shape()
    {
        var used = ArkitConversion.Rules.Where(r => r.ArkitSource != null).Select(r => r.ArkitSource).Distinct().ToList();
        Assert.Equal(52, used.Count);
        Assert.All(used, name => Assert.True(ArkitShapes.Contains(name), name));
        Assert.All(ArkitConversion.Rules.Where(r => r.Category == CoverageCategory.None), r => Assert.Null(r.ArkitSource));
    }

    [Fact]
    public void Split_sources_are_the_eight_combined_arkit_shapes()
    {
        var sources = ArkitConversion.Rules.Where(r => r.Category == CoverageCategory.Split).Select(r => r.ArkitSource).Distinct().OrderBy(s => s);
        Assert.Equal(new[] { "browInnerUp", "cheekPuff", "mouthFunnel", "mouthLeft", "mouthPucker", "mouthRight", "mouthRollLower", "mouthRollUpper" }, sources);
    }

    [Fact]
    public void Direction_keys_are_not_a_side_of_the_face()
    {
        Assert.Equal(FaceSide.Right, TrackingKeys.SideOf(TrackingKey.CheekPuffRight));
        Assert.Equal(FaceSide.Left, TrackingKeys.SideOf(TrackingKey.EyeLookOutLeft));
        Assert.Equal(FaceSide.Both, TrackingKeys.SideOf(TrackingKey.JawRight));
        Assert.Equal(FaceSide.Both, TrackingKeys.SideOf(TrackingKey.MouthUpperLeft));
        Assert.Equal(FaceSide.Both, TrackingKeys.SideOf(TrackingKey.TongueTwistRight));
        Assert.Equal(FaceSide.Both, TrackingKeys.SideOf(TrackingKey.JawOpen));
    }
}
