// ============================================================
//  Brick.shader  –  SaveThePrincess
//
//  Renders brick GameObjects with procedural texture patterns.
//  Each brick type has a distinct visual:
//    Normal    – sandstone cross-hatch lines
//    Strong    – dark stone with mortar lines
//    Metal     – metallic grid with specular
//    Explosive – red pulsing glow with hazard stripes
//    Glass     – semi-transparent with refraction-like shimmer
//    Redirect  – green with animated directional arrow
//
//  The _BrickType integer property drives the procedural pattern.
//  All drawing is purely mathematical (no textures needed).
// ============================================================
Shader "SaveThePrincess/Brick"
{
    Properties
    {
        _Color       ("Base Color",  Color) = (0.85, 0.68, 0.45, 1)
        _BrickType   ("Brick Type (0-5)", Int) = 0
        _CrackAlpha  ("Crack Alpha", Range(0,1)) = 0
        _ArrowDir    ("Arrow Direction (0=R,1=D,2=L,3=U)", Range(0,3)) = 0
        _PulseSpeed  ("Pulse Speed", Range(0, 5)) = 0
    }

    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }

        // Glass bricks need alpha blend; use a single pass with AlphaToMask
        // (A second transparent sub-shader is activated via material.renderQueue in code)
        ZWrite On
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Back
        Lighting Off

        Pass
        {
            CGPROGRAM
            #pragma vertex   vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            // ------------------------------------------------
            //  Properties
            // ------------------------------------------------
            fixed4 _Color;
            int    _BrickType;
            float  _CrackAlpha;
            float  _ArrowDir;
            float  _PulseSpeed;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv     : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv  : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv  = v.uv;
                return o;
            }

            // ------------------------------------------------
            //  Helpers
            // ------------------------------------------------

            // Grid lines: returns 1 near grid lines
            float GridLine(float2 uv, float freq, float width)
            {
                float2 g = frac(uv * freq);
                float2 d = min(g, 1.0 - g);
                return 1.0 - smoothstep(0.0, width, min(d.x, d.y));
            }

            // Diagonal stripes (hazard pattern)
            float HazardStripes(float2 uv, float freq)
            {
                return step(0.5, frac((uv.x + uv.y) * freq));
            }

            // Simple arrow: returns 1 inside the arrow shape
            float Arrow(float2 uv, float dir)
            {
                // Rotate UV so direction faces the right way
                float2 p = uv - 0.5;
                float s = sin(dir * 1.5708); // 0=0°,1=90°,2=180°,3=270°
                float c = cos(dir * 1.5708);
                float2 rp = float2(c*p.x - s*p.y, s*p.x + c*p.y);

                // Arrow pointing right in local space
                float shaft = step(abs(rp.y), 0.08) * step(-0.25, rp.x) * step(rp.x, 0.1);
                float head  = step(abs(rp.y), lerp(0.22, 0.0, (rp.x - 0.1) / 0.15))
                            * step(0.1, rp.x) * step(rp.x, 0.25);
                return shaft + head;
            }

            // Crack pattern using UV frac noise
            float CrackPattern(float2 uv)
            {
                float2 nuv = uv * 3.7;
                float  n   = frac(sin(dot(floor(nuv), float2(127.1, 311.7))) * 43758.5);
                return step(0.7, n) * 0.8;
            }

            // ------------------------------------------------
            //  Fragment shader
            // ------------------------------------------------
            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv  = i.uv;
                fixed4 col = _Color;

                // ── Type 0: Normal brick (sandstone crosshatch) ──
                if (_BrickType == 0)
                {
                    float lines = GridLine(uv, 4.0, 0.035);
                    col.rgb -= lines * 0.18;
                    // Slight grunge noise
                    float grunge = frac(sin(dot(floor(uv*8), float2(17.5,43.2)))*5423.1) * 0.08;
                    col.rgb -= grunge;
                }

                // ── Type 1: Strong brick (dark mortar) ──
                if (_BrickType == 1)
                {
                    float mortar = GridLine(uv, 2.5, 0.06);
                    col.rgb -= mortar * 0.30;
                    col.rgb  = saturate(col.rgb * 0.9);
                }

                // ── Type 2: Metal brick (reflective grid) ──
                if (_BrickType == 2)
                {
                    float grid = GridLine(uv, 6.0, 0.02);
                    col.rgb   -= grid * 0.15;
                    // Specular highlight
                    float spec = pow(max(0, 1.0 - length(uv - float2(0.35,0.7)) * 2.5), 3.0);
                    col.rgb   += spec * 0.45;
                    // Metallic anisotropic sheen
                    float sheen = 0.03 * sin(uv.x * 30.0 + uv.y * 5.0);
                    col.rgb    += sheen;
                }

                // ── Type 3: Explosive brick (hazard stripes + pulse) ──
                if (_BrickType == 3)
                {
                    float stripe = HazardStripes(uv, 4.0);
                    col.rgb = lerp(fixed3(0.9,0.2,0.05), fixed3(0.1,0.05,0.02), stripe);
                    // Pulsing glow
                    float pulse = 0.5 + 0.5 * sin(_Time.y * _PulseSpeed * 6.28);
                    col.rgb    += float3(0.3, 0.05, 0.0) * pulse;
                }

                // ── Type 4: Glass brick (transparent shimmer) ──
                if (_BrickType == 4)
                {
                    col.a  = 0.35;
                    // Iridescent shimmer
                    float2 shimUV  = uv + float2(_Time.y * 0.2, 0);
                    float  shimmer = 0.15 * sin(shimUV.x * 15.0 + shimUV.y * 9.0);
                    col.rgb = fixed3(0.70 + shimmer, 0.88 + shimmer * 0.5, 1.0);
                    // Edge highlight
                    float edge = GridLine(uv, 1.0, 0.06);
                    col.rgb   += edge * 0.25;
                }

                // ── Type 5: Redirect brick (green + arrow) ──
                if (_BrickType == 5)
                {
                    col.rgb = fixed3(0.20, 0.65, 0.35);
                    // Arrow overlay
                    float arrowMask = Arrow(uv, _ArrowDir);
                    col.rgb = lerp(col.rgb, fixed3(1, 1, 1), arrowMask * 0.8);
                    // Animated arrow pulse
                    float pulse = 0.5 + 0.5 * sin(_Time.y * 4.0);
                    col.rgb    += arrowMask * fixed3(0.1,0.3,0.1) * pulse;
                }

                // ── Crack overlay (shared by all types) ──
                if (_CrackAlpha > 0.01)
                {
                    float crack = CrackPattern(uv);
                    col.rgb = lerp(col.rgb, fixed3(0.1,0.08,0.06), crack * _CrackAlpha);
                }

                return saturate(col);
            }
            ENDCG
        }
    }

    Fallback "Sprites/Default"
}
