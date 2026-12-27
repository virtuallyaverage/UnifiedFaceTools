using System;
using System.Collections.Generic;

namespace UnifiedFaceTools.Core
{
    /// <summary>
    /// The 102 tracking keys of VRChat's native face tracking. They are the Unified Expressions base shapes.
    /// The order is the order of VRCAvatarDescriptor.FaceTrackingKey and of the /tracking/face/v1 OSC payload,
    /// so the value of each entry is its index there. Do not change the order.
    /// </summary>
    public enum TrackingKey
    {
        EyeLookOutRight, EyeLookInRight, EyeLookUpRight, EyeLookDownRight,
        EyeLookOutLeft, EyeLookInLeft, EyeLookUpLeft, EyeLookDownLeft,
        EyeClosedRight, EyeClosedLeft,
        EyeDilationRight, EyeDilationLeft, EyeConstrictRight, EyeConstrictLeft,
        EyeSquintRight, EyeSquintLeft, EyeWideRight, EyeWideLeft,

        BrowPinchRight, BrowPinchLeft, BrowLowererRight, BrowLowererLeft,
        BrowInnerUpRight, BrowInnerUpLeft, BrowOuterUpRight, BrowOuterUpLeft,

        NasalDilationRight, NasalDilationLeft, NasalConstrictRight, NasalConstrictLeft,

        CheekSquintRight, CheekSquintLeft, CheekPuffRight, CheekPuffLeft, CheekSuckRight, CheekSuckLeft,

        JawOpen, JawRight, JawLeft, JawForward, JawBackward, JawClench, JawMandibleRaise,
        MouthClosed,

        LipSuckUpperRight, LipSuckUpperLeft, LipSuckLowerRight, LipSuckLowerLeft,
        LipSuckCornerRight, LipSuckCornerLeft,
        LipFunnelUpperRight, LipFunnelUpperLeft, LipFunnelLowerRight, LipFunnelLowerLeft,
        LipPuckerUpperRight, LipPuckerUpperLeft, LipPuckerLowerRight, LipPuckerLowerLeft,

        MouthUpperUpRight, MouthUpperUpLeft, MouthUpperDeepenRight, MouthUpperDeepenLeft,
        NoseSneerRight, NoseSneerLeft,
        MouthLowerDownRight, MouthLowerDownLeft,
        MouthUpperRight, MouthUpperLeft, MouthLowerRight, MouthLowerLeft,
        MouthCornerPullRight, MouthCornerPullLeft, MouthCornerSlantRight, MouthCornerSlantLeft,
        MouthFrownRight, MouthFrownLeft, MouthStretchRight, MouthStretchLeft,
        MouthDimpleRight, MouthDimpleLeft,
        MouthRaiserUpper, MouthRaiserLower,
        MouthPressRight, MouthPressLeft, MouthTightenerRight, MouthTightenerLeft,

        TongueOut, TongueUp, TongueDown, TongueRight, TongueLeft,
        TongueRoll, TongueBendDown, TongueCurlUp, TongueSquish, TongueFlat,
        TongueTwistRight, TongueTwistLeft,

        SoftPalateClose, ThroatSwallow, NeckFlexRight, NeckFlexLeft,
    }

    /// <summary>A side of the face, as seen from the avatar.</summary>
    public enum FaceSide { Both, Left, Right }

    /// <summary>The upper or the lower lip.</summary>
    public enum LipHalf { Both, Upper, Lower }

    public static class TrackingKeys
    {
        public const int Count = 102;

        static readonly TrackingKey[] all = (TrackingKey[])Enum.GetValues(typeof(TrackingKey));
        static readonly string[] names = Enum.GetNames(typeof(TrackingKey));

        // "Right" and "Left" in these names are a direction of movement, not a side of the face.
        static readonly HashSet<TrackingKey> directional = new HashSet<TrackingKey>
        {
            TrackingKey.JawRight, TrackingKey.JawLeft,
            TrackingKey.MouthUpperRight, TrackingKey.MouthUpperLeft,
            TrackingKey.MouthLowerRight, TrackingKey.MouthLowerLeft,
            TrackingKey.TongueRight, TrackingKey.TongueLeft,
            TrackingKey.TongueTwistRight, TrackingKey.TongueTwistLeft,
        };

        public static IReadOnlyList<TrackingKey> All => all;

        public static string Name(TrackingKey key) => names[(int)key];

        public static bool TryParse(string name, out TrackingKey key)
        {
            var index = Array.IndexOf(names, name);
            key = index >= 0 ? all[index] : default;
            return index >= 0;
        }

        /// <summary>The side of the face that a key moves. Both for centre keys and for direction keys.</summary>
        public static FaceSide SideOf(TrackingKey key)
        {
            if (directional.Contains(key)) return FaceSide.Both;
            var name = Name(key);
            if (name.EndsWith("Right", StringComparison.Ordinal)) return FaceSide.Right;
            if (name.EndsWith("Left", StringComparison.Ordinal)) return FaceSide.Left;
            return FaceSide.Both;
        }
    }
}
