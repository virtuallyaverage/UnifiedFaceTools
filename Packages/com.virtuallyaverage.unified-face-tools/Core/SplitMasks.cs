using System;
using System.Collections.Generic;

namespace UnifiedFaceTools.Core
{
    /// <summary>
    /// Where the face centre line is on a mesh and which way is the avatar's right.
    /// A mesh can have any axis as its left/right axis, so the direction is a vector, not a fixed axis.
    /// </summary>
    public readonly struct SideFrame
    {
        /// <summary>Unit vector that points to the avatar's right side.</summary>
        public readonly float AxisX, AxisY, AxisZ;
        /// <summary>Position of the face centre line along the axis.</summary>
        public readonly float Center;
        /// <summary>True when the axis comes from blendshapes on the mesh. False when it is the default.</summary>
        public readonly bool Detected;

        public SideFrame(float axisX, float axisY, float axisZ, float center, bool detected)
        {
            AxisX = axisX;
            AxisY = axisY;
            AxisZ = axisZ;
            Center = center;
            Detected = detected;
        }

        /// <summary>The usual case in Unity: the avatar's right is at positive X and the centre line is at X = 0.</summary>
        public static SideFrame Default => new SideFrame(1f, 0f, 0f, 0f, false);
    }

    /// <summary>
    /// Per-vertex weights that cut one blendshape into parts. The weights of the parts add up to 1 at each vertex,
    /// so the parts together give back the source. Inputs are plain arrays, one value for each vertex.
    /// </summary>
    public static class SplitMasks
    {
        const float Epsilon = 1e-9f;

        /// <summary>How well the left/right pairs must agree on one direction: 1 = all the same, 0 = no common direction.</summary>
        const double PairAgreement = 0.8;

        /// <summary>In a mouth-open blendshape, a vertex that goes down this part of the largest movement is fully the lower lip.</summary>
        const float FullLowerLip = 0.35f;

        /// <summary>
        /// Finds the left/right direction and the centre line from left/right pairs of blendshapes.
        /// It does not trust the side in a name alone, and it does not assume an axis: it looks where each blendshape moves vertices.
        /// When the pairs do not agree on one direction, the mesh is not a face and the result is the default.
        /// </summary>
        /// <param name="x">X, Y and Z of each vertex.</param>
        /// <param name="pairs">For each pair, how far each vertex moves in the Left-named and the Right-named blendshape.</param>
        public static SideFrame DetectSides(float[] x, float[] y, float[] z, IReadOnlyList<(float[] Left, float[] Right)> pairs)
        {
            if (x == null) throw new ArgumentNullException(nameof(x));
            if (y == null) throw new ArgumentNullException(nameof(y));
            if (z == null) throw new ArgumentNullException(nameof(z));
            if (pairs == null) return SideFrame.Default;

            double sumX = 0, sumY = 0, sumZ = 0;
            var middles = new List<(double X, double Y, double Z)>();
            foreach (var (left, right) in pairs)
            {
                if (!Centroid(x, left, out var lx) || !Centroid(y, left, out var ly) || !Centroid(z, left, out var lz)) continue;
                if (!Centroid(x, right, out var rx) || !Centroid(y, right, out var ry) || !Centroid(z, right, out var rz)) continue;
                double dx = rx - lx, dy = ry - ly, dz = rz - lz;
                var length = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                if (length < Epsilon) continue;
                sumX += dx / length;
                sumY += dy / length;
                sumZ += dz / length;
                middles.Add(((lx + rx) * 0.5, (ly + ry) * 0.5, (lz + rz) * 0.5));
            }

            if (middles.Count == 0) return SideFrame.Default;

            // On a face, every pair points the same way and this value is near 1
            var sumLength = Math.Sqrt(sumX * sumX + sumY * sumY + sumZ * sumZ);
            if (sumLength / middles.Count < PairAgreement) return SideFrame.Default;

            double ax = sumX / sumLength, ay = sumY / sumLength, az = sumZ / sumLength;
            double center = 0;
            foreach (var middle in middles) center += middle.X * ax + middle.Y * ay + middle.Z * az;
            return new SideFrame((float)ax, (float)ay, (float)az, (float)(center / middles.Count), true);
        }

        /// <summary>
        /// The centre line along a direction that is already known: the mean, over the pairs, of the point between
        /// where the Left-named and the Right-named blendshape move. False when no pair gives a value.
        /// </summary>
        /// <param name="along">Position of each vertex along the left/right direction.</param>
        public static bool CenterAlong(float[] along, IReadOnlyList<(float[] Left, float[] Right)> pairs, out float center)
        {
            if (along == null) throw new ArgumentNullException(nameof(along));
            center = 0f;
            if (pairs == null) return false;

            double sum = 0;
            var used = 0;
            foreach (var (left, right) in pairs)
            {
                if (!Centroid(along, left, out var l) || !Centroid(along, right, out var r)) continue;
                sum += (l + r) * 0.5;
                used++;
            }
            if (used == 0) return false;
            center = (float)(sum / used);
            return true;
        }

