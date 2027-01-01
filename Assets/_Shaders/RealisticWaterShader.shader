// 12/19/2025 AI-Tag
// This was created with the help of Assistant, a Unity Artificial Intelligence product.

Shader "Custom/RealisticWaterShader"
{
    Properties
    {
        _MainTex ("Base Texture", 2D) = "white" {}
        _NormalMap ("Normal Map", 2D) = "bump" {}
        _WaveSpeed ("Wave Speed", Range(0.1, 10)) = 1.0
        _WaveHeight ("Wave Height", Range(0.1, 1)) = 0.1
        _WaveFrequency ("Wave Frequency", Range(0.1, 10)) = 1.0
        _ReflectionStrength ("Reflection Strength", Range(0, 1)) = 0.5
        _RefractionStrength ("Refraction Strength", Range(0, 1)) = 0.5
        _DepthColor ("Depth Color", Color) = (0,0.2,0.5,1)
        _ShallowColor ("Shallow Color", Color) = (0.2,0.5,1,1)
        _MainTex_ST ("Main Texture Tiling", Vector) = (1,1,0,0)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" }
        LOD 300
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : POSITION;
                float2 uv : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
            };

            sampler2D _MainTex;
            sampler2D _NormalMap;
            float _WaveSpeed;
            float _WaveHeight;
            float _WaveFrequency;
            float _ReflectionStrength;
            float _RefractionStrength;
            float4 _DepthColor;
            float4 _ShallowColor;
            float4 _MainTex_ST;

            v2f vert (appdata_t v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos.y += sin(_WaveFrequency * v.vertex.x + _WaveSpeed * _Time.y) * _WaveHeight;
                return o;
            }

            half4 frag (v2f i) : COLOR
            {
                float depth = saturate(i.worldPos.y / _WaveHeight);
                half4 color = lerp(_ShallowColor, _DepthColor, depth);
                half4 texColor = tex2D(_MainTex, i.uv);
                half4 normal = tex2D(_NormalMap, i.uv);
                color.rgb += _ReflectionStrength * texColor.rgb;
                color.rgb += _RefractionStrength * normal.rgb;
                return color;
            }
            ENDCG
        }
    }
    FallBack "Transparent/Cutout/VertexLit"
}