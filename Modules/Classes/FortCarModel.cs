/*
 * ii's Stupid Menu  Modules/Classes/FortCarModel.cs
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
        private static readonly Color32 Black = Rgb(34, 35, 40), Gray = Rgb(128, 133, 142), Seat = Rgb(92, 62, 48), Floor = Rgb(58, 58, 66), White = Rgb(255, 244, 205), Red = Rgb(214, 44, 40);

        /// <summary>Side view of a part from back to front, as (z, y).</summary>
        private static Vector2[] Side(params float[] numbers)
        {
            Vector2[] points = new Vector2[numbers.Length / 2];
            for (int i = 0; i < points.Length; i++)
                points[i] = new Vector2(numbers[i * 2], numbers[i * 2 + 1]);
            return points;
        }

        public static ToyMesh Body(int kind)
        {
            FortCarKind car = FortCarKind.All[kind];
            ToyMesh mesh = new ToyMesh();
            float wide = car.halfWidth * 2f, low = car.bottom, front = car.halfLength, back = -car.halfLength;
            if (kind == 0)
            {
                Color32 paint = Rgb(247, 189, 62), trim = Rgb(250, 243, 226);
                mesh.Plate(Side(0.42f, low, 0.42f, 0.86f, 0.8f, 0.8f, front - 0.08f, 0.62f, front, 0.48f, front - 0.05f, low), wide * 0.94f, paint)
                    .Plate(Side(back + 0.05f, low, back, 0.5f, back + 0.08f, 0.78f, -0.92f, 0.86f, -0.92f, low), wide * 0.94f, paint)
                    .Box(new Vector3(0f, 1.42f, -0.28f), new Vector3(wide * 0.82f, 0.07f, 1.05f), trim).Box(new Vector3(0f, 1.47f, -0.28f), new Vector3(wide * 0.62f, 0.05f, 0.8f), paint);
                foreach (float x in new[] { -0.52f, 0.52f })
                    mesh.Tube(new Vector3(x * 1.06f, 0.82f, 0.46f), new Vector3(x, 1.4f, 0.2f), 0.03f, 0.025f, trim, 6).Tube(new Vector3(x * 1.06f, 0.7f, -0.3f), new Vector3(x, 1.4f, -0.3f), 0.03f, 0.025f, trim, 6)
                        .Tube(new Vector3(x * 1.06f, 0.82f, -0.98f), new Vector3(x, 1.4f, -0.76f), 0.03f, 0.025f, trim, 6);
                mesh.Box(new Vector3(0f, 0.68f, -0.86f), new Vector3(wide * 0.8f, 0.4f, 0.12f), Seat);
            }
            else if (kind == 1)
            {
                Color32 paint = Rgb(28, 150, 148), trim = Rgb(255, 122, 82);
                mesh.Plate(Side(0.5f, low, 0.5f, 0.68f, 0.85f, 0.62f, front, 0.42f, front - 0.04f, low), wide * 0.96f, paint)
                    .Plate(Side(back + 0.12f, low, back, 0.62f, back + 0.16f, 0.72f, -0.5f, 0.7f, -0.5f, low), wide * 0.96f, paint)
                    .Box(new Vector3(0f, 0.695f, 0.72f), new Vector3(0.16f, 0.02f, 0.44f), trim).Box(new Vector3(0f, 0.73f, -0.9f), new Vector3(0.16f, 0.02f, 0.6f), trim);
                foreach (float x in new[] { -0.29f, 0.29f })
                    mesh.At(new Vector3(x, 0f, 0f)).Plate(Side(-0.52f, 0.68f, -0.6f, 0.88f, -0.75f, 0.86f, -1.2f, 0.7f), 0.3f, paint).At(new Vector3(x * 1.9f, 0f, 0f))
                        .Plate(Side(back + 0.02f, 0.66f, back - 0.08f, 0.92f, back + 0.06f, 0.92f, -0.95f, 0.7f), 0.04f, trim).At(Vector3.zero)
                        .Tube(new Vector3(x, low + 0.06f, back + 0.1f), new Vector3(x, low + 0.06f, back - 0.06f), 0.06f, 0.07f, Gray, 10);
                mesh.Tube(new Vector3(-0.55f, 0.68f, 0.5f), new Vector3(0f, 0.84f, 0.42f), 0.02f, 0.02f, trim, 5).Tube(new Vector3(0f, 0.84f, 0.42f), new Vector3(0.55f, 0.68f, 0.5f), 0.02f, 0.02f, trim, 5);
            }
            else
            {
                Color32 paint = Rgb(176, 74, 48), trim = Rgb(222, 205, 170), wood = Rgb(150, 108, 66);
                mesh.Plate(Side(0.6f, low, 0.6f, 1.02f, front - 0.1f, 0.98f, front, 0.9f, front, low), wide * 0.86f, paint)
                    .Box(new Vector3(0f, 1.04f, 0.98f), new Vector3(0.5f, 0.07f, 0.6f), trim).Box(new Vector3(0f, low + 0.08f, front + 0.05f), new Vector3(wide, 0.16f, 0.1f), Gray)
                    .Box(new Vector3(0f, 1.64f, 0.12f), new Vector3(wide * 0.86f, 0.08f, 0.95f), paint).Box(new Vector3(0f, 0.82f, -0.34f), new Vector3(wide * 0.9f, 0.68f, 0.06f), paint)
                    .Box(new Vector3(0f, low + 0.05f, -0.94f), new Vector3(wide * 0.95f, 0.1f, 1.12f), wood);
                foreach (float x in new[] { -0.6f, 0.6f })
                {
                    mesh.Tube(new Vector3(x, 1f, 0.62f), new Vector3(x, 1.62f, 0.5f), 0.035f, 0.035f, paint, 6).Tube(new Vector3(x, 1.1f, -0.34f), new Vector3(x, 1.62f, -0.3f), 0.035f, 0.035f, paint, 6);
                    for (int i = 0; i < 3; i++)
                        mesh.Box(new Vector3(x * 1.13f, 0.62f + i * 0.13f, -0.94f), new Vector3(0.04f, 0.09f, 1.12f), wood);
                    foreach (float z in new[] { -0.45f, -0.94f, -1.44f })
                        mesh.Box(new Vector3(x * 1.17f, 0.75f, z), new Vector3(0.05f, 0.5f, 0.06f), trim);
                }
                for (int i = 0; i < 3; i++)
                    mesh.Box(new Vector3(0f, 0.62f + i * 0.13f, back), new Vector3(wide * 0.94f, 0.09f, 0.04f), wood);
            }

            Color32 side = kind == 0 ? Rgb(247, 189, 62) : kind == 1 ? Rgb(28, 150, 148) : Rgb(176, 74, 48);
            float start = kind == 0 ? -0.94f : kind == 1 ? -0.52f : -0.36f, end = kind == 2 ? 0.62f : 0.5f, sill = kind == 2 ? 0.42f : 0.28f;
            mesh.Box(new Vector3(0f, low + 0.03f, (start + end) * 0.5f), new Vector3(wide * 0.9f, 0.06f, end - start), Floor)
                .Box(new Vector3(0f, low + 0.36f, end - 0.04f), new Vector3(wide * 0.88f, 0.2f, 0.14f), Black);
            foreach (float x in new[] { -1f, 1f })
            {
                mesh.Box(new Vector3(x * (car.halfWidth - 0.05f), low + sill * 0.5f, (start + end) * 0.5f), new Vector3(0.07f, sill, end - start), side)
                    .Box(new Vector3(x * (car.halfWidth - 0.01f), low + sill - 0.06f, car.doors[0].z), new Vector3(0.03f, 0.03f, 0.14f), Gray)
                    .Ball(new Vector3(x * car.halfWidth * 0.68f, low + (kind == 2 ? 0.3f : 0.16f), front - (kind == 1 ? 0.1f : 0.02f)), new Vector3(0.09f, kind == 1 ? 0.05f : 0.09f, 0.05f), White, 5, 8, true)
                    .Box(new Vector3(x * car.halfWidth * 0.7f, low + 0.2f, back - 0.005f), new Vector3(0.18f, 0.07f, 0.04f), Red);
                for (int i = 0; i < 2; i++)
                    mesh.Box(new Vector3(x * car.wheelX, low + 0.06f, i == 0 ? car.frontZ : car.backZ), new Vector3(0.16f, 0.05f, car.wheel * 2.3f), Black);
            }
            for (int i = 0; i < car.eyes.Length; i++)
            {
                Vector3 eye = car.eyes[i];
                float height = low + 0.12f;
                mesh.Box(new Vector3(eye.x, height, eye.z), new Vector3(0.38f, 0.1f, 0.36f), Seat).Box(new Vector3(eye.x, height + 0.2f, eye.z - 0.2f), new Vector3(0.36f, 0.4f, 0.07f), Seat);
            }
            return mesh;
        }

        public static ToyMesh Wheel(int kind)
        {
            FortCarKind car = FortCarKind.All[kind];
            float half = kind == 2 ? 0.11f : 0.085f;
            Color32 rim = kind == 0 ? Rgb(250, 243, 226) : kind == 1 ? Rgb(255, 122, 82) : Rgb(222, 205, 170);
            ToyMesh mesh = new ToyMesh().Tube(new Vector3(-half, 0f, 0f), new Vector3(half, 0f, 0f), car.wheel, car.wheel, Black, 16).Tube(new Vector3(-half - 0.01f, 0f, 0f), new Vector3(half + 0.01f, 0f, 0f), car.wheel * 0.62f, car.wheel * 0.62f, Gray, 12);
            for (int i = 0; i < 3; i++)
                mesh.At(Vector3.zero, new Vector3(i * 60f, 0f, 0f)).Box(Vector3.zero, new Vector3(half * 2f + 0.04f, car.wheel * 1.15f, 0.045f), rim);
            return mesh;
        }

        public static ToyMesh SteeringWheel()
        {
            ToyMesh mesh = new ToyMesh();
            for (int i = 0; i < 12; i++)
            {
                Vector3 At(int step) => new Vector3(Mathf.Cos(step * Mathf.PI / 6f), Mathf.Sin(step * Mathf.PI / 6f)) * 0.13f;
                mesh.Tube(At(i), At(i + 1), 0.013f, 0.013f, Black, 5);
            }
            return mesh.Box(Vector3.zero, new Vector3(0.25f, 0.03f, 0.015f), Gray).Box(Vector3.zero, new Vector3(0.07f, 0.07f, 0.03f), Gray);
        }
    }
}
