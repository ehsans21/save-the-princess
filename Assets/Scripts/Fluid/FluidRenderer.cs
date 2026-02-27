using UnityEngine;
using System.Collections.Generic;
using SaveThePrincess;

namespace SaveThePrincess
{
    // ============================================================
    //  FluidRenderer  –  draws fluid cells as dynamic meshes.
    //
    //  For each FluidType that is present in the grid, a single
    //  combined mesh is built every frame from all cells containing
    //  that type.  The top edge of each cell-quad is raised by the
    //  fluid amount (0..1) to fill the cell proportionally.
    //  A wave offset is added to the top verts using time-based
    //  sine for a lively animated surface.
    //
    //  Materials use the Fluid.shader (or a built-in fallback).
    //
    //  All drawing is done in a single draw call per fluid type
    //  (one MeshRenderer per type) for performance.
    // ============================================================
    public class FluidRenderer : MonoBehaviour
    {
        // ----------------------------------------------------------
        //  Per-fluid-type render data
        // ----------------------------------------------------------
        private class FluidRenderLayer
        {
            public FluidType     Type;
            public GameObject    GO;
            public MeshFilter    MF;
            public MeshRenderer  MR;
            public Material      Mat;
            public Mesh          Mesh;

            // Vertex/triangle lists reused every frame
            public List<Vector3> Verts  = new List<Vector3>(512);
            public List<Vector2> UVs    = new List<Vector2>(512);
            public List<Color>   Colors = new List<Color>(512);
            public List<int>     Tris   = new List<int>(1024);
        }

        // ----------------------------------------------------------
        //  State
        // ----------------------------------------------------------
        private FluidRenderLayer[] _layers;
        private GridCell[,]        _grid;
        private FluidSimulator     _sim;
        private LevelData          _levelData;

        private float _waveTime;
        private const float WAVE_FREQ      = 2.5f;   // wave speed (Hz)
        private const float WAVE_AMP       = 0.018f; // wave height (world units)
        private const float WAVE_CELL_FREQ = 1.8f;   // spatial wave frequency

        // ----------------------------------------------------------
        //  Initialise
        // ----------------------------------------------------------
        public void InitLevel(LevelData data, GridCell[,] grid, FluidSimulator sim)
        {
            Reset();

            _levelData = data;
            _grid      = grid;
            _sim       = sim;

            // Create one render layer per fluid type
            FluidType[] types = { FluidType.Water, FluidType.Lava,
                                   FluidType.Oil,   FluidType.Acid, FluidType.Mixed };
            _layers = new FluidRenderLayer[types.Length];

            for (int i = 0; i < types.Length; i++)
                _layers[i] = CreateLayer(types[i]);
        }

        public void Reset()
        {
            if (_layers == null) return;
            foreach (var layer in _layers)
            {
                if (layer?.GO != null) Destroy(layer.GO);
                if (layer?.Mat != null) Destroy(layer.Mat);
            }
            _layers = null;
            _grid   = null;
        }

        // ----------------------------------------------------------
        //  Unity Update – rebuild meshes each frame
        // ----------------------------------------------------------
        private void Update()
        {
            if (_grid == null || _layers == null) return;

            _waveTime += Time.deltaTime;

            foreach (var layer in _layers)
                RebuildLayer(layer);
        }

