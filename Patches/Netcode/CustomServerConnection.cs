/*
 * ii's Stupid Menu  Patches/Netcode/CustomServerConnection.cs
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

using GorillaNetworking;
using HarmonyLib;
using iiMenu.Libraries.Networking;
using Photon.Pun;
using Photon.Realtime;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;

namespace iiMenu.Patches.Netcode
{
    public class CustomServerConnection
    {
        private static readonly HashSet<string> customAddresses = new HashSet<string>();

        [HarmonyPatch(typeof(LoadBalancingClient), nameof(LoadBalancingClient.GetNameServerAddress))]
        public class Address
        {
            public static bool Prefix(ref string __result)
            {
                if (!CustomServers.Enabled)
                    return true;

                __result = CustomServers.Address;
                customAddresses.Add(__result);
                return false;
            }
        }

        // Goes by the address being talked to, not the toggle, so a switch halfway through a connection can't send the real login
        [HarmonyPatch]
        public class Login
        {
            public static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(LoadBalancingPeer), nameof(LoadBalancingPeer.OpAuthenticate));
                yield return AccessTools.Method(typeof(LoadBalancingPeer), nameof(LoadBalancingPeer.OpAuthenticateOnce));
            }

            public static void Prefix(LoadBalancingPeer __instance, ref AuthenticationValues authValues)
            {
                if (__instance.ServerAddress != null && customAddresses.Contains(__instance.ServerAddress))
                    authValues = new AuthenticationValues { AuthType = CustomAuthenticationType.Custom, AuthGetParameters = "key=" + CustomServers.Key };
            }
        }

        [HarmonyPatch(typeof(GorillaComputer), nameof(GorillaComputer.GeneralFailureMessage))]
        public class Failure
        {
            public static bool Prefix(string failMessage, GorillaComputer.FailureScreen kind) =>
                CustomServers.ShouldShowFailure(failMessage, kind);
        }

        [HarmonyPatch(typeof(HowManyMonke), nameof(HowManyMonke.FetchThisMany))]
        public class PlayerCount
        {
            public static bool Prefix(ref Task<int> __result)
            {
                if (!CustomServers.Enabled)
                    return true;

                __result = Task.FromResult(CustomServers.PlayerCount);
                return false;
            }
        }

        // Without a game login there is no ticket to refresh, and the game would wait for one forever
        [HarmonyPatch(typeof(NetworkSystem), nameof(NetworkSystem.RefreshNonce))]
        public class Ticket
        {
            public static bool Prefix(ref Task __result)
            {
                if (!CustomServers.Enabled || PhotonNetwork.AuthValues?.AuthPostData is Dictionary<string, object>)
                    return true;

                __result = Task.CompletedTask;
                return false;
            }
        }
    }
}
