using System;
using System.Collections.Generic;
using System.Linq;
using UnifiedFaceTools.Core;
using UnityEngine;

namespace UnifiedFaceTools.Editor
{
    /// <summary>The result of reading profile text. Either a profile, with warnings, or an error.</summary>
    internal sealed class ProfileReadResult
    {
        public ConverterProfile Profile;
        public string Error;
        public readonly List<string> Warnings = new List<string>();
        public bool Ok => Error == null;
    }

    /// <summary>Turns a converter's settings into profile text and back.</summary>
    internal static class ProfileIO
    {
        public const string FileExtension = "json";

        public static string ToolVersion
        {
            get
            {
                var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(ProfileIO).Assembly);
                return package != null ? package.version : "";
            }
        }

        /// <summary>A profile with a copy of the converter's settings.</summary>
        public static ConverterProfile Capture(ArkitToUnifiedConverter converter, string label)
        {
            return new ConverterProfile
            {
                type = ConverterProfile.TypeId,
                format = ConverterProfile.CurrentFormat,
                tool = ToolVersion,
                label = label ?? "",
                meshes = new List<string>(converter.meshes),
                splitSides = converter.splitSides,
                splitLips = converter.splitLips,
                blendWidth = converter.blendWidth,
                leftDirection = converter.leftDirection.ToString(),
                overrideCenter = converter.overrideCenter,
                centerX = converter.centerX,
                upperLipReferences = new List<string>(converter.upperLipReferences),
                lowerLipReferences = new List<string>(converter.lowerLipReferences),
                mouthOpenReferences = new List<string>(converter.mouthOpenReferences),
                overrides = converter.overrides.Where(o => o != null).Select(Copy).ToList(),
            };
        }

        public static string ToJson(ConverterProfile profile) => JsonUtility.ToJson(profile, true);

        /// <summary>Reads profile text. It does not change a converter.</summary>
        public static ProfileReadResult Read(string json)
        {
            var result = new ProfileReadResult();
            if (string.IsNullOrWhiteSpace(json))
            {
                result.Error = "There is no text to read.";
                return result;
            }

            ConverterProfile profile;
            try
            {
                profile = JsonUtility.FromJson<ConverterProfile>(json);
            }
            catch (ArgumentException)
            {
                result.Error = "This is not a Unified Face Tools profile: the text is not JSON.";
                return result;
            }

            if (profile == null || profile.type != ConverterProfile.TypeId)
            {
                result.Error = "This is not a Unified Face Tools profile.";
                return result;
            }
            if (profile.format < 1)
            {
                result.Error = "The profile has no format number.";
                return result;
            }
            if (profile.format > ConverterProfile.CurrentFormat)
            {
                var writer = string.IsNullOrEmpty(profile.tool) ? "a newer version" : "version " + profile.tool;
                result.Error = $"The profile was made with {writer} of Unified Face Tools, which this version cannot read. Update the package.";
                return result;
            }

            Clean(profile, result.Warnings);
            result.Profile = profile;
            return result;
        }

        /// <summary>Replaces the converter's settings with the profile's. The caller records the undo step.</summary>
        public static void Apply(ConverterProfile profile, ArkitToUnifiedConverter converter)
        {
            converter.meshes = new List<string>(profile.meshes);
            converter.splitSides = profile.splitSides;
            converter.splitLips = profile.splitLips;
            converter.blendWidth = profile.blendWidth;
            converter.leftDirection = Enum.TryParse(profile.leftDirection, true, out LeftDirection direction) ? direction : LeftDirection.Automatic;
            converter.overrideCenter = profile.overrideCenter;
            converter.centerX = profile.centerX;
            converter.upperLipReferences = new List<string>(profile.upperLipReferences);
            converter.lowerLipReferences = new List<string>(profile.lowerLipReferences);
            converter.mouthOpenReferences = new List<string>(profile.mouthOpenReferences);
            converter.overrides = profile.overrides.Select(Copy).ToList();
        }

        /// <summary>Makes the values of a profile valid, and says what was changed or will have no effect.</summary>
        static void Clean(ConverterProfile profile, List<string> warnings)
        {
            profile.meshes = CleanNames(profile.meshes);
            profile.upperLipReferences = CleanNames(profile.upperLipReferences);
            profile.lowerLipReferences = CleanNames(profile.lowerLipReferences);
            profile.mouthOpenReferences = CleanNames(profile.mouthOpenReferences);
            profile.overrides = (profile.overrides ?? new List<KeyOverrideEntry>()).Where(o => o != null).ToList();

            if (float.IsNaN(profile.blendWidth) || float.IsInfinity(profile.blendWidth) || profile.blendWidth < 0f)
            {
                warnings.Add($"The blend width {profile.blendWidth} is not valid. 0 is used.");
                profile.blendWidth = 0f;
            }
            if (float.IsNaN(profile.centerX) || float.IsInfinity(profile.centerX))
            {
                warnings.Add("The centre line value is not valid. The automatic centre line is used.");
                profile.centerX = 0f;
                profile.overrideCenter = false;
            }
            if (!Enum.TryParse(profile.leftDirection, true, out LeftDirection direction) || !Enum.IsDefined(typeof(LeftDirection), direction))
            {
                warnings.Add($"The left direction '{profile.leftDirection}' is not known. Automatic is used.");
                profile.leftDirection = nameof(LeftDirection.Automatic);
            }
            else
            {
                profile.leftDirection = direction.ToString();
            }

            var seen = new HashSet<string>();
            foreach (var entry in profile.overrides)
            {
                entry.key = (entry.key ?? "").Trim();
                entry.source = (entry.source ?? "").Trim();
                if (float.IsNaN(entry.multiplier) || float.IsInfinity(entry.multiplier))
                {
                    warnings.Add($"The multiplier of the override for '{entry.key}' is not valid. 1 is used.");
                    entry.multiplier = 1f;
                }
                if (!TrackingKeys.TryParse(entry.key, out _))
                {
                    warnings.Add($"The override for '{entry.key}' has no effect: that is not a tracking key.");
                }
                else if (!seen.Add(entry.key))
                {
                    warnings.Add($"There is more than one override for '{entry.key}'. The last one is used.");
                }
            }
        }

        static List<string> CleanNames(List<string> names)
        {
            return (names ?? new List<string>()).Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n.Trim()).ToList();
        }

        static KeyOverrideEntry Copy(KeyOverrideEntry entry)
        {
            return new KeyOverrideEntry
            {
                key = entry.key,
                source = entry.source,
                splitSide = entry.splitSide,
                skip = entry.skip,
                multiplier = entry.multiplier,
            };
        }
    }
}
