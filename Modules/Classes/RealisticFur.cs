/*
 * ii's Stupid Menu  Modules/Classes/RealisticFur.cs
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


using System.Collections.Generic;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using UnityEngine;
using UnityEngine.Rendering;

namespace iiMenu.Modules.Classes
{
    public sealed class RealisticFur : MonoBehaviour
    {
        private const string BundleName = "gorillafur-v2";
        private const string ShaderPath = "Assets/Shaders/GorillaFur.shader";
        private const int MaxLayers = 20;
        private static RealisticFur driver;
        private static int request;

        public static void Enable()
        {
            if (driver != null) return;
            Module module = Manager.GetIndex("Realistic Fur");
            // Old preference files can still contain this toggle from before excludeFromSave.
            if (Backend.Preferences.IsApplyingPreferences)
            {
                module.SetEnabled(false, false);
                return;
            }

            int ticket = ++request;
            string path = AssetBundleLoader.PathFor(BundleName);
            AssetBundleLoader.Ensure($"{PluginInfo.ServerResourcePath}/AssetBundles/{BundleName}", path,
                "Realistic Fur shells", bundle =>
                {
                    if (ticket != request || !module.enabled || driver != null)
                    {
                        if (!module.enabled) AssetBundleLoader.Unload(path);
                        return;
                    }
                    Shader shader = bundle != null ? bundle.LoadAsset<Shader>(ShaderPath) : null;
                    bool local = shader == null || !shader.isSupported || !SystemInfo.supportsInstancing;
                    if (local) shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                    bool ready = shader != null && shader.isSupported;
                    module.SetEnabled(ready, false);
                    if (ready)
                    {
                        driver = new GameObject("Realistic Fur").AddComponent<RealisticFur>();
                        DontDestroyOnLoad(driver.gameObject);
                        driver.Initialize(shader, local);
                        if (local) Logs.Log("Realistic Fur: using local cutout shells while the server shader is unavailable.");
                    }
                    else
                        Notifications.SendFormat("red", "REALISTIC FUR", "Shell shader unavailable. Check Server/AssetBundles/" + BundleName);
                    Frontend.Core.ReloadMenu();
                }, validate: bundle => bundle.LoadAsset<Shader>(ShaderPath) != null, optional: true);
        }

        public static void Disable()
        {
            request++;
            AssetBundleLoader.Forget(AssetBundleLoader.PathFor(BundleName));
            AssetBundleLoader.Unload(AssetBundleLoader.PathFor(BundleName));
            if (driver == null) return;
            driver.enabled = false;
            Destroy(driver.gameObject);
            driver = null;
        }

        private sealed class Coat
        {
            public readonly Mesh mesh = new Mesh { name = "Fur shell pose" };
            public readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();
            public int frame = -1;
            public Vector3 position, velocity;
            public Material material;
            public LocalFurShells local;
            public float length, density;

            public Coat() => mesh.MarkDynamic();
        }

        private readonly Dictionary<VRRig, Coat> coats = new Dictionary<VRRig, Coat>();
        private readonly List<VRRig> removed = new List<VRRig>();
        private readonly Plane[] planes = new Plane[6];
        private readonly Matrix4x4[] matrices = new Matrix4x4[MaxLayers];
        private MaterialPropertyBlock source;
        private Material fur;
        private Texture2D noise, mask;
        private bool localShells;

        private void Initialize(Shader shader, bool local)
        {
            localShells = local;
            fur = new Material(shader) { enableInstancing = !local };
            source = new MaterialPropertyBlock();
            noise = MakeTexture(false, local);
            mask = MakeTexture(true, local);
            if (local)
            {
                LocalFurShells.Configure(fur, noise);
                return;
            }
            fur.SetTexture("_Noise", noise);
            fur.SetTexture("_FaceMask", mask);
        }

        private static Texture2D MakeTexture(bool face, bool local)
        {
            const int size = 256;
            bool alpha = local && !face;
            var texture = new Texture2D(size, size, alpha ? TextureFormat.RGBA32 : TextureFormat.R8, false, true)
            {
                name = face ? "Fur face exclusion" : "Fur heights",
                wrapMode = face ? TextureWrapMode.Clamp : TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            var bytes = new byte[size * size];
            if (!face)
                new System.Random(742).NextBytes(bytes);
            else
            {
                // Project a 60 cm square onto the moving head. White permits fur.
                for (int i = 0; i < bytes.Length; i++)
                {
                    float x = ((i % size + 0.5f) / size - 0.5f) * 0.6f;
                    float y = ((i / size + 0.5f) / size - 0.5f) * 0.6f;
                    float eyes = new Vector2(x / 0.17f, (y + 0.012f) / 0.114f).magnitude;
                    float muzzle = new Vector2(x / 0.128f, (y + 0.124f) / 0.131f).magnitude;
                    bytes[i] = (byte)(255 * Mathf.SmoothStep(0, 1, (Mathf.Min(eyes, muzzle) - 1) * 7));
                }
            }
            if (alpha)
            {
                var pixels = new Color32[bytes.Length];
                for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, bytes[i]);
                texture.SetPixels32(pixels);
            }
            else texture.LoadRawTextureData(bytes);
            texture.Apply(false, !(local && face));
            return texture;
        }

        private void OnEnable() => RenderPipelineManager.beginCameraRendering += Render;
        private void OnDisable() => RenderPipelineManager.beginCameraRendering -= Render;

        private void LateUpdate()
        {
            var rigs = Players.ActiveRigs;
            foreach (var pair in coats)
                if (pair.Key == null || (pair.Key != References.LocalRig && !rigs.Contains(pair.Key)))
                    removed.Add(pair.Key);
            foreach (var rig in removed)
            {
                Destroy(coats[rig].mesh);
                coats[rig].local?.Dispose();
                coats.Remove(rig);
            }
            removed.Clear();
        }

        private void Render(ScriptableRenderContext context, Camera camera)
        {
            if (fur == null || camera == null || camera.cameraType == CameraType.Preview) return;
            var mode = UnityEngine.XR.XRSettings.stereoRenderingMode;
            CoreUtils.SetKeyword(fur, "IIMENU_STEREO_INSTANCING", camera.stereoEnabled &&
                mode == UnityEngine.XR.XRSettings.StereoRenderingMode.SinglePassInstanced);
            CoreUtils.SetKeyword(fur, "IIMENU_STEREO_MULTIVIEW", camera.stereoEnabled &&
                mode == UnityEngine.XR.XRSettings.StereoRenderingMode.SinglePassMultiview);
            GeometryUtility.CalculateFrustumPlanes(camera, planes);
            VRRig local = References.LocalRig;
            Draw(local, camera);
            foreach (VRRig rig in Players.ActiveRigs)
                if (rig != local) Draw(rig, camera);
        }

        private void Draw(VRRig rig, Camera camera)
        {
            if (rig == null || rig.headMesh == null) return;
            SkinnedMeshRenderer skin = rig.mainSkin;
            if (skin == null || !skin.enabled || skin.forceRenderingOff || !skin.gameObject.activeInHierarchy ||
                skin.sharedMesh == null || skin.sharedMesh.subMeshCount == 0 || skin.sharedMaterial == null ||
                (camera.cullingMask & (1 << skin.gameObject.layer)) == 0) return;

            float scale = Mathf.Max(0.01f, rig.scaleFactor);
            Bounds bounds = skin.bounds;
            bounds.Expand(0.05f * scale);
            float distance = Vector3.Distance(camera.transform.position, bounds.center) / scale;
            if (distance >= 15f || !GeometryUtility.TestPlanesAABB(planes, bounds)) return;
            int count = distance < 2.5f ? MaxLayers : distance < 5f ? 16 : distance < 8f ? 10 : 5;

            if (!coats.TryGetValue(rig, out Coat coat)) coats.Add(rig, coat = new Coat());
            if (coat.frame != Time.frameCount)
            {
                // All eyes, mirrors and spectator cameras share one animated body pose.
                skin.BakeMesh(coat.mesh, false);
                Transform head = rig.headMesh.transform;
                float dt = Mathf.Max(Time.deltaTime, 0.001f);
                Vector3 delta = head.position - coat.position;
                if (coat.frame != Time.frameCount - 1 || delta.sqrMagnitude > scale * scale)
                    coat.velocity = Vector3.zero;
                else
                    coat.velocity = Vector3.Lerp(coat.velocity, Vector3.ClampMagnitude(delta / (dt * scale), 5),
                        1 - Mathf.Exp(-12 * dt));
                coat.position = head.position;
                coat.frame = Time.frameCount;
                ReadSkin(rig, skin, coat);
                coat.properties.SetMatrix("_WorldToHead", Matrix4x4.TRS(head.position, head.rotation, Vector3.one * scale).inverse);
                coat.properties.SetVector("_Drape", Vector3.down * 0.32f - coat.velocity * 0.038f);
            }

            coat.properties.SetFloat("_Layers", count);
            Matrix4x4 matrix = skin.transform.localToWorldMatrix;
            for (int i = 0; i < count; i++) matrices[i] = matrix;
            var draw = new RenderParams(fur)
            {
                camera = camera, layer = skin.gameObject.layer, worldBounds = bounds,
                matProps = coat.properties, shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false, lightProbeUsage = LightProbeUsage.Off
            };
            if (localShells)
            {
                coat.local ??= new LocalFurShells();
                coat.local.Draw(draw, coat.mesh, matrix, mask, Mathf.Min(count, 16));
            }
            else
                Graphics.RenderMeshInstanced(draw, coat.mesh, 0, matrices, count);
        }

        private static readonly string[] Maps = { "_BaseMap", "_MainTex", "_BaseTex", "_AlbedoMap", "_ColorMap", "_DiffuseMap", "_MainTexture" };

        private void ReadSkin(VRRig rig, SkinnedMeshRenderer skin, Coat coat)
        {
            Material mat = skin.sharedMaterial;
            if (mat != coat.material)
            {
                coat.material = mat;
                string name = mat.name.ToLowerInvariant();
                if (name.Contains("lava") || name.Contains("magma") || name.Contains("infect") || name.Contains("molten"))
                    (coat.length, coat.density) = (0.007f, 0.55f);
                else if (name.Contains("rock") || name.Contains("stone"))
                    (coat.length, coat.density) = (0.005f, 0.62f);
                else if (name.Contains("paint") || name.Contains("battle"))
                    (coat.length, coat.density) = (0.010f, 0.74f);
                else if (name.Contains("hunt") || name.Contains("ice"))
                    (coat.length, coat.density) = (0.009f, 0.72f);
                else
                    (coat.length, coat.density) = (0.013f, 1f);
            }
            bool special = rig.setMatIndex > 0 || coat.density < 1;
            bool unknownMode = special && coat.density == 1;
            skin.GetPropertyBlock(source, 0);
            if (source.isEmpty) skin.GetPropertyBlock(source);
            var block = coat.properties;
            block.Clear();
            block.SetFloat("_Length", (unknownMode ? 0.008f : coat.length) * Mathf.Max(0.01f, rig.scaleFactor));
            block.SetFloat("_Density", unknownMode ? 0.65f : coat.density);
            Color tint = source.HasColor("_BaseColor") ? source.GetColor("_BaseColor") :
                source.HasColor("_Color") ? source.GetColor("_Color") :
                mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") :
                mat.HasProperty("_Color") ? mat.GetColor("_Color") : special ? Color.white : rig.playerColor;
            block.SetColor("_Tint", tint);
            block.SetColor("_Glow", source.HasColor("_EmissionColor") ? source.GetColor("_EmissionColor") :
                mat.HasProperty("_EmissionColor") && mat.IsKeywordEnabled("_EMISSION") ?
                    mat.GetColor("_EmissionColor") : Color.black);
            foreach (string key in Maps)
            {
                if (!mat.HasProperty(key)) continue;
                Texture map = source.HasTexture(key) ? source.GetTexture(key) : mat.GetTexture(key);
                if (map == null || map.dimension != TextureDimension.Tex2D) continue;
                block.SetTexture("_Coat", map);
                Vector2 scale = mat.GetTextureScale(key), offset = mat.GetTextureOffset(key);
                string transformKey = key + "_ST";
                block.SetVector("_Coat_ST", source.HasVector(transformKey) ? source.GetVector(transformKey) :
                    new Vector4(scale.x, scale.y, offset.x, offset.y));
                return;
            }
            if (special) block.SetFloat("_Density", 0.32f);
        }

        private void OnDestroy()
        {
            foreach (var coat in coats.Values) Destroy(coat.mesh);
            foreach (var coat in coats.Values) coat.local?.Dispose();
            Destroy(noise);
            Destroy(mask);
            Destroy(fur);
        }
    }
}
