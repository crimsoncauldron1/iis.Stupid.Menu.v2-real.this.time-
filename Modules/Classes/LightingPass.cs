/*
 * ii's Stupid Menu  Modules/Classes/LightingPass.cs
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
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace iiMenu.Modules.Classes
{
    public sealed class LightingPass : ScriptableRendererFeature
    {
        public struct EmissiveDraw
        {
            public Renderer Renderer;
            public int Submesh;
        }

        private static class Pass
        {
            public const int Composite = 0;
            public const int Occlusion = 2;
            public const int Volume = 4;
            public const int BlurOcclusion = 6;
            public const int BlurVolume = 8;
            public const int BloomPrefilter = 10;
            public const int BloomDown = 12;
            public const int BloomUp = 14;
            public const int EmissiveMask = 16;
            public const int Sky = 18;
        }

        private const int BloomLevels = 5;

        public const int ViewDesktop = 0;
        public const int ViewVR = 1;
        public const int ViewCombined = 2;

        public Material material;
        public int viewMode = ViewCombined;
        public bool composite;
        public bool occlusion;
        public bool volume;
        public bool bloom;
        public bool emissiveMask;
        public bool motionBlur;
        public bool sky;
        public int divisor = 2;
        public Camera planarCamera;

        public readonly List<EmissiveDraw> emissive = new List<EmissiveDraw>();
        public readonly HashSet<Camera> viewed = new HashSet<Camera>();

        private EffectsPass effectsPass;
        private SkyPass skyPass;

        public override void Create()
        {
            effectsPass = new EffectsPass(this);
            skyPass = new SkyPass(this);
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
        {
            Camera camera = data.cameraData.camera;
            if (material == null || camera.cameraType != CameraType.Game || data.cameraData.renderType != CameraRenderType.Base)
                return;

            if (planarCamera != null && camera == planarCamera)
            {
                if (sky)
                    renderer.EnqueuePass(skyPass);
                return;
            }

            if (!(camera.targetTexture == null || camera.stereoEnabled || camera == Camera.main))
                return;

            if (viewMode == ViewDesktop && camera.stereoEnabled)
                return;
            if (viewMode == ViewVR && !camera.stereoEnabled)
                return;

            viewed.Add(camera);

            if (sky)
                renderer.EnqueuePass(skyPass);
            if (composite)
                renderer.EnqueuePass(effectsPass);
        }

        private static void Draw(CommandBuffer cmd, Material material, int pass, bool stereo, RTHandle source, RTHandle target, MaterialPropertyBlock block, bool clear = false)
        {
            block.Clear();
            block.SetVector(Ids.BlitScaleBias, new Vector4(1f, 1f, 0f, 0f));
            if (source != null)
                block.SetTexture(Ids.BlitTexture, source);

            CoreUtils.SetRenderTarget(cmd, target, clear ? ClearFlag.Color : ClearFlag.None, Color.clear);
            cmd.DrawProcedural(Matrix4x4.identity, material, pass + (stereo ? 1 : 0), MeshTopology.Triangles, 3, 1, block);
        }

        private static class Ids
        {
            public static readonly int BlitTexture = Shader.PropertyToID("_BlitTexture");
            public static readonly int BlitScaleBias = Shader.PropertyToID("_BlitScaleBias");
            public static readonly int HalfTexel = Shader.PropertyToID("_HalfTexel");
            public static readonly int SourceTexel = Shader.PropertyToID("_SourceTexel");
            public static readonly int Occlusion = Shader.PropertyToID("_LightingOcclusion");
            public static readonly int Volume = Shader.PropertyToID("_LightingVolume");
            public static readonly int Bloom = Shader.PropertyToID("_LightingBloom");
            public static readonly int Emissive = Shader.PropertyToID("_LightingEmissive");
            public static readonly int CurrentVP = Shader.PropertyToID("_CurrentVP");
            public static readonly int PreviousVP = Shader.PropertyToID("_PreviousVP");
        }

        private sealed class SkyPass : ScriptableRenderPass
        {
            private readonly LightingPass owner;
            private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();

            private sealed class Data
            {
                public TextureHandle Color;
                public bool Stereo;
            }

            public SkyPass(LightingPass owner)
            {
                this.owner = owner;
                renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
                requiresIntermediateTexture = true;
                ConfigureInput(ScriptableRenderPassInput.Depth);
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                UniversalResourceData resources = frame.Get<UniversalResourceData>();
                UniversalCameraData camera = frame.Get<UniversalCameraData>();

                using IUnsafeRenderGraphBuilder builder = graph.AddUnsafePass("Lighting Sky", out Data data);
                data.Color = resources.activeColorTexture;
                data.Stereo = camera.xr != null && camera.xr.singlePassEnabled;

                builder.UseTexture(data.Color, AccessFlags.ReadWrite);
                if (resources.cameraDepthTexture.IsValid())
                    builder.UseTexture(resources.cameraDepthTexture);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc((Data pass, UnsafeGraphContext context) =>
                    Draw(CommandBufferHelpers.GetNativeCommandBuffer(context.cmd), owner.material, Pass.Sky, pass.Stereo, null, pass.Color, block));
            }
        }

        private sealed class EffectsPass : ScriptableRenderPass
        {
            private readonly LightingPass owner;
            private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
            private readonly Dictionary<long, Matrix4x4[]> history = new Dictionary<long, Matrix4x4[]>();

            private sealed class Data
            {
                public TextureHandle Color;
                public TextureHandle Source;
                public TextureHandle Occlusion;
                public TextureHandle OcclusionBlurred;
                public TextureHandle Volume;
                public TextureHandle VolumeBlurred;
                public TextureHandle Emissive;
                public readonly TextureHandle[] Bloom = new TextureHandle[BloomLevels];
                public readonly Vector2Int[] BloomSize = new Vector2Int[BloomLevels];
                public readonly Matrix4x4[] Current = new Matrix4x4[2];
                public readonly Matrix4x4[] Previous = new Matrix4x4[2];
                public Vector2Int Size;
                public Vector2Int Half;
                public bool Stereo;
                public bool UseOcclusion;
                public bool UseVolume;
                public bool UseBloom;
                public bool UseEmissive;
            }

            public EffectsPass(LightingPass owner)
            {
                this.owner = owner;
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
                requiresIntermediateTexture = true;
                ConfigureInput(ScriptableRenderPassInput.Depth);
            }

            private static Vector4 Texel(Vector2Int size) => new Vector4(1f / size.x, 1f / size.y, size.x, size.y);

            private static TextureHandle Texture(RenderGraph graph, RenderTextureDescriptor descriptor, Vector2Int size, GraphicsFormat format, string name)
            {
                descriptor.width = size.x;
                descriptor.height = size.y;
                descriptor.graphicsFormat = format;
                return UniversalRenderer.CreateRenderGraphTexture(graph, descriptor, name, false, FilterMode.Bilinear);
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                UniversalResourceData resources = frame.Get<UniversalResourceData>();
                UniversalCameraData camera = frame.Get<UniversalCameraData>();

                RenderTextureDescriptor descriptor = camera.cameraTargetDescriptor;
                descriptor.msaaSamples = 1;
                descriptor.bindMS = false;
                descriptor.depthStencilFormat = GraphicsFormat.None;
                descriptor.useMipMap = false;

                const GraphicsFormat half4 = GraphicsFormat.R16G16B16A16_SFloat;

                using IUnsafeRenderGraphBuilder builder = graph.AddUnsafePass("Lighting Effects", out Data data);
                data.Stereo = camera.xr != null && camera.xr.singlePassEnabled;
                data.UseVolume = owner.volume;
                data.UseOcclusion = owner.occlusion || owner.volume;
                data.UseBloom = owner.bloom;
                data.UseEmissive = owner.bloom && owner.emissiveMask;
                data.Size = new Vector2Int(descriptor.width, descriptor.height);
                data.Half = new Vector2Int(Mathf.Max(1, descriptor.width / owner.divisor), Mathf.Max(1, descriptor.height / owner.divisor));

                data.Color = resources.activeColorTexture;
                builder.UseTexture(data.Color, AccessFlags.ReadWrite);
                if (resources.cameraDepthTexture.IsValid())
                    builder.UseTexture(resources.cameraDepthTexture);

                data.Source = Texture(graph, descriptor, data.Size, descriptor.graphicsFormat, "_LightingSource");
                builder.UseTexture(data.Source, AccessFlags.ReadWrite);

                if (data.UseOcclusion)
                {
                    data.Occlusion = Texture(graph, descriptor, data.Half, half4, "_LightingOcclusionRaw");
                    data.OcclusionBlurred = Texture(graph, descriptor, data.Half, half4, "_LightingOcclusionBlurred");
                    builder.UseTexture(data.Occlusion, AccessFlags.ReadWrite);
                    builder.UseTexture(data.OcclusionBlurred, AccessFlags.ReadWrite);
                }

                if (data.UseVolume)
                {
                    data.Volume = Texture(graph, descriptor, data.Half, half4, "_LightingVolumeRaw");
                    data.VolumeBlurred = Texture(graph, descriptor, data.Half, half4, "_LightingVolumeBlurred");
                    builder.UseTexture(data.Volume, AccessFlags.ReadWrite);
                    builder.UseTexture(data.VolumeBlurred, AccessFlags.ReadWrite);
                }

                if (data.UseEmissive)
                {
                    data.Emissive = Texture(graph, descriptor, data.Half, GraphicsFormat.R8_UNorm, "_LightingEmissiveMask");
                    builder.UseTexture(data.Emissive, AccessFlags.ReadWrite);
                }

                if (data.UseBloom)
                {
                    Vector2Int size = data.Half;
                    for (int i = 0; i < BloomLevels; i++)
                    {
                        data.BloomSize[i] = size;
                        data.Bloom[i] = Texture(graph, descriptor, size, half4, "_LightingBloomLevel" + i);
                        builder.UseTexture(data.Bloom[i], AccessFlags.ReadWrite);
                        size = new Vector2Int(Mathf.Max(1, size.x / 2), Mathf.Max(1, size.y / 2));
                    }
                }

                if (owner.motionBlur)
                    TrackMotion(camera, data);

                builder.AllowPassCulling(false);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc((Data pass, UnsafeGraphContext context) => Render(CommandBufferHelpers.GetNativeCommandBuffer(context.cmd), pass));
            }

            private void TrackMotion(UniversalCameraData camera, Data data)
            {
                int views = data.Stereo ? 2 : 1;
                for (int i = 0; i < 2; i++)
                {
                    int view = Mathf.Min(i, views - 1);
                    data.Current[i] = camera.GetProjectionMatrix(view) * camera.GetViewMatrix(view);
                }

                long key = ((long)camera.camera.GetInstanceID() << 2) | (uint)(camera.xr != null && camera.xr.enabled ? camera.xr.multipassId + 1 : 0);
                if (!history.TryGetValue(key, out Matrix4x4[] previous))
                {
                    if (history.Count > 16)
                        history.Clear();
                    history[key] = previous = new[] { data.Current[0], data.Current[1] };
                }

                for (int i = 0; i < 2; i++)
                {
                    data.Previous[i] = previous[i];
                    previous[i] = data.Current[i];
                }
            }

            private void Render(CommandBuffer cmd, Data data)
            {
                Material material = owner.material;
                if (material == null)
                    return;

                Blitter.BlitCameraTexture(cmd, data.Color, data.Source);
                cmd.SetGlobalVector(Ids.HalfTexel, Texel(data.Half));

                if (data.UseOcclusion)
                {
                    Draw(cmd, material, Pass.Occlusion, data.Stereo, data.Source, data.Occlusion, block);
                    cmd.SetGlobalTexture(Ids.Occlusion, data.Occlusion);
                }

                if (data.UseVolume)
                {
                    Draw(cmd, material, Pass.Volume, data.Stereo, data.Source, data.Volume, block);
                    cmd.SetGlobalTexture(Ids.Volume, data.Volume);
                    Draw(cmd, material, Pass.BlurVolume, data.Stereo, data.Source, data.VolumeBlurred, block);
                    cmd.SetGlobalTexture(Ids.Volume, data.VolumeBlurred);
                }

                if (data.UseOcclusion)
                {
                    Draw(cmd, material, Pass.BlurOcclusion, data.Stereo, data.Source, data.OcclusionBlurred, block);
                    cmd.SetGlobalTexture(Ids.Occlusion, data.OcclusionBlurred);
                }

                if (data.UseEmissive)
                {
                    CoreUtils.SetRenderTarget(cmd, data.Emissive, ClearFlag.Color, Color.clear);
                    foreach (EmissiveDraw draw in owner.emissive)
                    {
                        if (draw.Renderer != null)
                            cmd.DrawRenderer(draw.Renderer, material, draw.Submesh, Pass.EmissiveMask + (data.Stereo ? 1 : 0));
                    }
                    cmd.SetGlobalTexture(Ids.Emissive, data.Emissive);
                }
                else
                    cmd.SetGlobalTexture(Ids.Emissive, TextureXR.GetBlackTexture());

                if (data.UseBloom)
                {
                    cmd.SetGlobalVector(Ids.SourceTexel, Texel(data.Size));
                    Draw(cmd, material, Pass.BloomPrefilter, data.Stereo, data.Source, data.Bloom[0], block);

                    for (int i = 1; i < BloomLevels; i++)
                    {
                        cmd.SetGlobalVector(Ids.SourceTexel, Texel(data.BloomSize[i - 1]));
                        Draw(cmd, material, Pass.BloomDown, data.Stereo, data.Bloom[i - 1], data.Bloom[i], block);
                    }

                    for (int i = BloomLevels - 1; i > 0; i--)
                    {
                        cmd.SetGlobalVector(Ids.SourceTexel, Texel(data.BloomSize[i]));
                        Draw(cmd, material, Pass.BloomUp, data.Stereo, data.Bloom[i], data.Bloom[i - 1], block);
                    }

                    cmd.SetGlobalTexture(Ids.Bloom, data.Bloom[0]);
                }

                if (owner.motionBlur)
                {
                    cmd.SetGlobalMatrixArray(Ids.CurrentVP, data.Current);
                    cmd.SetGlobalMatrixArray(Ids.PreviousVP, data.Previous);
                }

                Draw(cmd, material, Pass.Composite, data.Stereo, data.Source, data.Color, block);
            }
        }
    }
}