        /// <summary>The position of each vertex along a direction.</summary>
        public static float[] Project(float[] x, float[] y, float[] z, float axisX, float axisY, float axisZ)
        {
            if (x == null) throw new ArgumentNullException(nameof(x));
            if (y == null) throw new ArgumentNullException(nameof(y));
            if (z == null) throw new ArgumentNullException(nameof(z));
            var along = new float[x.Length];
            for (var i = 0; i < along.Length; i++) along[i] = x[i] * axisX + y[i] * axisY + z[i] * axisZ;
            return along;
        }

        /// <summary>The weight of one side at each vertex. The left and the right weights add up to 1.</summary>
        /// <param name="along">Position of each vertex along the frame's axis. See <see cref="Project"/>.</param>
        /// <param name="blendWidth">Distance from the centre line to where the other side has no more weight. 0 = hard cut.</param>
        public static float[] SideWeights(float[] along, SideFrame frame, FaceSide side, float blendWidth)
        {
            if (along == null) throw new ArgumentNullException(nameof(along));
            var weights = new float[along.Length];
            if (side == FaceSide.Both)
            {
                for (var i = 0; i < weights.Length; i++) weights[i] = 1f;
                return weights;
            }

            // The axis points to the avatar's right
            for (var i = 0; i < along.Length; i++)
            {
                var right = PositiveSideWeight(along[i] - frame.Center, blendWidth);
                weights[i] = side == FaceSide.Right ? right : 1f - right;
            }
            return weights;
        }

        /// <summary>
        /// The position of each vertex along the direction from the lower lip to the upper lip. The direction comes from
        /// where the reference blendshapes move vertices, so it is right for a mesh with any up axis. Null when it cannot be found.
        /// </summary>
        public static float[] LipHeights(float[] x, float[] y, float[] z, float[] upperMovement, float[] lowerMovement)
        {
            if (x == null) throw new ArgumentNullException(nameof(x));
            if (y == null) throw new ArgumentNullException(nameof(y));
            if (z == null) throw new ArgumentNullException(nameof(z));
            if (!Centroid(x, upperMovement, out var ux) || !Centroid(y, upperMovement, out var uy) || !Centroid(z, upperMovement, out var uz)) return null;
            if (!Centroid(x, lowerMovement, out var lx) || !Centroid(y, lowerMovement, out var ly) || !Centroid(z, lowerMovement, out var lz)) return null;

            double dx = ux - lx, dy = uy - ly, dz = uz - lz;
            var length = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (length < Epsilon) return null;
            return Project(x, y, z, (float)(dx / length), (float)(dy / length), (float)(dz / length));
        }

        /// <summary>
        /// The weight of the upper lip at each vertex. The lower lip weight is 1 minus this value.
        /// A vertex that the reference blendshapes move gets its weight from how far each one moves it.
        /// A vertex that they do not move gets its weight from its height against the line between the lips.
        /// </summary>
        /// <param name="y">Height of each vertex: its position along the direction from the lower lip to the upper lip. See <see cref="LipHeights"/>.</param>
        /// <param name="upperMovement">How far each vertex moves in the blendshapes that move only the upper lip.</param>
        /// <param name="lowerMovement">How far each vertex moves in the blendshapes that move only the lower lip.</param>
        /// <param name="bandFraction">Width of the soft edge, as a part of the distance between the lips.</param>
        public static float[] UpperLipWeights(float[] y, float[] upperMovement, float[] lowerMovement, float bandFraction = 0.25f)
        {
            if (y == null) throw new ArgumentNullException(nameof(y));
            if (upperMovement == null) throw new ArgumentNullException(nameof(upperMovement));
            if (lowerMovement == null) throw new ArgumentNullException(nameof(lowerMovement));
            if (upperMovement.Length != y.Length || lowerMovement.Length != y.Length)
            {
                throw new ArgumentException("The arrays must have one value for each vertex.");
            }

            var weights = new float[y.Length];
            var hasUpper = Centroid(y, upperMovement, out var upperY);
            var hasLower = Centroid(y, lowerMovement, out var lowerY);
            if (!hasUpper || !hasLower)
            {
                // No way to tell the lips apart: give each lip half
                for (var i = 0; i < weights.Length; i++) weights[i] = 0.5f;
                return weights;
            }

            var boundary = (upperY + lowerY) * 0.5;
            var upperIsAbove = upperY >= lowerY;
            var band = (float)(Math.Abs(upperY - lowerY) * Math.Max(bandFraction, 0f));

            var largest = 0f;
            for (var i = 0; i < y.Length; i++) largest = Math.Max(largest, upperMovement[i] + lowerMovement[i]);
            // A vertex that moves this far or more is decided by the reference blendshapes alone
            var confident = largest * 0.05f;

            for (var i = 0; i < y.Length; i++)
            {
                var above = PositiveSideWeight((float)(y[i] - boundary), band);
                var byHeight = upperIsAbove ? above : 1f - above;

                var total = upperMovement[i] + lowerMovement[i];
                if (total <= Epsilon || confident <= Epsilon)
                {
                    weights[i] = byHeight;
                    continue;
                }

                var byMovement = upperMovement[i] / total;
                var trust = Math.Min(1f, total / confident);
                weights[i] = byHeight + (byMovement - byHeight) * trust;
            }
            return weights;
        }

