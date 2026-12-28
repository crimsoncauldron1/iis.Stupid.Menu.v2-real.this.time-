Shader "iiMenu/GorillaFur"
{
    Properties
    {
        _Coat ("Body albedo", 2D) = "white" {}
        _Tint ("Body tint", Color) = (1,1,1,1)
        _Glow ("Emission", Color) = (0,0,0,0)
        _Shell ("Root to tip", Range(0,1)) = 1
        _Length ("Length in metres", Float) = 0.024
        _Opacity ("Opacity", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" "RenderType"="Transparent" }
        Pass
        {
            Cull Back
            ZTest LEqual
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ IIMENU_STEREO_INSTANCING IIMENU_STEREO_MULTIVIEW
            #if defined(IIMENU_STEREO_INSTANCING)
                #define STEREO_INSTANCING_ON 1
            #elif defined(IIMENU_STEREO_MULTIVIEW)
                #define STEREO_MULTIVIEW_ON 1
            #endif
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Coat);
            SAMPLER(sampler_Coat);
            CBUFFER_START(UnityPerMaterial)
                float4 _Coat_ST;
                float4 _Tint, _Glow;
                float _Shell, _Length, _Opacity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 light : TEXCOORD1;
                half sheen : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 n = TransformObjectToWorldNormal(v.normalOS);
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                // Bend progressively along the surface so the roots stay attached during animation.
                float3 down = float3(0,-1,0) + n * n.y;
                float3 groom = down * 0.62 + cross(n, down) * (0.13 * sin(v.uv.x * 91 + v.uv.y * 57));
                p += (n + groom * _Shell) * (_Shell * _Length);
                o.positionCS = TransformWorldToHClip(p);
                o.uv = v.uv;
                Light sun = GetMainLight();
                half3 view = GetWorldSpaceNormalizeViewDir(p);
                half3 strand = normalize(n + 2 * groom * _Shell);
                half3 h = SafeNormalize(view + sun.direction);
                half d = dot(strand, h);
                o.sheen = pow(saturate(1 - d*d), 12) * (1 - saturate(dot(n,view))) * 0.16;
                o.light = max(SampleSH(n), 0.28h) + sun.color * saturate(0.35h + 0.65h * dot(n,sun.direction));
                return o;
            }

            float3 hash(float2 cell)
            {
                float3 p = frac(cell.xyx * float3(.1031,.1030,.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                // Untransformed UVs keep the same follicle on every shell, even on scrolling lava.
                float2 grid = i.uv * 420;
                float3 seed = hash(floor(grid));
                float2 delta = frac(grid) - 0.5 - (seed.xy - 0.5) * 0.48;
                float reach = 0.48 + 0.62 * seed.z;
                float t = saturate(_Shell / reach);
                float radius = lerp(0.39, 0.055, t);
                float aa = clamp(length(fwidth(grid)) * 0.3, 0.025, 0.22);
                float coverage = 1 - smoothstep(radius-aa, radius+aa, length(delta));
                coverage *= saturate((reach - _Shell) * 12);
                half4 base = SAMPLE_TEXTURE2D(_Coat, sampler_Coat, TRANSFORM_TEX(i.uv, _Coat));
                clip(coverage - 0.015);
                half3 pigment = base.rgb * _Tint.rgb * (0.78 + 0.36 * seed.x);
                half3 color = pigment * i.light * lerp(0.46, 1.16, t) + i.sheen * t + base.rgb * _Glow.rgb;
                return half4(color, coverage * _Opacity * _Tint.a);
            }
            ENDHLSL
        }
    }
}
