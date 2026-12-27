using System.Collections.Generic;
using System.Linq;
using UnifiedFaceTools.Core;
using Xunit;

public class PlannerTests
{
    static List<string> FullArkit(params string[] without) => ArkitShapes.Names.Where(n => !without.Contains(n)).ToList();

    [Fact]
    public void Full_arkit_avatar_covers_68_keys_and_generates_20()
    {
        var plan = ConversionPlanner.Plan(FullArkit());

        Assert.Equal(40, plan.Count(KeyStatus.Direct));
        Assert.Equal(8, plan.Count(KeyStatus.Shared));
        Assert.Equal(20, plan.Count(KeyStatus.Generated));
        Assert.Equal(34, plan.Count(KeyStatus.NoSource));
        Assert.Equal(68, plan.CoveredCount);
        Assert.Equal(PlanSeverity.None, plan.WorstSeverity);

        Assert.Equal(20, plan.Generated.Count);
        Assert.All(plan.Generated, g => Assert.True(TrackingKeys.TryParse(g.Name, out _), g.Name));
        Assert.True(plan.Lips.Available);
        Assert.Equal(2, plan.Lips.Upper.Count);
        Assert.Equal(2, plan.Lips.Lower.Count);
    }

    [Fact]
    public void Generated_shapes_have_the_exact_key_name_and_the_right_cut()
    {
        var plan = ConversionPlanner.Plan(FullArkit());

        var cheek = plan[TrackingKey.CheekPuffLeft];
        Assert.Equal("CheekPuffLeft", cheek.Output);
        Assert.Equal("cheekPuff", cheek.Generated.Source);
        Assert.Equal(FaceSide.Left, cheek.Generated.Side);
        Assert.Equal(LipHalf.Both, cheek.Generated.Lip);

        var funnel = plan[TrackingKey.LipFunnelLowerRight].Generated;
        Assert.Equal("mouthFunnel", funnel.Source);
        Assert.Equal(FaceSide.Right, funnel.Side);
        Assert.Equal(LipHalf.Lower, funnel.Lip);

        var mouth = plan[TrackingKey.MouthUpperLeft].Generated;
        Assert.Equal("mouthLeft", mouth.Source);
        Assert.Equal(FaceSide.Both, mouth.Side);
        Assert.Equal(LipHalf.Upper, mouth.Lip);
    }

    [Fact]
    public void Direct_and_shared_keys_point_to_the_source_and_generate_nothing()
    {
        var plan = ConversionPlanner.Plan(FullArkit());

        Assert.Equal("eyeBlinkLeft", plan[TrackingKey.EyeClosedLeft].Output);
        Assert.Null(plan[TrackingKey.EyeClosedLeft].Generated);
        Assert.Equal(KeyStatus.Shared, plan[TrackingKey.BrowPinchRight].Status);
        Assert.Equal("browDownRight", plan[TrackingKey.BrowPinchRight].Output);
        Assert.Equal("browDownRight", plan[TrackingKey.BrowLowererRight].Output);
    }

    [Fact]
    public void With_no_way_to_tell_the_lips_apart_the_lip_cuts_fall_back_to_the_source_with_a_warning()
    {
        // No blendshape for the upper lip, and none that opens the mouth
        var plan = ConversionPlanner.Plan(FullArkit("mouthUpperUpLeft", "mouthUpperUpRight", "jawOpen"));

        Assert.False(plan.Lips.Available);
        Assert.Equal(8, plan.Count(KeyStatus.Generated));   // the left/right only cuts
        Assert.Equal(12, plan.Count(KeyStatus.Combined));   // funnel, pucker, mouth left/right
        var funnel = plan[TrackingKey.LipFunnelUpperLeft];
        Assert.Equal("mouthFunnel", funnel.Output);
        Assert.Equal(PlanSeverity.Warning, funnel.Severity);
        Assert.Contains("lips apart", funnel.Message);
        Assert.Equal(3, plan.Count(KeyStatus.MissingSource));
    }

