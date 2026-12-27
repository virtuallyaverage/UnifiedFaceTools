using System;
using System.Collections.Generic;

namespace UnifiedFaceTools
{
    /// <summary>
    /// The settings of a converter as a file, to move them between projects and between versions of an avatar.
    /// It has names only: no references to objects or assets of a project. Fields are public for Unity's JSON reader.
    /// A field that a file does not have keeps the value given here.
    /// </summary>
    [Serializable]
    public sealed class ConverterProfile
    {
        /// <summary>Value of <see cref="type"/> in every profile. It tells a profile apart from other JSON text.</summary>
        public const string TypeId = "UnifiedFaceTools.ConverterProfile";

        /// <summary>The format that this version of the tool writes. Increase it when the meaning of a field changes.</summary>
        public const int CurrentFormat = 1;

        public string type = "";
        public int format;
        /// <summary>Version of the tool that wrote the file. For messages only.</summary>
        public string tool = "";
        /// <summary>A name for the person who reads the file, such as the avatar's name. Not used by the tool.</summary>
        public string label = "";

        public List<string> meshes = new List<string>();
        public bool splitSides = true;
        public bool splitLips = true;
        public float blendWidth = 0.005f;
        /// <summary>Automatic, NegativeX or PositiveX.</summary>
        public string leftDirection = nameof(LeftDirection.Automatic);
        public bool overrideCenter;
        public float centerX;
        public List<string> upperLipReferences = new List<string>();
        public List<string> lowerLipReferences = new List<string>();
        public List<string> mouthOpenReferences = new List<string>();
        public List<KeyOverrideEntry> overrides = new List<KeyOverrideEntry>();
    }
}
