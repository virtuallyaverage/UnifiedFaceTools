using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnifiedFaceTools.Core;
using UnityEditor;
using UnityEngine;

namespace UnifiedFaceTools.Editor
{
    /// <summary>
    /// Copy, paste, export and import of a converter's settings, in the menu of the component (the three dots in its header).
    /// This is a stand-in until the inspector has these commands.
    /// </summary>
    internal static class ProfileMenu
    {
        const string Root = "CONTEXT/" + nameof(ArkitToUnifiedConverter) + "/";
        const string Title = "Unified Face Tools";

        [MenuItem(Root + "Copy Profile")]
        static void Copy(MenuCommand command)
        {
            var converter = (ArkitToUnifiedConverter)command.context;
            EditorGUIUtility.systemCopyBuffer = ProfileIO.ToJson(ProfileIO.Capture(converter, LabelFor(converter)));
            Debug.Log(AvatarConversion.LogPrefix + "Profile copied. Paste it on a converter in this or another project, or into a text file.", converter);
        }

        [MenuItem(Root + "Paste Profile")]
        static void Paste(MenuCommand command)
        {
            Import((ArkitToUnifiedConverter)command.context, EditorGUIUtility.systemCopyBuffer, "the clipboard");
        }

        [MenuItem(Root + "Export Profile...")]
        static void Export(MenuCommand command)
        {
            var converter = (ArkitToUnifiedConverter)command.context;
            var label = LabelFor(converter);
            var path = EditorUtility.SaveFilePanel("Export profile", "", label + " face profile", ProfileIO.FileExtension);
            if (string.IsNullOrEmpty(path)) return;

            File.WriteAllText(path, ProfileIO.ToJson(ProfileIO.Capture(converter, label)));
            Debug.Log(AvatarConversion.LogPrefix + $"Profile exported to '{path}'.", converter);
        }

        [MenuItem(Root + "Import Profile...")]
        static void ImportFile(MenuCommand command)
        {
            var path = EditorUtility.OpenFilePanel("Import profile", "", ProfileIO.FileExtension);
            if (string.IsNullOrEmpty(path)) return;
            Import((ArkitToUnifiedConverter)command.context, File.ReadAllText(path), $"'{Path.GetFileName(path)}'");
        }

        static string LabelFor(ArkitToUnifiedConverter converter) => AvatarConversion.FindAvatarRoot(converter).name;

        static void Import(ArkitToUnifiedConverter converter, string json, string from)
        {
            var read = ProfileIO.Read(json);
            if (!read.Ok)
            {
                // Nothing is changed when the text cannot be read
                EditorUtility.DisplayDialog(Title, $"The profile from {from} was not imported.\n\n{read.Error}", "OK");
                return;
            }

            Undo.RecordObject(converter, "Import Face Profile");
            ProfileIO.Apply(read.Profile, converter);
            EditorUtility.SetDirty(converter);

            var problems = new List<string>(read.Warnings);
            problems.AddRange(ProblemsOnAvatar(converter));
            foreach (var problem in problems) Debug.LogWarning(AvatarConversion.LogPrefix + problem, converter);

            var name = string.IsNullOrEmpty(read.Profile.label) ? "The profile" : $"The profile '{read.Profile.label}'";
            if (problems.Count == 0)
            {
                Debug.Log(AvatarConversion.LogPrefix + $"{name} from {from} was imported with no problems.", converter);
                return;
            }

            const int shown = 8;
            var text = string.Join("\n", problems.Take(shown).Select(p => "• " + p));
            if (problems.Count > shown) text += $"\n… and {problems.Count - shown} more in the Console.";
            EditorUtility.DisplayDialog(Title,
                $"{name} from {from} was imported, but parts of it do not fit this avatar:\n\n{text}\n\nUndo (Ctrl+Z) puts the earlier settings back.", "OK");
        }

        /// <summary>What does not fit after an import: names of the profile that this avatar does not have.</summary>
        internal static List<string> ProblemsOnAvatar(ArkitToUnifiedConverter converter)
        {
            var problems = new List<string>();
            var plan = AvatarConversion.Plan(AvatarConversion.FindAvatarRoot(converter), converter);
            problems.AddRange(AvatarConversion.MeshListProblems(plan));
            foreach (var mesh in plan.Meshes)
            {
                foreach (var key in mesh.Plan.Keys)
                {
                    if (key.Severity >= PlanSeverity.Warning) problems.Add($"'{mesh.Renderer.name}', {key.Key}: {key.Message}");
                }
            }
            return problems;
        }
    }
}