    [Fact]
    public void Without_a_blendshape_for_each_lip_the_mouth_open_blendshape_is_used()
    {
        var plan = ConversionPlanner.Plan(FullArkit("mouthUpperUpLeft", "mouthUpperUpRight"));

        Assert.False(plan.Lips.HasBothLips);
        Assert.True(plan.Lips.Available);
        Assert.Equal(20, plan.Count(KeyStatus.Generated));
        Assert.Equal(0, plan.Count(KeyStatus.Combined));
        // The plan says that the weaker evidence was used, on the keys that it affects and on no other
        Assert.Equal(PlanSeverity.Info, plan[TrackingKey.LipFunnelUpperLeft].Severity);
        Assert.Contains("jawOpen", plan[TrackingKey.LipFunnelUpperLeft].Message);
        Assert.Equal(PlanSeverity.None, plan[TrackingKey.CheekPuffLeft].Severity);
    }

    [Fact]
    public void A_bare_minimum_avatar_reports_what_is_missing()
    {
        var plan = ConversionPlanner.Plan(new[] { "jawOpen", "mouthSmileLeft", "mouthSmileRight", "Blink", "vrc.v_aa" });

        Assert.Equal(1, plan.Count(KeyStatus.Direct));
        Assert.Equal(4, plan.Count(KeyStatus.Shared));
        Assert.Equal(0, plan.Count(KeyStatus.Generated));
        Assert.Equal(63, plan.Count(KeyStatus.MissingSource));
        Assert.Equal(34, plan.Count(KeyStatus.NoSource));
        Assert.Equal(5, plan.CoveredCount);
        Assert.False(plan[TrackingKey.EyeClosedLeft].IsCovered);
    }

    [Fact]
    public void An_empty_mesh_covers_nothing_and_does_not_fail()
    {
        var plan = ConversionPlanner.Plan(new string[0]);
        Assert.Equal(0, plan.CoveredCount);
        Assert.Empty(plan.Generated);
        Assert.Empty(plan.SidePairs);
    }

    [Fact]
    public void A_blendshape_with_the_key_name_is_kept_and_only_the_other_side_is_generated()
    {
        var names = FullArkit();
        names.Add("CheekPuffRight");
        var plan = ConversionPlanner.Plan(names);

        Assert.Equal(KeyStatus.Existing, plan[TrackingKey.CheekPuffRight].Status);
        Assert.Equal("CheekPuffRight", plan[TrackingKey.CheekPuffRight].Output);
        Assert.Equal(KeyStatus.Generated, plan[TrackingKey.CheekPuffLeft].Status);
        Assert.DoesNotContain(plan.Generated, g => g.Name == "CheekPuffRight");
    }

    [Fact]
    public void Sources_are_found_with_no_regard_to_case_but_the_exact_name_wins()
    {
        var plan = ConversionPlanner.Plan(new[] { "CheekPuff", "JAWOPEN", "jawOpen" });

        Assert.Equal("CheekPuff", plan[TrackingKey.CheekPuffLeft].Generated.Source);
        // "JAWOPEN" has the key's name in another case, and comes first
        Assert.Equal(KeyStatus.Existing, plan[TrackingKey.JawOpen].Status);
        Assert.Equal("JAWOPEN", plan[TrackingKey.JawOpen].Output);
    }

    [Fact]
    public void An_override_source_supplies_a_key_that_arkit_does_not_have()
    {
        var options = new PlanOptions();
        options.Overrides[TrackingKey.CheekSuckLeft] = new KeyOverride { Source = "cheek_suck", Multiplier = 0.8f };
        var plan = ConversionPlanner.Plan(new[] { "cheek_suck" }, options);

        var key = plan[TrackingKey.CheekSuckLeft];
        Assert.Equal(KeyStatus.Generated, key.Status);
        Assert.Equal("CheekSuckLeft", key.Output);
        Assert.Equal("cheek_suck", key.Generated.Source);
        Assert.Equal(FaceSide.Left, key.Generated.Side);
        Assert.Equal(0.8f, key.Generated.Weight);
        Assert.Equal(PlanSeverity.Info, key.Severity);
    }

