/*
 * ii's Stupid Menu  Modules/Classes/LightingEnvironment.cs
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

using GorillaLocomotion;
using GorillaLocomotion.Swimming;
using iiMenu.Core;
using iiMenu.Libraries.Interface;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes
{
    /// <summary>
    /// Feeds the lighting shader what the camera image cannot tell it: where the sun and rain are blocked,
    /// where water is, which renderers glow, what the mirror camera sees, and the sky picture.
    /// </summary>
    public sealed class LightingEnvironment : MonoBehaviour
    {
        private const int MaxWater = 4;
        private const int MaxViews = 3;
        private const int MaxEmissive = 128;
        private const float SunBack = 80f;

        public const string SkyOff = "Off";
        public const string SkyProcedural = "Procedural";

        public static string SkyFolder => $"{PluginInfo.BaseDirectory}/HDRIs";

        private static readonly Regex RainName = new Regex("(^|[^a-z])rain($|[^a-z])", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private Material material;
        private LightingPass pass;

        private RayMap sunMap;
        private RayMap farSunMap;
        private Vector3 mapDirection;
        private RayMap rainMap;

        private Vector3 sunDirection = Vector3.down;
        private readonly LightingSky skyClock = new LightingSky();
        private float cloudDrift;
        private float rain;
        private float storm;
        private float lens;
        private float fogBase;
        private float sunShare = 1f;
        private float sunOpen = 1f;

        private float nextWater;
        private readonly List<Bounds> water = new List<Bounds>();
        private readonly Vector4[] waterMin = new Vector4[MaxWater];
        private readonly Vector4[] waterMax = new Vector4[MaxWater];

        private float nextRainScan;
        private readonly List<ParticleSystemRenderer> rainRenderers = new List<ParticleSystemRenderer>();

        private float nextSkyScan;
        private readonly List<Renderer> domes = new List<Renderer>();
        private Texture2D skyTexture;
        private string skyLoaded = SkyOff;
        private Task<Radiance> skyTask;

        private const float SlipRange = 40f;
        private readonly Collider[] nearby = new Collider[4096];
        private int nearbyCount;
        private int nearbyNext;
        private float nextSlipScan;
        private List<LightingPass.GlossDraw> slippery = new List<LightingPass.GlossDraw>();
        private Mesh cube;

        private float nextPlayerScan;
        private readonly List<LightingPass.EmissiveDraw> playerParts = new List<LightingPass.EmissiveDraw>();
        private readonly List<Renderer> rigRenderers = new List<Renderer>();
        private float nextEmissiveScan;
        private Renderer[] scanning = Array.Empty<Renderer>();
        private int scanned;
        private readonly List<LightingPass.EmissiveDraw> glowing = new List<LightingPass.EmissiveDraw>();
        private List<LightingPass.EmissiveDraw> found = new List<LightingPass.EmissiveDraw>();
        private readonly List<Material> shared = new List<Material>();

        private Camera mirror;
        private Camera probe;
        private RenderTexture probeCube;
        private int probeSide;
        private float nextProbe;
        private readonly RenderTexture[] mirrorTextures = new RenderTexture[MaxViews];
        private readonly Vector4[] mirrorEyes = new Vector4[MaxViews];
        private readonly Matrix4x4[] mirrorMatrices = new Matrix4x4[MaxViews];
        private static readonly string[] mirrorNames = { "_PlanarTex0", "_PlanarTex1", "_PlanarTex2" };
        private readonly List<Camera> cameras = new List<Camera>();
        private readonly Plane[] frustum = new Plane[6];
        private int mirrorFails;

        private RaycastHit floorHit;
        private float floorY;
        private bool hasFloor;

        /// <summary>
        /// A grid of rays cast in one direction around the player. Each texel says how far the ray got.
        /// The game has no realtime lights or shadow maps, so this is what decides where sun and rain reach.
        /// </summary>
        private sealed class RayMap : IDisposable
        {
            private const int Hits = 5;
            private const float FadeTime = 0.3f;

            public readonly int Size;
            public readonly float Width;
            public Texture2D Texture { get; private set; }
            public Texture2D OldTexture { get; private set; }
            public Matrix4x4 OldMatrix { get; private set; }
            private Matrix4x4 shownMatrix;
            private float shownTime;
            private static readonly HashSet<int> lids = new HashSet<int>();
            public Vector3 Origin { get; private set; }
            public Quaternion Rotation { get; private set; }

            private readonly float[] pixels;
            private readonly Dictionary<int, int> counts = new Dictionary<int, int>();
            private NativeArray<RaycastCommand> commands;
            private NativeArray<RaycastHit> results;
            private JobHandle handle;
            private bool running;
            private float ceiling;

            public RayMap(int size, float width)
            {
                Size = size;
                Width = width;
                pixels = new float[size * size];
                Texture = new Texture2D(size, size, TextureFormat.RFloat, false, true) { hideFlags = HideFlags.HideAndDontSave };
                OldTexture = new Texture2D(size, size, TextureFormat.RFloat, false, true) { hideFlags = HideFlags.HideAndDontSave };
                commands = new NativeArray<RaycastCommand>(size * size, Allocator.Persistent);
                results = new NativeArray<RaycastHit>(size * size * Hits, Allocator.Persistent);
            }

            public bool Running => running;

            /// <summary>1 right after an update, 0 once the new picture has fully faded in.</summary>
            public float Fade => shownTime <= 0f ? 0f : 1f - Mathf.SmoothStep(0f, 1f, (Time.unscaledTime - shownTime) / FadeTime);

            public Matrix4x4 Matrix => Matrix4x4.TRS(new Vector3(0.5f, 0.5f, 0f), Quaternion.identity, new Vector3(1f / Width, 1f / Width, 1f)) *
                Matrix4x4.TRS(Origin, Rotation, Vector3.one).inverse;

            public void Cast(Vector3 center, Vector3 direction, float back, float distance, int mask)
            {
                if (running) return;

                // Snap to whole texels so shadow edges hold still while the player walks
                Quaternion rotation = Quaternion.LookRotation(direction, Mathf.Abs(direction.y) > 0.99f ? Vector3.forward : Vector3.up);
                Vector3 local = Quaternion.Inverse(rotation) * center;
                float texel = Width / Size;
                local.x = Mathf.Round(local.x / texel) * texel;
                local.y = Mathf.Round(local.y / texel) * texel;

                Rotation = rotation;
                ceiling = center.y + 5f;
                Origin = rotation * local - direction * back;

                QueryParameters query = new QueryParameters(mask, false, QueryTriggerInteraction.Ignore, true);
                Vector3 right = rotation * Vector3.right;
                Vector3 up = rotation * Vector3.up;
                for (int y = 0; y < Size; y++)
                {
                    Vector3 row = Origin + up * (((y + 0.5f) / Size - 0.5f) * Width);
                    for (int x = 0; x < Size; x++)
                        commands[y * Size + x] = new RaycastCommand(row + right * (((x + 0.5f) / Size - 0.5f) * Width), direction, query, distance);
                }

                handle = RaycastCommand.ScheduleBatch(commands, results, 128, Hits);
                running = true;
            }

            public bool Finish(Func<RaycastHit, float> value, float empty)
            {
                if (!running || !handle.IsCompleted) return false;

                handle.Complete();
                running = false;

                // An invisible box spread over most of the grid is a map boundary, not a roof
                counts.Clear();
                for (int i = 0; i < results.Length; i++)
                {
                    int id = results[i].colliderInstanceID;
                    if (id == 0) continue;
                    counts.TryGetValue(id, out int count);
                    counts[id] = count + 1;
                }

                foreach (KeyValuePair<int, int> entry in counts)
                {
                    if (entry.Value < pixels.Length * 0.25f) continue;
                    Collider cover = Resources.InstanceIDToObject(entry.Key) as Collider;
                    if (cover != null && (cover is BoxCollider || cover.bounds.min.y > ceiling) && cover.GetComponent<Renderer>() == null)
                        lids.Add(entry.Key);
                }

                for (int i = 0; i < pixels.Length; i++)
                {
                    float best = float.MaxValue;
                    float result = empty;
                    for (int hit = 0; hit < Hits; hit++)
                    {
                        RaycastHit candidate = results[i * Hits + hit];
                        if (candidate.colliderInstanceID == 0) break;
                        if (lids.Contains(candidate.colliderInstanceID) || candidate.distance >= best) continue;
                        best = candidate.distance;
                        result = value(candidate);
                    }
                    pixels[i] = result;
                }

                (Texture, OldTexture) = (OldTexture, Texture);
                Texture.SetPixelData(pixels, 0);
                Texture.Apply(false);
                OldMatrix = shownMatrix;
                shownMatrix = Matrix;
                shownTime = shownTime == 0f ? -1f : Time.unscaledTime;
                return true;
            }

            public float Share(float distance)
            {
                int count = 0;
                foreach (float pixel in pixels)
                {
                    if (pixel >= distance) count++;
                }
                return count / (float)pixels.Length;
            }

            public float this[int x, int y] => pixels[y * Size + x];

            public void Dispose()
            {
                if (running)
                    handle.Complete();
                running = false;
                if (commands.IsCreated) commands.Dispose();
                if (results.IsCreated) results.Dispose();
                if (Texture != null) Destroy(Texture);
                if (OldTexture != null) Destroy(OldTexture);
            }
        }

        public sealed class Radiance
        {
            public int Width;
            public int Height;
            public ushort[] Pixels;
            public string Name;
        }

        public void Begin(Material target, LightingPass feature)
        {
            material = target;
            pass = feature;
            sunMap = new RayMap(64, 40f);
            farSunMap = new RayMap(64, 130f);
            rainMap = new RayMap(48, 30f);
            Application.onBeforeRender += OnBeforeRender;
        }

        private static int BlockingLayers()
        {
            try { return References.Player.locomotionEnabledLayers; }
            catch { return Physics.DefaultRaycastLayers; }
        }

        private void LateUpdate()
        {
            if (material == null || pass == null) return;

            Camera main = References.MainCamera;
            if (main == null) return;

            Vector3 head = main.transform.position;
            material.SetFloat("_LightingTime", Time.time % 3600f);

            try
            {
                UpdateSun(head);
                UpdateMaps(head);
                UpdateWater(head);
                UpdateRain(head);
                UpdateSky();
                UpdateEmissive();
                UpdatePlayers();
                UpdateSlippery(head);
            }
            catch (Exception e)
            {
                Logs.Debug(e);
            }
        }

        #region Sun and maps

        private void UpdateSun(Vector3 head)
        {
            bool ownSky = skyLoaded == SkyProcedural;
            float? heading = null;
            if (LightingDriver.SunAngle > 0)
                heading = (LightingDriver.SunAngle - 1) * 15f;
            float? height = null;
            if (LightingDriver.SunHeight > 0)
                height = (LightingDriver.SunHeight - 1) * 5f;

            skyClock.Update(BetterDayNightManager.instance, ownSky, heading, height, head);
            sunDirection = skyClock.LightDirection;

            Color sun = skyClock.LightColor * Mathf.Lerp(1f, 0.30f, ownSky ? Mathf.Max(rain, storm) : rain);
            float day = skyClock.Day;

            Color fog = Color.Lerp(new Color(0.05f, 0.07f, 0.12f), new Color(0.52f, 0.60f, 0.70f), day);
            fog = Color.Lerp(fog, sun * Mathf.Lerp(0.2f, 0.7f, day), 0.25f);
            fog = Color.Lerp(fog, new Color(0.30f, 0.34f, 0.39f) * Mathf.Lerp(0.25f, 1f, day), rain * 0.7f);

            material.SetVector("_SunColor", new Vector4(sun.r, sun.g, sun.b, day));
            material.SetVector("_FogColor", fog);
            material.SetVector("_Wind", new Vector4(0.12f, 0f, 0.05f, 0f));

            if (!ownSky) return;

            cloudDrift += Time.unscaledDeltaTime * 0.006f * LightingDriver.CloudSpeed;
            material.SetVector("_SkySun", new Vector4(skyClock.Sun.x, skyClock.Sun.y, skyClock.Sun.z, 1f));
            material.SetVector("_SkyMoon", skyClock.Moon);
            material.SetMatrix("_SkyStars", skyClock.Stars);
            material.SetFloat("_SkyDrift", cloudDrift);
            material.SetVector("_SkyTune", new Vector4(LightingDriver.Stars, LightingDriver.Twinkle, LightingDriver.DiscSize, LightingDriver.SkyGlow));
            material.SetVector("_SkyTune2", new Vector4(LightingDriver.Clouds, material.GetTexture("_MoonTex") != null ? 1f : 0f, LightingDriver.MoonPhase * Mathf.Deg2Rad, LightingDriver.Fast ? 1f : 0f));
            material.SetFloat("_SkyStorm", storm);
        }

        private void UpdateMaps(Vector3 head)
        {
            int mask = BlockingLayers();

            bool needSun = LightingDriver.SunShadow > 0f || LightingDriver.Rays > 0f || LightingDriver.Fog > 0f ||
                LightingDriver.Subsurface > 0f || LightingDriver.Rim > 0f || LightingDriver.Caustics > 0f;

            if (needSun)
            {
                if (sunMap.Finish(hit => hit.distance, 1e4f))
                {
                    material.SetMatrix("_SunMatrix", sunMap.Matrix);
                    material.SetTexture("_SunMap", sunMap.Texture);
                    material.SetTexture("_SunMapOld", sunMap.OldTexture);
                    material.SetMatrix("_SunMatrixOld", sunMap.OldMatrix);
                    material.SetVector("_SunMapSize", new Vector4(sunMap.Size, 0f, 0f, 0f));
                    sunShare = sunMap.Share(SunBack - 2f);
                }

                if (farSunMap.Finish(hit => hit.distance, 1e4f))
                {
                    material.SetMatrix("_SunFarMatrix", farSunMap.Matrix);
                    material.SetTexture("_SunFarMap", farSunMap.Texture);
                    material.SetTexture("_SunFarMapOld", farSunMap.OldTexture);
                    material.SetMatrix("_SunFarMatrixOld", farSunMap.OldMatrix);
                    material.SetVector("_SunFarSize", new Vector4(farSunMap.Size, 0f, 0f, 0f));
                }

                // The grid turns with the light, so hold it still until the light has moved enough to matter
                if (Vector3.Angle(mapDirection, sunDirection) > 0.75f)
                    mapDirection = sunDirection;

                if (!farSunMap.Running && farSunMap.Fade <= 0f)
                    farSunMap.Cast(head, mapDirection, SunBack * 2f, SunBack * 2f + 100f, mask);

                if (!sunMap.Running && sunMap.Fade <= 0f)
                    sunMap.Cast(head, mapDirection, SunBack, SunBack + 60f, mask);

                material.SetVector("_SunFade", new Vector4(sunMap.Fade, farSunMap.Fade, 0f, 0f));
            }

            material.SetVector("_SunDirection", sunDirection);

            if (rain > 0f || LightingDriver.LensRain)
            {
                if (rainMap.Finish(hit => hit.point.y, -1e4f))
                {
                    material.SetTexture("_RainMap", rainMap.Texture);
                    material.SetVector("_RainMapSize", new Vector4(rainMap.Size, 0f, 0f, 0f));
                    material.SetVector("_RainMapArea", new Vector4(rainMap.Origin.x - rainMap.Width / 2f, rainMap.Origin.z - rainMap.Width / 2f, rainMap.Width, 0f));

                    int middle = rainMap.Size / 2;
                    lensOpen = rainMap[middle, middle] < head.y + 0.5f;
                }

                if (!rainMap.Running)
                    rainMap.Cast(head, Vector3.down, 60f, 140f, mask);
            }

            // Caves and rooms are baked dark already, so sun shadows fade out where no sun gets in
            sunOpen = Mathf.MoveTowards(sunOpen, Mathf.InverseLerp(0.04f, 0.25f, sunShare), Time.unscaledDeltaTime);
            material.SetFloat("_SunShadow", LightingDriver.SunShadow * sunOpen * skyClock.LightStrength * Mathf.Lerp(1f, 0.4f, rain));

            hasFloor = Physics.Raycast(head, Vector3.down, out floorHit, 30f, mask, QueryTriggerInteraction.Ignore);
            if (hasFloor)
            {
                floorY = floorHit.point.y;
                fogBase = Mathf.Lerp(fogBase, floorY, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 0.8f));
                if (Mathf.Abs(fogBase - floorY) > 40f)
                    fogBase = floorY;
            }

            material.SetFloat("_FogBase", fogBase);
            material.SetFloat("_FogHeight", 9f);
        }

        #endregion

        #region Water

        private void UpdateWater(Vector3 head)
        {
            if (LightingDriver.Planar <= 0f && LightingDriver.Caustics <= 0f)
            {
                material.SetInt("_WaterCount", 0);
                water.Clear();
                return;
            }

            if (Time.time < nextWater) return;
            nextWater = Time.time + 1.5f;

            water.Clear();
            foreach (WaterVolume volume in FindObjectsByType<WaterVolume>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (volume.LiquidType != GTPlayer.LiquidType.Water) continue;

                Bounds bounds = default;
                bool any = false;
                foreach (Collider part in volume.volumeColliders)
                {
                    if (part == null || !part.enabled || !part.gameObject.activeInHierarchy) continue;
                    if (any) bounds.Encapsulate(part.bounds);
                    else bounds = part.bounds;
                    any = true;
                }

                if (!any || bounds.SqrDistance(head) > 120f * 120f) continue;
                if (volume.surfacePlane != null)
                {
                    if (volume.surfacePlane.up.y < 0.98f) continue;
                    bounds.SetMinMax(bounds.min, new Vector3(bounds.max.x, volume.surfacePlane.position.y, bounds.max.z));
                }

                // The trigger can be narrower than the water people see
                foreach (MeshRenderer sheet in volume.GetComponentsInChildren<MeshRenderer>())
                {
                    Bounds seen = sheet.bounds;
                    if (!sheet.enabled || seen.size.y > 0.3f || Mathf.Abs(seen.max.y - bounds.max.y) > 0.5f) continue;
                    bounds.SetMinMax(Vector3.Min(bounds.min, new Vector3(seen.min.x, bounds.min.y, seen.min.z)),
                        new Vector3(Mathf.Max(bounds.max.x, seen.max.x), seen.max.y, Mathf.Max(bounds.max.z, seen.max.z)));
                }

                water.Add(bounds);
            }

            water.Sort((a, b) => a.SqrDistance(head).CompareTo(b.SqrDistance(head)));
            int count = Mathf.Min(MaxWater, water.Count);
            for (int i = 0; i < MaxWater; i++)
            {
                Vector3 min = i < count ? water[i].min : Vector3.zero;
                Vector3 max = i < count ? water[i].max : Vector3.zero;
                waterMin[i] = new Vector4(min.x, min.y, min.z, 0f);
                waterMax[i] = new Vector4(max.x, max.y, max.z, 0f);
            }

            material.SetInt("_WaterCount", count);
            material.SetVectorArray("_WaterMin", waterMin);
            material.SetVectorArray("_WaterMax", waterMax);
        }

        #endregion

        #region Rain

        private bool lensOpen;

        private void UpdateRain(Vector3 head)
        {
            BetterDayNightManager clock = BetterDayNightManager.instance;
            bool raining = LightingDriver.CustomRain && clock != null && clock.CurrentWeather() == BetterDayNightManager.WeatherType.Raining;
            storm = Mathf.MoveTowards(storm, clock != null && clock.CurrentWeather() == BetterDayNightManager.WeatherType.Raining ? 1f : 0f, Time.unscaledDeltaTime / 6f);

            if (raining && Time.time >= nextRainScan)
            {
                nextRainScan = Time.time + 2f;
                foreach (ParticleSystemRenderer particles in FindObjectsByType<ParticleSystemRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (particles.enabled && RainName.IsMatch(particles.name) && !rainRenderers.Contains(particles))
                        rainRenderers.Add(particles);
                }
            }

            bool here = false;
            foreach (ParticleSystemRenderer particles in rainRenderers)
            {
                if (particles == null) continue;
                particles.enabled = !raining;
                here |= particles.gameObject.activeInHierarchy;
            }

            if (!raining)
                rainRenderers.Clear();

            float dt = Time.unscaledDeltaTime;
            rain = Mathf.MoveTowards(rain, raining && here ? 1f : 0f, dt / 4f);
            lens = Mathf.MoveTowards(lens, LightingDriver.LensRain && rain > 0.2f && lensOpen ? 1f : 0f, dt / 1.5f);

            material.SetFloat("_Rain", rain);
            material.SetFloat("_LensRain", lens);
        }

        #endregion

        #region Sky

        public static string[] SkyNames()
        {
            List<string> names = new List<string> { SkyOff, SkyProcedural };
            try
            {
                if (Directory.Exists(SkyFolder))
                    names.AddRange(Directory.GetFiles(SkyFolder).Where(IsSky).Select(Path.GetFileName).OrderBy(name => name, StringComparer.OrdinalIgnoreCase));
            }
            catch (Exception e)
            {
                Logs.Debug(e);
            }

            return names.ToArray();
        }

        private static bool IsSky(string path)
        {
            string extension = Path.GetExtension(path).ToLowerInvariant();
            return extension == ".hdr" || extension == ".png" || extension == ".jpg" || extension == ".jpeg";
        }

        private void UpdateSky()
        {
            string wanted = LightingDriver.Sky;
            if (wanted != skyLoaded)
            {
                skyLoaded = wanted;
                skyTask = null;
                if (skyTexture != null) Destroy(skyTexture);
                skyTexture = null;

                if (wanted != SkyOff && wanted != SkyProcedural)
                    LoadSky(wanted);
            }

            if (skyTask != null && skyTask.IsCompleted)
            {
                Task<Radiance> done = skyTask;
                skyTask = null;
                if (done.IsFaulted || done.Result == null)
                {
                    Logs.LogError($"Shaders: could not read sky {skyLoaded}: {done.Exception?.GetBaseException().Message}");
                    Notifications.SendFormat("red", "ERROR", "Could not read that sky file.");
                }
                else if (done.Result.Name == skyLoaded)
                {
                    skyTexture = new Texture2D(done.Result.Width, done.Result.Height, TextureFormat.RGBAHalf, false, true);
                    skyTexture.SetPixelData(done.Result.Pixels, 0);
                    FinishSky();
                }
            }

            bool show = skyLoaded == SkyProcedural || skyTexture != null;
            pass.sky = show;
            material.SetFloat("_SkyMode", !show ? 0f : skyLoaded == SkyProcedural ? 1f : 2f);
            material.SetFloat("_SkyRotation", LightingDriver.SkyRotation / 360f);
            material.SetFloat("_SkyExposure", LightingDriver.SkyExposure);

            if (!show)
            {
                RestoreDomes();
                return;
            }

            if (Time.time >= nextSkyScan)
            {
                nextSkyScan = Time.time + 3f;
                foreach (MeshRenderer renderer in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (!renderer.enabled || domes.Contains(renderer)) continue;
                    Material sky = renderer.sharedMaterial;
                    if (sky != null && (sky.name.StartsWith("newsky", StringComparison.OrdinalIgnoreCase) || sky.name.IndexOf("skybox", StringComparison.OrdinalIgnoreCase) >= 0))
                        domes.Add(renderer);
                }
            }

            foreach (Renderer dome in domes)
            {
                if (dome != null)
                    dome.enabled = false;
            }
        }

        private void LoadSky(string file)
        {
            string path = Path.Combine(SkyFolder, Path.GetFileName(file));
            if (!File.Exists(path)) return;

            if (Path.GetExtension(path).Equals(".hdr", StringComparison.OrdinalIgnoreCase))
            {
                skyTask = Task.Run(() => ReadRadiance(path, file));
                return;
            }

            skyTexture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (skyTexture.LoadImage(File.ReadAllBytes(path)))
                FinishSky();
            else
            {
                Destroy(skyTexture);
                skyTexture = null;
            }
        }

        private void FinishSky()
        {
            skyTexture.wrapModeU = TextureWrapMode.Repeat;
            skyTexture.wrapModeV = TextureWrapMode.Clamp;
            skyTexture.filterMode = FilterMode.Bilinear;
            skyTexture.Apply(false, true);
            material.SetTexture("_SkyTex", skyTexture);
        }

        public static Radiance ReadRadiance(string path, string name)
        {
            byte[] data = File.ReadAllBytes(path);
            int at = 0;

            string Line()
            {
                int start = at;
                while (at < data.Length && data[at] != '\n') at++;
                string line = System.Text.Encoding.ASCII.GetString(data, start, at - start).TrimEnd('\r');
                at++;
                return line;
            }

            if (!Line().StartsWith("#?"))
                throw new InvalidDataException("not a Radiance file");
            while (at < data.Length && Line().Length > 0) { }

            string[] size = Line().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (size.Length != 4 || size[0] != "-Y" || size[2] != "+X")
                throw new InvalidDataException("unsupported orientation");

            int height = int.Parse(size[1]);
            int width = int.Parse(size[3]);
            if (width < 8 || height < 1 || width > 16384 || height > 8192)
                throw new InvalidDataException("unsupported size");

            int shrink = Mathf.Max(1, Mathf.CeilToInt(width / 4096f));
            Radiance sky = new Radiance { Width = width / shrink, Height = height / shrink, Name = name };
            sky.Pixels = new ushort[sky.Width * sky.Height * 4];
            byte[] row = new byte[width * 4];

            for (int y = 0; y < height; y++)
            {
                bool packed = data[at] == 2 && data[at + 1] == 2 && ((data[at + 2] << 8) | data[at + 3]) == width;
                if (packed)
                {
                    at += 4;
                    for (int channel = 0; channel < 4; channel++)
                    {
                        int x = 0;
                        while (x < width)
                        {
                            int run = data[at++];
                            bool repeat = run > 128;
                            if (repeat) run -= 128;
                            if (run == 0 || x + run > width) throw new InvalidDataException("damaged row");
                            for (int i = 0; i < run; i++)
                                row[(x + i) * 4 + channel] = data[repeat ? at : at + i];
                            at += repeat ? 1 : run;
                            x += run;
                        }
                    }
                }
                else
                {
                    Buffer.BlockCopy(data, at, row, 0, row.Length);
                    at += row.Length;
                }

                if (y % shrink != 0 || y / shrink >= sky.Height) continue;
                int target = (sky.Height - 1 - y / shrink) * sky.Width * 4;
                for (int x = 0; x < sky.Width; x++)
                {
                    int from = x * shrink * 4;
                    float scale = row[from + 3] == 0 ? 0f : (float)Math.Pow(2, row[from + 3] - 136);
                    for (int channel = 0; channel < 3; channel++)
                        sky.Pixels[target++] = Mathf.FloatToHalf(Math.Min(row[from + channel] * scale, 60000f));
                    sky.Pixels[target++] = 15360;
                }
            }

            return sky;
        }

        private void RestoreDomes()
        {
            if (domes.Count == 0) return;
            foreach (Renderer dome in domes)
            {
                if (dome != null)
                    dome.enabled = true;
            }
            domes.Clear();
            nextSkyScan = 0f;
        }

        #endregion

        #region Emissive

        private void UpdateEmissive()
        {
            bool wanted = LightingDriver.Bloom > 0f && !LightingDriver.BloomBright;
            pass.emissive.Clear();
            pass.emissiveMask = wanted;
            if (!wanted) return;

            if (scanned >= scanning.Length && Time.time >= nextEmissiveScan)
            {
                nextEmissiveScan = Time.time + 6f;
                scanning = FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                scanned = 0;
                found = new List<LightingPass.EmissiveDraw>();
            }

            int stop = Mathf.Min(scanning.Length, scanned + 250);
            for (; scanned < stop; scanned++)
            {
                Renderer renderer = scanning[scanned];
                if (renderer == null || !(renderer is MeshRenderer || renderer is SkinnedMeshRenderer)) continue;

                renderer.GetSharedMaterials(shared);
                for (int i = 0; i < shared.Count; i++)
                {
                    if (shared[i] != null && shared[i].renderQueue < 3000 && shared[i].IsKeywordEnabled("_EMISSION"))
                        found.Add(new LightingPass.EmissiveDraw { Renderer = renderer, Submesh = i });
                }

                if (scanned == scanning.Length - 1)
                {
                    glowing.Clear();
                    glowing.AddRange(found);
                    scanning = Array.Empty<Renderer>();
                    scanned = 0;
                    break;
                }
            }

            foreach (LightingPass.EmissiveDraw draw in glowing)
            {
                if (draw.Renderer == null || !draw.Renderer.enabled || !draw.Renderer.isVisible) continue;
                pass.emissive.Add(draw);
                if (pass.emissive.Count == (LightingDriver.Fast ? MaxEmissive / 4 : MaxEmissive)) break;
            }
        }

        #endregion

        #region Players

        private void UpdatePlayers()
        {
            pass.players.Clear();
            if (!pass.playerMask) return;

            if (Time.time >= nextPlayerScan)
            {
                nextPlayerScan = Time.time + 1f;
                playerParts.Clear();
                foreach (VRRig rig in FindObjectsByType<VRRig>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    rig.GetComponentsInChildren(rigRenderers);
                    foreach (Renderer renderer in rigRenderers)
                    {
                        if (!(renderer is MeshRenderer || renderer is SkinnedMeshRenderer)) continue;

                        renderer.GetSharedMaterials(shared);
                        for (int i = 0; i < shared.Count; i++)
                        {
                            if (shared[i] != null && shared[i].renderQueue < 3000)
                                playerParts.Add(new LightingPass.EmissiveDraw { Renderer = renderer, Submesh = i });
                        }
                    }
                }
            }

            foreach (LightingPass.EmissiveDraw part in playerParts)
            {
                if (part.Renderer != null && part.Renderer.enabled && part.Renderer.gameObject.activeInHierarchy && part.Renderer.isVisible)
                    pass.players.Add(part);
            }
        }

        #endregion

        #region Slippery surfaces

        // Slipperiness belongs to the colliders. Most of the map's visible meshes are merged and no longer carry it.
        private void UpdateSlippery(Vector3 head)
        {
            if (LightingDriver.SlipReflection <= 0f && LightingDriver.RoughnessMap <= 0f)
            {
                pass.gloss.Clear();
                slippery.Clear();
                nearbyCount = nearbyNext = 0;
                return;
            }

            if (nearbyNext >= nearbyCount && Time.time >= nextSlipScan)
            {
                nextSlipScan = Time.time + 1f;
                nearbyCount = Physics.OverlapSphereNonAlloc(head, SlipRange, nearby, BlockingLayers(), QueryTriggerInteraction.Ignore);
                nearbyNext = 0;
                slippery.Clear();
            }

            if (nearbyNext >= nearbyCount) return;

            int end = Mathf.Min(nearbyNext + 250, nearbyCount);
            for (; nearbyNext < end; nearbyNext++)
            {
                if (nearby[nearbyNext] != null)
                    AddSlippery(nearby[nearbyNext]);
                nearby[nearbyNext] = null;
            }

            if (nearbyNext < nearbyCount) return;
            pass.gloss.Clear();
            pass.gloss.AddRange(slippery);
        }

        private void AddSlippery(Collider collider)
        {
            List<GTPlayer.MaterialData> surfaces = References.Player.materialData;
            float Slide(int index) => index >= 0 && index < surfaces.Count && surfaces[index].overrideSlidePercent ? surfaces[index].slidePercent : 0f;

            MeshCollider meshCollider = collider as MeshCollider;
            Mesh mesh = meshCollider != null ? meshCollider.sharedMesh : null;

            if (collider.TryGetComponent(out GorillaSurfaceOverride surface))
            {
                float slide = surface.slidePercentageOverride >= 0f ? surface.slidePercentageOverride : Slide(surface.overrideIndex);
                if (slide < 0.1f) return;

                if (mesh != null)
                {
                    for (int i = 0; i < mesh.subMeshCount; i++)
                        AddGloss(mesh, collider.transform.localToWorldMatrix, i, slide);
                }
                else if (collider is BoxCollider box)
                {
                    if (cube == null)
                        cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                    AddGloss(cube, box.transform.localToWorldMatrix * Matrix4x4.TRS(box.center, Quaternion.identity, box.size), 0, slide);
                }
                return;
            }

            if (mesh == null || meshCollider.convex || !collider.TryGetComponent(out Renderer renderer)) return;

            renderer.GetSharedMaterials(shared);
            for (int i = 0; i < shared.Count && i < mesh.subMeshCount; i++)
            {
                if (shared[i] == null) continue;
                string surfaceName = shared[i].name;
                if (surfaceName.EndsWith("Uber"))
                    surfaceName = surfaceName.Substring(0, surfaceName.Length - 4);
                float slide = Slide(surfaces.FindIndex(entry => entry.matName == surfaceName));
                if (slide >= 0.1f)
                    AddGloss(mesh, collider.transform.localToWorldMatrix, i, slide);
            }
        }

        private void AddGloss(Mesh mesh, Matrix4x4 matrix, int submesh, float slide) =>
            slippery.Add(new LightingPass.GlossDraw { Mesh = mesh, Matrix = matrix, Submesh = submesh, Gloss = Mathf.Clamp01(slide) });

        #endregion

        #region Planar reflections

        private void OnBeforeRender()
        {
            if (this == null || material == null || pass == null || mirrorFails >= 5) return;

            try
            {
                RenderMirrors();
                RenderProbe();
                mirrorFails = 0;
            }
            catch (Exception e)
            {
                mirrorFails++;
                Logs.LogError($"Shaders: planar reflection failed: {e.Message}");
            }
        }

        private void RenderMirrors()
        {
            cameras.Clear();
            foreach (Camera seen in pass.viewed)
            {
                if (seen != null && seen.isActiveAndEnabled && seen != mirror && seen != probe)
                    cameras.Add(seen);
            }
            pass.viewed.Clear();

            for (int i = 0; i < MaxViews; i++)
                mirrorEyes[i] = Vector4.zero;

            float planarFloor = LightingDriver.PlanarFloor ? LightingDriver.Planar : 0f;
            int slot = 0;
            int used = -1;

            if (LightingDriver.Planar > 0f && !LightingDriver.Fast && cameras.Count > 0)
            {
                Vector3 head = cameras[0].transform.position;
                int count = Mathf.Min(MaxWater, water.Count);
                for (int i = 0; i < count && used < 0; i++)
                {
                    Bounds sheet = water[i];
                    if (head.y <= sheet.max.y) continue;
                    sheet.SetMinMax(new Vector3(sheet.min.x, sheet.max.y - 0.05f, sheet.min.z), sheet.max);
                    if (sheet.SqrDistance(head) > 70f * 70f) continue;

                    foreach (Camera view in cameras)
                    {
                        GeometryUtility.CalculateFrustumPlanes(view, frustum);
                        if (GeometryUtility.TestPlanesAABB(frustum, sheet)) { used = i; break; }
                    }
                }

                bool floor = used < 0 && planarFloor > 0f && hasFloor;
                if (used >= 0 || floor)
                {
                    float height = used >= 0 ? water[used].max.y : floorY;
                    foreach (Camera view in cameras)
                    {
                        if (view.stereoEnabled)
                        {
                            if (slot + 2 > MaxViews) continue;
                            Vector3 half = view.transform.right * (view.stereoSeparation * 0.5f);
                            RenderMirror(view, slot++, view.transform.position - half, view.GetStereoProjectionMatrix(Camera.StereoscopicEye.Left), height, 0.4f);
                            RenderMirror(view, slot++, view.transform.position + half, view.GetStereoProjectionMatrix(Camera.StereoscopicEye.Right), height, 0.4f);
                        }
                        else if (slot < MaxViews)
                            RenderMirror(view, slot++, view.transform.position, view.projectionMatrix, height, 0.5f);
                    }
                }

                if (!floor)
                    planarFloor = 0f;
            }

            for (int i = 0; i < MaxWater; i++)
                waterMin[i].w = i == used ? 1f : 0f;

            material.SetVectorArray("_WaterMin", waterMin);
            material.SetVectorArray("_PlanarEye", mirrorEyes);
            material.SetMatrixArray("_PlanarVP", mirrorMatrices);
            material.SetFloat("_PlanarFloor", slot > 0 ? planarFloor : 0f);
            material.SetFloat("_FloorY", floorY);
        }

        // One side of a cube map per step. It does not depend on where the player looks, so reflections hold still.
        private void RenderProbe()
        {
            bool wanted = cameras.Count > 0 && ((pass.gloss.Count > 0 && LightingDriver.SlipReflection > 0f) ||
                (water.Count > 0 && LightingDriver.Planar > 0f && (LightingDriver.Fast || water.Count > 1)));
            if (!wanted)
            {
                probeSide = 0;
                material.SetFloat("_ProbeReady", 0f);
                return;
            }

            bool ready = probeSide >= 6;
            if (ready && Time.unscaledTime < nextProbe) return;
            nextProbe = Time.unscaledTime + (LightingDriver.Fast ? 0.35f : 0.12f);

            if (probe == null)
            {
                GameObject holder = new GameObject("Lighting_ProbeCamera");
                holder.transform.SetParent(transform, false);
                probe = holder.AddComponent<Camera>();
                probe.enabled = false;
                UniversalAdditionalCameraData data = probe.GetUniversalAdditionalCameraData();
                data.renderShadows = false;
                data.renderPostProcessing = false;
                data.allowXRRendering = false;
                probe.stereoTargetEye = StereoTargetEyeMask.None;
                probe.allowMSAA = false;
                probe.allowHDR = false;
                pass.probeCamera = probe;

                probeCube = new RenderTexture(128, 128, 24, RenderTextureFormat.RGB111110Float)
                {
                    dimension = TextureDimension.Cube, useMipMap = true, autoGenerateMips = false,
                    filterMode = FilterMode.Trilinear, hideFlags = HideFlags.HideAndDontSave
                };
                material.SetTexture("_ProbeCube", probeCube);
            }

            Camera view = cameras[0];
            // Every side has to be taken from one spot, or the sides do not line up
            if (probeSide % 6 == 0)
                probe.transform.position = view.transform.position;
            // Far enough out to leave the player's own body out of the picture
            probe.nearClipPlane = 0.8f;
            probe.farClipPlane = view.farClipPlane;
            probe.cullingMask = view.cullingMask & ~LightingPass.OverlayMask;
            probe.clearFlags = view.clearFlags == CameraClearFlags.Nothing ? CameraClearFlags.Skybox : view.clearFlags;
            probe.backgroundColor = view.backgroundColor;
            probe.RenderToCubemap(probeCube, 1 << (probeSide % 6));

            probeSide = probeSide == 11 ? 6 : probeSide + 1;
            if (probeSide < 6) return;
            probeCube.GenerateMips();
            material.SetVector("_ProbePosition", probe.transform.position);
            material.SetFloat("_ProbeReady", 1f);
        }

        private void RenderMirror(Camera view, int slot, Vector3 eye, Matrix4x4 projection, float height, float scale)
        {
            if (mirror == null)
            {
                GameObject holder = new GameObject("Lighting_MirrorCamera");
                holder.transform.SetParent(transform, false);
                mirror = holder.AddComponent<Camera>();
                mirror.enabled = false;
                UniversalAdditionalCameraData data = mirror.GetUniversalAdditionalCameraData();
                data.renderShadows = false;
                data.renderPostProcessing = false;
                data.allowXRRendering = false;
                pass.planarCamera = mirror;
            }

            int tall = Mathf.Clamp((int)(view.pixelHeight * scale), 128, 900);
            int wide = Mathf.Clamp((int)(tall * (view.pixelWidth / (float)Mathf.Max(1, view.pixelHeight))), 128, 1600);
            RenderTexture texture = mirrorTextures[slot];
            if (texture == null || texture.width != wide || texture.height != tall)
            {
                if (texture != null)
                {
                    mirror.targetTexture = null;
                    texture.Release();
                    Destroy(texture);
                }
                mirrorTextures[slot] = texture = new RenderTexture(wide, tall, 24, RenderTextureFormat.RGB111110Float) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            }

            Quaternion rotation = view.transform.rotation;
            Vector3 forward = rotation * Vector3.forward;
            Vector3 up = rotation * Vector3.up;

            mirror.transform.SetPositionAndRotation(new Vector3(eye.x, 2f * height - eye.y, eye.z),
                Quaternion.LookRotation(new Vector3(forward.x, -forward.y, forward.z), new Vector3(up.x, -up.y, up.z)));
            mirror.nearClipPlane = view.nearClipPlane;
            mirror.farClipPlane = view.farClipPlane;
            mirror.cullingMask = view.cullingMask;
            mirror.clearFlags = view.clearFlags == CameraClearFlags.Nothing ? CameraClearFlags.Skybox : view.clearFlags;
            mirror.backgroundColor = view.backgroundColor;
            mirror.stereoTargetEye = StereoTargetEyeMask.None;
            mirror.allowMSAA = false;
            mirror.allowHDR = false;
            mirror.useOcclusionCulling = false;

            Matrix4x4 reflect = Matrix4x4.identity;
            reflect.m11 = -1f;
            reflect.m13 = 2f * height;

            // Mirroring turns triangles inside out, so the picture is also flipped sideways
            Matrix4x4 look = Matrix4x4.Scale(new Vector3(-1f, 1f, 1f)) * Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) *
                Matrix4x4.TRS(eye, rotation, Vector3.one).inverse * reflect;
            projection.m02 = -projection.m02;

            mirror.worldToCameraMatrix = look;
            mirror.projectionMatrix = projection;

            Vector3 point = look.MultiplyPoint(new Vector3(0f, height + 0.03f, 0f));
            Vector3 normal = look.MultiplyVector(Vector3.up).normalized;
            mirror.projectionMatrix = mirror.CalculateObliqueMatrix(new Vector4(normal.x, normal.y, normal.z, -Vector3.Dot(point, normal)));
            mirror.targetTexture = texture;
            mirror.Render();

            mirrorEyes[slot] = new Vector4(eye.x, eye.y, eye.z, 1f);
            mirrorMatrices[slot] = projection * look;
            material.SetTexture(mirrorNames[slot], texture);
        }

        #endregion

        private void OnDestroy()
        {
            Application.onBeforeRender -= OnBeforeRender;

            foreach (ParticleSystemRenderer particles in rainRenderers)
            {
                if (particles != null)
                    particles.enabled = true;
            }

            RestoreDomes();
            sunMap?.Dispose();
            farSunMap?.Dispose();
            rainMap?.Dispose();

            if (probeCube != null)
            {
                probeCube.Release();
                Destroy(probeCube);
            }
            if (skyTexture != null) Destroy(skyTexture);
            foreach (RenderTexture texture in mirrorTextures)
            {
                if (texture == null) continue;
                texture.Release();
                Destroy(texture);
            }
        }
    }
}
