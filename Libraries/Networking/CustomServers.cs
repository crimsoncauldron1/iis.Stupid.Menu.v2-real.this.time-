/*
 * ii's Stupid Menu  Libraries/Networking/CustomServers.cs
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
using iiMenu.Core;
using iiMenu.Libraries.Interface;
using iiMenu.Modules;
using Photon.Pun;
using Photon.Realtime;
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace iiMenu.Libraries.Networking
{
    public static class CustomServers
    {
        public const string DefaultHost = "ph.iidk.online";
        public const int DefaultPort = 5058;

        private static readonly string AddressPath = $"{PluginInfo.BaseDirectory}/iiMenu_CustomServer.txt";
        private static readonly string KeyPath = $"{PluginInfo.BaseDirectory}/iiMenu_CustomServerKey.txt";

        public static bool Enabled { get; private set; }

        private static string address;
        public static string Address
        {
            get => address ??= File.Exists(AddressPath) ? Normalize(File.ReadAllText(AddressPath)) : $"{DefaultHost}:{DefaultPort}";
            set
            {
                address = Normalize(value);
                File.WriteAllText(AddressPath, address);
                if (Enabled)
                    Leave();
            }
        }

        private static string key;
        public static string Key
        {
            get
            {
                if (key != null)
                    return key;

                string saved = File.Exists(KeyPath) ? File.ReadAllText(KeyPath).Trim() : "";
                if (saved.Length < 32)
                {
                    byte[] random = new byte[32];
                    using (RandomNumberGenerator generator = RandomNumberGenerator.Create())
                        generator.GetBytes(random);
                    saved = BitConverter.ToString(random).Replace("-", "").ToLowerInvariant();
                    File.WriteAllText(KeyPath, saved);
                }

                return key = saved;
            }
        }

        private static string Normalize(string input)
        {
            input = input.Trim();
            if (input.Length == 0)
                input = DefaultHost;
            return input.Contains(":") ? input : $"{input}:{DefaultPort}";
        }

        public static void Enable()
        {
            var login = HarmonyLib.Harmony.GetPatchInfo(AccessTools.Method(typeof(LoadBalancingPeer), nameof(LoadBalancingPeer.OpAuthenticate)));
            if (login == null || login.Prefixes.All(p => p.owner != PluginInfo.GUID))
            {
                Manager.GetIndex("Custom Servers").enabled = false;
                Notifications.SendFormat("red", "ERROR", "Custom Servers can't hide your game login on this game version, so it stayed off.");
                return;
            }

            Enabled = true;
            Leave();
        }

        public static void Disable()
        {
            if (!Enabled)
                return;

            Enabled = false;
            Leave();

            string realId = ManagerRegistry.PlayFabAuthenticator?.GetPlayFabPlayerId();
            if (PhotonNetwork.AuthValues != null && !string.IsNullOrEmpty(realId))
                PhotonNetwork.AuthValues.UserId = realId;
        }

        private static void Leave() =>
            ManagerRegistry.NetworkSystem?.ReturnToSinglePlayer();
    }
}
