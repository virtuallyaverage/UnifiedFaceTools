using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace UnifiedFaceTools.Editor
{
    /// <summary>The meshes that a list of names selects on one avatar.</summary>
    internal sealed class MeshTargetResult
    {
        public readonly List<SkinnedMeshRenderer> Renderers = new List<SkinnedMeshRenderer>();
        /// <summary>Names that no mesh of the avatar has.</summary>
        public readonly List<string> Unresolved = new List<string>();
        /// <summary>Names that more than one mesh of the avatar has. The first mesh is used.</summary>
        public readonly List<string> Ambiguous = new List<string>();
    }

    /// <summary>
    /// Finds the meshes of an avatar from names. A name is the path of an object from the avatar root,
    /// or the name of an object anywhere in the avatar. Names stay valid in other projects; references do not.
    /// </summary>
    internal static class MeshTargets
    {
        public static MeshTargetResult Resolve(GameObject avatarRoot, IEnumerable<string> names)
        {
            var result = new MeshTargetResult();
            var all = avatarRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);

            foreach (var raw in names ?? Enumerable.Empty<string>())
            {
                var name = (raw ?? "").Trim();
                if (name.Length == 0) continue;

                // A path from the avatar root is exact, so it is tried first
                var atPath = avatarRoot.transform.Find(name);
                var renderer = atPath != null ? atPath.GetComponent<SkinnedMeshRenderer>() : null;

                if (renderer == null)
                {
                    var byName = all.Where(r => string.Equals(r.gameObject.name, name, StringComparison.Ordinal)).ToList();
                    if (byName.Count == 0)
                    {
                        result.Unresolved.Add(name);
                        continue;
                    }
                    if (byName.Count > 1) result.Ambiguous.Add(name);
                    renderer = byName[0];
                }

                if (!result.Renderers.Contains(renderer)) result.Renderers.Add(renderer);
            }
            return result;
        }

        /// <summary>
        /// The name to save for a mesh: the object's name when no other mesh of the avatar has it,
        /// the path from the avatar root otherwise.
        /// </summary>
        public static string NameFor(GameObject avatarRoot, SkinnedMeshRenderer renderer)
        {
            var name = renderer.gameObject.name;
            var sameName = avatarRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .Count(r => string.Equals(r.gameObject.name, name, StringComparison.Ordinal));
            if (sameName <= 1 && !name.Contains("/")) return name;

            var path = name;
            for (var current = renderer.transform.parent; current != null && current != avatarRoot.transform; current = current.parent)
            {
                path = current.name + "/" + path;
            }
            return path;
        }
    }
}
