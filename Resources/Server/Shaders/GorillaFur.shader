Shader "iiMenu/GorillaFur"
{
    Properties
    {
        _Coat ("Body albedo", 2D) = "white" {}
        _GlowMap ("Body emission", 2D) = "black" {}
        _Noise ("Strand heights", 2D) = "black" {}
        _FaceMask ("Head exclusion", 2D) = "black" {}
        _Tint ("Body tint", Color) = (1,1,1,1)
        _Glow ("Emission tint", Color) = (0,0,0,0)
        _ShellParams ("Length, density, layers", Vector) = (0.012,1,16,0)
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        Pass
        {
            Cull Back
            ZTest LEqual
            ZWrite On
            Blend Off

            HLSLPROGRAM
            #pragma target 4.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ IIMENU_STEREO_INSTANCING
            #if !defined(FUR_D3D11)
                #if defined(IIMENU_STEREO_INSTANCING)
                    #define STEREO_INSTANCING_ON 1
                #endif
                #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #else
                // Direct3D standalone build. Match the per-camera fields in the bundle.
                #if defined(IIMENU_STEREO_INSTANCING)
                    cbuffer UnityStereoViewBuffer : register(b1)
                    {
                        float4x4 unity_StereoMatrixVP[2] : packoffset(c32);
                    };
                #endif
                cbuffer FurGlobals : register(b0) {
                    float4x4 unity_MatrixVP;
            #endif
                float4x4 _FurToWorld, _WorldToHead;
                float4 _Drape, _ShellParams, _ViewPos, _Tint, _Coat_ST, _Glow, _GlowMap_ST;
            #if defined(FUR_D3D11)
                };
            #endif

            #if defined(FUR_D3D11) && defined(FUR_VERTEX)
                Texture2D _FaceMask : register(t0);
                SamplerState sampler_FaceMask : register(s0);
            #else
                Texture2D _Noise, _FaceMask, _Coat, _GlowMap;
                SamplerState sampler_Noise, sampler_FaceMask, sampler_Coat, sampler_GlowMap;
            #endif

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                uint instance : SV_InstanceID;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 uvHeight : TEXCOORD0;
                float3 head : TEXCOORD1;
                float2 lightRim : TEXCOORD2;
                #if defined(IIMENU_STEREO_INSTANCING)
                    uint eye : SV_RenderTargetArrayIndex;
                #endif
            };

            // Sample the projected mask before extrusion, then again across face triangles.
            float furMask(float3 head)
            {
                if (head.z <= -0.01 || head.z >= 0.39 || abs(head.x) > 0.21 || abs(head.y) > 0.30)
                    return 1;
                float face = _FaceMask.SampleLevel(sampler_FaceMask, head.xy / 0.6 + 0.5, 0).r;
                float front = smoothstep(-0.01, 0.025, head.z) * (1 - smoothstep(0.34, 0.39, head.z));
                return lerp(1, face, front);
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                uint layer = v.instance;
                #if defined(IIMENU_STEREO_INSTANCING)
                    o.eye = layer & 1;
                    layer >>= 1;
                #endif
                // The layers all have the same transform. Only height varies per instance.
                float h = 1 - (layer + 0.5) / max(1, _ShellParams.z);
                float3 p = mul(_FurToWorld, float4(v.positionOS, 1)).xyz;
                float3 n = normalize(mul((float3x3)_FurToWorld, v.normalOS));
                o.head = mul(_WorldToHead, float4(p, 1)).xyz;
                float3 bend = _Drape.xyz - n * dot(n, _Drape.xyz);
                p += (n + bend * h) * (_ShellParams.x * h * furMask(o.head));
                #if defined(IIMENU_STEREO_INSTANCING)
                    o.positionCS = mul(unity_StereoMatrixVP[o.eye], float4(p, 1));
                #else
                    o.positionCS = mul(unity_MatrixVP, float4(p, 1));
                #endif
                o.uvHeight = float3(v.uv, h);
                float rim = 1 - saturate(dot(n, normalize(_ViewPos.xyz - p)));
                o.lightRim = float2(0.82 + 0.22 * n.y, rim * rim * rim);
                return o;
            }

            #if !defined(FUR_VERTEX)
            float4 frag(Varyings i) : SV_Target
            {
                float h = i.uvHeight.z;
                float2 uv = i.uvHeight.xy;
                float noiseVal = _Noise.SampleLevel(sampler_Noise, uv * 3, 0).r;
                clip(noiseVal - lerp(1, h, _ShellParams.y) - 0.0001);
                clip(furMask(i.head) - 0.001);
                float3 base = _Coat.Sample(sampler_Coat, uv * _Coat_ST.xy + _Coat_ST.zw).rgb;
                float ao = lerp(0.45, 1.12, smoothstep(0, 1, h));
                float3 color = base * _Tint.rgb * (i.lightRim.x * ao);
                color += (0.007 + 0.049 * i.lightRim.y) * (0.25 + 0.75 * h);
                if (_Glow.a > 0)
                    color += _Glow.rgb * _GlowMap.Sample(sampler_GlowMap, uv * _GlowMap_ST.xy + _GlowMap_ST.zw).rgb;
                return float4(color, 1);
            }
            #endif
            ENDHLSL
        }
    }
}
