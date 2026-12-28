/*
 * ii's Stupid Menu  Modules/Classes/HumanBody.cs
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
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace iiMenu.Modules.Classes
{
    /// <summary>
    /// Turns the pose of a humanoid skeleton into two gorilla rigs: an upright one for the upper body and an
    /// upside-down one whose arms are the legs. Hand positions are local to the rig, the way the game sends them.
    /// </summary>
    public static class HumanBody
    {
        [Serializable]
        public struct Arm
        {
            public Vector3 position;
            public Quaternion rotation;
            public Vector3 elbow;
        }

        [Serializable]
        public struct Rig
        {
            public Vector3 position;
            public Quaternion rotation;
            public Quaternion head;
            public Arm left;
            public Arm right;
        }

        public const float TorsoLength = 0.4f;
        public const float HeadHeight = HipHeight + TorsoLength;
        private const float HipHeight = 0.883f;
        private const float HipsBack = 0.03f;
        private const float AnkleDrop = 0f;
        private const float ArmReach = 0.788f / 0.49f;

        private static readonly Vector3 LeftShoulder = new Vector3(-0.13f, -0.026f, -0.027f);
        private static readonly Vector3 RightShoulder = new Vector3(0.13f, -0.026f, -0.027f);

        private static readonly Quaternion BodySpace = new Quaternion(0.7071068f, 0f, 0f, -0.7071068f) * new Quaternion(0.7525f, 0f, 0f, 0.6586f);
        private static readonly Quaternion LeftShoulderSpace = BodySpace * new Quaternion(-0.59150106f, 0.3665933f, 0.20795153f, 0.68738055f);
        private static readonly Quaternion RightShoulderSpace = BodySpace * new Quaternion(-0.591501f, -0.3665933f, -0.20795153f, 0.6873807f);

        private static readonly Quaternion Upright = Quaternion.Euler(0f, 0f, 90f);
        private static readonly Quaternion UpsideDown = Quaternion.Euler(0f, 0f, 180f);
        private static readonly Quaternion TuckedHead = Quaternion.Euler(23f, -94f, 169f);

        private static readonly Quaternion LeftFootRest = Quaternion.Inverse(Quaternion.LookRotation(new Vector3(0f, 0.88f, 0.48f), Vector3.left));
        private static readonly Quaternion RightFootRest = Quaternion.Inverse(Quaternion.LookRotation(new Vector3(0f, -0.88f, -0.48f), Vector3.left));
        private static readonly Quaternion LeftHandAsFoot = Quaternion.LookRotation(Vector3.right, Vector3.forward);
        private static readonly Quaternion RightHandAsFoot = Quaternion.LookRotation(Vector3.left, Vector3.forward);

        public static Rig Top(Animator human)
        {
            Transform chest = human.GetBoneTransform(HumanBodyBones.Neck).parent;
            Rig rig = new Rig { rotation = chest.rotation * Upright };
            rig.position = Hips(human) + rig.rotation * Vector3.up * TorsoLength;
            rig.head = Quaternion.Inverse(rig.rotation) * human.GetBoneTransform(HumanBodyBones.Head).rotation * Upright;
            rig.left = UpperArm(human, rig, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, LeftShoulder, LeftShoulderSpace, Quaternion.Euler(0f, 0f, 75f));
            rig.right = UpperArm(human, rig, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, RightShoulder, RightShoulderSpace, Quaternion.Euler(180f, 0f, -75f));
            return rig;
        }

        /// <summary>Legs that hang from the bottom of the given upper body.</summary>
        public static Rig Legs(Animator human, Rig top)
        {
            Vector3 hips = Hips(human);
            Vector3 wanted = top.position - top.rotation * Vector3.up * TorsoLength;
            Vector3 feetOffset = Vector3.ProjectOnPlane(wanted - hips, Vector3.up);

            Rig rig = new Rig { rotation = top.rotation * UpsideDown, head = TuckedHead };
            rig.position = wanted - top.rotation * Vector3.forward * HipsBack - rig.rotation * new Vector3(0f, LeftShoulder.y, LeftShoulder.z);
            rig.right = Leg(human, rig, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, feetOffset, LeftFootRest, RightHandAsFoot, RightShoulderSpace);
            rig.left = Leg(human, rig, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, feetOffset, RightFootRest, LeftHandAsFoot, LeftShoulderSpace);
            return rig;
        }

        private static Vector3 Hips(Animator human) =>
            (human.GetBoneTransform(HumanBodyBones.LeftUpperLeg).position + human.GetBoneTransform(HumanBodyBones.RightUpperLeg).position) / 2f;

        private static Arm UpperArm(Animator human, Rig rig, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones hand, Vector3 shoulder, Quaternion shoulderSpace, Quaternion handOffset)
        {
            Vector3 start = human.GetBoneTransform(upper).position;
            Vector3 middle = human.GetBoneTransform(lower).position;
            Transform end = human.GetBoneTransform(hand);
            Quaternion toRig = Quaternion.Inverse(rig.rotation);
            return new Arm
            {
                position = shoulder + toRig * (end.position - start) * ArmReach,
                rotation = toRig * end.rotation * handOffset,
                elbow = Elbow(rig, shoulderSpace, start, middle, end.position, rig.rotation * Vector3.back)
            };
        }

        private static Arm Leg(Animator human, Rig rig, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones foot, Vector3 offset, Quaternion footRest, Quaternion handAsFoot, Quaternion shoulderSpace)
        {
            Vector3 start = human.GetBoneTransform(upper).position;
            Vector3 middle = human.GetBoneTransform(lower).position;
            Transform end = human.GetBoneTransform(foot);
            Quaternion toRig = Quaternion.Inverse(rig.rotation);
            Quaternion sole = end.rotation * footRest;
            return new Arm
            {
                position = toRig * (end.position + offset - sole * Vector3.up * AnkleDrop - rig.position),
                rotation = toRig * sole * handAsFoot,
                elbow = Elbow(rig, shoulderSpace, start, middle, end.position, sole * Vector3.forward)
            };
        }

        // A straight limb has no bend to read, so it leans on the natural way it would bend.
        private static Vector3 Elbow(Rig rig, Quaternion shoulderSpace, Vector3 start, Vector3 middle, Vector3 end, Vector3 natural)
        {
            Vector3 bend = Vector3.ProjectOnPlane(middle - start, end - start) + natural * 0.05f;
            return (Quaternion.Inverse(rig.rotation * shoulderSpace) * bend).normalized;
        }
    }

    /// <summary>Blends idle, walk, run, jump, fall and landing clips on a humanoid from how it is moving.</summary>
    public sealed class HumanAnimator
    {
        public const float WalkSpeed = 2f;
        public const float RunSpeed = 5.335f;
        public static readonly string[] ClipNames = { "Idle", "Walk", "Run", "Jump", "Fall", "WalkLand", "RunLand" };

        private const int Idle = 0, Walk = 1, Run = 2, Jump = 3, Fall = 4, WalkLand = 5, RunLand = 6;
        private const float BlendTime = 0.13f;

        private readonly Animator animator;
        private readonly AnimationClip[] clips;
        private readonly AnimationClipPlayable[] playables;
        private readonly float[] weights;
        private readonly float[] times;
        private PlayableGraph graph;
        private AnimationMixerPlayable mixer;
        private int state;
        private float stateTime;
        private float phase;

        public HumanAnimator(Animator animator, AnimationClip[] clips)
        {
            this.animator = animator;
            this.clips = clips;
            weights = new float[clips.Length];
            times = new float[clips.Length];
            playables = new AnimationClipPlayable[clips.Length];
            weights[Idle] = 1f;

            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            graph = PlayableGraph.Create("iiMenu_Human");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            mixer = AnimationMixerPlayable.Create(graph, clips.Length);
            for (int i = 0; i < clips.Length; i++)
            {
                playables[i] = AnimationClipPlayable.Create(graph, clips[i]);
                playables[i].SetApplyFootIK(true);
                graph.Connect(playables[i], 0, mixer, i);
            }
            AnimationPlayableOutput.Create(graph, "Human", animator).SetSourcePlayable(mixer);
            graph.Play();
        }

        public void Destroy()
        {
            if (graph.IsValid())
                graph.Destroy();
        }

        /// <summary>Speed is along the way the legs face, so it is negative when backing up.</summary>
        public void Step(float deltaTime, float speed, float verticalSpeed, bool grounded)
        {
            float pace = Mathf.Abs(speed);
            stateTime += deltaTime;

            bool airborne = state == Jump || state == Fall;
            bool landing = (state == WalkLand || state == RunLand) && stateTime < (pace > 0.1f ? 0.18f : 0.3f);
            if (!grounded)
            {
                if (!airborne)
                    Enter(verticalSpeed > 1f ? Jump : Fall);
                else if (state == Jump && stateTime > 0.3f)
                    Enter(Fall);
            }
            else if (airborne)
                Enter(pace > 3f ? RunLand : WalkLand);
            else if (!landing)
                state = Idle;

            float walking = Mathf.Clamp01(pace / WalkSpeed);
            float running = Mathf.InverseLerp(WalkSpeed, RunSpeed, pace);
            float cycle = Mathf.Lerp(clips[Walk].length, clips[Run].length, running);
            float stride = Mathf.Max(pace / Mathf.Lerp(WalkSpeed, RunSpeed, running), pace > 0.05f ? 0.6f : 0f);
            phase = Mathf.Repeat(phase + Mathf.Sign(speed) * stride * deltaTime / cycle, 1f);

            float total = 0f;
            for (int i = 0; i < clips.Length; i++)
            {
                float goal = state != Idle ? (i == state ? 1f : 0f)
                    : i == Idle ? 1f - walking
                    : i == Walk ? walking - running
                    : i == Run ? running : 0f;
                weights[i] = Mathf.MoveTowards(weights[i], goal, deltaTime / BlendTime);
                total += weights[i];
            }

            for (int i = 0; i < clips.Length; i++)
            {
                times[i] += deltaTime;
                float length = clips[i].length;
                float time = i == Walk || i == Run ? phase * length : i == Idle || i == Fall ? Mathf.Repeat(times[i], length) : Mathf.Min(times[i], length);
                mixer.SetInputWeight(i, weights[i] / total);
                // Setting it twice stops the playable from also sweeping over the jump in time.
                playables[i].SetTime(time);
                playables[i].SetTime(time);
            }

            Transform body = animator.transform;
            Vector3 position = body.position;
            Quaternion rotation = body.rotation;
            graph.Evaluate(0f);
            body.SetPositionAndRotation(position, rotation);
        }

        private void Enter(int next)
        {
            state = next;
            stateTime = 0f;
            times[next] = 0f;
        }
    }
}
