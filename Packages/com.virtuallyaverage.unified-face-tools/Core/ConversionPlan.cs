using System.Collections.Generic;
using System.Linq;

namespace UnifiedFaceTools.Core
{
    /// <summary>What the tool does for one tracking key on one mesh.</summary>
    public enum KeyStatus
    {
        /// <summary>The mesh already has a blendshape with the key's name. Nothing to do.</summary>
        Existing,
        /// <summary>A source blendshape has the same meaning. Nothing is generated.</summary>
        Direct,
        /// <summary>A source blendshape is shared with another key. Nothing is generated; both keys use the source.</summary>
        Shared,
        /// <summary>A new blendshape with the key's name is generated from a part of the source.</summary>
        Generated,
        /// <summary>The source must be cut, but the cut is not possible. The keys use the source as one.</summary>
        Combined,
        /// <summary>The source that the rule or an override needs is not on the mesh.</summary>
        MissingSource,
        /// <summary>ARKit has no shape for the key and no override supplies one.</summary>
        NoSource,
        /// <summary>An override turned the key off.</summary>
        Skipped,
    }

    public enum PlanSeverity { None, Info, Warning, Error }

    /// <summary>A blendshape that the tool adds to the mesh.</summary>
    public sealed class GeneratedShape
    {
        /// <summary>Name of the new blendshape. It is the exact name of the tracking key.</summary>
        public string Name { get; internal set; }
        /// <summary>Name of the blendshape on the mesh that supplies the movement.</summary>
        public string Source { get; internal set; }
        public FaceSide Side { get; internal set; }
        public LipHalf Lip { get; internal set; }
        /// <summary>Multiplier for the movement. 1 = as in the source.</summary>
        public float Weight { get; internal set; }
    }

    public sealed class KeyPlan
    {
        public TrackingKey Key { get; internal set; }
        public ConversionRule Rule { get; internal set; }
        public KeyStatus Status { get; internal set; }
        /// <summary>The blendshape on the mesh that supplies the key. Null when there is none.</summary>
        public string Source { get; internal set; }
        /// <summary>The blendshape that the key must point to after generation. Null when the key is not covered.</summary>
        public string Output { get; internal set; }
        /// <summary>Set when Status is Generated.</summary>
        public GeneratedShape Generated { get; internal set; }
        public PlanSeverity Severity { get; internal set; }
        /// <summary>The reason for the status when it is not the normal result. Null otherwise.</summary>
        public string Message { get; internal set; }

        /// <summary>True when tracking can move the key after generation.</summary>
        public bool IsCovered => Output != null;
    }

    /// <summary>
    /// The blendshapes that show where the upper and the lower lip are. There are two kinds of evidence:
    /// a blendshape for each lip, or one blendshape that opens the mouth (the lower lip goes down in it).
    /// Neither kind needs a standard name: the caller can give any blendshape.
    /// </summary>
    public sealed class LipReferences
    {
        /// <summary>Blendshapes that move only the upper lip.</summary>
        public IReadOnlyList<string> Upper { get; internal set; }
        /// <summary>Blendshapes that move only the lower lip.</summary>
        public IReadOnlyList<string> Lower { get; internal set; }
        /// <summary>Blendshapes that open the mouth.</summary>
        public IReadOnlyList<string> MouthOpen { get; internal set; }

        /// <summary>True when there is a blendshape for each lip. This is the better evidence.</summary>
        public bool HasBothLips => Upper.Count > 0 && Lower.Count > 0;
        /// <summary>True when the lips can be told apart in some way.</summary>
        public bool Available => HasBothLips || MouthOpen.Count > 0;
    }

    /// <summary>A left and a right blendshape of the same movement. They show where the sides of the face are.</summary>
    public sealed class SidePair
    {
        public string Left { get; internal set; }
        public string Right { get; internal set; }
    }

    public sealed class ConversionPlan
    {
        /// <summary>One entry for each tracking key, in key order.</summary>
        public IReadOnlyList<KeyPlan> Keys { get; internal set; }
        public IReadOnlyList<GeneratedShape> Generated { get; internal set; }
        public LipReferences Lips { get; internal set; }
        public IReadOnlyList<SidePair> SidePairs { get; internal set; }

        public KeyPlan this[TrackingKey key] => Keys[(int)key];

        public int Count(KeyStatus status) => Keys.Count(k => k.Status == status);
        public int CoveredCount => Keys.Count(k => k.IsCovered);
        public PlanSeverity WorstSeverity => Keys.Count == 0 ? PlanSeverity.None : Keys.Max(k => k.Severity);
        public bool NeedsSideSplit => Generated.Any(g => g.Side != FaceSide.Both);
        public bool NeedsLipSplit => Generated.Any(g => g.Lip != LipHalf.Both);
    }

    /// <summary>A manual change to one key. It is plain data so that it can be saved and moved between projects.</summary>
    public sealed class KeyOverride
    {
        /// <summary>Use this blendshape as the source in place of the automatic one. Null or empty = automatic.</summary>
        public string Source;
        /// <summary>Keep only the key's own side of the source. Off = use the full source.</summary>
        public bool SplitSide = true;
        /// <summary>Do not supply this key.</summary>
        public bool Skip;
        /// <summary>Multiplier for a generated blendshape. 1 = as in the source.</summary>
        public float Multiplier = 1f;
    }

    public sealed class PlanOptions
    {
        public Dictionary<TrackingKey, KeyOverride> Overrides = new Dictionary<TrackingKey, KeyOverride>();
        /// <summary>Cut both-sides sources into a left and a right blendshape.</summary>
        public bool SplitSides = true;
        /// <summary>Cut whole-mouth sources into an upper lip and a lower lip blendshape.</summary>
        public bool SplitLips = true;
        /// <summary>Blendshapes that move only the upper lip. Empty = automatic.</summary>
        public List<string> UpperLipReferences = new List<string>();
        /// <summary>Blendshapes that move only the lower lip. Empty = automatic.</summary>
        public List<string> LowerLipReferences = new List<string>();
        /// <summary>
        /// Blendshapes that open the mouth, used when there is no blendshape for each lip. The caller fills this from
        /// what it knows about the avatar (the 'aa' viseme of the avatar descriptor). Empty = a blendshape named jawOpen.
        /// </summary>
        public List<string> MouthOpenReferences = new List<string>();
    }
}