        // ----------------------------------------------------------
        //  Rebuild the mesh for one fluid type
        // ----------------------------------------------------------
        private void RebuildLayer(FluidRenderLayer layer)
        {
            layer.Verts.Clear();
            layer.UVs.Clear();
            layer.Colors.Clear();
            layer.Tris.Clear();

            int w = _levelData.gridWidth;
            int h = _levelData.gridHeight;
            float cs = LevelManager.CELL_SIZE;

            // Grid origin offset (grid is centred at world origin)
            float ox = -w * cs * 0.5f;
            float oy = -h * cs * 0.5f;

            for (int x = 0; x < w; x++)
            {
                for (int y = 0; y < h; y++)
                {
                    GridCell cell = _grid[x, y];
                    if (cell.fluidType != layer.Type) continue;
                    if (cell.fluidAmount < 0.005f)    continue;

                    float amount = Mathf.Clamp01(cell.fluidAmount);

                    // Cell world-space corners
                    float left   = ox + x  * cs;
                    float right  = ox + (x + 1) * cs;
                    float bottom = oy + y  * cs;
                    float top    = oy + y  * cs + cs * amount; // fill proportional to amount

                    // Wave offset on top edge verts
                    float waveL = Mathf.Sin(_waveTime * WAVE_FREQ * Mathf.PI * 2f
                                            + x * WAVE_CELL_FREQ) * WAVE_AMP;
                    float waveR = Mathf.Sin(_waveTime * WAVE_FREQ * Mathf.PI * 2f
                                            + (x+1) * WAVE_CELL_FREQ + 0.9f) * WAVE_AMP;

                    // Only add wave if not at top of cell (to avoid poking above solid bricks)
                    if (amount >= 0.98f) { waveL = 0f; waveR = 0f; }

                    // Alpha fades with low fill (surface tension look)
                    float alpha = Mathf.Lerp(0.5f, 0.9f, amount);
                    Color col   = FluidColors.GetColor(layer.Type);
                    col.a = alpha;

                    // Emissive tint for lava (simulate glow)
                    Color emissive = FluidColors.GetEmissive(layer.Type);
                    Color finalCol = col + emissive * 0.25f;

                    int vi = layer.Verts.Count;

                    // Bottom-left, bottom-right, top-right (with wave), top-left (with wave)
                    layer.Verts.Add(new Vector3(left,  bottom,          0.05f));
                    layer.Verts.Add(new Vector3(right, bottom,          0.05f));
                    layer.Verts.Add(new Vector3(right, top + waveR,     0.05f));
                    layer.Verts.Add(new Vector3(left,  top + waveL,     0.05f));

                    // UV – horizontal normalised by world position, vertical by fill
                    layer.UVs.Add(new Vector2(x / (float)w,       0f     ));
                    layer.UVs.Add(new Vector2((x+1) / (float)w,   0f     ));
                    layer.UVs.Add(new Vector2((x+1) / (float)w,   amount ));
                    layer.UVs.Add(new Vector2(x / (float)w,       amount ));

                    layer.Colors.Add(finalCol);
                    layer.Colors.Add(finalCol);
                    layer.Colors.Add(finalCol);
                    layer.Colors.Add(finalCol);

                    // Two triangles
                    layer.Tris.Add(vi);     layer.Tris.Add(vi+1); layer.Tris.Add(vi+2);
                    layer.Tris.Add(vi);     layer.Tris.Add(vi+2); layer.Tris.Add(vi+3);
                }
            }

            // Apply to mesh
            if (layer.Verts.Count == 0)
            {
                layer.Mesh.Clear();
                return;
            }

            layer.Mesh.Clear();
            layer.Mesh.SetVertices(layer.Verts);
            layer.Mesh.SetUVs(0, layer.UVs);
            layer.Mesh.SetColors(layer.Colors);
            layer.Mesh.SetTriangles(layer.Tris, 0);
            layer.Mesh.RecalculateNormals();
        }

        // ----------------------------------------------------------
        //  Create a render layer
        // ----------------------------------------------------------
        private FluidRenderLayer CreateLayer(FluidType type)
        {
            var layer = new FluidRenderLayer { Type = type };

            layer.GO = new GameObject($"FluidLayer_{type}");
            layer.GO.transform.SetParent(transform);
            layer.GO.transform.localPosition = Vector3.zero;

            layer.MF   = layer.GO.AddComponent<MeshFilter>();
            layer.MR   = layer.GO.AddComponent<MeshRenderer>();
            layer.Mesh = new Mesh { name = $"FluidMesh_{type}" };
            layer.Mesh.MarkDynamic();
            layer.MF.mesh = layer.Mesh;

            layer.Mat = CreateFluidMaterial(type);
            layer.MR.material = layer.Mat;

            // Sorting layer: render above background, behind UI
            layer.MR.sortingOrder = 5;

            return layer;
        }

        // ----------------------------------------------------------
        //  Material setup
        // ----------------------------------------------------------
        private Material CreateFluidMaterial(FluidType type)
        {
            // Try to load the custom Fluid shader; fall back to Sprites/Default
            Shader sh = Shader.Find("SaveThePrincess/Fluid");
            if (sh == null) sh = Shader.Find("Sprites/Default");

            Material mat = new Material(sh);
            mat.color = FluidColors.GetColor(type);

            // Transparency
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite",   0);
            mat.renderQueue = 3000; // transparent queue

            // Per-type shader properties
            switch (type)
            {
                case FluidType.Lava:
                    mat.SetFloat("_WaveAmp",   0.025f);
                    mat.SetFloat("_GlowStr",   1.5f);
                    mat.SetColor("_GlowColor", new Color(1f, 0.4f, 0f, 1f));
                    break;
                case FluidType.Oil:
                    mat.SetFloat("_WaveAmp", 0.01f);
                    break;
                case FluidType.Acid:
                    mat.SetFloat("_BubbleStr", 0.8f);
                    mat.SetFloat("_GlowStr",   0.5f);
                    mat.SetColor("_GlowColor", new Color(0f, 1f, 0f, 1f));
                    break;
            }

            return mat;
        }
    }
}
