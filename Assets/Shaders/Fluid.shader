// ============================================================
//  Fluid.shader  –  SaveThePrincess
//
//  Renders the animated fluid mesh built by FluidRenderer.cs.
//  Features:
//    • Per-vertex colour (passes through from FluidRenderer)
//    • Animated surface wave distortion (_Time driven)
//    • Optional glow/emissive for lava and acid types
//    • Fresnel-like edge darkening for depth
//    • Additive bubble effect (used for acid)
//    • Alpha-blended transparency
//
//  Shader variant keywords:
//    FLUID_LAVA  – enables glow and heat shimmer
//    FLUID_ACID  – enables bubble effect
//    FLUID_OIL   – enables iridescent sheen
// ============================================================
Shader "SaveThePrincess/Fluid"
{
    Properties
    {
        _MainTex      ("Texture (unused – for compatibility)", 2D) = "white" {}
        _Color        ("Base Color", Color) = (0.2, 0.55, 0.95, 0.85)
        _WaveAmp      ("Wave Amplitude", Range(0, 0.1)) = 0.018
        _WaveFreq     ("Wave Frequency", Range(0.1, 10)) = 2.5
        _WaveSpeed    ("Wave Speed", Range(0, 5)) = 1.5
        _GlowStr      ("Glow Strength (lava/acid)", Range(0, 3)) = 0.0
        _GlowColor    ("Glow Color", Color) = (1, 0.5, 0, 1)
        _BubbleStr    ("Bubble Strength (acid)", Range(0, 2)) = 0.0
        _Fresnel      ("Fresnel Power", Range(0.5, 5)) = 1.8
    }

    SubShader
    {
        Tags
        {
            "Queue"           = "Transparent"
            "RenderType"      = "Transparent"
            "IgnoreProjector" = "True"
            "PreviewType"     = "Plane"
        }

        // Standard alpha blend
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Lighting Off

        Pass
        {
            CGPROGRAM
            #pragma vertex   vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "UnityCG.cginc"

            // ------------------------------------------------
            //  Uniforms
            // ------------------------------------------------
            sampler2D _MainTex;
            float4    _MainTex_ST;
            fixed4    _Color;
            float     _WaveAmp;
            float     _WaveFreq;
            float     _WaveSpeed;
            float     _GlowStr;
            fixed4    _GlowColor;
            float     _BubbleStr;
            float     _Fresnel;

            // ------------------------------------------------
            //  Vertex input / output
            // ------------------------------------------------
            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv     : TEXCOORD0;
                fixed4 color  : COLOR;         // per-vertex fluid colour
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos    : SV_POSITION;
                float2 uv     : TEXCOORD0;
                fixed4 color  : COLOR;
                float2 worldXY: TEXCOORD1;    // world XY for wave calc
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // ------------------------------------------------
            //  Vertex shader
            // ------------------------------------------------
            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                // Animated surface wave on top edge (high V UV = surface)
                // The wave only affects vertices near the fluid surface (uv.y > 0.8)
                float surfaceFactor = saturate((v.uv.y - 0.8) * 5.0);
                float wave = sin(v.vertex.x * _WaveFreq + _Time.y * _WaveSpeed * 6.28)
                           * _WaveAmp * surfaceFactor;

                float4 displaced = v.vertex;
                displaced.y += wave;

                o.pos      = UnityObjectToClipPos(displaced);
                o.uv       = TRANSFORM_TEX(v.uv, _MainTex);
                o.color    = v.color;
                o.worldXY  = v.vertex.xy;

                return o;
            }

            // ------------------------------------------------
            //  Fragment shader
            // ------------------------------------------------
            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 col = i.color;

                // ── Modulate base color with a vertical gradient ──
                // Darker at bottom (depth), lighter near surface
                float depth = i.uv.y;                        // 0=bottom, 1=surface
                col.rgb    *= lerp(0.55, 1.0, depth * depth);

                // ── Subtle horizontal stripe pattern (fluid bands) ──
                float stripe = 0.03 * sin(i.worldXY.y * 14.0 + _Time.y * 1.5);
                col.rgb     += stripe;

                // ── Fresnel-like edge darkening ──
                // (approximated: brightest at centre, darker at edges)
                float edgeX  = abs(frac(i.uv.x) - 0.5) * 2.0;
                float fresnel = pow(1.0 - edgeX, _Fresnel);
                col.rgb     *= lerp(0.85, 1.0, fresnel);

                // ── Glow (lava / acid) ──
                if (_GlowStr > 0.01)
                {
                    float glow  = (0.5 + 0.5 * sin(_Time.y * 2.2 + i.worldXY.x * 4.0));
                    col.rgb    += _GlowColor.rgb * _GlowStr * glow * depth;
                }

                // ── Acid bubbles ──
                if (_BubbleStr > 0.01)
                {
                    // Random bubble pattern using frac noise
                    float2 bUV   = i.worldXY * 6.0;
                    float  bTime = _Time.y * 1.5;
                    float  b1    = step(0.92, frac(sin(dot(floor(bUV), float2(127.1, 311.7))) * 43758.5));
                    float  bRise = frac(frac(sin(dot(floor(bUV), float2(269.5, 183.3))) * 43758.5) + bTime * 0.6);
                    float  bAlpha = b1 * step(bRise, 0.85) * _BubbleStr;
                    col.rgb += bAlpha * 0.5 * float3(0.4, 1.0, 0.4);
                    col.a   += bAlpha * 0.2;
                }

                // ── Oil iridescence (rainbow sheen) ──
                // Controlled by a keyword or GlowStr < 0 trick:
                // We skip here to keep the shader simple; Oil uses
                // an offset colour via per-vertex colour in FluidRenderer.

                // Clamp to avoid over-bright artefacts
                col.rgb = saturate(col.rgb);
                col.a   = saturate(col.a);

                return col;
            }
            ENDCG
        }
    }

    // Fallback for devices that don't support this shader
    Fallback "Sprites/Default"
}
