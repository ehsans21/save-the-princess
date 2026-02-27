using UnityEngine;
using SaveThePrincess;

namespace SaveThePrincess
{
    // ============================================================
    //  BackgroundRenderer  –  draws a parallax scrolling background
    //  for each world entirely in code (no external textures).
    //
    //  Each world has:
    //    • A gradient sky (2–3 colour stops)
    //    • A midground layer (simple geometric shapes)
    //    • A foreground layer (darker, moves faster)
    //
    //  All layers are MeshRenderer quads with vertex colours.
    //  The parallax scroll is a continuous upward drift to convey
    //  that fluid is "alive" even before the level starts.
    // ============================================================
    public class BackgroundRenderer : MonoBehaviour
    {
        // ----------------------------------------------------------
        //  State
        // ----------------------------------------------------------
        private int          _currentWorld = -1;
        private GameObject   _bgRoot;
        private float        _scrollY;

        // Parallax layer GameObjects
        private MeshRenderer _skyLayer;
        private GameObject   _midRoot;
        private GameObject   _foreRoot;

        // World colour palettes  [sky-top, sky-bottom, mid-colour, fore-colour]
        private static readonly Color[][] WORLD_PALETTES = {
            // World 1 – Water
            new[] { new Color(0.08f, 0.18f, 0.45f), new Color(0.20f, 0.40f, 0.70f),
                    new Color(0.15f, 0.35f, 0.60f), new Color(0.05f, 0.20f, 0.40f) },
            // World 2 – Lava
            new[] { new Color(0.25f, 0.05f, 0.02f), new Color(0.55f, 0.18f, 0.05f),
                    new Color(0.40f, 0.12f, 0.03f), new Color(0.18f, 0.04f, 0.01f) },
            // World 3 – Oil
            new[] { new Color(0.05f, 0.05f, 0.08f), new Color(0.12f, 0.10f, 0.15f),
                    new Color(0.09f, 0.08f, 0.12f), new Color(0.03f, 0.03f, 0.05f) },
            // World 4 – Acid
            new[] { new Color(0.04f, 0.15f, 0.04f), new Color(0.10f, 0.30f, 0.10f),
                    new Color(0.06f, 0.22f, 0.06f), new Color(0.02f, 0.10f, 0.02f) },
            // World 5 – Mixed
            new[] { new Color(0.18f, 0.04f, 0.22f), new Color(0.06f, 0.12f, 0.28f),
                    new Color(0.14f, 0.08f, 0.22f), new Color(0.08f, 0.03f, 0.12f) },
        };

        // ----------------------------------------------------------
        //  Public API
        // ----------------------------------------------------------
        public void SetWorld(int world)
        {
            if (_currentWorld == world) return;
            _currentWorld = world;
            Rebuild(world);
        }

        // ----------------------------------------------------------
        //  Unity Update – scroll midground & foreground
        // ----------------------------------------------------------
        private void Update()
        {
            _scrollY += Time.deltaTime * 0.12f;  // slow upward drift

            if (_midRoot != null)
                _midRoot.transform.localPosition =
                    new Vector3(0, Mathf.Repeat(_scrollY * 0.5f, 4f) - 2f, 0.5f);

            if (_foreRoot != null)
                _foreRoot.transform.localPosition =
                    new Vector3(0, Mathf.Repeat(_scrollY * 1.2f, 4f) - 2f, 0.8f);
        }

        // ----------------------------------------------------------
        //  Rebuild background for the given world
        // ----------------------------------------------------------
        private void Rebuild(int world)
        {
            if (_bgRoot != null) Destroy(_bgRoot);
            _bgRoot = new GameObject("Background");
            _bgRoot.transform.SetParent(transform);
            _bgRoot.transform.localPosition = new Vector3(0, 0, 1f); // behind grid

            // Clamp world to palette range
            int pi = Mathf.Clamp(world - 1, 0, WORLD_PALETTES.Length - 1);
            Color[] pal = WORLD_PALETTES[pi];

            // Sky gradient quad
            BuildSkyGradient(_bgRoot.transform, pal[0], pal[1]);

            // Mid and foreground geometry layers
            _midRoot  = BuildGeometryLayer(_bgRoot.transform, pal[2], 8, world, 0.5f);
            _foreRoot = BuildGeometryLayer(_bgRoot.transform, pal[3], 5, world, 1.0f);

            _midRoot.transform.localPosition  = new Vector3(0, 0, 0.5f);
            _foreRoot.transform.localPosition = new Vector3(0, 0, 0.8f);
        }

