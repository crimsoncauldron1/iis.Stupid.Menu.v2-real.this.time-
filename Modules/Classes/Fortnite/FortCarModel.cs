/*
 * ii's Stupid Menu  Modules/Classes/Fortnite/FortCarModel.cs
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
using UnityEngine;
using static iiMenu.Modules.Classes.ToyKit;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes
{
    /// <summary>The looks and the sounds of the cars. All of it is made up here, nothing is downloaded.</summary>
    public static class FortCarModel
    {
        private static readonly Color32 Black = Rgb(34, 35, 40), Gray = Rgb(128, 133, 142), Chrome = Rgb(206, 210, 216), Floor = Rgb(58, 58, 66), White = Rgb(255, 244, 205), Red = Rgb(214, 44, 40), Amber = Rgb(255, 150, 40);
        private static readonly Color32[] Paints = { Rgb(247, 189, 62), Rgb(28, 150, 148), Rgb(176, 74, 48) }, Trims = { Rgb(250, 243, 226), Rgb(255, 122, 82), Rgb(222, 205, 170) };
        private const float Around = 0.08f, Above = 0.03f;

        // Every row is a slice of the body: z, half width, bottom, belt line, fender, hood, half width of the hood
        private static readonly float[][][] Slices =
        {
            new[]
            {
                new[] { -1.2f, 0.5f, 0.34f, 0.6f, 0.66f, 0.7f, 0.38f }, new[] { -1.13f, 0.58f, 0.28f, 0.68f, 0.76f, 0.8f, 0.44f }, new[] { -0.96f, 0.62f, 0.24f, 0.72f, 0.82f, 0.86f, 0.5f },
                new[] { 0.5f, 0.62f, 0.24f, 0.72f, 0.81f, 0.86f, 0.5f }, new[] { 0.82f, 0.62f, 0.24f, 0.69f, 0.79f, 0.82f, 0.44f }, new[] { 1.06f, 0.58f, 0.28f, 0.63f, 0.72f, 0.74f, 0.4f },
                new[] { 1.2f, 0.5f, 0.34f, 0.57f, 0.62f, 0.64f, 0.34f }
            },
            new[]
            {
                new[] { -1.35f, 0.54f, 0.32f, 0.6f, 0.68f, 0.69f, 0.42f }, new[] { -1.26f, 0.62f, 0.24f, 0.62f, 0.72f, 0.71f, 0.48f }, new[] { -0.85f, 0.64f, 0.17f, 0.6f, 0.74f, 0.7f, 0.48f },
                new[] { -0.52f, 0.62f, 0.17f, 0.58f, 0.7f, 0.7f, 0.48f }, new[] { 0.5f, 0.6f, 0.17f, 0.57f, 0.66f, 0.66f, 0.46f }, new[] { 0.9f, 0.64f, 0.17f, 0.56f, 0.645f, 0.57f, 0.4f },
                new[] { 1.2f, 0.6f, 0.19f, 0.44f, 0.5f, 0.46f, 0.38f }, new[] { 1.35f, 0.5f, 0.23f, 0.32f, 0.35f, 0.36f, 0.34f }
            },
            new[]
            {
                new[] { -1.5f, 0.68f, 0.38f, 0.88f, 0.92f, 0.93f, 0.6f }, new[] { -1.44f, 0.71f, 0.34f, 0.92f, 0.94f, 0.95f, 0.62f }, new[] { -0.4f, 0.71f, 0.34f, 0.92f, 0.94f, 0.95f, 0.62f },
                new[] { 0.6f, 0.71f, 0.34f, 0.94f, 1.01f, 1.04f, 0.56f }, new[] { 1.34f, 0.7f, 0.34f, 0.9f, 0.96f, 1f, 0.54f }, new[] { 1.46f, 0.68f, 0.38f, 0.84f, 0.9f, 0.94f, 0.52f },
                new[] { 1.5f, 0.64f, 0.42f, 0.8f, 0.85f, 0.88f, 0.48f }
            }
        };

        // Parts without a hood over them, as from, to and the height of the floor
        private static readonly Vector3[][] Open =
        {
            new[] { new Vector3(-0.94f, 0.5f, 0.39f) },
            new[] { new Vector3(-0.52f, 0.5f, 0.33f) },
            new[] { new Vector3(-1.44f, -0.4f, 0.56f), new Vector3(-0.34f, 0.62f, 0.51f) }
        };

        private static Material pane;
        public static Material Pane
        {
            get
            {
                if (pane == null)
                {
                    pane = Blended(Texture2D.whiteTexture, false);
                    pane.color = new Color32(196, 228, 240, 30);
                }
                return pane;
            }
        }

        /// <summary>Side view of a part from back to front, as (z, y).</summary>
        private static Vector2[] Side(params float[] numbers)
        {
            Vector2[] points = new Vector2[numbers.Length / 2];
            for (int i = 0; i < points.Length; i++)
                points[i] = new Vector2(numbers[i * 2], numbers[i * 2 + 1]);
            return points;
        }

        private static float[] Slice(int kind, float z)
        {
            float[][] rows = Slices[kind];
            int next = 1;
            while (next < rows.Length - 1 && rows[next][0] < z)
                next++;
            float part = Mathf.InverseLerp(rows[next - 1][0], rows[next][0], z);
            float[] slice = new float[7];
            for (int i = 0; i < slice.Length; i++)
                slice[i] = Mathf.Lerp(rows[next - 1][i], rows[next][i], part);
            return slice;
        }

        /// <summary>The same face on the right and mirrored on the left.</summary>
        private static void Both(ToyMesh mesh, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 color)
        {
            Vector3 Flip(Vector3 point) => new Vector3(-point.x, point.y, point.z);
            mesh.Quad(a, b, c, d, color).Quad(Flip(d), Flip(c), Flip(b), Flip(a), color);
        }

        /// <summary>Connects two outlines of the right half, both from the bottom up to the middle.</summary>
        private static void Loft(ToyMesh mesh, Vector2[] a, float from, Vector2[] b, float to, Color32[] colors)
        {
            for (int i = 0; i < a.Length - 1; i++)
                Both(mesh, new Vector3(a[i].x, a[i].y, from), new Vector3(a[i + 1].x, a[i + 1].y, from), new Vector3(b[i + 1].x, b[i + 1].y, to), new Vector3(b[i].x, b[i].y, to), colors[i]);
        }

        private static void Cap(ToyMesh mesh, Vector2[] half, float z, bool front, Color32 color)
        {
            for (int i = 0; i < half.Length - 1; i++)
            {
                Vector3 a = new Vector3(-half[i].x, half[i].y, z), b = new Vector3(half[i].x, half[i].y, z), c = new Vector3(half[i + 1].x, half[i + 1].y, z), d = new Vector3(-half[i + 1].x, half[i + 1].y, z);
                if (front)
                    mesh.Quad(a, b, c, d, color);
                else
                    mesh.Quad(d, c, b, a, color);
            }
        }

        private static void Shell(ToyMesh mesh, int kind, Color32 band, Color32 stripe, float striped)
        {
            FortCarKind car = FortCarKind.All[kind];
            Color32 paint = Paints[kind];
            float arch = car.wheel + Around, hub = car.wheel + Above;
            float[] wheels = { car.frontZ, car.backZ };

            Vector2[] Outline(float z, float wheel, float floor)
            {
                float[] at = Slice(kind, z);
                float edge = at[2], wide = at[1];
                if (!float.IsNaN(wheel))
                    edge = Mathf.Max(edge, hub + Mathf.Sqrt(Mathf.Max(0f, arch * arch - (z - wheel) * (z - wheel))));
                Vector2 low = new Vector2(float.IsNaN(wheel) ? wide - 0.03f : wide, edge), sill = new Vector2(wide, Mathf.Max(edge, at[2] + 0.08f)), belt = new Vector2(wide, at[3]);
                return float.IsNaN(floor)
                    ? new[] { low, sill, belt, new Vector2(wide - 0.05f, at[4]), new Vector2(at[6], at[5]), new Vector2(striped, at[5] + 0.015f), new Vector2(0f, at[5] + 0.015f) }
                    : new[] { low, sill, belt, new Vector2(wide - 0.025f, at[3] + 0.02f), new Vector2(wide - 0.07f, at[3]), new Vector2(wide - 0.08f, floor), new Vector2(0f, floor) };
            }

            List<float> cuts = new List<float>();
            foreach (float[] row in Slices[kind])
                cuts.Add(row[0]);
            foreach (float wheel in wheels)
                for (int i = 0; i <= 8; i++)
                    cuts.Add(wheel + arch * Mathf.Cos(i * Mathf.PI / 8f));
            foreach (Vector3 part in Open[kind])
            {
                cuts.Add(part.x);
                cuts.Add(part.y);
            }
            cuts.Sort();

            Color32[] closed = { band, paint, paint, paint, paint, stripe }, opened = { band, paint, paint, Black, Floor, Floor };
            for (int i = 0; i < cuts.Count - 1; i++)
            {
                float from = cuts[i], to = cuts[i + 1], middle = (from + to) * 0.5f, wheel = float.NaN, floor = float.NaN;
                if (to - from < 0.001f)
                    continue;
                foreach (float z in wheels)
                    if (Mathf.Abs(middle - z) < arch)
                        wheel = z;
                foreach (Vector3 part in Open[kind])
                    if (middle > part.x && middle < part.y)
                        floor = part.z;
                Vector2[] a = Outline(from, wheel, floor), b = Outline(to, wheel, floor);
                Loft(mesh, a, from, b, to, float.IsNaN(floor) ? closed : opened);

                float lowA = Slice(kind, from)[2], lowB = Slice(kind, to)[2], insideA = a[0].x, insideB = b[0].x;
                if (!float.IsNaN(wheel))
                {
                    // The front wheels steer, so they need more room
                    insideA = insideB = car.wheelX - (wheel > 0f ? 0.23f : 0.13f);
                    Loft(mesh, new[] { new Vector2(insideA, lowA), new Vector2(insideA, a[0].y), a[0] }, from, new[] { new Vector2(insideB, lowB), new Vector2(insideB, b[0].y), b[0] }, to, new[] { Black, Black });
                }
                Loft(mesh, new[] { new Vector2(0f, lowA), new Vector2(insideA, lowA) }, from, new[] { new Vector2(0f, lowB), new Vector2(insideB, lowB) }, to, new[] { Black });
            }

            float[][] rows = Slices[kind];
            Cap(mesh, Outline(rows[0][0], float.NaN, float.NaN), rows[0][0], false, paint);
            Cap(mesh, Outline(rows[rows.Length - 1][0], float.NaN, float.NaN), rows[rows.Length - 1][0], true, paint);
            foreach (Vector3 part in Open[kind])
            {
                Cap(mesh, Outline(part.x, float.NaN, float.NaN), part.x, true, Floor);
                Cap(mesh, Outline(part.y, float.NaN, float.NaN), part.y, false, Floor);
            }

            foreach (float wheel in wheels)
                for (int i = 0; i < 8; i++)
                {
                    Vector3 Lip(int step, float radius, float outward)
                    {
                        float angle = step * Mathf.PI / 8f, z = wheel + Mathf.Cos(angle) * radius;
                        return new Vector3(Slice(kind, z)[1] + outward, hub + Mathf.Sin(angle) * radius, z);
                    }
                    Both(mesh, Lip(i, arch, 0.03f), Lip(i + 1, arch, 0.03f), Lip(i + 1, arch + 0.035f, 0.03f), Lip(i, arch + 0.035f, 0.03f), band);
                    Both(mesh, Lip(i, arch + 0.035f, 0.03f), Lip(i + 1, arch + 0.035f, 0.03f), Lip(i + 1, arch + 0.055f, -0.01f), Lip(i, arch + 0.055f, -0.01f), band);
                    Both(mesh, Lip(i, arch, -0.04f), Lip(i + 1, arch, -0.04f), Lip(i + 1, arch, 0.03f), Lip(i, arch, 0.03f), Black);
                }
        }

        /// <summary>Every row is z, half width and height.</summary>
        private static void Roof(ToyMesh mesh, Color32 color, Color32 lining, params Vector3[] rows)
        {
            Vector2[] Outline(Vector3 row) => new[] { new Vector2(0f, row.z - 0.05f), new Vector2(row.y - 0.03f, row.z - 0.06f), new Vector2(row.y, row.z - 0.03f), new Vector2(row.y * 0.82f, row.z + 0.02f), new Vector2(0f, row.z + 0.03f) };
            for (int i = 0; i < rows.Length - 1; i++)
                Loft(mesh, Outline(rows[i]), rows[i].x, Outline(rows[i + 1]), rows[i + 1].x, new[] { lining, color, color, color });
            Cap(mesh, Outline(rows[0]), rows[0].x, false, color);
            Cap(mesh, Outline(rows[rows.Length - 1]), rows[rows.Length - 1].x, true, color);
        }

        private static void Lamp(ToyMesh mesh, Vector3 at, float radius, float way, Color32 ring, Color32 light)
        {
            Vector3 out1 = new Vector3(0f, 0f, way);
            mesh.Tube(at - out1 * 0.05f, at + out1 * 0.015f, radius * 1.25f, radius * 1.15f, ring, 12).Tube(at, at + out1 * 0.03f, radius, radius * 0.7f, light, 12, true);
        }

        private static void Chair(ToyMesh mesh, Vector3 eye, float floor, Color32 color, Color32 piping)
        {
            Vector3 low = new Vector3(eye.x, floor, eye.z);
            mesh.Box(low + new Vector3(0f, 0.05f, 0f), new Vector3(0.26f, 0.1f, 0.28f), Black).Box(low + new Vector3(0f, 0.12f, 0.01f), new Vector3(0.32f, 0.08f, 0.36f), color, 0.9f, 0.7f);
            mesh.At(low + new Vector3(0f, 0.14f, -0.17f), new Vector3(-9f, 0f, 0f)).Box(new Vector3(0f, 0.18f, 0f), new Vector3(0.32f, 0.36f, 0.08f), color, 0.86f, 0.94f).Box(new Vector3(0f, 0.18f, 0.043f), new Vector3(0.17f, 0.28f, 0.012f), piping)
                .Box(new Vector3(0f, 0.41f, 0f), new Vector3(0.17f, 0.09f, 0.06f), color).At(Vector3.zero);
        }

        public static ToyMesh Body(int kind)
        {
            FortCarKind car = FortCarKind.All[kind];
            ToyMesh mesh = new ToyMesh();
            Color32 paint = Paints[kind], trim = Trims[kind], seat = kind == 0 ? Rgb(150, 84, 56) : kind == 1 ? Rgb(52, 52, 60) : Rgb(120, 84, 58);
            float front = car.halfLength, back = -car.halfLength, end = Open[kind][Open[kind].Length - 1].y, start = Open[kind][Open[kind].Length - 1].x;
            Shell(mesh, kind, kind == 1 ? Rgb(38, 44, 52) : Black, kind == 2 ? paint : trim, kind == 0 ? 0.13f : 0.11f);

            foreach (float x in new[] { -1f, 1f })
            {
                Vector3 On(float z, float y, float outward) => new Vector3(x * (Slice(kind, z)[1] + outward), y, z);
                if (kind == 0)
                {
                    Lamp(mesh, new Vector3(x * 0.35f, 0.5f, front), 0.085f, 1f, Chrome, White);
                    Lamp(mesh, new Vector3(x * 0.38f, 0.55f, back), 0.055f, -1f, Chrome, Red);
                    mesh.Box(new Vector3(x * 0.2f, 0.47f, front + 0.01f), new Vector3(0.06f, 0.035f, 0.03f), Amber, glow: true)
                        .Tube(new Vector3(x * 0.575f, 0.8f, 0.52f), new Vector3(x * 0.47f, 1.39f, 0.17f), 0.035f, 0.03f, trim, 6).Tube(new Vector3(x * 0.6f, 0.72f, -0.3f), new Vector3(x * 0.5f, 1.4f, -0.3f), 0.035f, 0.03f, trim, 6)
                        .Tube(new Vector3(x * 0.575f, 0.8f, -0.98f), new Vector3(x * 0.46f, 1.37f, -0.8f), 0.045f, 0.035f, trim, 6)
                        .Tube(new Vector3(x * 0.36f, 1.47f, -0.7f), new Vector3(x * 0.36f, 1.5f, 0.05f), 0.014f, 0.014f, Gray, 5)
                        .Box(On(0.45f, 0.66f, 0.004f), new Vector3(0.012f, 0.03f, 0.1f), trim);
                }
                else if (kind == 1)
                {
                    mesh.At(new Vector3(x * 0.44f, 0.475f, 1.2f), new Vector3(24f, x * 16f, 0f)).Box(Vector3.zero, new Vector3(0.24f, 0.05f, 0.14f), Black).Box(new Vector3(0f, 0.008f, 0.012f), new Vector3(0.2f, 0.045f, 0.13f), White, glow: true).At(Vector3.zero)
                        .Box(new Vector3(x * 0.38f, 0.27f, front - 0.01f), new Vector3(0.16f, 0.07f, 0.04f), Black)
                        .At(new Vector3(x * 0.29f, 0f, 0f)).Plate(Side(-0.52f, 0.68f, -0.58f, 0.9f, -0.72f, 0.89f, -1.2f, 0.7f), 0.24f, paint).At(Vector3.zero)
                        .Tube(new Vector3(x * 0.41f, 0.66f, -0.6f), new Vector3(x * 0.38f, 0.99f, -0.6f), 0.022f, 0.022f, Gray, 6).Tube(new Vector3(x * 0.38f, 0.99f, -0.6f), new Vector3(x * 0.2f, 0.99f, -0.6f), 0.022f, 0.022f, Gray, 6)
                        .Tube(new Vector3(x * 0.2f, 0.99f, -0.6f), new Vector3(x * 0.17f, 0.66f, -0.6f), 0.022f, 0.022f, Gray, 6)
                        .At(new Vector3(x * 0.45f, 0f, 0f)).Plate(Side(-1.1f, 0.68f, -1.24f, 0.96f, -1.36f, 0.96f, -1.26f, 0.68f), 0.03f, Black).At(new Vector3(x * 0.62f, 0f, 0f)).Plate(Side(-1.14f, 0.92f, -1.18f, 1.02f, -1.44f, 1.08f, -1.42f, 0.92f), 0.025f, trim).At(Vector3.zero)
                        .Tube(new Vector3(x * 0.29f, car.bottom + 0.06f, back + 0.1f), new Vector3(x * 0.29f, car.bottom + 0.06f, back - 0.06f), 0.065f, 0.075f, Gray, 12).Tube(new Vector3(x * 0.29f, car.bottom + 0.06f, back), new Vector3(x * 0.29f, car.bottom + 0.06f, back - 0.063f), 0.05f, 0.055f, Black, 12)
                        .Box(On(-0.46f, 0.42f, 0f), new Vector3(0.03f, 0.2f, 0.14f), Black, 1f, 0.45f).Box(On(0.02f, 0.235f, 0.012f), new Vector3(0.03f, 0.05f, 0.94f), trim)
                        .Tube(new Vector3(x * 0.56f, 0.66f, 0.4f), new Vector3(x * 0.29f, 0.85f, 0.52f), 0.014f, 0.014f, Black, 5);
                }
                else
                {
                    Lamp(mesh, new Vector3(x * 0.46f, 0.72f, front), 0.1f, 1f, Gray, White);
                    mesh.Box(new Vector3(x * 0.6f, 0.72f, back - 0.005f), new Vector3(0.09f, 0.2f, 0.03f), Red, glow: true).Box(new Vector3(x * 0.46f, 0.555f, front + 0.01f), new Vector3(0.12f, 0.04f, 0.03f), Amber, glow: true)
                        .Tube(new Vector3(x * 0.64f, 0.96f, 0.62f), new Vector3(x * 0.56f, 1.59f, 0.44f), 0.04f, 0.035f, paint, 6).Tube(new Vector3(x * 0.65f, 0.92f, -0.36f), new Vector3(x * 0.57f, 1.59f, -0.3f), 0.045f, 0.04f, paint, 6)
                        .Tube(new Vector3(x * 0.3f, 0.44f, front + 0.09f), new Vector3(x * 0.27f, 0.9f, front + 0.07f), 0.025f, 0.025f, Black, 6)
                        .Tube(new Vector3(x * 0.16f, 1.68f, 0.44f), new Vector3(x * 0.16f, 1.68f, 0.5f), 0.045f, 0.055f, Black, 8).Tube(new Vector3(x * 0.16f, 1.68f, 0.48f), new Vector3(x * 0.16f, 1.68f, 0.51f), 0.042f, 0.042f, White, 8, true)
                        .Tube(new Vector3(x * 0.42f, 1.68f, 0.42f), new Vector3(x * 0.42f, 1.68f, 0.48f), 0.045f, 0.055f, Black, 8).Tube(new Vector3(x * 0.42f, 1.68f, 0.46f), new Vector3(x * 0.42f, 1.68f, 0.49f), 0.042f, 0.042f, White, 8, true)
                        .Box(On(0.1f, 0.4f, 0.03f), new Vector3(0.1f, 0.04f, 0.78f), Gray);
                    for (int i = 0; i < 2; i++)
                        mesh.Box(new Vector3(x * 0.67f, 1f + i * 0.12f, -0.94f), new Vector3(0.035f, 0.085f, 1.04f), i == 0 ? Rgb(150, 108, 66) : Rgb(168, 122, 76));
                    foreach (float z in new[] { -0.46f, -0.94f, -1.42f })
                        mesh.Box(new Vector3(x * 0.695f, 1.02f, z), new Vector3(0.03f, 0.26f, 0.06f), trim);
                }

                float belt = Slice(kind, 0.3f)[3], low = Slice(kind, 0f)[2] + 0.09f, high = kind == 1 ? 0.78f : belt + 0.14f, across = kind == 1 ? 0.7f : 0.75f;
                float[] lines = kind == 0 ? new[] { 0.44f, -0.3f } : kind == 1 ? new[] { 0.42f, -0.34f } : new[] { 0.5f, -0.3f };
                foreach (float z in lines)
                    mesh.Box(On(z, (belt + low) * 0.5f, 0.002f), new Vector3(0.008f, belt - low, 0.014f), Black);
                mesh.Box(new Vector3(x * (car.halfWidth - (kind == 1 ? 0.01f : 0.002f)), belt - 0.07f, kind == 2 ? 0f : car.doors[0].z - 0.16f), new Vector3(0.03f, 0.03f, 0.14f), Chrome)
                    .Tube(new Vector3(x * (across - 0.13f), belt + 0.01f, end - 0.08f), new Vector3(x * across, high, end - 0.06f), 0.012f, 0.012f, Black, 5)
                    .Box(new Vector3(x * across, high + 0.03f, end - 0.06f), new Vector3(0.13f, 0.09f, 0.05f), kind == 0 ? trim : paint, 0.8f, 0.8f).Box(new Vector3(x * across, high + 0.03f, end - 0.09f), new Vector3(0.1f, 0.065f, 0.01f), Chrome);
            }

            if (kind == 0)
            {
                Roof(mesh, trim, trim, new Vector3(-0.86f, 0.44f, 1.4f), new Vector3(-0.74f, 0.5f, 1.44f), new Vector3(-0.28f, 0.53f, 1.455f), new Vector3(0.1f, 0.51f, 1.445f), new Vector3(0.21f, 0.46f, 1.41f));
                mesh.Box(new Vector3(0f, 0.36f, front + 0.02f), new Vector3(1.08f, 0.08f, 0.08f), Chrome, 0.9f, 0.7f).Box(new Vector3(0f, 0.36f, back - 0.02f), new Vector3(1.08f, 0.08f, 0.08f), Chrome).Box(new Vector3(0f, 0.55f, front + 0.005f), new Vector3(0.24f, 0.02f, 0.02f), Chrome)
                    .Box(new Vector3(0f, 0.41f, front + 0.005f), new Vector3(0.34f, 0.02f, 0.02f), Black).Box(new Vector3(0f, 0.47f, back - 0.01f), new Vector3(0.24f, 0.1f, 0.015f), trim).Box(new Vector3(0f, 1.36f, 0.205f), new Vector3(0.84f, 0.03f, 0.03f), trim)
                    .Tube(new Vector3(0.3f, 0.32f, back + 0.1f), new Vector3(0.3f, 0.3f, back - 0.05f), 0.03f, 0.03f, Gray, 8).Box(new Vector3(0f, 0.68f, -0.88f), new Vector3(0.98f, 0.3f, 0.09f), seat);
                foreach (float x in new[] { -0.36f, 0.36f })
                    mesh.Box(new Vector3(x, 1.495f, -0.32f), new Vector3(0.05f, 0.02f, 0.78f), Gray);
            }
            else if (kind == 1)
                mesh.Box(new Vector3(0f, 0.2f, front - 0.04f), new Vector3(1.12f, 0.03f, 0.22f), trim, 0.8f).Box(new Vector3(0f, 0.27f, front), new Vector3(0.44f, 0.06f, 0.02f), Black).Box(new Vector3(0f, 0.99f, -1.3f), new Vector3(1.24f, 0.03f, 0.2f), paint, 1f, 0.6f)
                    .Box(new Vector3(0f, 0.575f, back - 0.005f), new Vector3(1.02f, 0.05f, 0.03f), Red, glow: true).Box(new Vector3(0f, 0.36f, back), new Vector3(0.94f, 0.13f, 0.03f), Black).Box(new Vector3(0f, 0.27f, back - 0.02f), new Vector3(0.8f, 0.04f, 0.1f), Black)
                    .Tube(new Vector3(-0.29f, 0.85f, 0.52f), new Vector3(0.29f, 0.85f, 0.52f), 0.014f, 0.014f, Black, 5).Box(new Vector3(0f, 0.42f, -0.08f), new Vector3(0.12f, 0.18f, 0.7f), Black);
            else
            {
                Roof(mesh, paint, trim, new Vector3(-0.38f, 0.55f, 1.6f), new Vector3(-0.28f, 0.6f, 1.63f), new Vector3(0.44f, 0.6f, 1.63f), new Vector3(0.56f, 0.55f, 1.6f));
                mesh.Box(new Vector3(0f, 0.44f, front + 0.06f), new Vector3(1.38f, 0.14f, 0.12f), Gray, 0.92f, 0.8f).Box(new Vector3(0f, 0.44f, back - 0.03f), new Vector3(1.34f, 0.1f, 0.08f), Gray).Box(new Vector3(0f, 0.72f, front), new Vector3(0.62f, 0.24f, 0.02f), Black)
                    .Tube(new Vector3(-0.44f, 0.9f, front + 0.07f), new Vector3(0.44f, 0.9f, front + 0.07f), 0.025f, 0.025f, Black, 6).Box(new Vector3(0f, 1.05f, 1f), new Vector3(0.44f, 0.07f, 0.46f), trim, 0.8f, 0.3f).Box(new Vector3(0f, 1.06f, 0.765f), new Vector3(0.34f, 0.03f, 0.02f), Black)
                    .Box(new Vector3(0f, 1.06f, -0.37f), new Vector3(1.2f, 0.24f, 0.05f), paint).Box(new Vector3(0f, 0.86f, back - 0.005f), new Vector3(0.24f, 0.04f, 0.03f), Black).Box(new Vector3(0f, 0.66f, back - 0.005f), new Vector3(0.26f, 0.11f, 0.02f), trim)
                    .Tube(new Vector3(0.66f, 0.92f, -0.42f), new Vector3(0.66f, 1.72f, -0.42f), 0.04f, 0.04f, Gray, 8).Tube(new Vector3(0.66f, 1.72f, -0.42f), new Vector3(0.66f, 1.8f, -0.48f), 0.04f, 0.045f, Chrome, 8);
                for (int i = 0; i < 6; i++)
                    mesh.Box(new Vector3(-0.25f + i * 0.1f, 0.72f, front + 0.012f), new Vector3(0.035f, 0.21f, 0.02f), trim);
                for (int i = 0; i < 5; i++)
                    mesh.Box(new Vector3(-0.48f + i * 0.24f, 0.57f, -0.92f), new Vector3(0.22f, 0.02f, 1.02f), i % 2 == 0 ? Rgb(150, 108, 66) : Rgb(134, 95, 58));
            }

            float dash = car.bottom + 0.36f, inside = Slice(kind, end)[1] * 2f - 0.16f;
            mesh.Box(new Vector3(0f, dash + 0.02f, end - 0.04f), new Vector3(inside, 0.18f, 0.14f), Black).Box(new Vector3(0f, dash - 0.02f, end - 0.113f), new Vector3(inside, 0.03f, 0.01f), kind == 1 ? trim : paint)
                .Box(new Vector3(0.06f, dash + 0.02f, end - 0.114f), new Vector3(0.36f, 0.18f, 0.01f), Floor);
            Vector3 hubOfWheel = new Vector3(car.eyes[0].x, car.bottom + 0.42f, car.eyes[0].z + 0.33f);
            mesh.Tube(hubOfWheel, new Vector3(hubOfWheel.x, dash, end - 0.06f), 0.025f, 0.035f, Black, 6);
            for (int i = 0; i < car.eyes.Length; i++)
                Chair(mesh, car.eyes[i], i > 1 && kind == 2 ? 0.58f : Open[kind][Open[kind].Length - 1].z, seat, kind == 0 ? trim : kind == 1 ? trim : Rgb(150, 110, 78));
            return mesh;
        }

        public static ToyMesh Glass(int kind)
        {
            ToyMesh mesh = new ToyMesh();
            if (kind == 0)
            {
                mesh.Quad(new Vector3(-0.56f, 0.86f, 0.5f), new Vector3(0.56f, 0.86f, 0.5f), new Vector3(0.46f, 1.37f, 0.19f), new Vector3(-0.46f, 1.37f, 0.19f), White).Quad(new Vector3(-0.56f, 0.86f, -0.97f), new Vector3(0.56f, 0.86f, -0.97f), new Vector3(0.45f, 1.36f, -0.81f), new Vector3(-0.45f, 1.36f, -0.81f), White);
                Both(mesh, new Vector3(0.595f, 0.74f, -0.32f), new Vector3(0.505f, 1.4f, -0.32f), new Vector3(0.465f, 1.37f, -0.79f), new Vector3(0.58f, 0.74f, -0.98f), White);
            }
            else if (kind == 1)
            {
                mesh.Quad(new Vector3(-0.33f, 0.66f, 0.66f), new Vector3(0.33f, 0.66f, 0.66f), new Vector3(0.29f, 0.85f, 0.52f), new Vector3(-0.29f, 0.85f, 0.52f), White);
                Both(mesh, new Vector3(0.33f, 0.66f, 0.66f), new Vector3(0.29f, 0.85f, 0.52f), new Vector3(0.56f, 0.66f, 0.4f), new Vector3(0.56f, 0.655f, 0.41f), White);
            }
            else
                mesh.Quad(new Vector3(-0.62f, 1.03f, 0.63f), new Vector3(0.62f, 1.03f, 0.63f), new Vector3(0.55f, 1.58f, 0.45f), new Vector3(-0.55f, 1.58f, 0.45f), White).Quad(new Vector3(-0.6f, 1.18f, -0.35f), new Vector3(0.6f, 1.18f, -0.35f), new Vector3(0.55f, 1.58f, -0.31f), new Vector3(-0.55f, 1.58f, -0.31f), White);
            return mesh;
        }

        public static ToyMesh Wheel(int kind)
        {
            float half = kind == 2 ? 0.11f : 0.085f, radius = FortCarKind.All[kind].wheel, rim = radius * (kind == 1 ? 0.74f : 0.62f);
            Color32 color = Trims[kind];
            ToyMesh mesh = new ToyMesh().Tube(new Vector3(-half * 0.65f, 0f, 0f), new Vector3(half * 0.65f, 0f, 0f), radius, radius, Black, 16, caps: false);
            foreach (float way in new[] { -1f, 1f })
            {
                Vector3 X(float x) => new Vector3(way * x, 0f, 0f);
                mesh.Tube(X(half * 0.65f), X(half), radius, radius * 0.9f, Black, 16, caps: false).Tube(X(half), X(half * 0.92f), radius * 0.9f, rim, Floor, 16, caps: false)
                    .Tube(X(half * 0.92f), X(half * 1.02f), rim, rim * 0.93f, kind == 1 ? color : Chrome, 16, caps: false).Tube(X(half * 1.02f), X(half * 0.6f), rim * 0.93f, rim * 0.84f, Gray, 16, caps: false).Tube(X(half * 0.5f), X(half * 0.6f), rim * 0.84f, rim * 0.84f, Black, 16);
                if (kind == 0)
                    mesh.Tube(X(half * 0.5f), X(half * 1.05f), rim * 0.72f, rim * 0.5f, color, 12).Tube(X(half), X(half * 1.15f), rim * 0.24f, rim * 0.16f, Chrome, 8);
                else
                    mesh.Tube(X(half * 0.5f), X(half * 1.08f), rim * 0.3f, rim * 0.22f, kind == 1 ? Black : Chrome, 8);
                int spokes = kind == 2 ? 6 : 5;
                for (int i = 0; i < spokes; i++)
                {
                    mesh.At(Vector3.zero, new Vector3(i * 360f / spokes, 0f, 0f));
                    if (kind == 0)
                        mesh.Box(new Vector3(way * half * 0.8f, rim * 0.72f, 0f), new Vector3(half * 0.3f, rim * 0.3f, 0.03f), Black);
                    else if (kind == 1)
                        mesh.Box(new Vector3(way * half * 0.82f, rim * 0.56f, 0f), new Vector3(half * 0.3f, rim * 0.74f, 0.04f), color);
                    else
                        mesh.Box(new Vector3(way * half * 0.76f, rim * 0.56f, 0f), new Vector3(half * 0.35f, rim * 0.7f, 0.085f), color);
                }
                mesh.At(Vector3.zero);
            }
            if (kind == 2)
                for (int i = 0; i < 10; i++)
                    mesh.At(Vector3.zero, new Vector3(i * 36f, 0f, 0f)).Box(new Vector3(half * (i % 2 == 0 ? 0.45f : -0.45f), radius - 0.004f, 0f), new Vector3(half, 0.016f, 0.07f), Floor);
            return mesh.At(Vector3.zero);
        }

        public static ToyMesh SteeringWheel()
        {
            ToyMesh mesh = new ToyMesh();
            for (int i = 0; i < 12; i++)
            {
                Vector3 At(int step) => new Vector3(Mathf.Cos(step * Mathf.PI / 6f), Mathf.Sin(step * Mathf.PI / 6f)) * 0.13f;
                mesh.Tube(At(i), At(i + 1), 0.014f, 0.014f, i == 2 || i == 3 ? Trims[0] : Black, 6);
            }
            return mesh.Box(Vector3.zero, new Vector3(0.25f, 0.028f, 0.015f), Gray).Box(new Vector3(0f, -0.06f, 0f), new Vector3(0.028f, 0.12f, 0.015f), Gray).Tube(new Vector3(0f, 0f, -0.02f), new Vector3(0f, 0f, 0.015f), 0.035f, 0.045f, Black, 10);
        }
    }
}
