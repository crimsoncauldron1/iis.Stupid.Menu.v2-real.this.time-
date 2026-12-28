Shader "iiMenu/GorillaFur"
{
    Properties
    {
        _Coat ("Body albedo", 2D) = "white" {}
        _Noise ("Strand heights", 2D) = "white" {}
        _FaceMask ("Head exclusion", 2D) = "black" {}
        _Tint ("Body tint", Color) = (1,1,1,1)
        _Glow ("Emission", Color) = (0,0,0,0)
        _Length ("Coat length", Float) = 0.013
        _Density ("Coverage", Float) = 1
        _Layers ("Shell count", Float) = 20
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
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma instancing_options nolightprobe nolightmap nolodfade
            #pragma multi_compile _ IIMENU_STEREO_INSTANCING IIMENU_STEREO_MULTIVIEW
            #if defined(IIMENU_STEREO_INSTANCING)
                #define STEREO_INSTANCING_ON 1
            #elif defined(IIMENU_STEREO_MULTIVIEW)
                #define STEREO_MULTIVIEW_ON 1
            #endif
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Coat);
            SAMPLER(sampler_Coat);
            TEXTURE2D(_Noise);
            SAMPLER(sampler_Noise);
            TEXTURE2D(_FaceMask);
            SAMPLER(sampler_FaceMask);
            CBUFFER_START(UnityPerMaterial)
                float4x4 _WorldToHead;
                float4 _Coat_ST, _Tint, _Glow, _Drape;
                float _Length, _Density, _Layers;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 uvHeight : TEXCOORD0;
                float3 head : TEXCOORD1;
                half4 lightRim : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // Head-local projected UVs stay fixed when a skin's albedo tiles or scrolls.
            float furMask(float3 head)
            {
                float2 uv = head.xy / 0.6 + 0.5;
                float face = SAMPLE_TEXTURE2D_LOD(_FaceMask, sampler_FaceMask, uv, 0).r;
                float front = smoothstep(-0.01, 0.025, head.z) * (1 - smoothstep(0.34, 0.39, head.z));
                return lerp(1, face, front);
            }

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                // Unity removes the stereo eye bit from unity_InstanceID.
                float index = 0;
                #if UNITY_ANY_INSTANCING_ENABLED
                    index = unity_InstanceID;
                #endif
                // Outer shells first. Depth writes reject covered inner fragments.
                float h = 1 - (index + 0.5) / _Layers;
                float3 p = TransformObjectToWorld(v.positionOS);
                float3 n = TransformObjectToWorldNormal(v.normalOS);
                o.head = mul(_WorldToHead, float4(p, 1)).xyz;
                float mask = furMask(o.head);
                float3 bend = _Drape.xyz - n * dot(n, _Drape.xyz);
                p += (n + bend * h) * (_Length * h * mask);
                o.positionCS = TransformWorldToHClip(p);
                o.uvHeight = float3(v.uv, h);
                Light sun = GetMainLight();
                half3 view = GetWorldSpaceNormalizeViewDir(p);
                half rim = 1 - saturate(dot(n, view));
                half3 diffuse = max(SampleSH(n), 0.36h) + sun.color * saturate(0.35h + 0.65h * dot(n, sun.direction));
                o.lightRim = half4(diffuse, rim * rim * rim);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float h = i.uvHeight.z;
                float2 uv = i.uvHeight.xy;
                // Sample the same continuous height field at every depth. Bilinear filtering
                // narrows each tuft toward the tips. Limit mip averaging to avoid solid sheets.
                float noiseVal = SAMPLE_TEXTURE2D_LOD(_Noise, sampler_Noise, uv * 3.0, 0).r;
                float mask = furMask(i.head);
                clip(min(mask - 0.001, (noiseVal - 1 + _Density) - h * _Density - 0.0001));
                half3 albedo = SAMPLE_TEXTURE2D(_Coat, sampler_Coat, TRANSFORM_TEX(uv, _Coat)).rgb;
                half ao = lerp(0.42h, 1.12h, smoothstep(0, 1, h));
                half3 pigment = albedo * _Tint.rgb;
                half3 color = pigment * i.lightRim.rgb * ao + albedo * _Glow.rgb;
                color += (0.012h + 0.065h * i.lightRim.a) * (0.25h + 0.75h * h);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
