using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnifiedFaceTools.Core;
using UnityEngine;

namespace UnifiedFaceTools.Editor
{
    /// <summary>Reads a mesh for the planner and makes the copy of a mesh that has the generated blendshapes.</summary>
    internal static class MeshConversion
    {
        // Change this when the generated result changes for the same settings, so that cached meshes are made again.
        const string AlgorithmVersion = "3";

        public static string[] BlendshapeNames(Mesh mesh)
        {
            var names = new string[mesh.blendShapeCount];
            for (var i = 0; i < names.Length; i++) names[i] = mesh.GetBlendShapeName(i);
            return names;
        }

        public static PlanOptions OptionsFrom(ArkitToUnifiedConverter settings)
        {
            var options = new PlanOptions
            {
                SplitSides = settings.splitSides,
                SplitLips = settings.splitLips,
            };
            options.UpperLipReferences.AddRange(settings.upperLipReferences);
            options.LowerLipReferences.AddRange(settings.lowerLipReferences);
            options.MouthOpenReferences.AddRange(settings.mouthOpenReferences);

            foreach (var entry in settings.overrides)
            {
                if (entry == null || !TrackingKeys.TryParse(entry.key, out var key)) continue;
                options.Overrides[key] = new KeyOverride
                {
                    Source = entry.source,
                    SplitSide = entry.splitSide,
                    Skip = entry.skip,
                    Multiplier = entry.multiplier,
                };
            }
            return options;
        }

        /// <summary>Entries of the override list that do not name a tracking key. They have no effect.</summary>
        public static List<string> UnknownOverrideKeys(ArkitToUnifiedConverter settings)
        {
            var unknown = new List<string>();
            foreach (var entry in settings.overrides)
            {
                if (entry != null && !TrackingKeys.TryParse(entry.key, out _)) unknown.Add(entry.key ?? "");
            }
            return unknown;
        }

        /// <summary>Everything that decides the generated mesh, but for the source mesh itself. Used as the cache key.</summary>
        public static string SettingsKey(ConversionPlan plan, ArkitToUnifiedConverter settings, MeshGeometry geometry)
        {
            var text = new StringBuilder();
            text.Append("v").Append(AlgorithmVersion);
            // Where the vertices are on the avatar: the same mesh on bones in another rest pose gives another result
            text.Append("|geometry=").Append(geometry.OnAvatar ? geometry.Checksum() : "mesh");
            text.Append("|open=").Append(string.Join(",", plan.Lips.MouthOpen));
            text.Append("|blend=").Append(settings.blendWidth.ToString("R", CultureInfo.InvariantCulture));
            text.Append("|left=").Append(settings.leftDirection);
            text.Append("|center=").Append(settings.overrideCenter ? settings.centerX.ToString("R", CultureInfo.InvariantCulture) : "auto");
            text.Append("|upper=").Append(string.Join(",", plan.Lips.Upper));
            text.Append("|lower=").Append(string.Join(",", plan.Lips.Lower));
            foreach (var pair in plan.SidePairs) text.Append("|pair=").Append(pair.Left).Append('/').Append(pair.Right);
            foreach (var shape in plan.Generated)
            {
                text.Append("|shape=").Append(shape.Name).Append('<').Append(shape.Source)
                    .Append(':').Append(shape.Side).Append(':').Append(shape.Lip)
                    .Append(':').Append(shape.Weight.ToString("R", CultureInfo.InvariantCulture));
            }
            return text.ToString();
        }

        /// <summary>Where the centre line is and which way is the avatar's right, from the mesh and the manual settings.</summary>
        public static SideFrame ResolveSides(MeshGeometry geometry, ConversionPlan plan, ArkitToUnifiedConverter settings)
        {
            var pairs = new List<(float[] Left, float[] Right)>();
            foreach (var pair in plan.SidePairs)
            {
                pairs.Add((geometry.Movement(new[] { pair.Left }), geometry.Movement(new[] { pair.Right })));
            }

            // With no usable pair, the result is the avatar's own right (positive X of the avatar root) and X = 0.
            // That needs no blendshape of any name.
            var detected = SplitMasks.DetectSides(geometry.X, geometry.Y, geometry.Z, pairs);
            float axisX = detected.AxisX, axisY = detected.AxisY, axisZ = detected.AxisZ, center = detected.Center;

            if (settings.leftDirection != LeftDirection.Automatic)
            {
                // A direction set by hand is on the X axis. The axis points to the avatar's right.
                axisX = settings.leftDirection == LeftDirection.NegativeX ? 1f : -1f;
                axisY = 0f;
                axisZ = 0f;
                if (!SplitMasks.CenterAlong(SplitMasks.Project(geometry.X, geometry.Y, geometry.Z, axisX, axisY, axisZ), pairs, out center)) center = 0f;
            }
            // The centre set by hand is the X of the centre line
            if (settings.overrideCenter) center = settings.centerX * axisX;

            return new SideFrame(axisX, axisY, axisZ, center, detected.Detected);
        }