        // ----------------------------------------------------------
        //  Sky gradient: a single large quad with per-vertex colour
        // ----------------------------------------------------------
        private void BuildSkyGradient(Transform parent, Color topCol, Color botCol)
        {
            float W = 20f, H = 30f;

            GameObject go = new GameObject("Sky");
            go.transform.SetParent(parent);
            go.transform.localPosition = new Vector3(0, 0, 1f);

            MeshFilter mf = go.AddComponent<MeshFilter>();
            MeshRenderer mr = go.AddComponent<MeshRenderer>();

            Vector3[] v = {
                new(-W, -H, 0), new(W, -H, 0),
                new( W,  H, 0), new(-W,  H, 0)
            };
            Color[] c = { botCol, botCol, topCol, topCol };
            int[]   t = { 0, 1, 2, 0, 2, 3 };
            Vector2[] u = { new(0,0), new(1,0), new(1,1), new(0,1) };

            Mesh mesh = new Mesh { vertices=v, colors=c, uv=u, triangles=t };
            mesh.RecalculateNormals();
            mf.mesh = mesh;

            Material mat = new Material(Shader.Find("Sprites/Default"));
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
            mr.material = mat;
            mr.sortingOrder = -10;
        }

        // ----------------------------------------------------------
        //  Geometry layer: world-specific shapes
        // ----------------------------------------------------------
        private GameObject BuildGeometryLayer(Transform parent, Color col,
                                               int count, int world, float zLayer)
        {
            GameObject root = new GameObject("GeoLayer");
            root.transform.SetParent(parent);

            var rng = new System.Random(world * 100 + (int)(zLayer * 10));

            for (int i = 0; i < count; i++)
            {
                float x  = (float)(rng.NextDouble() * 10.0 - 5.0);
                float y  = (float)(rng.NextDouble() * 8.0  - 4.0);
                float sz = (float)(rng.NextDouble() * 0.4  + 0.1);

                GameObject shape = BuildWorldShape(root.transform, world, col, sz, rng);
                shape.transform.localPosition = new Vector3(x, y, 0f);
            }

            return root;
        }

        private GameObject BuildWorldShape(Transform parent, int world, Color col,
                                            float size, System.Random rng)
        {
            GameObject go = new GameObject("Shape");
            go.transform.SetParent(parent);

            MeshFilter   mf = go.AddComponent<MeshFilter>();
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sortingOrder = -9;

            Mesh mesh;
            switch (world)
            {
                case 1: mesh = BuildDroplet(size); break;      // Water: teardrops
                case 2: mesh = BuildHexagon(size); break;      // Lava: hexagonal stones
                case 3: mesh = BuildOilBlob(size, rng); break; // Oil: irregular blobs
                case 4: mesh = BuildBubble(size); break;       // Acid: bubbles
                default: mesh = BuildStar(size); break;        // Mixed: stars
            }
            mf.mesh = mesh;

            // Slightly transparent
            Color c = col;
            c.a = 0.35f;
            Material mat = new Material(Shader.Find("Sprites/Default"));
            mat.color = c;
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mr.material = mat;

            return go;
        }

        // ----------------------------------------------------------
        //  Shape meshes
        // ----------------------------------------------------------

        private Mesh BuildDroplet(float s)
        {
            // Teardrop: circle top + pointed bottom
            int segs = 12;
            var verts = new System.Collections.Generic.List<Vector3>();
            var tris  = new System.Collections.Generic.List<int>();

            verts.Add(new Vector3(0, s * 1.2f, 0));  // centre-top

            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                float y = Mathf.Sin(a) * s;
                float x = Mathf.Cos(a) * s * (1f + y / s * 0.3f);
                verts.Add(new Vector3(x, y, 0));
            }

