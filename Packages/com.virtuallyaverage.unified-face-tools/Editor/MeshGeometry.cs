using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnifiedFaceTools.Editor
{
    /// <summary>
    /// The vertices of a mesh, measured on the avatar: X is the avatar's right, Y is up, Z is forward, from the avatar root.
    /// A mesh has its own axes and scale (a model from Blender often has Z up), and those must not decide anything.
    /// The positions are in the rest pose of the bones and are relative to the avatar root, so they do not change
    /// when the avatar is moved, turned or scaled in the scene, or put under another object.
    /// </summary>
    internal sealed class MeshGeometry
    {
        public Mesh Mesh { get; private set; }
        /// <summary>Position of each vertex on the avatar.</summary>
        public float[] X { get; private set; }
        public float[] Y { get; private set; }
        public float[] Z { get; private set; }
        /// <summary>True when the positions are on an avatar. False when they are the mesh's own (no avatar was given).</summary>
        public bool OnAvatar { get; private set; }

        // For each vertex, the change from the mesh's axes to the avatar's. Null = no change.
        Matrix4x4[] toAvatar;

        /// <summary>The mesh's own axes are used as the avatar's. For a mesh that is not on an avatar.</summary>
        public static MeshGeometry FromMesh(Mesh mesh)
        {
            var geometry = new MeshGeometry { Mesh = mesh, OnAvatar = false };
            geometry.Fill(mesh.vertices);
            return geometry;
        }

        public static MeshGeometry FromRenderer(SkinnedMeshRenderer renderer, Transform avatarRoot)
        {
            var mesh = renderer.sharedMesh;
            var vertices = mesh.vertices;
            var geometry = new MeshGeometry { Mesh = mesh, OnAvatar = true };

            // A vertex with no usable bone is placed by the renderer's own object
            var unskinned = RelativeToRoot(renderer.transform, avatarRoot);

            var bones = renderer.bones;
            var bindposes = mesh.bindposes;
            var weights = mesh.boneWeights;
            var skinned = bones != null && bones.Length > 0 && bindposes.Length == bones.Length && weights.Length == vertices.Length;

            Matrix4x4[] boneMatrices = null;
            if (skinned)
            {
                boneMatrices = new Matrix4x4[bones.Length];
                for (var i = 0; i < bones.Length; i++)
                {
                    // A missing bone gives a zero matrix: its weight is then left out below
                    boneMatrices[i] = bones[i] != null ? RelativeToRoot(bones[i], avatarRoot) * bindposes[i] : Matrix4x4.zero;
                }
            }

            geometry.toAvatar = new Matrix4x4[vertices.Length];
            for (var v = 0; v < vertices.Length; v++)
            {
                if (!skinned)
                {
                    geometry.toAvatar[v] = unskinned;
                    continue;
                }

                var weight = weights[v];
                var matrix = Matrix4x4.zero;
                var total = 0f;
                Add(ref matrix, ref total, boneMatrices, bones, weight.boneIndex0, weight.weight0);
                Add(ref matrix, ref total, boneMatrices, bones, weight.boneIndex1, weight.weight1);
                Add(ref matrix, ref total, boneMatrices, bones, weight.boneIndex2, weight.weight2);
                Add(ref matrix, ref total, boneMatrices, bones, weight.boneIndex3, weight.weight3);
                if (total <= 1e-6f)
                {
                    geometry.toAvatar[v] = unskinned;
                    continue;
                }
                if (Mathf.Abs(total - 1f) > 1e-4f)
                {
                    for (var i = 0; i < 16; i++) matrix[i] /= total;
                }
                geometry.toAvatar[v] = matrix;
            }

            var positions = new Vector3[vertices.Length];
            for (var v = 0; v < vertices.Length; v++) positions[v] = geometry.toAvatar[v].MultiplyPoint3x4(vertices[v]);
            geometry.Fill(positions);
            return geometry;
        }

        /// <summary>
        /// Where an object is, measured from the avatar root. It is made from the local position, rotation and scale of
        /// each object between the two, and not from positions in the scene: then the numbers are exactly the same
        /// wherever the avatar is. A way through scene positions gives small rounding differences when the avatar is moved.
        /// </summary>
        static Matrix4x4 RelativeToRoot(Transform transform, Transform root)
        {
            var matrix = Matrix4x4.identity;
            for (var current = transform; current != root; current = current.parent)
            {
                // Not under the avatar root: only the scene positions relate the two
                if (current == null) return root.worldToLocalMatrix * transform.localToWorldMatrix;
                matrix = Matrix4x4.TRS(current.localPosition, current.localRotation, current.localScale) * matrix;
            }
            return matrix;
        }

        static void Add(ref Matrix4x4 matrix, ref float total, Matrix4x4[] boneMatrices, Transform[] bones, int index, float weight)
        {
            if (weight <= 0f || index < 0 || index >= boneMatrices.Length || bones[index] == null) return;
            var bone = boneMatrices[index];
            for (var i = 0; i < 16; i++) matrix[i] += bone[i] * weight;
            total += weight;
        }

        void Fill(Vector3[] positions)
        {
            X = new float[positions.Length];
            Y = new float[positions.Length];
            Z = new float[positions.Length];
            for (var i = 0; i < positions.Length; i++)
            {
                X[i] = positions[i].x;
                Y[i] = positions[i].y;
                Z[i] = positions[i].z;
            }
        }

        /// <summary>How far each vertex moves at full weight, on the avatar's scale, added up over the given blendshapes.</summary>
        public float[] Movement(IReadOnlyList<string> blendshapes)
        {
            var movement = new float[X.Length];
            var deltas = new Vector3[X.Length];
            foreach (var name in blendshapes)
            {
                if (!ReadDeltas(name, deltas)) continue;
                for (var i = 0; i < movement.Length; i++) movement[i] += OnAvatarAxes(i, deltas[i]).magnitude;
            }
            return movement;
        }

        /// <summary>How far each vertex goes up and how far it goes down on the avatar, added up over the given blendshapes.</summary>
        public void VerticalMovement(IReadOnlyList<string> blendshapes, out float[] up, out float[] down)
        {
            up = new float[X.Length];
            down = new float[X.Length];
            var deltas = new Vector3[X.Length];
            foreach (var name in blendshapes)
            {
                if (!ReadDeltas(name, deltas)) continue;
                for (var i = 0; i < up.Length; i++)
                {
                    var vertical = OnAvatarAxes(i, deltas[i]).y;
                    if (vertical > 0f) up[i] += vertical;
                    else down[i] -= vertical;
                }
            }
        }

        bool ReadDeltas(string blendshape, Vector3[] deltas)
        {
            var index = Mesh.GetBlendShapeIndex(blendshape);
            if (index < 0) return false;
            var lastFrame = Mesh.GetBlendShapeFrameCount(index) - 1;
            if (lastFrame < 0) return false;
            Mesh.GetBlendShapeFrameVertices(index, lastFrame, deltas, null, null);
            return true;
        }

        Vector3 OnAvatarAxes(int vertex, Vector3 delta) => toAvatar != null ? toAvatar[vertex].MultiplyVector(delta) : delta;

        /// <summary>A short text that changes when the positions change. For the cache key: bones in another rest pose give another result.</summary>
        public string Checksum()
        {
            unchecked
            {
                // Positions to a tenth of a millimetre
                ulong hash = 14695981039346656037UL;
                void Mix(float value)
                {
                    var rounded = (long)Math.Round(value * 10000.0);
                    hash = (hash ^ (ulong)rounded) * 1099511628211UL;
                }
                for (var i = 0; i < X.Length; i++)
                {
                    Mix(X[i]);
                    Mix(Y[i]);
                    Mix(Z[i]);
                }
                return hash.ToString("x16");
            }
        }
    }
}
