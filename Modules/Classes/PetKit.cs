/*
 * ii's Stupid Menu  Modules/Classes/PetKit.cs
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
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using static iiMenu.Modules.Classes.Pixiu;

namespace iiMenu.Modules.Classes
{
    /// <summary>
    /// The shared half of a sculpted pet. A pet gives its parts in Sculpt, puts them on joints in Build and moves the joints in Pose.
    /// Sculpt runs on another thread and must not touch Unity objects.
    /// </summary>
    public abstract class SculptedPet : AnimePet
    {
        private static readonly Dictionary<Type, Task<Part[]>> models = new Dictionary<Type, Task<Part[]>>();

        protected readonly Transform holder;
        /// <summary>The joint that carries the chest. The scruff follows it once it is set in Build.</summary>
        protected Transform chest;
        /// <summary>The head's renderer, from Add. Its face changes with the mood.</summary>
        protected MeshRenderer faceRenderer;
        protected Material[] faces;

        /// <summary>Seconds alive, meters a second at size 1, and the walk cycle in radians.</summary>
        protected float age, pace, stride;
        /// <summary>From 0 to 1: how much it runs, sits, sleeps, is held, and is held by the scruff.</summary>
        protected float run, sit, sleep, held, scruffed;
        /// <summary>Swing is the walk from -1 to 1, breath goes from -1 to 1, and touched is how far it leans into a hand, in degrees.</summary>
        protected float swing, breath, touched;
        protected bool happy;

        private readonly List<MeshRenderer> painted = new List<MeshRenderer>();
        private Color tint = Color.white;
        private Vector3 last;
        private float rest, happyUntil, touchUntil, lean, cuddled, snoreAt;
        private bool built;

        protected SculptedPet(Transform holder)
        {
            this.holder = holder;
            last = holder.position;
            if (!models.ContainsKey(GetType()))
                models[GetType()] = Task.Run(() =>
                {
                    Part[] parts = Sculpt();
                    foreach (Part part in parts.Where(part => part != null && part.points == null))
                        Shape(part);
                    return parts;
                });
        }

        protected abstract Part[] Sculpt();
        protected abstract void Build(Part[] parts);
        protected abstract void Pose(float delta);

        /// <summary>0 is awake, 1 is eyes closed and 2 is happy.</summary>
        protected virtual int Look => happy || cuddled > 0.5f ? 2 : sleep > 0.5f || Mathf.Repeat(age, 3.7f) < 0.13f ? 1 : 0;
        protected virtual float StepRate => 6f + pace * 4f;

        public override Vector3 Scruff => (chest != null ? chest : holder).TransformPoint(ScruffPoint);

        protected MeshRenderer Add(Part part, Transform parent)
        {
            MeshRenderer renderer = Assemble(part, parent);
            painted.Add(renderer);
            return renderer;
        }

        protected void AddFace(Part part, Transform parent)
        {
            faceRenderer = Add(part, parent);
            faces = part.materials;
        }

        public override void Paint(Color color)
        {
            if (!built || color == tint)
                return;
            tint = color;
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            foreach (MeshRenderer renderer in painted)
                renderer.SetPropertyBlock(block);
        }

        public override void Happy()
        {
            happyUntil = age + 1.6f;
            rest = Mathf.Min(rest, 3f);
        }

        public override void Touch(Vector3 hand)
        {
            touchUntil = age + 0.25f;
            lean = Mathf.Clamp(holder.InverseTransformPoint(hand).x * 160f, -16f, 16f);
            rest = Mathf.Min(rest, 3f);
        }

        public override void Animate(float delta, float size)
        {
            if (!built)
            {
                if (!models.TryGetValue(GetType(), out Task<Part[]> model) || !model.IsCompleted)
                    return;
                if (model.IsFaulted)
                {
                    Core.Logs.LogError($"{GetType().Name}: {model.Exception?.InnerException}");
                    models.Remove(GetType());
                    return;
                }
                Build(model.Result);
                built = true;
            }

            float speed = (holder.position - last).magnitude / Mathf.Max(delta, 0.001f) / Mathf.Max(size, 0.1f);
            last = holder.position;
            age += delta;
            pace = Mathf.Lerp(pace, speed > 20f ? 0f : speed, 1f - Mathf.Exp(-10f * delta));
            // How far it is tipped back tells how it is held, by the ribs or by the scruff
            float ribs = Mathf.Cos((90f + RibsTilt) * Mathf.Deg2Rad), scruff = Mathf.Cos((90f + ScruffTilt) * Mathf.Deg2Rad), middle = (ribs + scruff) * 0.5f;
            held = Mathf.InverseLerp(0.25f, 0.65f, holder.forward.y);
            scruffed = Mathf.Lerp(scruffed, Mathf.InverseLerp(middle - 0.03f, middle + 0.03f, holder.forward.y), 1f - Mathf.Exp(-10f * delta));
            cuddled = held > 0.5f && scruffed < 0.5f ? cuddled + delta : 0f;
            pace *= 1f - held;
            rest = pace > 0.15f || held > 0f ? 0f : Mathf.Min(rest + delta, Naps ? 60f : 20f);
            touched = Mathf.Lerp(touched, age < touchUntil ? lean : 0f, 1f - Mathf.Exp(-8f * delta));
            happy = age < happyUntil;
            run = Mathf.Clamp01(pace / 1.5f);
            sleep = Mathf.SmoothStep(0f, 1f, (rest - 25f) * 0.7f);
            sit = Mathf.SmoothStep(0f, 1f, (rest - 1.2f) * 2f) * (1f - sleep);
            stride += delta * StepRate * run;
            swing = Mathf.Sin(stride) * run;
            breath = Mathf.Sin(age * (sleep > 0.5f ? 1.6f : 2.6f));
            Pose(delta);

            if (faceRenderer != null)
            {
                Material face = faces[Mathf.Min(Look, faces.Length - 1)];
                if (faceRenderer.sharedMaterial != face)
                    faceRenderer.sharedMaterial = face;
            }

            if (sleep < 1f || age < snoreAt)
                return;
            snoreAt = age + 2.2f;
            ToyWorld.Say(holder.position + Vector3.up * (0.45f * size), "z", Color.white, 0.5f);
        }

        public static void Forget() => models.Clear();

        /// <summary>Puts a part on both sides. It is made for the right side, and the joints come back left first.</summary>
        protected Transform[] Pair(Part part, Transform parent, Vector3 at, Vector3 turn)
        {
            Transform[] pair = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                pair[i] = Joint(part.name, parent, V(side * at.x, at.y, at.z));
                pair[i].localRotation = Quaternion.Euler(turn.x, side * turn.y, side * turn.z);
                pair[i].localScale = V(side, 1f, 1f);
                Add(part, pair[i]);
            }
            return pair;
        }

        /// <summary>The flat outline of a leaf that stands on 0,0, like a pointed ear.</summary>
        protected static float Leaf(float x, float y, float width, float length)
        {
            float w = width * 0.5f, h = length * 0.5f, round = (h * h + w * w) / (2f * w);
            return new Vector2(Mathf.Abs(x) + round - w, y - h).magnitude - round;
        }

        /// <summary>A leaf that is thick in the middle and thin at its rim.</summary>
        protected static float Leaf(Vector3 p, float width, float length, float thick) =>
            (Leaf(p.x, p.y, width, length) + Mathf.Abs(p.z) * width / thick) / Mathf.Sqrt(1f + width * width / (thick * thick));

        /// <summary>A ball of fluff made of smaller balls.</summary>
        protected static float Puff(Vector3 p, Vector3 at, Vector3 half, float lump)
        {
            float d = Oval(p, at, half * (1f - lump * 0.5f));
            for (int i = 0; i < 14; i++)
            {
                float up = 1f - (i + 0.5f) / 7f, ring = Mathf.Sqrt(1f - up * up), turn = i * 2.39996f;
                d = Mathf.Min(d, Oval(p, at + Vector3.Scale(V(ring * Mathf.Cos(turn), up, ring * Mathf.Sin(turn)), half) * (1f - lump), half * (lump * 1.5f)));
            }
            return d;
        }

        /// <summary>A round tube along a curve, for tails, stalks and whiskers. Width and paint go from 0 at the start to 1 at the end.</summary>
        protected static Part Tube(string name, Vector3[] spine, Func<float, float> width, Func<float, Vector3, Color> paint, Color line, int columns = 16, int rows = 36)
        {
            Vector3 Spine(float along)
            {
                float at = Mathf.Clamp(along, 0f, 0.9999f) * (spine.Length - 1);
                int i = (int)at;
                float t = at - i;
                Vector3 a = spine[Mathf.Max(i - 1, 0)], b = spine[i], c = spine[i + 1], d = spine[Mathf.Min(i + 2, spine.Length - 1)];
                return 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t));
            }

            // The axis the curve never runs along, so the rings can't flip over
            Vector3 most = Vector3.zero;
            for (int i = 0; i <= 40; i++)
            {
                Vector3 way = (Spine(i / 40f + 0.02f) - Spine(i / 40f - 0.02f)).normalized;
                most = Vector3.Max(most, V(Mathf.Abs(way.x), Mathf.Abs(way.y), Mathf.Abs(way.z)));
            }
            Vector3 across = most.x <= most.y && most.x <= most.z ? Vector3.right : most.z <= most.y ? Vector3.forward : Vector3.up;

            return new Part
            {
                name = name,
                columns = columns,
                rows = rows,
                size = 96,
                line = line,
                surface = (u, v) =>
                {
                    float along = Mathf.Clamp01((v - 0.12f) / 0.76f), cap = v < 0.12f ? v / 0.12f - 1f : v > 0.88f ? (v - 0.88f) / 0.12f : 0f, dome = cap * Mathf.PI * 0.5f;
                    Vector3 way = (Spine(along + 0.02f) - Spine(along - 0.02f)).normalized, side = Vector3.Cross(way, across).normalized;
                    Vector3 round = Vector3.Cross(way, side) * Mathf.Sin(u * Mathf.PI * 2f) + side * Mathf.Cos(u * Mathf.PI * 2f), normal = round * Mathf.Cos(dome) + way * Mathf.Sin(dome);
                    return (Spine(along) + normal * width(along), normal);
                },
                paint = (p, n) =>
                {
                    float best = float.MaxValue, along = 0f;
                    for (int i = 0; i <= 60; i++)
                    {
                        float away = (Spine(i / 60f) - p).sqrMagnitude;
                        if (away < best)
                            (best, along) = (away, i / 60f);
                    }
                    return paint(along, n);
                }
            };
        }

        /// <summary>A flat board cut along an outline that goes around once, in the x and y plane.</summary>
        protected static Part Slab(string name, Vector2[] outline, float thick, Func<Vector2, Color> paint, Color line)
        {
            int count = outline.Length;
            float area = 0f;
            for (int i = 0; i < count; i++)
                area += Cross(outline[i], outline[(i + 1) % count]);
            if (area < 0f)
                Array.Reverse(outline = (Vector2[])outline.Clone());

            Vector2 low = outline[0], high = outline[0];
            foreach (Vector2 point in outline)
            {
                low = Vector2.Min(low, point);
                high = Vector2.Max(high, point);
            }

            Part part = new Part { name = name, size = 128, line = line, points = new Vector3[count * 2], normals = new Vector3[count * 2], uvs = new Vector2[count * 2] };
            List<int> triangles = new List<int>(), left = new List<int>();
            for (int i = 0; i < count; i++)
            {
                Vector2 before = (outline[i] - outline[(i + count - 1) % count]).normalized, after = (outline[(i + 1) % count] - outline[i]).normalized;
                Vector2 a = new Vector2(before.y, -before.x), b = new Vector2(after.y, -after.x), corner = (a + b) / Mathf.Max(1f + Vector2.Dot(a, b), 0.4f);
                for (int side = 0; side < 2; side++)
                {
                    int at = i + side * count;
                    part.points[at] = V(outline[i].x, outline[i].y, side == 0 ? thick * 0.5f : -thick * 0.5f);
                    part.normals[at] = V(corner.x, corner.y, side == 0 ? 1f : -1f);
                    part.uvs[at] = new Vector2((outline[i].x - low.x) / (high.x - low.x), (outline[i].y - low.y) / (high.y - low.y));
                }
                int next = (i + 1) % count;
                triangles.AddRange(new[] { i, i + count, next, next, i + count, next + count });
                left.Add(i);
            }

            for (int tries = count * count; left.Count > 2 && tries > 0; tries--)
            {
                int turn = tries % left.Count, a = left[(turn + left.Count - 1) % left.Count], b = left[turn], c = left[(turn + 1) % left.Count];
                bool ear = Cross(outline[b] - outline[a], outline[c] - outline[b]) > 0f;
                foreach (int other in left)
                    if (other != a && other != b && other != c && Cross(outline[b] - outline[a], outline[other] - outline[a]) >= 0f && Cross(outline[c] - outline[b], outline[other] - outline[b]) >= 0f && Cross(outline[a] - outline[c], outline[other] - outline[c]) >= 0f)
                        ear = false;
                if (!ear)
                    continue;
                triangles.AddRange(new[] { a, b, c, a + count, c + count, b + count });
                left.RemoveAt(turn);
            }
            part.triangles = triangles.ToArray();

            part.pixels = new[] { new Color32[part.size * part.size * 2] };
            for (int y = 0; y < part.size; y++)
                for (int x = 0; x < part.size * 2; x++)
                    part.pixels[0][y * part.size * 2 + x] = paint(new Vector2(Mathf.Lerp(low.x, high.x, (x + 0.5f) / (part.size * 2)), Mathf.Lerp(low.y, high.y, (y + 0.5f) / part.size)));
            return part;
        }

        /// <summary>Two oval eyes with a glint, and the lines they close to. The lower half fades to the iris color.</summary>
        protected static Color Eyes(Color color, Vector3 p, int look, float ex, float ey, float rx, float ry, Color iris, Color ink)
        {
            float x = Mathf.Abs(p.x), y = p.y;
            if (look != 0)
                return Over(color, ink, Fill(Arc(x, y, ex, look == 1 ? ey + rx * 0.7f : ey - rx * 0.7f, rx * 1.1f, look == 1 ? 215f : 25f, look == 1 ? 325f : 155f, 0.0019f)));
            float eye = Ring(x, y, ex, ey, rx, ry);
            color = Over(color, Color.Lerp(iris, ink, Mathf.Clamp01((y - ey) / ry * 1.6f + 0.7f)), Fill(eye));
            color = Over(color, ink, Fill(Mathf.Abs(eye) - 0.001f));
            return Over(color, Color.white, Fill(Ring(p.x, y, (p.x < 0f ? -ex : ex) - rx * 0.1f, ey + ry * 0.45f, rx * 0.36f, ry * 0.34f)));
        }

        /// <summary>A happy open mouth. Top is where its upper edge is in the middle.</summary>
        protected static Color Grin(Color color, float x, float y, float top, float width, float height, Color inside, Color tongue, Color line)
        {
            float mouth = Mathf.Max(Ring(x, y, 0f, top, width, height), y - top - x * 0.16f);
            color = Over(color, inside, Fill(mouth));
            color = Over(color, tongue, Fill(Mathf.Max(mouth, Ring(x, y, 0f, top - height, width * 0.75f, height * 0.6f))));
            return Over(color, line, Fill(Mathf.Abs(mouth) - 0.0009f));
        }

        /// <summary>The small mouth that looks like a w.</summary>
        protected static Color Smile(Color color, float x, float y, float at, float width, Color line) => Over(color, line, Fill(Arc(x, y, width, at, width, 190f, 350f, 0.001f)));

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
    }

    /// <summary>Walks on four legs. Parts go in the order head, body, tail, front leg, back leg. Anything after that is for the pet's own Build.</summary>
    public abstract class FourLegPet : SculptedPet
    {
        protected Transform body, head, skull, tail;
        protected readonly Transform[] legs = new Transform[4];

        protected FourLegPet(Transform holder) : base(holder) { }

        protected virtual Vector3 Hips => V(0f, 0.11f, -0.09f);
        protected virtual Vector3 Neck => V(0f, 0.212f, 0.058f);
        /// <summary>From the neck to the middle of the head.</summary>
        protected virtual Vector3 HeadAt => V(0f, 0.062f, 0.03f);
        protected virtual Vector3 TailAt => V(0f, 0.17f, -0.14f);
        /// <summary>Where the legs start on its right side, front and back.</summary>
        protected virtual Vector3 FrontLegAt => V(0.037f, 0.106f, 0.045f);
        protected virtual Vector3 BackLegAt => V(0.037f, 0.106f, -0.088f);
        protected virtual float SitDrop => 0.046f;
        protected virtual float SleepDrop => 0.062f;
        protected virtual float SitTilt => -32f;
        protected virtual float Wag => 13f;

        protected override void Build(Part[] parts)
        {
            body = Joint("Hips", holder, Hips);
            chest = Joint("Body", body, -Hips);
            Add(parts[1], chest);
            head = Joint("Neck", chest, Neck);
            skull = Joint("Skull", head, HeadAt);
            AddFace(parts[0], skull);
            tail = Joint("Tail", chest, TailAt);
            if (parts[2] != null)
                Add(parts[2], tail);
            for (int i = 0; i < 4; i++)
            {
                Vector3 at = i < 2 ? FrontLegAt : BackLegAt;
                legs[i] = Joint("Leg", chest, V(i % 2 == 0 ? -at.x : at.x, at.y, at.z));
                Add(parts[i < 2 ? 3 : 4], legs[i]);
            }
        }

        protected override void Pose(float delta)
        {
            float pitch = sit * SitTilt + swing * 5f;
            body.localPosition = Hips + V(0f, Mathf.Abs(Mathf.Sin(stride)) * 0.035f * run - sit * SitDrop - sleep * SleepDrop, 0f);
            body.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            body.localScale = V(1f + breath * 0.008f + sit * 0.1f, 1f + breath * 0.012f, 1f);
            head.localScale = V(1f / body.localScale.x, 1f, 1f);
            head.localRotation = Quaternion.Euler(-pitch + sleep * 14f - swing * 4f + (happy ? -8f : 0f) + held * Mathf.Lerp(52f, 78f, scruffed), sleep * 14f, -touched + Mathf.Sin(age * (happy ? 7f : 0.8f)) * 6f * (1f - sleep) * (1f - run));
            tail.localRotation = Quaternion.Euler(-pitch * 0.6f - sit * 18f - sleep * 38f + run * 8f - held * 40f, Mathf.Sin(age * (happy || run > 0.3f ? 9f : 2.2f)) * Wag * (1f - sleep), 0f);
            for (int i = 0; i < 4; i++)
            {
                bool front = i < 2;
                float side = i % 2 == 0 ? -1f : 1f;
                Quaternion turn = Quaternion.Euler((i % 3 == 0 ? swing : -swing) * 40f + sit * (front ? 30f : 32f) + sleep * (front ? -78f : -80f), sit * (front ? 0f : side * 20f), 0f);
                if (held > 0f)
                    turn = Quaternion.Slerp(turn, front ? Quaternion.Euler(Mathf.Lerp(2f, 52f, scruffed), 0f, side * Mathf.Lerp(14f, 5f, scruffed)) : Quaternion.Euler(Mathf.Lerp(30f, 22f, scruffed) + Mathf.Sin(age * 2f + i * 2f) * Mathf.Lerp(7f, 3f, scruffed), 0f, side * 8f), held);
                legs[i].localRotation = turn;
                legs[i].localScale = V(-side, front ? 1f + sit * 0.2f : 1f - sit * 0.45f, 1f);
            }
        }
    }

    /// <summary>Walks on two legs. Parts go in the order head, body, tail (or null), arm, leg. Arms and legs are made for its left side and hang down.</summary>
    public abstract class TwoLegPet : SculptedPet
    {
        protected Transform body, head, skull, tail;
        protected readonly Transform[] arms = new Transform[2], legs = new Transform[2];

        protected TwoLegPet(Transform holder) : base(holder) { }

        public override Vector3 Ribs => V(0f, Neck.y * 0.75f, 0f);
        public override Vector3 ScruffPoint => V(0f, Neck.y, -0.03f);
        public override float RibsTilt => -30f;
        public override float ScruffTilt => -50f;

        protected virtual Vector3 Hips => V(0f, 0.05f, 0f);
        protected virtual Vector3 Neck => V(0f, 0.15f, 0f);
        /// <summary>From the neck to the middle of the head.</summary>
        protected virtual Vector3 HeadAt => V(0f, 0.07f, 0f);
        protected virtual Vector3 TailAt => V(0f, 0.06f, -0.05f);
        /// <summary>Where the arm and the leg start on its right side.</summary>
        protected virtual Vector3 ArmAt => V(0.05f, 0.13f, 0f);
        protected virtual Vector3 LegAt => V(0.03f, 0.05f, 0f);
        protected virtual float SitDrop => 0.03f;
        /// <summary>How far the arms hang away from the body, in degrees.</summary>
        protected virtual float ArmOut => 14f;
        protected virtual float Wag => 13f;

        protected override void Build(Part[] parts)
        {
            body = Joint("Hips", holder, Hips);
            chest = Joint("Body", body, -Hips);
            Add(parts[1], chest);
            head = Joint("Neck", chest, Neck);
            skull = Joint("Skull", head, HeadAt);
            AddFace(parts[0], skull);
            tail = Joint("Tail", chest, TailAt);
            if (parts[2] != null)
                Add(parts[2], tail);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                arms[i] = Joint("Arm", chest, V(side * ArmAt.x, ArmAt.y, ArmAt.z));
                legs[i] = Joint("Leg", holder, V(side * LegAt.x, LegAt.y, LegAt.z));
                arms[i].localScale = legs[i].localScale = V(-side, 1f, 1f);
                if (parts[3] != null)
                    Add(parts[3], arms[i]);
                if (parts[4] != null)
                    Add(parts[4], legs[i]);
            }
        }

        protected override void Pose(float delta)
        {
            float low = Mathf.Max(sit, sleep), hop = happy ? Mathf.Abs(Mathf.Sin(age * 9f)) * 0.02f * (1f - held) : 0f, tip = Mathf.Lerp(RibsTilt, ScruffTilt, scruffed);
            Vector3 lift = V(0f, Mathf.Abs(Mathf.Sin(stride)) * 0.012f * run + hop - low * SitDrop, 0f);
            body.localPosition = Hips + lift;
            body.localRotation = Quaternion.Euler(run * 8f + sleep * 10f, 0f, swing * 5f);
            body.localScale = V(1f + breath * 0.008f, 1f + breath * 0.012f, 1f);
            head.localRotation = Quaternion.Euler(-run * 6f + sleep * 18f + (happy ? -8f : 0f) - held * tip * 0.8f, sleep * 10f, -touched - swing * 4f + Mathf.Sin(age * (happy ? 7f : 0.8f)) * 5f * (1f - sleep) * (1f - run));
            tail.localRotation = Quaternion.Euler(0f, Mathf.Sin(age * (happy || run > 0.3f ? 9f : 2.2f)) * Wag * (1f - sleep), 0f);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                float raise = happy && held < 0.5f ? 130f + Mathf.Sin(age * 18f + i) * 12f : ArmOut + breath * 2f + held * 30f;
                arms[i].localRotation = Quaternion.Euler(side * swing * 45f - low * 20f, 0f, side * raise);
                legs[i].localPosition = V(side * LegAt.x, LegAt.y, LegAt.z) + lift;
                legs[i].localRotation = Quaternion.Euler(-side * swing * 45f - low * 82f * (1f - held) - held * (tip * 0.6f + Mathf.Sin(age * 2f + i * 2f) * 6f), low * side * 14f, 0f);
            }
        }
    }
}
