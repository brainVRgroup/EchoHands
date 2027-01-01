Shader "SpellBeat/SB_UnlitAlpha"
{
    Properties
    {
        [HDR]_Color ("Color", Color) = (1,1,1,1)
        [MainTexture]_BaseMap ("Main Texture", 2D) = "white" {}

        [Toggle]_UseArenaColor ("Use Arena Color", Float) = 1

        [Toggle]_UseWorldFade ("Use World Fade", Float) = 1
        _WorldOrigin ("World Origin", Vector) = (0,0,0,0)
        _WorldFadeDistance ("World Fade Distance", Range(0,500)) = 50
        _WorldFadeWeight ("World Fade Weight", Range(0,1)) = 1
        _WorldFadeExponent ("World Fade Exponent", Range(0,8)) = 1
        _GlobalFade ("Global Fade", Range(0,2)) = 1
        [Toggle]_UseArenaMaxFadeDistance ("Use Arena Max Fade", Float) = 1

        [Toggle]_UseLocalFade ("Use Local Fade", Float) = 0
        _LocalFadeDistance ("Local Fade Distance (UV)", Range(0,1)) = 1
        _LocalFadeWeight ("Local Fade Weight", Range(0,1)) = 1
        [Enum(X,0,Y,1)] _LocalFadeAxis ("Local Fade Axis", Int) = 1
        [Toggle]_LocalFadeInvert ("Invert Local Fade", Float) = 0
    }

    SubShader
    {
        Tags{
            "RenderPipeline"="UniversalPipeline"
            "UniversalMaterialType"="Unlit"
            "Queue"="Transparent"
            "RenderType"="Transparent"
        }

        Cull Back
        ZTest LEqual
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "UniversalForward"
            Tags{ "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex vert
            #pragma fragment frag

            // XR / Instancing support
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _ArenaColor;
            float  _ArenaColorIntensity;
            float  _ArenaMaxFadeDistance;
            float  _DebugArenaColor;

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                half4  _Color;
                float4 _BaseMap_ST;

                half   _UseArenaColor;

                half   _UseWorldFade;
                float4 _WorldOrigin;
                half   _WorldFadeDistance;
                half   _WorldFadeWeight;
                half   _WorldFadeExponent;

                half   _GlobalFade;
                half   _UseArenaMaxFadeDistance;

                half   _UseLocalFade;
                half   _LocalFadeDistance;
                half   _LocalFadeWeight;
                half   _LocalFadeAxis;
                half   _LocalFadeInvert;
            CBUFFER_END

            struct Attributes {
                float3 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;

                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                half   worldFade  : TEXCOORD1;
                half3  arenaTint  : TEXCOORD2;
                half4  vtxColor   : COLOR;
                half   localCoord : TEXCOORD3;

                UNITY_VERTEX_OUTPUT_STEREO
            };

            half3 BuildArenaTint()
            {
                half dbg  = step(0.5h, (half)_DebugArenaColor);
                half3 col = lerp((half3)_ArenaColor.rgb, half3(1,1,1), dbg);
                half inten = lerp((half)_ArenaColorIntensity, 0.0h, dbg);
                return lerp(half3(1,1,1), col * inten, saturate(_UseArenaColor));
            }

            Varyings vert (Attributes IN)
            {
                Varyings OUT;

                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                OUT.positionCS = TransformObjectToHClip(IN.positionOS);
                OUT.uv         = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.vtxColor   = IN.color;

                float3 wp = TransformObjectToWorld(IN.positionOS).xyz;

                half useMax  = saturate(_UseArenaMaxFadeDistance);
                half maxAFD  = lerp(500.0h, (half)_ArenaMaxFadeDistance, useMax);
                half fadeDst = min((half)_WorldFadeDistance, maxAFD);
                half dist    = distance((half3)_WorldOrigin.xyz, (half3)wp);
                half baseF   = 1.0h - smoothstep(0.0h, max(1e-3h, fadeDst), dist);
                baseF        = pow(saturate(baseF * _WorldFadeWeight), max(0.0h, _WorldFadeExponent));
                OUT.worldFade= lerp(1.0h, baseF, saturate(_UseWorldFade)) * _GlobalFade;

                OUT.arenaTint = BuildArenaTint();

                half coord = lerp(OUT.uv.x, OUT.uv.y, saturate(_LocalFadeAxis));
                OUT.localCoord = lerp(coord, 1.0h - coord, saturate(_LocalFadeInvert));

                return OUT;
            }

            half4 frag (Varyings IN) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half4 col = tex * _Color;

                col *= IN.vtxColor;

                half localBase = 1.0h - smoothstep(0.0h,
                                                   max(1e-5h, saturate(_LocalFadeDistance)),
                                                   IN.localCoord);
                localBase *= saturate(_LocalFadeWeight);
                half localFade = lerp(1.0h, localBase, saturate(_UseLocalFade));
                col *= localFade;

                col.rgb *= IN.arenaTint;
                col *= IN.worldFade;

                return col;
            }
            ENDHLSL
        }
    }

    FallBack Off
}
