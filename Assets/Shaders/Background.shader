// ============================================================
//  Background.shader  –  SaveThePrincess
//
//  Used by BackgroundRenderer for the sky gradient layer.
//  Supports per-vertex colour (set on the mesh by CPU code)
//  so the gradient is controlled entirely from C#.
//  Also adds a subtle animated star/noise pattern for night skies.
// ============================================================
Shader "SaveThePrincess/Background"
{
    Properties
    {
        _StarDensity  ("Star Density (0=off)", Range(0, 1))  = 0.0
        _StarBrightness("Star Brightness",    Range(0, 1))  = 0.8
        _NebulaStr    ("Nebula Strength",     Range(0, 1))  = 0.0
        _NebulaColor  ("Nebula Color", Color)               = (0.5,0.1,0.8,1)
        _ScrollSpeed  ("Scroll Speed",        Range(0, 0.5))= 0.05
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Opaque" }
        ZWrite Off
        Cull Off
        Lighting Off

        Pass
        {
            CGPROGRAM
            #pragma vertex   vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float  _StarDensity;
            float  _StarBrightness;
            float  _NebulaStr;
            fixed4 _NebulaColor;
            float  _ScrollSpeed;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv     : TEXCOORD0;
                fixed4 color  : COLOR;     // gradient colour from C# mesh
            };

            struct v2f
            {
                float4 pos  : SV_POSITION;
                float2 uv   : TEXCOORD0;
                fixed4 color: COLOR;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos   = UnityObjectToClipPos(v.vertex);
                o.uv    = v.uv;
                o.color = v.color;
                return o;
            }

            // Cheap hash for star field
            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1f, 311.7f))) * 43758.5453123f);
            }

            // Smooth noise (Perlin-like using bilinear blend of hashes)
            float SmoothNoise(float2 p)
            {
                float2 ip = floor(p);
                float2 fp = frac(p);
                fp = fp * fp * (3.0 - 2.0 * fp); // smoothstep
                return lerp(
                    lerp(Hash(ip),           Hash(ip + float2(1,0)), fp.x),
                    lerp(Hash(ip+float2(0,1)), Hash(ip + float2(1,1)), fp.x),
                    fp.y);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // Base: per-vertex gradient colour
                fixed4 col = i.color;

                // ── Stars ──
                if (_StarDensity > 0.01)
                {
                    // Tile the UV into a dense star grid
                    float2 starUV = i.uv * 80.0 + float2(0, _Time.y * _ScrollSpeed * 0.1);
                    float2 cell   = floor(starUV);
                    float2 local  = frac(starUV);

                    float h  = Hash(cell);
                    float h2 = Hash(cell + 0.1);

                    // Only draw a star if hash > (1 - density)
                    if (h > 1.0 - _StarDensity)
                    {
                        // Star position within cell
                        float2 starPos = float2(Hash(cell + 0.31), Hash(cell + 0.73));
                        float  dist    = length(local - starPos);

                        // Twinkle
                        float twinkle  = 0.6 + 0.4 * sin(_Time.y * (3.0 + h * 5.0) + h2 * 6.28);
                        float starBright = (1.0 - smoothstep(0.0, 0.12, dist)) * _StarBrightness * twinkle;

                        col.rgb += starBright;
                    }
                }

                // ── Nebula clouds ──
                if (_NebulaStr > 0.01)
                {
                    float2 nUV  = i.uv * 3.0 + float2(_Time.y * _ScrollSpeed * 0.05, 0);
                    float  n    = SmoothNoise(nUV)
                                * SmoothNoise(nUV * 2.5 + 0.3)
                                * SmoothNoise(nUV * 5.0 + 0.7);
                    n           = n * n * 4.0;
                    col.rgb    += _NebulaColor.rgb * n * _NebulaStr;
                }

                return saturate(col);
            }
            ENDCG
        }
    }

    Fallback "Sprites/Default"
}