        /// <summary>
        /// The weight of the upper lip at each vertex, from one blendshape that opens the mouth.
        /// In such a blendshape the lower lip, the chin and the lower teeth go down, and the upper lip does not.
        /// Only what goes down is used: on a real avatar, parts that are not the upper lip went up.
        /// </summary>
        /// <param name="height">Height of each vertex on the avatar.</param>
        /// <param name="downMovement">How far each vertex goes down in the blendshape. 0 for a vertex that does not go down.</param>
        public static float[] UpperLipWeightsFromMouthOpen(float[] height, float[] downMovement)
        {
            if (height == null) throw new ArgumentNullException(nameof(height));
            if (downMovement == null) throw new ArgumentNullException(nameof(downMovement));
            if (downMovement.Length != height.Length) throw new ArgumentException("The arrays must have one value for each vertex.");

            var largest = 0f;
            for (var i = 0; i < height.Length; i++) largest = Math.Max(largest, downMovement[i]);

            var weights = new float[height.Length];
            if (largest <= Epsilon)
            {
                // Nothing goes down: this blendshape does not open the mouth, and the lips cannot be told apart
                for (var i = 0; i < weights.Length; i++) weights[i] = 0.5f;
                return weights;
            }

            // The chin moves the most, the lower lip a little less, the mouth corners much less, and the upper lip not at all.
            // A vertex that goes down this far, or more, is fully the lower lip.
            var full = largest * FullLowerLip;

            // Where the lower lip is in height: the middle and the top of the vertices that fully go down.
            // A vertex below the middle is on the lower side even when the blendshape does not move it,
            // as the chin is when a viseme moves only the lips.
            double sum = 0, weight = 0;
            var heights = new List<float>();
            for (var i = 0; i < height.Length; i++)
            {
                if (downMovement[i] < full) continue;
                sum += (double)height[i] * downMovement[i];
                weight += downMovement[i];
                heights.Add(height[i]);
            }
            heights.Sort();
            var middle = (float)(sum / weight);
            var top = heights[Math.Min(heights.Count - 1, (int)(heights.Count * 0.95f))];
            if (top < middle) top = middle;

            for (var i = 0; i < weights.Length; i++)
            {
                var byMovement = Math.Min(1f, downMovement[i] / full);
                float byHeight;
                if (height[i] <= middle) byHeight = 1f;
                else if (height[i] >= top || top - middle <= Epsilon) byHeight = 0f;
                else
                {
                    var t = (height[i] - middle) / (top - middle);
                    byHeight = 1f - t * t * (3f - 2f * t);
                }
                weights[i] = 1f - Math.Max(byMovement, byHeight);
            }
            return weights;
        }

        /// <summary>The weight for one generated blendshape: its side weight times its lip weight.</summary>
        public static float[] Combine(float[] sideWeights, float[] upperLipWeights, LipHalf lip, float multiplier = 1f)
        {
            if (sideWeights == null) throw new ArgumentNullException(nameof(sideWeights));
            var weights = new float[sideWeights.Length];
            for (var i = 0; i < weights.Length; i++)
            {
                var lipWeight = 1f;
                if (lip != LipHalf.Both)
                {
                    if (upperLipWeights == null) throw new ArgumentNullException(nameof(upperLipWeights));
                    lipWeight = lip == LipHalf.Upper ? upperLipWeights[i] : 1f - upperLipWeights[i];
                }
                weights[i] = sideWeights[i] * lipWeight * multiplier;
            }
            return weights;
        }

        /// <summary>Weight of the side above zero: 0 far below, 1 far above, a smooth step in the band.</summary>
        static float PositiveSideWeight(float distance, float blendWidth)
        {
            if (blendWidth <= Epsilon) return distance > 0f ? 1f : distance < 0f ? 0f : 0.5f;
            var t = distance / (2f * blendWidth) + 0.5f;
            if (t <= 0f) return 0f;
            if (t >= 1f) return 1f;
            return t * t * (3f - 2f * t);
        }

        /// <summary>The mean position of the vertices, weighted by how far each one moves.</summary>
        static bool Centroid(float[] position, float[] movement, out double centroid)
        {
            centroid = 0;
            if (movement == null || movement.Length != position.Length) return false;
            double sum = 0, weight = 0;
            for (var i = 0; i < position.Length; i++)
            {
                sum += (double)position[i] * movement[i];
                weight += movement[i];
            }
            if (weight <= Epsilon) return false;
            centroid = sum / weight;
            return true;
        }
    }
}
