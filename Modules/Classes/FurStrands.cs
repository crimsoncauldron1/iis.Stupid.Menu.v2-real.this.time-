/*
 * ii's Stupid Menu  Modules/Classes/FurStrands.cs
 * A mod menu for Gorilla Tag with over 2000+ mods
 *
 * Copyright (C) 2026  Goldentrophy Software
 * https://tianjo.cc/goldentrophy/iis.Stupid.Menu
 *
 * This program is free software: you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation, either version 3 of the License, or
 * (at your option) any later version.
 *
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 * GNU General Public License for more details.
 *
 * You should have received a copy of the GNU General Public License
 * along with this program.  If not, see <https://www.gnu.org/licenses/>.
 */

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace iiMenu.Modules.Classes
{
    // Fallback for installations without the server bundle. Each root stays on the same
    // body triangle through animation. The game's own shader handles mode effects and tint.
    internal sealed class FurStrands : System.IDisposable
    {
        private const int MaxStrands = 12000;
        private struct Root
        {
            public int a, b, c;
            public float u, v, reach, lean;
        }

        private readonly Mesh pose = new Mesh { name = "Fur sampling pose" };
        private readonly Dictionary<Mesh, Root[]> roots = new Dictionary<Mesh, Root[]>();
        private readonly List<Vector3> points = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Vector2> uv = new List<Vector2>();
        private readonly Vector3[] vertices = new Vector3[MaxStrands * 3];
        private readonly Vector3[] directions = new Vector3[MaxStrands * 3];
        private readonly Vector2[] coords = new Vector2[MaxStrands * 3];
        private readonly int[] indices = new int[MaxStrands * 6];

        public FurStrands()
        {
            pose.MarkDynamic();
            for (int i = 0; i < MaxStrands; i++)
            {
                int j = 6 * i;
                // Both windings for materials with backface culling.
                indices[j] = indices[j + 3] = i * 3;
                indices[j + 1] = indices[j + 5] = i * 3 + 1;
                indices[j + 2] = indices[j + 4] = i * 3 + 2;
            }
        }

        private Root[] SampleRoots()
        {
            int[] triangles = pose.GetTriangles(0);
            float[] areas = new float[triangles.Length / 3];
            float total = 0;
            for (int i = 0; i < areas.Length; i++)
            {
                Vector3 a = points[triangles[i * 3]];
                Vector3 b = points[triangles[i * 3 + 1]];
                Vector3 c = points[triangles[i * 3 + 2]];
                total += Vector3.Cross(b - a, c - a).magnitude;
                areas[i] = total;
            }
            if (total <= 0) return System.Array.Empty<Root>();

            // Select by area so small, highly tessellated parts don't collect extra fur.
            var random = new System.Random(742);
            Root[] samples = new Root[MaxStrands];
            for (int i = 0; i < samples.Length; i++)
            {
                int face = System.Array.BinarySearch(areas, (float)random.NextDouble() * total);
                int j = (face < 0 ? ~face : face) * 3;
                float u = (float)random.NextDouble(), v = (float)random.NextDouble();
                if (u + v > 1) { u = 1 - u; v = 1 - v; }
                samples[i] = new Root
                {
                    a = triangles[j], b = triangles[j + 1], c = triangles[j + 2],
                    u = u, v = v, reach = 0.55f + 0.55f * (float)random.NextDouble(),
                    lean = (float)random.NextDouble() - 0.5f
                };
            }
            return samples;
        }

        public void Draw(SkinnedMeshRenderer skin, Mesh mesh, MaterialPropertyBlock source,
            float length, float density, float distance)
        {
            skin.BakeMesh(pose, false);
            pose.GetVertices(points);
            pose.GetNormals(normals);
            pose.GetUVs(0, uv);
            if (points.Count == 0 || normals.Count != points.Count || uv.Count != points.Count) return;
            if (!roots.TryGetValue(skin.sharedMesh, out Root[] samples))
                roots[skin.sharedMesh] = samples = SampleRoots();

            int count = Mathf.RoundToInt(samples.Length * density * Mathf.Clamp01(1.5f / Mathf.Max(distance, 1f)));
            if (count == 0) return;
            Vector3 down = skin.transform.InverseTransformDirection(Vector3.down);
            float scale = 1f / Mathf.Max(Mathf.Abs(skin.transform.lossyScale.y), 0.001f);
            for (int i = 0; i < count; i++)
            {
                Root r = samples[i];
                float w = 1 - r.u - r.v;
                Vector3 p = points[r.a] * w + points[r.b] * r.u + points[r.c] * r.v;
                Vector3 n = (normals[r.a] * w + normals[r.b] * r.u + normals[r.c] * r.v).normalized;
                Vector3 side = Vector3.Cross(n, down);
                if (side.sqrMagnitude < 0.001f) side = Vector3.Cross(n, Vector3.right);
                side.Normalize();
                Vector3 comb = down - n * Vector3.Dot(n, down);
                Vector3 width = (side + comb * r.lean) * (0.0016f * scale);
                int j = 3 * i;
                vertices[j] = p - width;
                vertices[j + 1] = p + width;
                vertices[j + 2] = p + (n + comb * 0.65f + side * r.lean) * (length * scale * r.reach);
                directions[j] = directions[j + 1] = directions[j + 2] = n;
                coords[j] = coords[j + 1] = coords[j + 2] = uv[r.a] * w + uv[r.b] * r.u + uv[r.c] * r.v;
            }

            mesh.Clear();
            mesh.SetVertices(vertices, 0, count * 3);
            mesh.SetNormals(directions, 0, count * 3);
            mesh.SetUVs(0, coords, 0, count * 3);
            mesh.SetTriangles(indices, 0, count * 6, 0, false);
            Bounds bounds = pose.bounds;
            bounds.Expand(0.1f * scale);
            mesh.bounds = bounds;
            Graphics.DrawMesh(mesh, skin.transform.localToWorldMatrix, skin.sharedMaterial, skin.gameObject.layer,
                null, 0, source, ShadowCastingMode.Off, skin.receiveShadows);
        }

        public void Dispose() => Object.Destroy(pose);
    }
}
