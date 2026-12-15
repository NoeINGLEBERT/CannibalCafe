
Shader "UI/LiquidProgressBar"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}

        _Color ("Tint", Color) = (1, 1, 1, 1)

        _Fill ("Fill Amount", Range(0, 1)) = 0.5
        _FillMin ("Fill Bottom", Range(0, 1)) = 0.1
        _FillMax ("Fill Top", Range(0, 1)) = 0.85

        _WaveAmplitude ("Wave Amplitude", Range(0, 0.1)) = 0.015
        _WaveFrequency ("Wave Frequency", Range(0, 30)) = 8
        _WaveSpeed ("Wave Speed", Range(0, 10)) = 2
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM

            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            float4 _Color;

            float _Fill;
            float _FillMin;
            float _FillMax;

            float _WaveAmplitude;
            float _WaveFrequency;
            float _WaveSpeed;

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;

                // Sample texture
                fixed4 col = tex2D(_MainTex, uv) * i.color;

                // Calculate liquid height
                float fillHeight = lerp(_FillMin, _FillMax, _Fill);

                // Animated wave
                float wave = sin(
                    uv.x * _WaveFrequency +
                    _Time.y * _WaveSpeed
                ) * _WaveAmplitude;

                // Liquid surface position
                float surface = fillHeight + wave;

                // Keep pixels below the surface
                float mask = step(uv.y, surface);

                col.a *= mask;

                return col;
            }

            ENDCG
        }
    }
}
