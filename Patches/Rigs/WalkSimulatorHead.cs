/*
 * ii's Stupid Menu  Patches/Rigs/WalkSimulatorHead.cs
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

using BepInEx.Bootstrap;
using HarmonyLib;
using iiMenu.Core;
using iiMenu.Libraries.Interface;
using System;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace iiMenu.Patches.Rigs
{
    /// <summary>
    /// WalkSimulator aims its camera with the rig's head and writes over that head every frame, so mods that pose the
    /// rig move the camera and lose their pose. This gives it your real look direction instead, and feeds that to the
    /// rig the way a headset would. Nothing here is patched when WalkSimulator is not installed.
    /// </summary>
    public class WalkSimulatorHead
    {
        private static Type headDriver;
        private static Type HeadDriver => headDriver ??= Chainloader.PluginInfos.Values
            .Where(plugin => plugin.Instance != null)
            .Select(plugin => plugin.Instance.GetType().Assembly.GetType("WalkSimulator.Rigging.HeadDriver"))
            .FirstOrDefault(type => type != null);

        private static Transform look;
        private static Transform previousTarget;

        private static MethodInfo Find(string method) =>
            HeadDriver == null ? null : AccessTools.DeclaredMethod(HeadDriver, method);

        [RunOnLaunch]
        public static void Warn()
        {
            if (HeadDriver != null)
                Notifications.SendFormat("yellow", "WARNING", "You have WalkSimulator installed. Some rig mods that use your hands may not work right while it is controlling you.", 10000);
        }

        [HarmonyPatch]
        public class LateUpdate
        {
            public static bool Prepare() => Find("LateUpdate") != null;
            public static MethodBase TargetMethod() => Find("LateUpdate");

            public static void Prefix(out Quaternion __state)
            {
                Transform head = GorillaTagger.Instance.offlineVRRig.head.rigTarget;
                __state = head.rotation;
                head.rotation = References.HeadCollider.transform.rotation;
            }

            public static void Postfix(Quaternion __state)
            {
                VRRig rig = GorillaTagger.Instance.offlineVRRig;
                rig.head.rigTarget.rotation = __state;

                if (look == null)
                {
                    look = new GameObject("iiMenu_WalkSimulatorLook").transform;
                    look.SetParent(References.HeadCollider.transform, false);
                }

                look.position = rig.mainCamera.transform.position;
                if (rig.head.overrideTarget != look)
                {
                    previousTarget = rig.head.overrideTarget;
                    rig.head.overrideTarget = look;
                }
            }
        }

        [HarmonyPatch]
        public class OnDisable
        {
            public static bool Prepare() => Find("OnDisable") != null;
            public static MethodBase TargetMethod() => Find("OnDisable");

            public static void Postfix()
            {
                VRMap head = GorillaTagger.Instance?.offlineVRRig?.head;
                if (head != null && look != null && head.overrideTarget == look)
                    head.overrideTarget = previousTarget;
            }
        }
    }
}