    [Fact]
    public void An_override_source_that_is_not_on_the_mesh_is_an_error_and_the_automatic_source_is_used()
    {
        var options = new PlanOptions();
        options.Overrides[TrackingKey.CheekPuffLeft] = new KeyOverride { Source = "does_not_exist" };
        options.Overrides[TrackingKey.CheekSuckLeft] = new KeyOverride { Source = "does_not_exist" };
        var plan = ConversionPlanner.Plan(FullArkit(), options);

        var puff = plan[TrackingKey.CheekPuffLeft];
        Assert.Equal(KeyStatus.Generated, puff.Status);
        Assert.Equal("cheekPuff", puff.Generated.Source);
        Assert.Equal(PlanSeverity.Error, puff.Severity);

        var suck = plan[TrackingKey.CheekSuckLeft];
        Assert.Equal(KeyStatus.NoSource, suck.Status);
        Assert.Equal(PlanSeverity.Error, suck.Severity);
        Assert.Equal(PlanSeverity.Error, plan.WorstSeverity);
    }

    [Fact]
    public void A_skipped_key_is_not_covered()
    {
        var options = new PlanOptions();
        options.Overrides[TrackingKey.JawOpen] = new KeyOverride { Skip = true };
        var plan = ConversionPlanner.Plan(FullArkit(), options);

        Assert.Equal(KeyStatus.Skipped, plan[TrackingKey.JawOpen].Status);
        Assert.False(plan[TrackingKey.JawOpen].IsCovered);
    }

    [Fact]
    public void A_multiplier_on_a_key_that_is_not_generated_is_flagged()
    {
        var options = new PlanOptions();
        options.Overrides[TrackingKey.JawOpen] = new KeyOverride { Multiplier = 0.5f };
        options.Overrides[TrackingKey.CheekPuffLeft] = new KeyOverride { Multiplier = 0.5f };
        var plan = ConversionPlanner.Plan(FullArkit(), options);

        Assert.Equal(PlanSeverity.Warning, plan[TrackingKey.JawOpen].Severity);
        Assert.Equal(0.5f, plan[TrackingKey.CheekPuffLeft].Generated.Weight);
        Assert.Equal(PlanSeverity.None, plan[TrackingKey.CheekPuffLeft].Severity);
    }

    [Fact]
    public void Turning_the_side_split_off_leaves_the_sources_as_one()
    {
        var plan = ConversionPlanner.Plan(FullArkit(), new PlanOptions { SplitSides = false });

        Assert.Equal(KeyStatus.Combined, plan[TrackingKey.CheekPuffLeft].Status);
        Assert.Equal("cheekPuff", plan[TrackingKey.CheekPuffLeft].Output);
        // Upper/lower only cuts are still made
        Assert.Equal(KeyStatus.Generated, plan[TrackingKey.MouthUpperLeft].Status);
        Assert.Equal(4, plan.Count(KeyStatus.Generated));
    }

    [Fact]
    public void Side_pairs_are_the_left_and_right_shapes_that_are_both_on_the_mesh()
    {
        var plan = ConversionPlanner.Plan(new[] { "eyeBlinkLeft", "eyeBlinkRight", "mouthSmileLeft", "cheekSquintRight" });

        var pair = Assert.Single(plan.SidePairs);
        Assert.Equal("eyeBlinkLeft", pair.Left);
        Assert.Equal("eyeBlinkRight", pair.Right);
    }

