using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace UnifiedFaceTools.Editor.Tests
{
    /// <summary>
    /// A flat 9 x 9 grid that stands in for a face: 2 cm between vertices, the centre vertex at the origin.
    /// The avatar's left is at negative X, as in Unity. It has a few ARKit blendshapes.
    /// </summary>
    internal static class TestFace
    {
        public const int Size = 9;
        public const float Step = 0.01f;

        /// <param name="mirrored">The avatar's left is at positive X.</param>
        /// <param name="zUp">The up axis of the mesh is Z and its front is -Y, as in a model from Blender.</param>
        public static Mesh Build(bool mirrored = false, bool zUp = false)
        {
            // The face is made with Y up. For Z up, each position and each movement is turned at the end.
            Func<Vector3, Vector3> turn = v => zUp ? new Vector3(v.x, -v.z, v.y) : v;

            var vertices = new List<Vector3>();
            for (var iy = 0; iy < Size; iy++)
            {
                for (var ix = 0; ix < Size; ix++)
                {
                    vertices.Add(new Vector3((ix - Size / 2) * Step, (iy - Size / 2) * Step, 0f));
                }
            }

            var triangles = new List<int>();
            for (var iy = 0; iy < Size - 1; iy++)
            {
                for (var ix = 0; ix < Size - 1; ix++)
                {
                    var a = iy * Size + ix;
                    triangles.AddRange(new[] { a, a + Size, a + 1, a + 1, a + Size, a + Size + 1 });
                }
            }

            var mesh = new Mesh { name = "TestFace" };
            mesh.SetVertices(vertices.Select(turn).ToList());
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            // On a mirrored mesh, the avatar's left is at positive X
            Func<Vector3, bool> isLeft = v => mirrored ? v.x > 0f : v.x < 0f;
            Func<Vector3, bool> isRight = v => mirrored ? v.x < 0f : v.x > 0f;
            Func<Vector3, bool> upperLip = v => v.y > 0f && v.y <= 0.02f + 1e-6f;
            Func<Vector3, bool> lowerLip = v => v.y < 0f && v.y >= -0.02f - 1e-6f;

            Add(mesh, vertices, "eyeBlinkLeft", v => isLeft(v) && v.y > 0.025f ? new Vector3(0f, -0.005f, 0f) : Vector3.zero, turn);
            Add(mesh, vertices, "eyeBlinkRight", v => isRight(v) && v.y > 0.025f ? new Vector3(0f, -0.005f, 0f) : Vector3.zero, turn);
            Add(mesh, vertices, "cheekPuff", v => new Vector3(0f, 0f, 0.01f), turn);
            Add(mesh, vertices, "mouthUpperUpLeft", v => !isRight(v) && upperLip(v) ? new Vector3(0f, 0.004f, 0f) : Vector3.zero, turn);
            Add(mesh, vertices, "mouthUpperUpRight", v => !isLeft(v) && upperLip(v) ? new Vector3(0f, 0.004f, 0f) : Vector3.zero, turn);
            Add(mesh, vertices, "mouthLowerDownLeft", v => !isRight(v) && lowerLip(v) ? new Vector3(0f, -0.004f, 0f) : Vector3.zero, turn);
            Add(mesh, vertices, "mouthLowerDownRight", v => !isLeft(v) && lowerLip(v) ? new Vector3(0f, -0.004f, 0f) : Vector3.zero, turn);
            // The funnel is wider than the lip references: the rows at 3 cm are moved by the funnel and by no reference
            Add(mesh, vertices, "mouthFunnel", v => Mathf.Abs(v.y) <= 0.03f + 1e-6f ? new Vector3(0f, 0f, 0.006f) : Vector3.zero, turn);
            return mesh;
        }

        public static int Index(int ix, int iy) => (iy + Size / 2) * Size + (ix + Size / 2);

        public static Vector3[] Deltas(Mesh mesh, string blendshape)
        {
            var index = mesh.GetBlendShapeIndex(blendshape);
            if (index < 0) throw new ArgumentException($"No blendshape '{blendshape}'.");
            var deltas = new Vector3[mesh.vertexCount];
            mesh.GetBlendShapeFrameVertices(index, mesh.GetBlendShapeFrameCount(index) - 1, deltas, null, null);
            return deltas;
        }

        static void Add(Mesh mesh, List<Vector3> vertices, string name, Func<Vector3, Vector3> delta, Func<Vector3, Vector3> turn)
        {
            var deltas = new Vector3[vertices.Count];
            for (var i = 0; i < deltas.Length; i++) deltas[i] = turn(delta(vertices[i]));
            mesh.AddBlendShapeFrame(name, 100f, deltas, null, null);
        }
    }
}
