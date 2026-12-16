Shader "UI/Cannibal Cafe/Surface"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Accent ("Focus ink", Color) = (0.851,0.165,0.251,1)
        _Lens ("Lens", Vector) = (0,0,1,0)
        _Light ("Light", Vector) = (0.5,0.5,0,0)
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #pragma multi_compile_local _ CAFE_PHOTO CAFE_THUMBNAIL
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct Vertex
            {
                float4 vertex : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float4 shape : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float4 shape : TEXCOORD1;
                float2 local : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            float4 _ClipRect, _Lens, _Light;
            half4 _Accent;

            Varyings vert(Vertex input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.position = UnityObjectToClipPos(input.vertex);
                o.local = input.vertex.xy;
                o.uv = input.uv;
                o.shape = input.shape;
                o.color = input.color;
                return o;
            }

            half4 photograph(float2 uv)
            {
                // A slow camera move, with a shallower layer for the raised fibres.
                // All coordinates are periodic and stay within the original photo.
                float2 p = (uv - .5) * _Lens.z + .5 + _Lens.xy;
                half depth = tex2D(_MainTex, p).r;
                p -= _Lens.xy * (.105 * smoothstep(.015, .42, depth));
                half4 film = tex2D(_MainTex, p);
                float2 d = (p - _Light.xy) * float2(1, 1.77778);
                half falloff = exp2(-9 * dot(d,d));
                half shine = smoothstep(.065, .6, film.r + .4 * film.g);
                half intensity = falloff * (.53 + .34 * _Lens.w);
                // Only the veins catch a moving highlight. Shadows stay dark.
                film.rgb *= .93 + intensity * half3(.88,.52,.45) + .1 * _Lens.w;
                film.rgb += shine * intensity * half3(.105,.034,.027);
                return film;
            }

            half4 contour(float2 p, float4 shape, half4 ink)
            {
                float2 extent = abs(shape.xy);
                bool tail = p.y < 0 && (p.x < 0 ? shape.x : shape.y) < 0;
                float radius = tail ? 0 : shape.z;
                float2 q = abs(p) - extent + radius;
                float dist = min(max(q.x, q.y), 0) + length(max(q, 0)) - radius;
                // Convert a screen pixel to local units even while the button scales.
                float pixel = max(.001, length(float2(ddx(dist), ddy(dist))));
                float edge = 1.22 * pixel;
                float cover = saturate(.5 - dist / edge);
                if (shape.w > 0)
                {
                    float stroke = max(shape.w, 1.12 * pixel);
                    cover *= saturate(.5 + (dist + stroke) / edge);
                }
                else if (shape.w < 0)
                {
                    float t = saturate(-shape.w);
                    float progress = (p.x / max(extent.x, 1) + 1) * .5;
                    float sweep = smoothstep(progress * .6, progress * .6 + .4, t);
                    float amount = smoothstep(0, .35, t) * (.28 + .72 * sweep);
                    float width = max(3.35, 1.75 * pixel) * amount;
                    float rim = saturate(.5 - (dist - width) / edge);
                    float halo = .22 * amount * saturate(1 - max(dist - width, 0) / 9);
                    halo *= halo / .22;
                    ink.rgb = lerp(ink.rgb, _Accent.rgb, 1 - cover);
                    cover = max(cover, max(rim, halo));
                }
                ink.a *= cover;
                return ink;
            }

            half4 thumbnail(float2 uv, float2 circle)
            {
                // At list size a single pixel may contain several strands of hair.
                // Combine four subpixels, then feather the silhouette in screen space.
                float dist = length(circle) - 1;
                float edge = max(.0001, 1.24 * length(float2(ddx(dist), ddy(dist))));
                float2 u = ddx(uv) * .25;
                float2 v = ddy(uv) * .25;
                half4 c = (tex2D(_MainTex, uv - u - v) + tex2D(_MainTex, uv + u - v) +
                           tex2D(_MainTex, uv - u + v) + tex2D(_MainTex, uv + u + v)) * .25;
                c.a *= saturate(.5 - dist / edge);
                return c;
            }

            half4 frag(Varyings input) : SV_Target
            {
                #ifdef CAFE_PHOTO
                    half4 c = input.color * photograph(input.uv);
                #elif defined(CAFE_THUMBNAIL)
                    half4 c = input.color * thumbnail(input.uv, input.shape.xy);
                #else
                    half4 c = contour(input.uv, input.shape, input.color);
                #endif
                #ifdef UNITY_UI_CLIP_RECT
                    c.a *= UnityGet2DClipping(input.local, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                    clip(c.a - .001);
                #endif
                c.rgb *= c.a;
                return c;
            }
            ENDCG
        }
    }
}
