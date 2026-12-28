/*
 * ii's Stupid Menu  Patches/Netcode/RigSerialization.cs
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

using HarmonyLib;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Networking;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace iiMenu.Patches.Netcode
{
    [HarmonyPatch(typeof(VRRig), nameof(VRRig.SerializeReadShared))]
    public class RigSerialization
    {
        public static bool stopSerialization;
        public static bool antiBodyTracking;
        public static float? delay;

        public static readonly HashSet<VRRig> skippedRigs = new HashSet<VRRig>();

        public static event Action<VRRig> OnPlayerSerialize;
        public static bool Prefix(VRRig __instance, ref InputStruct data)
        {
            if (stopSerialization)
                return false;

            if (skippedRigs.Contains(__instance))
                return false;

            if (delay != null)
            {
                InputStruct delayed = data;
                InputStruct newest = data;
                if (antiBodyTracking)
                    StraightenBody(__instance, ref newest);
                Modules.Classes.LagGhost.Receive(__instance, newest);

                Coroutines.instance.StartCoroutine(
                    Serialization.SerializationDelay(() =>
                    {
                        float oldDelay = delay.Value;
                        delay = null;
                        try
                        {
                            __instance.SerializeReadShared(delayed);
                        }
                        catch (Exception swallowed) { iiMenu.Core.Logs.Debug(swallowed); }
                        delay = oldDelay;
                    }, delay.Value)
                );

                return false;
            }

            if (antiBodyTracking)
                StraightenBody(__instance, ref data);

            return true;
        }

        // Head and hands are sent relative to the body, so they are moved back to where they were in the world
        private static void StraightenBody(VRRig rig, ref InputStruct data)
        {
            Quaternion body = BitPackUtils.UnpackQuaternionFromNetwork(data.rotation);
            Quaternion head = body * BitPackUtils.UnpackQuaternionFromNetwork(data.headRotation);
            Quaternion straight = Quaternion.Euler(0f, head.eulerAngles.y, 0f);
            Vector3 position = BitPackUtils.UnpackWorldPosFromNetwork(data.position);
            Vector3 straightPosition = position + (straight * rig.headBodyOffset - body * rig.headBodyOffset) * rig.scaleFactor;

            Quaternion turn = Quaternion.Inverse(straight) * body;
            Vector3 shift = Quaternion.Inverse(straight) * (position - straightPosition) / Mathf.Max(0.01f, rig.scaleFactor);

            long MoveHand(long packed)
            {
                BitPackUtils.UnpackHandPosRotFromNetwork(packed, out Vector3 handPosition, out Quaternion handRotation);
                return BitPackUtils.PackHandPosRotForNetwork(turn * handPosition + shift, turn * handRotation);
            }

            data.leftHandLong = MoveHand(data.leftHandLong);
            data.rightHandLong = MoveHand(data.rightHandLong);
            data.headRotation = BitPackUtils.PackQuaternionForNetwork(Quaternion.Inverse(straight) * head);
            data.rotation = BitPackUtils.PackQuaternionForNetwork(straight);
            data.position = BitPackUtils.PackWorldPosForNetwork(straightPosition);

            if (rig.myIk == null)
                rig.myIk = rig.GetComponent<GorillaIK>();
            if (rig.myIk != null)
                data.bodyRotation = BitPackUtils.PackQuaternionForNetwork(rig.myIk.bodyInitialRot);
        }

        public static void Postfix(VRRig __instance, InputStruct data) =>
            OnPlayerSerialize?.Invoke(__instance);
    }
}
