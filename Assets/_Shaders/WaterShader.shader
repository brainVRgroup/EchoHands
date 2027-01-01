
Shader "Custom/WaterShader"
{
    Properties
    {
        _Color ("Main Color", Color) = (0,0.5,1,1)
        _WaveSpeed ("Wave Speed", Range(0.1, 10)) = 1.0
        _WaveHeight ("Wave Height", Range(0.1, 1)) = 0.1
        _WaveFrequency ("Wave Frequency", Range(0.1, 10)) = 1.0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" }
        LOD 200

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
            };

            float _WaveSpeed;
            float _WaveHeight;
            float _WaveFrequency;
            float4 _Color;

            v2f vert (appdata_t v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.pos.y += sin(_WaveFrequency * v.vertex.x + _WaveSpeed * _Time.y) * _WaveHeight;
                return o;
            }

            half4 frag (v2f i) : COLOR
            {
                return _Color;
            }
            ENDCG
        }
    }
    FallBack "Transparent/Cutout/VertexLit"
}