        /// <summary>The weight of the upper lip at each vertex, from the best evidence that the plan has. Null when there is none.</summary>
        public static float[] ResolveLips(MeshGeometry geometry, ConversionPlan plan)
        {
            if (plan.Lips.HasBothLips)
            {
                var upperMovement = geometry.Movement(plan.Lips.Upper);
                var lowerMovement = geometry.Movement(plan.Lips.Lower);
                // The direction between the lips comes from the two blendshapes. The avatar's up is used only if that fails.
                var heights = SplitMasks.LipHeights(geometry.X, geometry.Y, geometry.Z, upperMovement, lowerMovement) ?? geometry.Y;
                return SplitMasks.UpperLipWeights(heights, upperMovement, lowerMovement);
            }
            if (plan.Lips.MouthOpen.Count > 0)
            {
                geometry.VerticalMovement(plan.Lips.MouthOpen, out _, out var down);
                return SplitMasks.UpperLipWeightsFromMouthOpen(geometry.Y, down);
            }
            return null;
        }

        /// <summary>The same as the other Generate, for a mesh that is not on an avatar: the mesh's own axes are used as the avatar's.</summary>
        public static Mesh Generate(Mesh source, ConversionPlan plan, ArkitToUnifiedConverter settings, out SideFrame frame)
        {
            return Generate(MeshGeometry.FromMesh(source), plan, settings, out frame);
        }

        /// <summary>
        /// A copy of the mesh with the plan's blendshapes added at the end. The source mesh is not changed,
        /// and the blendshapes it has keep their indexes.
        /// </summary>
        public static Mesh Generate(MeshGeometry geometry, ConversionPlan plan, ArkitToUnifiedConverter settings, out SideFrame frame)
        {
            var source = geometry.Mesh;
            var count = geometry.X.Length;

            frame = plan.NeedsSideSplit ? ResolveSides(geometry, plan, settings) : SideFrame.Default;
            var alongSides = SplitMasks.Project(geometry.X, geometry.Y, geometry.Z, frame.AxisX, frame.AxisY, frame.AxisZ);
            var upperLip = plan.NeedsLipSplit ? ResolveLips(geometry, plan) : null;

            var sideWeights = new Dictionary<FaceSide, float[]>();
            var mesh = UnityEngine.Object.Instantiate(source);
            mesh.name = source.name + " (Unified Face Tools)";

            var positions = new Vector3[count];
            var normals = new Vector3[count];
            var tangents = new Vector3[count];
            foreach (var shape in plan.Generated)
            {
                var sourceIndex = source.GetBlendShapeIndex(shape.Source);
                if (sourceIndex < 0) throw new InvalidOperationException($"The mesh '{source.name}' has no blendshape '{shape.Source}'.");

                if (!sideWeights.TryGetValue(shape.Side, out var side))
                {
                    side = SplitMasks.SideWeights(alongSides, frame, shape.Side, settings.blendWidth);
                    sideWeights[shape.Side] = side;
                }
                var weights = SplitMasks.Combine(side, upperLip, shape.Lip, shape.Weight);

                var frames = source.GetBlendShapeFrameCount(sourceIndex);
                for (var f = 0; f < frames; f++)
                {
                    source.GetBlendShapeFrameVertices(sourceIndex, f, positions, normals, tangents);
                    var hasNormals = Scale(normals, weights);
                    var hasTangents = Scale(tangents, weights);
                    Scale(positions, weights);
                    // AddBlendShapeFrame copies the arrays, so they can be used again for the next frame
                    mesh.AddBlendShapeFrame(shape.Name, source.GetBlendShapeFrameWeight(sourceIndex, f),
                        positions, hasNormals ? normals : null, hasTangents ? tangents : null);
                }
            }

            return mesh;
        }

        /// <summary>Multiplies each vector by its vertex weight. Returns false when all the input vectors are zero.</summary>
        static bool Scale(Vector3[] vectors, float[] weights)
        {
            var any = false;
            for (var i = 0; i < vectors.Length; i++)
            {
                if (vectors[i] != Vector3.zero) any = true;
                vectors[i] *= weights[i];
            }
            return any;
        }
    }
}