            verts.Add(new Vector3(0, -s * 1.5f, 0));  // bottom point

            // Fan tris from centre
            for (int i = 1; i <= segs; i++)
            {
                tris.Add(0); tris.Add(i); tris.Add(i < segs ? i+1 : 1);
            }
            // Triangle to bottom point
            for (int i = 1; i <= segs; i++)
            {
                tris.Add(verts.Count - 1); tris.Add(i < segs ? i+1 : 1); tris.Add(i);
            }

            Mesh m = new Mesh { vertices=verts.ToArray(), triangles=tris.ToArray() };
            m.RecalculateNormals();
            Vector2[] uv = new Vector2[verts.Count];
            for (int i = 0; i < uv.Length; i++)
                uv[i] = new Vector2(verts[i].x/s*0.5f+0.5f, verts[i].y/s*0.5f+0.5f);
            m.uv = uv;
            return m;
        }

        private Mesh BuildHexagon(float s)
        {
            var v = new Vector3[7];
            v[0] = Vector3.zero;
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f + Mathf.PI / 6f;
                v[i+1] = new Vector3(Mathf.Cos(a)*s, Mathf.Sin(a)*s, 0);
            }
            int[] t = { 0,1,2, 0,2,3, 0,3,4, 0,4,5, 0,5,6, 0,6,1 };
            Vector2[] u = new Vector2[7];
            for (int i = 0; i < 7; i++) u[i] = new Vector2(v[i].x/s*0.5f+0.5f, v[i].y/s*0.5f+0.5f);
            Mesh m = new Mesh { vertices=v, uv=u, triangles=t };
            m.RecalculateNormals();
            return m;
        }

        private Mesh BuildOilBlob(float s, System.Random rng)
        {
            int segs = 10;
            var v = new Vector3[segs + 1];
            v[0] = Vector3.zero;
            for (int i = 0; i < segs; i++)
            {
                float a = i / (float)segs * Mathf.PI * 2f;
                float r = s * (float)(0.7 + rng.NextDouble() * 0.6);
                v[i+1] = new Vector3(Mathf.Cos(a)*r, Mathf.Sin(a)*r, 0);
            }
            var t = new System.Collections.Generic.List<int>();
            for (int i = 1; i <= segs; i++) { t.Add(0); t.Add(i); t.Add(i < segs ? i+1 : 1); }
            Vector2[] u = new Vector2[v.Length];
            for (int i = 0; i < u.Length; i++) u[i] = new Vector2(v[i].x/s*0.5f+0.5f, v[i].y/s*0.5f+0.5f);
            Mesh m = new Mesh { vertices=v, uv=u, triangles=t.ToArray() };
            m.RecalculateNormals();
            return m;
        }

        private Mesh BuildBubble(float s)
        {
            return BuildHexagon(s); // reuse hexagon for bubbles; shader would make it round
        }

        private Mesh BuildStar(float s)
        {
            int points = 5;
            var v = new Vector3[points * 2 + 1];
            v[0]  = Vector3.zero;
            for (int i = 0; i < points * 2; i++)
            {
                float a  = i / (float)(points * 2) * Mathf.PI * 2f - Mathf.PI / 2f;
                float r  = (i % 2 == 0) ? s : s * 0.4f;
                v[i + 1] = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f);
            }
            var t = new System.Collections.Generic.List<int>();
            for (int i = 1; i <= points * 2; i++)
            {
                t.Add(0); t.Add(i); t.Add(i < points * 2 ? i + 1 : 1);
            }
            Vector2[] u = new Vector2[v.Length];
            for (int i = 0; i < u.Length; i++) u[i] = new Vector2(v[i].x/s*0.5f+0.5f, v[i].y/s*0.5f+0.5f);
            Mesh m = new Mesh { vertices=v, uv=u, triangles=t.ToArray() };
            m.RecalculateNormals();
            return m;
        }
    }
}
