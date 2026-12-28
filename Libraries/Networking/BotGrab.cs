/*
 * ii's Stupid Menu  Libraries/Networking/BotGrab.cs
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

using UnityEngine;
using iiMenu.Core;
using iiMenu.Libraries.Controls;

namespace iiMenu.Libraries.Networking
{
    /// <summary>
    /// Pick up and throw bot physics, integrated on the main client.
    ///
    /// While the grab grip is held the bot cluster follows the right hand. On
    /// release the hand's velocity becomes the throw velocity, and gravity is
    /// integrated here each frame until the cluster lands. Only the resulting
    /// absolute position is sent to the bots, so the physics cost stays on the
    /// host and the bots just teleport to it.
    /// </summary>
    public static class BotGrab
    {
        public const int None = 0;
        public const int Held = 1;
        public const int Airborne = 2;

        public static bool InternalGrab;
        public static bool ExternalGrab;
        public static int ThrowPower = 10; // 1..20 -> 0.1x..2.0x hand speed
        public static int Gravity = 10;    // 1..30 -> scaled gravity

        public static int Mode { get; private set; }
        public static Vector3 Position { get; private set; }

        private static bool AnyEnabled => InternalGrab || ExternalGrab;

        // The middle of a rig is at its neck
        private const float StandHeight = 0.75f;
        private const float WallDistance = 0.3f;
        private const float MaxAirTime = 10f;

        private static Vector3 velocity;
        private static Vector3 lastHand;
        private static Vector3 handVel;
        private static float airTime;
        private static int lastFrame = -1;

        /// <summary>
        /// Advances the physics once per frame. Safe to call from more than one
        /// host tick: later calls in the same frame are ignored.
        /// </summary>
        public static void Tick()
        {
            if (lastFrame == Time.frameCount)
                return;
            lastFrame = Time.frameCount;

            if (!AnyEnabled || References.RightHand == null)
            {
                Mode = None;
                handVel = Vector3.zero;
                return;
            }

            Vector3 hand = References.RightHand.position;
            float dt = Mathf.Clamp(Time.deltaTime, 0.0001f, 0.1f);
            handVel = Vector3.Lerp(handVel, (hand - lastHand) / dt, 0.5f);
            lastHand = hand;

            if (Controllers.rightGrab)
            {
                Mode = Held;
                Position = hand;
            }
            else if (Mode == Held)
            {
                Mode = Airborne;
                airTime = 0f;
                velocity = handVel * Mathf.Clamp(ThrowPower, 1, 20) / 10f;
            }
            else if (Mode == Airborne)
                Fly(dt);
        }

        private static void Fly(float dt)
        {
            airTime += dt;
            velocity.y -= Mathf.Clamp(Gravity, 1, 30) * 0.981f * dt;

            LayerMask mask = References.Player.locomotionEnabledLayers;
            if (Physics.Raycast(Position, velocity, out RaycastHit wall, velocity.magnitude * dt + WallDistance, mask, QueryTriggerInteraction.Ignore) && wall.normal.y < 0.7f)
                velocity = Vector3.Reflect(velocity, wall.normal) * 0.5f;

            Vector3 next = Position + velocity * dt;
            float drop = Mathf.Max(0f, Position.y - next.y);
            if (velocity.y <= 0f && Physics.Raycast(new Vector3(next.x, Position.y, next.z), Vector3.down, out RaycastHit floor, StandHeight + drop, mask, QueryTriggerInteraction.Ignore))
            {
                next.y = floor.point.y + StandHeight;
                velocity = new Vector3(velocity.x * 0.6f, velocity.y * -0.3f, velocity.z * 0.6f);
                if (velocity.magnitude < 1f)
                    Mode = None;
            }

            Position = next;
            if (airTime > MaxAirTime)
                Mode = None;
        }
    }
}
