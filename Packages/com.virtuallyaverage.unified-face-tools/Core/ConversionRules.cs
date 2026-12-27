using System.Collections.Generic;
using K = UnifiedFaceTools.Core.TrackingKey;

namespace UnifiedFaceTools.Core
{
    /// <summary>How a tracking key relates to the ARKit set. See Docs/arkit-to-unified-expressions.md.</summary>
    public enum CoverageCategory
    {
        /// <summary>An ARKit shape has the same meaning.</summary>
        Direct,
        /// <summary>An ARKit shape has this key and others in it. It must be cut left/right, upper/lower, or both.</summary>
        Split,
        /// <summary>An ARKit shape has this key and another that moves the same area. A cut cannot separate them.</summary>
        Shared,
        /// <summary>ARKit has no shape for this key.</summary>
        None,
    }

    public sealed class ConversionRule
    {
        public K Key { get; }
        public CoverageCategory Category { get; }
        /// <summary>The ARKit shape that supplies the key. Null when the category is None.</summary>
        public string ArkitSource { get; }
        /// <summary>The side of the source to keep. Both when no left/right cut is necessary.</summary>
        public FaceSide Side { get; }
        /// <summary>The lip of the source to keep. Both when no upper/lower cut is necessary.</summary>
        public LipHalf Lip { get; }

        internal ConversionRule(K key, CoverageCategory category, string arkitSource, FaceSide side, LipHalf lip)
        {
            Key = key;
            Category = category;
            ArkitSource = arkitSource;
            Side = side;
            Lip = lip;
        }
    }

    /// <summary>The rule for each tracking key when the source is an ARKit avatar.</summary>
    public static class ArkitConversion
    {
        static readonly ConversionRule[] rules = Build();

        public static IReadOnlyList<ConversionRule> Rules => rules;

        public static ConversionRule RuleFor(K key) => rules[(int)key];

        static ConversionRule[] Build()
        {
            var table = new ConversionRule[TrackingKeys.Count];

            void Set(K key, CoverageCategory category, string source, FaceSide side = FaceSide.Both, LipHalf lip = LipHalf.Both)
            {
                table[(int)key] = new ConversionRule(key, category, source, side, lip);
            }

            // Same meaning, different name
            Set(K.EyeClosedRight, CoverageCategory.Direct, "eyeBlinkRight");
            Set(K.EyeClosedLeft, CoverageCategory.Direct, "eyeBlinkLeft");
            Set(K.MouthClosed, CoverageCategory.Direct, "mouthClose");
            Set(K.MouthRaiserUpper, CoverageCategory.Direct, "mouthShrugUpper");
            Set(K.MouthRaiserLower, CoverageCategory.Direct, "mouthShrugLower");

            // Two keys in the same area of one ARKit shape
            Set(K.BrowPinchRight, CoverageCategory.Shared, "browDownRight");
            Set(K.BrowLowererRight, CoverageCategory.Shared, "browDownRight");
            Set(K.BrowPinchLeft, CoverageCategory.Shared, "browDownLeft");
            Set(K.BrowLowererLeft, CoverageCategory.Shared, "browDownLeft");
            Set(K.MouthCornerPullRight, CoverageCategory.Shared, "mouthSmileRight");
            Set(K.MouthCornerSlantRight, CoverageCategory.Shared, "mouthSmileRight");
            Set(K.MouthCornerPullLeft, CoverageCategory.Shared, "mouthSmileLeft");
            Set(K.MouthCornerSlantLeft, CoverageCategory.Shared, "mouthSmileLeft");

            // Left/right cut
            Set(K.BrowInnerUpRight, CoverageCategory.Split, "browInnerUp", FaceSide.Right);
            Set(K.BrowInnerUpLeft, CoverageCategory.Split, "browInnerUp", FaceSide.Left);
            Set(K.CheekPuffRight, CoverageCategory.Split, "cheekPuff", FaceSide.Right);
            Set(K.CheekPuffLeft, CoverageCategory.Split, "cheekPuff", FaceSide.Left);
            Set(K.LipSuckUpperRight, CoverageCategory.Split, "mouthRollUpper", FaceSide.Right);
            Set(K.LipSuckUpperLeft, CoverageCategory.Split, "mouthRollUpper", FaceSide.Left);
            Set(K.LipSuckLowerRight, CoverageCategory.Split, "mouthRollLower", FaceSide.Right);
            Set(K.LipSuckLowerLeft, CoverageCategory.Split, "mouthRollLower", FaceSide.Left);

            // Left/right and upper/lower cut
            Set(K.LipFunnelUpperRight, CoverageCategory.Split, "mouthFunnel", FaceSide.Right, LipHalf.Upper);
            Set(K.LipFunnelUpperLeft, CoverageCategory.Split, "mouthFunnel", FaceSide.Left, LipHalf.Upper);
            Set(K.LipFunnelLowerRight, CoverageCategory.Split, "mouthFunnel", FaceSide.Right, LipHalf.Lower);
            Set(K.LipFunnelLowerLeft, CoverageCategory.Split, "mouthFunnel", FaceSide.Left, LipHalf.Lower);
            Set(K.LipPuckerUpperRight, CoverageCategory.Split, "mouthPucker", FaceSide.Right, LipHalf.Upper);
            Set(K.LipPuckerUpperLeft, CoverageCategory.Split, "mouthPucker", FaceSide.Left, LipHalf.Upper);
            Set(K.LipPuckerLowerRight, CoverageCategory.Split, "mouthPucker", FaceSide.Right, LipHalf.Lower);
            Set(K.LipPuckerLowerLeft, CoverageCategory.Split, "mouthPucker", FaceSide.Left, LipHalf.Lower);

            // Upper/lower cut. Right and Left are the direction of movement here.
            Set(K.MouthUpperRight, CoverageCategory.Split, "mouthRight", FaceSide.Both, LipHalf.Upper);
            Set(K.MouthLowerRight, CoverageCategory.Split, "mouthRight", FaceSide.Both, LipHalf.Lower);
            Set(K.MouthUpperLeft, CoverageCategory.Split, "mouthLeft", FaceSide.Both, LipHalf.Upper);
            Set(K.MouthLowerLeft, CoverageCategory.Split, "mouthLeft", FaceSide.Both, LipHalf.Lower);

            // The rest: a key with the name of an ARKit shape (but for the first letter) is that shape
            foreach (var key in TrackingKeys.All)
            {
                if (table[(int)key] != null) continue;
                var name = TrackingKeys.Name(key);
                var arkit = char.ToLowerInvariant(name[0]) + name.Substring(1);
                if (ArkitShapes.Contains(arkit)) Set(key, CoverageCategory.Direct, arkit);
                else Set(key, CoverageCategory.None, null);
            }

            return table;
        }
    }
}
