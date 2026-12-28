/*
 * ii's Stupid Menu  Modules/Classes/LocalFurShells.cs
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
    // Compatibility path for clients missing the compiled shader. One combined cutout
    // mesh per visible rig, using the game's particle shader for vertex colour and clip.
    internal sealed class LocalFurShells : System.IDisposable
    {
        private const float Cutoff = 0.025f;
        private readonly Mesh shells = new Mesh { name = "Local fur shells", indexFormat = IndexFormat.UInt32 };
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Vector2> uv = new List<Vector2>();
        private readonly List<int> triangles = new List<int>();
        private Vector3[] positions;
        private Color[] colors;
        private Vector2[] coords;
        private int[] indices;
        private int frame = -1, layers;

        public LocalFurShells() => shells.MarkDynamic();

        public static void Configure(Material material, Texture noise)
        {
            material.SetTexture("_BaseMap", noise);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Surface", 0);
            material.SetFloat("_AlphaClip", 1);
            material.SetFloat("_Cutoff", Cutoff);
            material.SetFloat("_ZWrite", 1);
            material.SetFloat("_SrcBlend", (float)BlendMode.One);
            material.SetFloat("_DstBlend", (float)BlendMode.Zero);
            material.SetFloat("_Cull", (float)CullMode.Back);
            material.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.EnableKeyword("_ALPHATEST_ON");
            material.SetOverrideTag("RenderType", "TransparentCutout");
            material.renderQueue = (int)RenderQueue.AlphaTest;
        }

        public void Draw(RenderParams draw, Mesh pose, Matrix4x4 matrix, Texture2D mask, int count)
        {
            if (frame != Time.frameCount || layers != count)
            {
                pose.GetVertices(vertices);
                pose.GetNormals(normals);
                pose.GetUVs(0, uv);
                pose.GetTriangles(triangles, 0);
                int size = vertices.Count;
                if (size == 0 || normals.Count != size || uv.Count != size || triangles.Count == 0) return;
                if (positions == null || positions.Length < size * count || indices.Length < triangles.Count * count)
                {
                    positions = new Vector3[size * 16];
                    colors = new Color[positions.Length];
                    coords = new Vector2[positions.Length];
                    indices = new int[triangles.Count * 16];
                }

                MaterialPropertyBlock props = draw.matProps;
                Vector3 down = props.GetVector("_Drape");
                Matrix4x4 head = props.GetMatrix("_WorldToHead");
                Color tint = props.GetColor("_Tint") + props.GetColor("_Glow");
                float length = props.GetFloat("_Length"), density = props.GetFloat("_Density");
                Vector3 camera = draw.camera.transform.position;
                for (int i = 0; i < size; i++)
                {
                    Vector3 p = matrix.MultiplyPoint3x4(vertices[i]);
                    Vector3 n = matrix.MultiplyVector(normals[i]).normalized;
                    Vector3 q = head.MultiplyPoint3x4(p);
                    float coverage = q.z >= -0.01f && q.z < 0.39f ?
                        mask.GetPixelBilinear(q.x / 0.6f + 0.5f, q.y / 0.6f + 0.5f).r : 1f;
                    Vector3 bend = down - n * Vector3.Dot(n, down);
                    float rim = 1 - Mathf.Clamp01(Vector3.Dot(n, (camera - p).normalized));
                    Color baseColor = tint * (0.75f + 0.24f * n.y) + Color.white * (0.012f + 0.065f * rim * rim * rim);
                    for (int layer = 0; layer < count; layer++)
                    {
                        int j = i + layer * size;
                        float h = 1 - (layer + 0.5f) / count;
                        positions[j] = p + (n + bend * h) * (length * h * coverage);
                        coords[j] = uv[i] * 3;
                        colors[j] = baseColor * (0.42f + 0.7f * h);
                        // noise * vertexAlpha >= Cutoff is equivalent to noise >= threshold.
                        colors[j].a = coverage * Cutoff / (1 - density + density * h);
                    }
                }

                int used = 0;
                for (int i = 0; i < triangles.Count; i += 3)
                {
                    int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                    if (colors[a].a == 0 || colors[b].a == 0 || colors[c].a == 0) continue;
                    for (int layer = 0; layer < count; layer++)
                    {
                        int offset = layer * size;
                        indices[used++] = a + offset;
                        indices[used++] = b + offset;
                        indices[used++] = c + offset;
                    }
                }
                shells.Clear();
                shells.SetVertices(positions, 0, size * count);
                shells.SetUVs(0, coords, 0, size * count);
                shells.SetColors(colors, 0, size * count);
                shells.SetTriangles(indices, 0, used, 0, false);
                shells.bounds = draw.worldBounds;
                frame = Time.frameCount;
                layers = count;
            }
            draw.matProps = null;
            Graphics.RenderMesh(draw, shells, 0, Matrix4x4.identity);
        }

        public void Dispose() => Object.Destroy(shells);
    }
}
