using System;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace UnifiedFaceTools.Editor
{
    /// <summary>
    /// Keeps generated meshes as assets. A mesh is made again only when its source mesh or its settings change,
    /// so a build with no change only loads the asset. The folder is safe to delete.
    /// </summary>
    internal static class GeneratedMeshStore
    {
        public const string Folder = "Assets/UnifiedFaceTools/Generated";

        /// <summary>The cached mesh for this source and these settings. It is made with <paramref name="build"/> when there is none.</summary>
        public static Mesh GetOrCreate(Mesh source, string settingsKey, Func<Mesh> build, out bool fromCache)
        {
            var path = PathFor(source, settingsKey);
            var cached = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (cached != null)
            {
                fromCache = true;
                return cached;
            }

            fromCache = false;
            var mesh = build();
            EnsureFolder();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static string PathFor(Mesh source, string settingsKey)
        {
            // The identity of the source: which asset it is, and the state of that asset's content
            string identity;
            if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(source, out var guid, out long localId))
            {
                var assetPath = AssetDatabase.GUIDToAssetPath(guid);
                identity = guid + ":" + localId + ":" + AssetDatabase.GetAssetDependencyHash(assetPath);
            }
            else
            {
                // A mesh that is not an asset has no stable identity. Make a new mesh each time.
                identity = GUID.Generate().ToString();
            }

            var hash = Hash128.Compute(identity + "|" + settingsKey);
            var name = Regex.Replace(source.name, "[^A-Za-z0-9_-]", "_");
            return $"{Folder}/{name}_{hash}.asset";
        }

        static void EnsureFolder()
        {
            var parts = Folder.Split('/');
            var current = parts[0];
            for (var i = 1; i < parts.Length; i++)
            {
                var next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }
    }
}