    [Fact]
    public void A_full_arkit_avatar_has_18_side_pairs_with_no_duplicates()
    {
        var plan = ConversionPlanner.Plan(FullArkit());

        // 16 from direct keys, and browDown and mouthSmile, which two keys each share
        Assert.Equal(18, plan.SidePairs.Count);
        Assert.Equal(18, plan.SidePairs.Select(p => p.Left + "/" + p.Right).Distinct().Count());
        Assert.Contains(plan.SidePairs, p => p.Left == "mouthSmileLeft" && p.Right == "mouthSmileRight");
        Assert.Contains(plan.SidePairs, p => p.Left == "browDownLeft" && p.Right == "browDownRight");
    }

    [Fact]
    public void A_blendshape_that_opens_the_mouth_is_enough_to_cut_the_lips()
    {
        // No mouthUpperUp or mouthLowerDown, but jawOpen is there
        var plan = ConversionPlanner.Plan(new[] { "mouthFunnel", "jawOpen" });

        Assert.False(plan.Lips.HasBothLips);
        Assert.Equal(new[] { "jawOpen" }, plan.Lips.MouthOpen);
        Assert.True(plan.Lips.Available);
        Assert.Equal(KeyStatus.Generated, plan[TrackingKey.LipFunnelUpperLeft].Status);
    }

    [Fact]
    public void The_mouth_open_blendshape_can_have_any_name_when_the_caller_gives_it()
    {
        var options = new PlanOptions();
        options.MouthOpenReferences.Add("Ah");
        var plan = ConversionPlanner.Plan(new[] { "mouthFunnel", "Ah", "jawOpen" }, options);

        // What the caller gives is used in place of the name jawOpen
        Assert.Equal(new[] { "Ah" }, plan.Lips.MouthOpen);
        Assert.Equal(KeyStatus.Generated, plan[TrackingKey.LipFunnelUpperLeft].Status);
    }

    [Fact]
    public void A_mesh_with_no_standard_name_at_all_is_converted_from_overrides()
    {
        var options = new PlanOptions();
        options.MouthOpenReferences.Add("Ah");
        options.Overrides[TrackingKey.CheekPuffLeft] = new KeyOverride { Source = "Puff" };
        options.Overrides[TrackingKey.CheekPuffRight] = new KeyOverride { Source = "Puff" };
        options.Overrides[TrackingKey.LipFunnelUpperLeft] = new KeyOverride { Source = "Kiss" };
        options.Overrides[TrackingKey.LipFunnelLowerRight] = new KeyOverride { Source = "Kiss" };
        options.Overrides[TrackingKey.JawOpen] = new KeyOverride { Source = "Ah" };
        var plan = ConversionPlanner.Plan(new[] { "Puff", "Kiss", "Ah" }, options);

        Assert.Equal(5, plan.Generated.Count);
        Assert.Empty(plan.SidePairs);
        var puff = plan[TrackingKey.CheekPuffLeft].Generated;
        Assert.Equal(FaceSide.Left, puff.Side);
        var funnel = plan[TrackingKey.LipFunnelLowerRight].Generated;
        Assert.Equal(FaceSide.Right, funnel.Side);
        Assert.Equal(LipHalf.Lower, funnel.Lip);
        // JawOpen is a centre key: the full source, with the key's name
        var jaw = plan[TrackingKey.JawOpen].Generated;
        Assert.Equal("JawOpen", jaw.Name);
        Assert.Equal(FaceSide.Both, jaw.Side);
        Assert.Equal(LipHalf.Both, jaw.Lip);
    }

    [Fact]
    public void Lip_references_can_be_set_by_hand()
    {
        var options = new PlanOptions();
        options.UpperLipReferences.Add("upper_lip_only");
        options.LowerLipReferences.Add("lower_lip_only");
        var plan = ConversionPlanner.Plan(new[] { "mouthFunnel", "upper_lip_only", "lower_lip_only" }, options);

        Assert.True(plan.Lips.Available);
        Assert.Equal(KeyStatus.Generated, plan[TrackingKey.LipFunnelUpperLeft].Status);
    }
}
