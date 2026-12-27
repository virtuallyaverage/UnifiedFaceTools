using System;
using System.Collections.Generic;
using UnityEngine;
using VRC.SDKBase;

namespace UnifiedFaceTools
{
    /// <summary>Which way is the avatar's left, on the X axis of the avatar root.</summary>
    public enum LeftDirection
    {
        /// <summary>Found from left/right blendshapes on the mesh. The avatar's own left (negative X of the avatar root) when there are none.</summary>
        Automatic,
        NegativeX,
        PositiveX,
    }

    /// <summary>A manual change to one tracking key. The key is saved by name so that it stays valid in other projects.</summary>
    [Serializable]
    public sealed class KeyOverrideEntry
    {
        [Tooltip("The tracking key's name, e.g. CheekPuffLeft.")]
        public string key;

        [Tooltip("Blendshape to use as the source. Empty = automatic.")]
        public string source;

        [Tooltip("Keep only the key's own side of the source.")]
        public bool splitSide = true;

        [Tooltip("Do not supply this key.")]
        public bool skip;

        [Tooltip("Multiplier for the generated blendshape. 1 = as in the source.")]
        public float multiplier = 1f;
    }

    /// <summary>
    /// Makes Unified Expressions blendshapes from the ARKit blendshapes of an avatar.
    /// This component only holds settings. They are applied to the copy of the avatar that is built, never to the avatar in the scene,
    /// and the component is not uploaded.
    /// </summary>
    [AddComponentMenu("Unified Face Tools/ARKit to Unified Expressions")]
    [DisallowMultipleComponent]
    public sealed class ArkitToUnifiedConverter : MonoBehaviour, IEditorOnly
    {
        [Tooltip("Meshes to convert, by the name of the object (Body) or its path from the avatar root (Armature/Head/Face). " +
                 "Empty = each mesh of the avatar that has ARKit blendshapes to cut. Names are used, not references, so that the settings stay valid in other projects.")]
        public List<string> meshes = new List<string>();

        [Tooltip("Cut both-sides blendshapes such as cheekPuff into a left and a right blendshape.")]
        public bool splitSides = true;

        [Tooltip("Cut whole-mouth blendshapes such as mouthFunnel into an upper lip and a lower lip blendshape.")]
        public bool splitLips = true;

        [Tooltip("Width of the soft edge at the face centre line, from the centre to one side, in metres at the avatar's own scale. 0 = hard cut.")]
        [Min(0f)]
        public float blendWidth = 0.005f;

        [Tooltip("Which way is the avatar's left. Automatic = from the avatar's left and right blendshapes, or else the avatar's own left (negative X of the avatar root).")]
        public LeftDirection leftDirection = LeftDirection.Automatic;

        [Tooltip("Set the X of the face centre line by hand.")]
        public bool overrideCenter;

        [Tooltip("X of the face centre line, measured from the avatar root.")]
        public float centerX;

        [Tooltip("Blendshapes that move only the upper lip. Empty = mouthUpperUpLeft and mouthUpperUpRight.")]
        public List<string> upperLipReferences = new List<string>();

        [Tooltip("Blendshapes that move only the lower lip. Empty = mouthLowerDownLeft and mouthLowerDownRight.")]
        public List<string> lowerLipReferences = new List<string>();

        [Tooltip("Blendshapes that open the mouth. They show where the lips are when there is no blendshape for each lip. " +
                 "Empty = the 'aa' viseme of the avatar descriptor, or a blendshape named jawOpen.")]
        public List<string> mouthOpenReferences = new List<string>();

        [Tooltip("Manual changes for single tracking keys.")]
        public List<KeyOverrideEntry> overrides = new List<KeyOverrideEntry>();
    }
}
