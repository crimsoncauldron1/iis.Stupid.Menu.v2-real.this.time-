/*
 * ii's Stupid Menu  Modules/Classes/ToyKit.cs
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

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes
{
    /// <summary>Builds flat shaded low poly meshes. Colors and their shading sit in one shared palette texture, so every toy uses the same material.</summary>
    public sealed class ToyMesh
    {
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<int> triangles = new List<int>();
        private Vector3 offset;
        private Quaternion turn = Quaternion.identity;

        public ToyMesh At(Vector3 position, Vector3 euler = default)
        {
            offset = position;
            turn = Quaternion.Euler(euler);
            return this;
        }

        public ToyMesh Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 color, bool glow = false)
        {
            Tri(a, b, c, color, glow);
            return Tri(a, c, d, color, glow);
        }

        public ToyMesh Tri(Vector3 a, Vector3 b, Vector3 c, Color32 color, bool glow = false)
        {
            a = turn * a + offset;
            b = turn * b + offset;
            c = turn * c + offset;
            Vector3 normal = Vector3.Cross(b - a, c - a);
            if (normal.sqrMagnitude < 1e-14f)
                return this;

            Vector2 uv = ToyKit.Shade(color, glow ? 1f : 0.5f + 0.5f * Vector3.Dot(normal.normalized, new Vector3(0.35f, 0.85f, -0.4f)));
            int start = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            for (int i = 0; i < 3; i++)
            {
                uvs.Add(uv);
                triangles.Add(start + i);
            }
            return this;
        }

        /// <summary>front is how big the +Z face is compared to the back one.</summary>
        public ToyMesh Box(Vector3 center, Vector3 size, Color32 color, float frontX = 1f, float frontY = 1f, bool glow = false)
        {
            Vector3 h = size * 0.5f;
            Vector3 P(float x, float y, float z) => center + new Vector3(x * h.x * (z > 0f ? frontX : 1f), y * h.y * (z > 0f ? frontY : 1f), z * h.z);
            Vector3 a = P(-1, -1, -1), b = P(1, -1, -1), c = P(1, 1, -1), d = P(-1, 1, -1), e = P(-1, -1, 1), f = P(1, -1, 1), g = P(1, 1, 1), i = P(-1, 1, 1);
            Quad(a, d, c, b, color, glow);
            Quad(e, f, g, i, color, glow);
            Quad(d, i, g, c, color, glow);
            Quad(a, b, f, e, color, glow);
            Quad(b, c, g, f, color, glow);
            return Quad(a, e, i, d, color, glow);
        }

        public ToyMesh Tube(Vector3 from, Vector3 to, float startRadius, float endRadius, Color32 color, int sides = 8, bool glow = false, bool caps = true)
        {
            Vector3 axis = (to - from).normalized;
            Vector3 right = Vector3.Cross(Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up, axis).normalized;
            Vector3 up = Vector3.Cross(axis, right);
            Vector3 Ring(int i)
            {
                float angle = (i + 0.5f) * Mathf.PI * 2f / sides;
                return right * Mathf.Cos(angle) + up * Mathf.Sin(angle);
            }

            for (int i = 0; i < sides; i++)
            {
                Vector3 a = Ring(i), b = Ring(i + 1);
                Quad(from + a * startRadius, from + b * startRadius, to + b * endRadius, to + a * endRadius, color, glow);
                if (!caps)
                    continue;
                Tri(from, from + b * startRadius, from + a * startRadius, color, glow);
                Tri(to, to + a * endRadius, to + b * endRadius, color, glow);
            }
            return this;
        }

        public ToyMesh Ball(Vector3 center, Vector3 radius, Color32 color, int rings = 6, int sides = 10, bool glow = false)
        {
            Vector3 P(int ring, int side)
            {
                float v = Mathf.PI * ring / rings, u = Mathf.PI * 2f * side / sides;
                return center + new Vector3(Mathf.Sin(v) * Mathf.Cos(u) * radius.x, Mathf.Cos(v) * radius.y, Mathf.Sin(v) * Mathf.Sin(u) * radius.z);
            }

            for (int ring = 0; ring < rings; ring++)
                for (int side = 0; side < sides; side++)
                    Quad(P(ring, side), P(ring, side + 1), P(ring + 1, side + 1), P(ring + 1, side), color, glow);
            return this;
        }

        /// <summary>A flat outline in the YZ plane pushed out along X, for blades and axe heads. Points go around the shape once.</summary>
        public ToyMesh Plate(Vector2[] points, float thickness, Color32 color, bool glow = false)
        {
            float half = thickness * 0.5f, area = 0f;
            Vector2 middle = Vector2.zero;
            for (int i = 0; i < points.Length; i++)
            {
                Vector2 a = points[i], b = points[(i + 1) % points.Length];
                middle += a / points.Length;
                area += a.x * b.y - b.x * a.y;
            }

            for (int i = 0; i < points.Length; i++)
            {
                Vector2 a = points[i], b = points[(i + 1) % points.Length];
                if (area < 0f)
                    (a, b) = (b, a);
                Tri(new Vector3(half, middle.y, middle.x), new Vector3(half, b.y, b.x), new Vector3(half, a.y, a.x), color, glow);
                Tri(new Vector3(-half, middle.y, middle.x), new Vector3(-half, a.y, a.x), new Vector3(-half, b.y, b.x), color, glow);
                Quad(new Vector3(-half, a.y, a.x), new Vector3(half, a.y, a.x), new Vector3(half, b.y, b.x), new Vector3(-half, b.y, b.x), color, glow);
            }
            return this;
        }

        public Mesh Build()
        {
            Mesh mesh = new Mesh { name = "iiMenu_Toy" };
            if (vertices.Count > 65000)
                mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }

        public GameObject Make(string name, Transform parent = null)
        {
            GameObject made = new GameObject(name);
            made.transform.SetParent(parent, false);
            Mesh mesh = Build();
            made.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = made.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = ToyKit.Solid;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            OwnedAssets.Track(made, mesh);
            return made;
        }
    }

    public static class ToyKit
    {
        private const int Colors = 256, Shades = 16;
        private static readonly Dictionary<int, int> colorIndex = new Dictionary<int, int>();
        private static readonly Dictionary<string, AudioClip> sounds = new Dictionary<string, AudioClip>();
        private static readonly Dictionary<string, Task<float[]>> warming = new Dictionary<string, Task<float[]>>();
        private static Texture2D palette, dot, rounded;
        private static Material solid, glow, soft, sprite;
        private static Sprite roundedSprite;
        private static Mesh quad;
        private static bool paletteChanged;

        public static Color32 Rgb(int r, int g, int b) => new Color32((byte)r, (byte)g, (byte)b, 255);

        public static Vector2 Shade(Color32 color, float light)
        {
            _ = Solid;
            int key = color.r << 16 | color.g << 8 | color.b;
            if (!colorIndex.TryGetValue(key, out int column))
            {
                column = colorIndex.Count % Colors;
                colorIndex[key] = column;
                for (int row = 0; row < Shades; row++)
                {
                    float strength = Mathf.Lerp(0.42f, 1f, row / (Shades - 1f));
                    palette.SetPixel(column, row, (Color)color * new Color(strength, strength, Mathf.Min(1f, strength * 1.06f), 1f));
                }
                paletteChanged = true;
            }
            return new Vector2((column + 0.5f) / Colors, (Mathf.RoundToInt(Mathf.Clamp01(light) * (Shades - 1)) + 0.5f) / Shades);
        }

        public static Material Solid
        {
            get
            {
                if (solid == null)
                {
                    colorIndex.Clear();
                    palette = new Texture2D(Colors, Shades, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                    solid = new Material(ToyPlayer.UnlitShader) { color = Color.white, mainTexture = palette };
                    solid.SetFloat("_Cull", 0f);
                }
                return solid;
            }
        }

        public static void Flush()
        {
            if (!paletteChanged || palette == null)
                return;
            paletteChanged = false;
            palette.Apply(false);
        }

        /// <summary>A white dot that fades out.</summary>
        public static Texture2D Dot
        {
            get
            {
                if (dot != null)
                    return dot;
                dot = new Texture2D(64, 64, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
                Color32[] pixels = new Color32[64 * 64];
                for (int i = 0; i < pixels.Length; i++)
                {
                    float x = (i % 64 - 31.5f) / 31.5f, y = (i / 64 - 31.5f) / 31.5f;
                    float fade = Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y));
                    pixels[i] = new Color32(255, 255, 255, (byte)(fade * fade * (3f - 2f * fade) * 255f));
                }
                dot.SetPixels32(pixels);
                dot.Apply(true, true);
                return dot;
            }
        }

        public static Sprite Rounded
        {
            get
            {
                if (roundedSprite != null)
                    return roundedSprite;
                const int size = 256;
                rounded = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
                Color32[] pixels = new Color32[size * size];
                for (int i = 0; i < pixels.Length; i++)
                {
                    float x = Mathf.Max(0f, Mathf.Abs(i % size - 127.5f) - 39.5f), y = Mathf.Max(0f, Mathf.Abs(i / size - 127.5f) - 39.5f);
                    pixels[i] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(88f - Mathf.Sqrt(x * x + y * y)) * 255f));
                }
                rounded.SetPixels32(pixels);
                rounded.Apply(true, true);
                return roundedSprite = Sprite.Create(rounded, new Rect(0f, 0f, size, size), Vector2.one * 0.5f, 100f, 0, SpriteMeshType.FullRect, Vector4.one * 88f);
            }
        }

        public static Material Blended(Texture texture, bool additive)
        {
            Material material = new Material(ToyPlayer.UnlitShader) { color = Color.white, mainTexture = texture };
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", additive ? 2f : 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_Cull", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            return material;
        }

        public static Material Glow => glow != null ? glow : glow = Blended(Dot, true);
        public static Material Soft => soft != null ? soft : soft = Blended(Dot, false);

        /// <summary>Keeps vertex colors, for particles and trails.</summary>
        public static Material Painted => sprite != null ? sprite : sprite = new Material(ToyPlayer.SpriteShader) { mainTexture = Dot };

        public static Mesh QuadMesh
        {
            get
            {
                if (quad != null)
                    return quad;
                quad = new Mesh { name = "iiMenu_ToyQuad" };
                quad.SetVertices(new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f) });
                quad.SetUVs(0, new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up });
                quad.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
                quad.RecalculateNormals();
                quad.RecalculateBounds();
                return quad;
            }
        }

        public static MeshRenderer Quad(string name, Transform parent, Material material)
        {
            GameObject made = new GameObject(name);
            made.transform.SetParent(parent, false);
            made.AddComponent<MeshFilter>().sharedMesh = QuadMesh;
            MeshRenderer renderer = made.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        public static void Free()
        {
            foreach (AudioClip clip in sounds.Values)
                Object.Destroy(clip);
            sounds.Clear();
            warming.Clear();
            colorIndex.Clear();
            foreach (Object asset in new Object[] { roundedSprite, solid, glow, soft, sprite, palette, dot, rounded, quad })
                if (asset != null)
                    Object.Destroy(asset);
            roundedSprite = null;
            solid = glow = soft = sprite = null;
            palette = dot = rounded = null;
            quad = null;
            paletteChanged = false;
        }

        #region Sounds

        private struct Voice
        {
            public float length, startPitch, endPitch, noise, muffle, decay, crunch, wobble, wobbleSpeed, attack, low, swell, swellAt;
            public int shape;
            public bool loop;
        }

        // shape: 0 sine, 1 saw, 2 square. muffle: 0 lets all noise through, 1 almost none.
        // low: cuts the noise steeply above this many Hz instead of muffle. swell: how much louder it gets again around swellAt seconds.
        private static readonly Dictionary<string, Voice> voices = new Dictionary<string, Voice>
        {
            ["pistol"] = new Voice { length = 0.32f, startPitch = 210, endPitch = 55, noise = 0.8f, muffle = 0.45f, decay = 15f, crunch = 2.5f },
            ["smg"] = new Voice { length = 0.2f, startPitch = 260, endPitch = 80, noise = 0.8f, muffle = 0.35f, decay = 24f, crunch = 2f },
            ["rifle"] = new Voice { length = 0.4f, startPitch = 170, endPitch = 45, noise = 0.85f, muffle = 0.5f, decay = 13f, crunch = 3f },
            ["shotgun"] = new Voice { length = 0.6f, startPitch = 130, endPitch = 32, noise = 0.9f, muffle = 0.65f, decay = 8f, crunch = 4f },
            ["sniper"] = new Voice { length = 1f, startPitch = 190, endPitch = 28, noise = 0.85f, muffle = 0.6f, decay = 5f, crunch = 4f },
            ["launcher"] = new Voice { length = 0.55f, startPitch = 110, endPitch = 45, noise = 0.6f, muffle = 0.8f, decay = 8f, crunch = 2f },
            ["explosion"] = new Voice { length = 1.6f, startPitch = 90, endPitch = 22, noise = 0.9f, muffle = 0.88f, decay = 3f, crunch = 5f },
            ["nuke"] = new Voice { length = 6f, startPitch = 60, endPitch = 16, noise = 0.9f, muffle = 0.95f, decay = 0.7f, crunch = 6f },
            ["laser"] = new Voice { length = 0.5f, startPitch = 420, endPitch = 420, shape = 1, noise = 0.05f, decay = 0f, wobble = 0.03f, wobbleSpeed = 24f, loop = true },
            ["plasma"] = new Voice { length = 0.3f, startPitch = 900, endPitch = 140, shape = 2, noise = 0.1f, decay = 10f },
            ["railgun"] = new Voice { length = 0.9f, startPitch = 1600, endPitch = 50, shape = 1, noise = 0.45f, muffle = 0.3f, decay = 5f, crunch = 3f },
            ["tesla"] = new Voice { length = 0.25f, startPitch = 120, endPitch = 90, shape = 2, noise = 0.7f, decay = 9f, wobble = 0.5f, wobbleSpeed = 70f },
            ["blackhole"] = new Voice { length = 1f, startPitch = 48, endPitch = 48, shape = 1, noise = 0.25f, muffle = 0.93f, wobble = 0.15f, wobbleSpeed = 5f, loop = true },
            ["swing"] = new Voice { length = 0.22f, startPitch = 90, endPitch = 40, noise = 1f, muffle = 0.8f, decay = 9f, attack = 0.07f },
            ["thud"] = new Voice { length = 0.25f, startPitch = 140, endPitch = 50, noise = 0.45f, muffle = 0.8f, decay = 16f, crunch = 2f },
            ["clang"] = new Voice { length = 0.8f, startPitch = 1240, endPitch = 1190, noise = 0.05f, decay = 7f, wobble = 0.35f, wobbleSpeed = 370f },
            ["hum"] = new Voice { length = 0.5f, startPitch = 96, endPitch = 96, shape = 1, muffle = 0.5f, wobble = 0.04f, wobbleSpeed = 8f, loop = true },
            ["click"] = new Voice { length = 0.06f, startPitch = 900, endPitch = 400, shape = 2, noise = 0.3f, decay = 60f },
            ["beep"] = new Voice { length = 0.12f, startPitch = 1300, endPitch = 1300, decay = 6f },
            ["break"] = new Voice { length = 0.4f, startPitch = 300, endPitch = 90, noise = 0.95f, muffle = 0.3f, decay = 12f, wobble = 0.8f, wobbleSpeed = 37f, crunch = 2f },
            ["bounce"] = new Voice { length = 0.12f, startPitch = 420, endPitch = 160, noise = 0.2f, decay = 25f },
            ["shutter"] = new Voice { length = 0.14f, startPitch = 200, endPitch = 700, noise = 0.9f, decay = 22f, wobble = 0.9f, wobbleSpeed = 14f },
            ["engine"] = new Voice { length = 1f, startPitch = 42, endPitch = 42, shape = 1, noise = 0.25f, muffle = 0.85f, wobble = 0.2f, wobbleSpeed = 21f, crunch = 2f, loop = true },
            ["growl"] = new Voice { length = 1.2f, startPitch = 82, endPitch = 58, shape = 1, noise = 0.35f, muffle = 0.85f, decay = 1.2f, wobble = 0.35f, wobbleSpeed = 27f, crunch = 3f, attack = 0.15f },
            ["roar"] = new Voice { length = 2f, startPitch = 120, endPitch = 42, shape = 1, noise = 0.55f, muffle = 0.75f, decay = 1f, wobble = 0.4f, wobbleSpeed = 33f, crunch = 5f, attack = 0.2f },
            ["screech"] = new Voice { length = 1.1f, startPitch = 640, endPitch = 1250, shape = 1, noise = 0.4f, muffle = 0.2f, decay = 1.8f, wobble = 0.25f, wobbleSpeed = 41f, crunch = 4f, attack = 0.04f },
            ["static"] = new Voice { length = 1f, startPitch = 60, endPitch = 60, noise = 0.9f, muffle = 0.25f, wobble = 0.5f, wobbleSpeed = 9f, loop = true },
            ["drone"] = new Voice { length = 1f, startPitch = 151, endPitch = 151, shape = 1, noise = 0.15f, muffle = 0.5f, wobble = 0.3f, wobbleSpeed = 11f, crunch = 3f, loop = true },
            ["wail"] = new Voice { length = 1f, startPitch = 388, endPitch = 388, noise = 0.1f, muffle = 0.3f, wobble = 0.45f, wobbleSpeed = 4f, crunch = 2f, loop = true },
            ["stone"] = new Voice { length = 0.5f, startPitch = 70, endPitch = 45, noise = 1f, muffle = 0.7f, decay = 5f, wobble = 0.7f, wobbleSpeed = 31f },
            ["step"] = new Voice { length = 0.5f, startPitch = 75, endPitch = 25, noise = 0.4f, muffle = 0.93f, decay = 9f, crunch = 3f },
            ["purr"] = new Voice { length = 1.5f, startPitch = 54, endPitch = 48, shape = 1, noise = 0.6f, muffle = 0.93f, wobble = 0.8f, wobbleSpeed = 31f, crunch = 2f, attack = 0.25f },
            ["blast"] = new Voice { length = 4f, startPitch = 62, endPitch = 30, noise = 0.74f, low = 1100f, decay = 0.75f, crunch = 4f, attack = 0.01f },
            ["rumble"] = new Voice { length = 14f, startPitch = 46, endPitch = 36, noise = 0.86f, low = 150f, decay = 0.07f, crunch = 1.3f, attack = 0.05f, swell = 1f, swellAt = 4.5f },
            ["rasengan"] = new Voice { length = 1.6f, startPitch = 237, endPitch = 237, shape = 1, noise = 0.72f, muffle = 0.32f, wobble = 0.3f, wobbleSpeed = 10f, crunch = 1.5f, loop = true },
            ["chidori"] = new Voice { length = 1.7f, startPitch = 58, endPitch = 58, shape = 2, noise = 0.93f, wobble = 0.85f, wobbleSpeed = 17f, crunch = 2.5f, loop = true, muffle = 0.12f },
            ["genki"] = new Voice { length = 2f, startPitch = 108, endPitch = 108, shape = 1, noise = 0.5f, muffle = 0.62f, wobble = 0.12f, wobbleSpeed = 3f, loop = true },
            ["menace"] = new Voice { length = 1.6f, startPitch = 250, endPitch = 250, shape = 1, noise = 0.2f, muffle = 0.9f, wobble = 0.75f, wobbleSpeed = 0.49f, crunch = 3f, loop = true },
            ["water"] = new Voice { length = 0.9f, startPitch = 180, endPitch = 90, noise = 0.95f, muffle = 0.45f, decay = 3f, wobble = 0.35f, wobbleSpeed = 7f, attack = 0.12f },
            ["blackflash"] = new Voice { length = 3f, startPitch = 66, endPitch = 48, noise = 0.5f, muffle = 0.5f, decay = 1.4f, wobble = 0.2f, wobbleSpeed = 13f, crunch = 3f, attack = 0.02f },
            ["slice"] = new Voice { length = 0.98f, startPitch = 1500, endPitch = 2600, noise = 0.75f, muffle = 0.45f, decay = 4.5f, attack = 0.05f },
            ["haki"] = new Voice { length = 1.5f, startPitch = 820, endPitch = 560, shape = 0, noise = 0.25f, muffle = 0.8f, decay = 2.2f, wobble = 0.35f, wobbleSpeed = 19f, crunch = 4f, attack = 0.03f },
            ["teleport"] = new Voice { length = 1.3f, startPitch = 1380, endPitch = 1500, noise = 0.04f, decay = 3.4f, wobble = 0.05f, wobbleSpeed = 28f, attack = 0.05f },
            ["stretch"] = new Voice { length = 0.5f, startPitch = 420, endPitch = 1900, shape = 1, noise = 0.25f, muffle = 0.4f, decay = 3f, wobble = 0.12f, wobbleSpeed = 24f, attack = 0.02f },
            ["scribble"] = new Voice { length = 0.8f, startPitch = 900, endPitch = 700, noise = 0.97f, muffle = 0.15f, decay = 1.2f, wobble = 0.95f, wobbleSpeed = 2.1f },
            ["gather"] = new Voice { length = 2f, startPitch = 86, endPitch = 86, shape = 1, noise = 0.6f, low = 500f, wobble = 0.12f, wobbleSpeed = 3f, loop = true }
        };

        public static IEnumerable<string> SoundNames => voices.Keys;

        /// <summary>Samples for one sound, between -1 and 1.</summary>
        public static float[] Synthesize(string name, int rate)
        {
            Voice voice = voices[name];
            int count = (int)(voice.length * rate);
            float[] samples = new float[count];
            System.Random random = new System.Random(name.Length * 7919 + name[0]);
            float phase = 0f, low = 0f, peak = 0.001f;
            float cutoff = Mathf.Pow(1f - Mathf.Min(voice.muffle, 0.98f), 2f);
            float steep = 1f - Mathf.Exp(-2f * Mathf.PI * voice.low / rate), floor = 1f - Mathf.Exp(-2f * Mathf.PI * 22f / rate), second = 0f, third = 0f;
            // How much louder noise has to be made after losing everything above low
            float lift = voice.low > 0f ? 0.7f / Mathf.Sqrt(steep / 4f) : 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count, seconds = i / (float)rate;
                float pitch = voice.startPitch * Mathf.Pow(voice.endPitch / voice.startPitch, Mathf.Sqrt(t));
                pitch *= 1f + voice.wobble * 0.5f * Mathf.Sin(seconds * voice.wobbleSpeed * Mathf.PI * 2f);
                phase = (phase + pitch / rate) % 1f;

                float tone = voice.shape == 1 ? phase * 2f - 1f : voice.shape == 2 ? (phase < 0.5f ? 0.7f : -0.7f) : Mathf.Sin(phase * Mathf.PI * 2f);
                low += ((float)random.NextDouble() * 2f - 1f - low) * (voice.low > 0f ? steep : cutoff);
                float noise = low * (1f + voice.muffle * 5f);
                if (voice.low > 0f)
                {
                    second += (low - second) * steep;
                    third += (second - third) * floor;
                    noise = (second - third) * lift;
                }
                float sample = tone * (1f - voice.noise) + noise * voice.noise;
                sample *= 1f - voice.wobble * 0.5f * (1f + Mathf.Sin(seconds * voice.wobbleSpeed * 5.1f));
                if (voice.crunch > 0f)
                    sample = (float)Math.Tanh(sample * voice.crunch);

                float shape = Mathf.Exp(-voice.decay * seconds);
                if (voice.swell > 0f)
                    shape += voice.swell * Mathf.Exp(-Mathf.Pow((seconds - voice.swellAt) / (voice.swellAt * 0.45f), 2f));
                if (voice.attack > 0f)
                    shape *= Mathf.Clamp01(seconds / voice.attack);
                if (!voice.loop)
                    shape *= Mathf.Clamp01((1f - t) * 12f);

                samples[i] = sample * shape;
            }

            if (voice.loop)
            {
                int blend = count / 8;
                for (int i = 0; i < blend; i++)
                    samples[count - blend + i] = Mathf.Lerp(samples[count - blend + i], samples[blend - 1 - i], i / (float)blend);
            }

            foreach (float sample in samples)
                peak = Mathf.Max(peak, Mathf.Abs(sample));
            for (int i = 0; i < count; i++)
                samples[i] = samples[i] / peak * 0.9f;
            return samples;
        }

        private const int Rate = 24000;

        /// <summary>Works out long sounds in the background, so the first time they play does not cause a hitch.</summary>
        public static void Warm(params string[] names)
        {
            foreach (string name in names)
                if (!sounds.ContainsKey(name) && !warming.ContainsKey(name))
                    warming[name] = Task.Run(() => Synthesize(name, Rate));
        }

        public static AudioClip Sound(string name)
        {
            if (sounds.TryGetValue(name, out AudioClip clip) && clip != null)
                return clip;
            float[] samples = warming.TryGetValue(name, out Task<float[]> made) ? made.Result : Synthesize(name, Rate);
            warming.Remove(name);
            clip = AudioClip.Create("iiMenu_" + name, samples.Length, 1, Rate, false);
            clip.SetData(samples, 0);
            return sounds[name] = clip;
        }

        #endregion
    }
}
