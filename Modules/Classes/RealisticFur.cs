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
    [DefaultExecutionOrder(32000)]
    public sealed class RealisticFur : MonoBehaviour
    {
        private const string BundleName = "gorillafur-v1";
        private const string ShaderPath = "Assets/Shaders/GorillaFur.shader";
        private static RealisticFur driver;
        private static int request;

        public static void Enable()
        {
            if (driver != null) return;
            int ticket = request;
            string path = AssetBundleLoader.PathFor(BundleName);
            Module module = Manager.GetIndex("Realistic Fur");
            if (!AssetBundleLoader.IsDownloaded(path))
                module.SetEnabled(false);

            AssetBundleLoader.Ensure($"{PluginInfo.ServerResourcePath}/AssetBundles/{BundleName}", path,
                "Realistic Fur shader", bundle =>
                {
                    if (ticket != request || driver != null) return;
                    Shader shader = bundle != null ? bundle.LoadAsset<Shader>(ShaderPath) : null;
                    module.SetEnabled(true);
                    driver = new GameObject("Realistic Fur").AddComponent<RealisticFur>();
                    DontDestroyOnLoad(driver.gameObject);
                    if (shader != null && shader.isSupported)
                        driver.fur = new Material(shader);
                    else
                    {
                        driver.strands = new FurStrands();
                        Notifications.SendFormat("yellow", "REALISTIC FUR", "Custom shader unavailable. Drawing strands with the current skin material.");
                    }
                    Frontend.Core.ReloadMenu();
                }, validate: bundle => bundle.LoadAsset<Shader>(ShaderPath) != null, optional: true);
        }

        public static void Disable()
        {
            request++;
            AssetBundleLoader.Forget(AssetBundleLoader.PathFor(BundleName));
            if (driver == null) return;
            driver.enabled = false;
            Destroy(driver.gameObject);
            driver = null;
        }

        private Material fur;
        private FurStrands strands;
        private readonly Dictionary<VRRig, Mesh> poses = new Dictionary<VRRig, Mesh>();
        private readonly List<VRRig> removed = new List<VRRig>();
        private MaterialPropertyBlock source, shell;

        private void Awake()
        {
            source = new MaterialPropertyBlock();
            shell = new MaterialPropertyBlock();
        }

        private void OnEnable() => RenderPipelineManager.beginCameraRendering += PrepareCamera;
        private void OnDisable() => RenderPipelineManager.beginCameraRendering -= PrepareCamera;

        private void PrepareCamera(ScriptableRenderContext context, Camera camera)
        {
            if (fur == null) return;
            var mode = UnityEngine.XR.XRSettings.stereoRenderingMode;
            CoreUtils.SetKeyword(fur, "IIMENU_STEREO_INSTANCING", camera.stereoEnabled &&
                mode == UnityEngine.XR.XRSettings.StereoRenderingMode.SinglePassInstanced);
            CoreUtils.SetKeyword(fur, "IIMENU_STEREO_MULTIVIEW", camera.stereoEnabled &&
                mode == UnityEngine.XR.XRSettings.StereoRenderingMode.SinglePassMultiview);
        }

        private void LateUpdate()
        {
            List<VRRig> rigs = Players.ActiveRigs;
            VRRig local = References.LocalRig;
            Draw(local);
            foreach (VRRig rig in rigs)
                if (rig != local) Draw(rig);

            foreach (var pair in poses)
                if (pair.Key == null || (pair.Key != local && !rigs.Contains(pair.Key)))
                    removed.Add(pair.Key);
            foreach (VRRig rig in removed)
            {
                Destroy(poses[rig]);
                poses.Remove(rig);
            }
            removed.Clear();
        }

        private void Draw(VRRig rig)
        {
            if (rig == null) return;
            SkinnedMeshRenderer skin = rig.mainSkin;
            if (skin == null || !skin.enabled || skin.forceRenderingOff || !skin.gameObject.activeInHierarchy ||
                skin.sharedMesh == null || skin.sharedMesh.subMeshCount == 0 || skin.sharedMaterial == null) return;

            Camera camera = Camera.main;
            float distance = camera == null ? 0 : Vector3.Distance(camera.transform.position, skin.bounds.center);
            if (distance >= (strands == null ? 14f : 7f)) return;
            if (!poses.TryGetValue(rig, out Mesh mesh))
            {
                mesh = new Mesh { name = "Fur pose" };
                mesh.MarkDynamic();
                poses.Add(rig, mesh);
            }

            Material mat = skin.sharedMaterial;
            skin.GetPropertyBlock(source, 0);
            if (source.isEmpty) skin.GetPropertyBlock(source);
            var profile = Profile(mat);
            bool special = rig.setMatIndex > 0 || profile.length > 0;
            if (profile.length == 0) profile = special ? (0.014f, 0.44f) : (0.024f, 0.94f);
            if (strands != null)
            {
                strands.Draw(skin, mesh, source, profile.length, profile.opacity, distance);
                return;
            }

            // Bake once after IK. Only slot zero is body skin, leaving eyes and accessories alone.
            skin.BakeMesh(mesh, false);
            Bounds bounds = mesh.bounds;
            bounds.Expand(0.08f);
            mesh.bounds = bounds;
            ReadSkin(rig, mat, special, profile);
            int layers = distance < 2.5f ? 14 : distance < 6f ? 8 : 4;
            Matrix4x4 matrix = skin.transform.localToWorldMatrix;
            for (int i = 1; i <= layers; i++)
            {
                shell.SetFloat("_Shell", (float)i / layers);
                Graphics.DrawMesh(mesh, matrix, fur, skin.gameObject.layer, null, 0, shell,
                    ShadowCastingMode.Off, false, null, LightProbeUsage.Off);
            }
        }

        private static readonly string[] Maps = { "_BaseMap", "_MainTex", "_BaseTex", "_AlbedoMap", "_ColorMap", "_DiffuseMap", "_MainTexture" };
        private readonly Dictionary<Material, (float length, float opacity)> profiles = new Dictionary<Material, (float length, float opacity)>();

        // Length in metres and strand opacity. Keep animated cracks, paint and team markings visible.
        private (float length, float opacity) Profile(Material mat)
        {
            if (profiles.TryGetValue(mat, out var profile)) return profile;
            string name = mat.name.ToLowerInvariant();
            if (name.Contains("lava") || name.Contains("magma") || name.Contains("infect") || name.Contains("molten"))
                profile = (0.012f, 0.32f);
            else if (name.Contains("rock") || name.Contains("stone"))
                profile = (0.009f, 0.42f);
            else if (name.Contains("paint") || name.Contains("battle"))
                profile = (0.017f, 0.48f);
            else if (name.Contains("hunt") || name.Contains("ice"))
                profile = (0.016f, 0.44f);
            else
                profile = default;
            profiles[mat] = profile;
            return profile;
        }

        private void ReadSkin(VRRig rig, Material mat, bool special, (float length, float opacity) profile)
        {
            shell.Clear();

            // Follow the actual mode material, including team colours and renderer overrides.
            // Avoid assuming paintbrawl, rock or hunt use fixed material indices.
            Color tint = source.HasColor("_BaseColor") ? source.GetColor("_BaseColor") :
                source.HasColor("_Color") ? source.GetColor("_Color") :
                mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") :
                mat.HasProperty("_Color") ? mat.GetColor("_Color") : special ? Color.white : rig.playerColor;
            shell.SetColor("_Tint", tint);
            shell.SetFloat("_Length", profile.length);
            shell.SetFloat("_Opacity", profile.opacity);
            shell.SetColor("_Glow", source.HasColor("_EmissionColor") ? source.GetColor("_EmissionColor") :
                mat.HasProperty("_EmissionColor") && mat.IsKeywordEnabled("_EMISSION") ?
                    mat.GetColor("_EmissionColor") : Color.black);

            foreach (string key in Maps)
            {
                if (!mat.HasProperty(key)) continue;
                Texture map = source.HasTexture(key) ? source.GetTexture(key) : mat.GetTexture(key);
                if (map == null || map.dimension != TextureDimension.Tex2D) continue;
                shell.SetTexture("_Coat", map);
                Vector2 scale = mat.GetTextureScale(key), offset = mat.GetTextureOffset(key);
                shell.SetVector("_Coat_ST", source.HasVector(key + "_ST") ? source.GetVector(key + "_ST") :
                    new Vector4(scale.x, scale.y, offset.x, offset.y));
                return;
            }
            // A procedural mode shader may have no 2D albedo to sample.
            if (special) shell.SetFloat("_Opacity", 0.18f);
        }

        private void OnDestroy()
        {
            foreach (Mesh mesh in poses.Values) Destroy(mesh);
            strands?.Dispose();
            Destroy(fur);
        }
    }
}
