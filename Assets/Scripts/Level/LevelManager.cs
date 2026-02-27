using UnityEngine;
using System.Collections;
using SaveThePrincess;

namespace SaveThePrincess
{
    // ============================================================
    //  LevelManager  –  central authority for a running level.
    //  Responsibilities:
    //    • Build the GridCell[,] from LevelData
    //    • Coordinate BrickManager, FluidSimulator, PrincessController
    //    • Monitor win/lose conditions
    //    • Provide the coordinate conversion API (cell ↔ world)
    // ============================================================
    public class LevelManager : MonoBehaviour
    {
        // ----------------------------------------------------------
        //  World-space size of one grid cell (used throughout project)
        // ----------------------------------------------------------
        public const float CELL_SIZE = 0.7f;

        // ----------------------------------------------------------
        //  Inspector references
        // ----------------------------------------------------------
        [Header("Subsystem References")]
        public FluidSimulator   FluidSimulator;
        public BrickManager     BrickManager;
        public FluidRenderer    FluidRenderer;
        public PrincessController Princess;
        public ParticlePool     ParticlePool;
        public BackgroundRenderer Background;

        // ----------------------------------------------------------
        //  Runtime state
        // ----------------------------------------------------------
        public LevelData   CurrentLevelData { get; private set; }
        public GridCell[,] Grid             { get; private set; }
        public bool        IsLevelActive     { get; private set; }

        // Princess platform GO
        private GameObject _platformGO;

        // Drain indicator GOs
        private GameObject[] _drainGOs;

        // ----------------------------------------------------------
        //  Load a level
        // ----------------------------------------------------------
        public void LoadLevel(int world, int level)
        {
            // Tear down previous level
            UnloadCurrentLevel();

            // Fetch level data
            CurrentLevelData = LevelLoader.GetLevel(world, level);
            if (CurrentLevelData == null)
            {
                Debug.LogError($"[LevelManager] Level {world}-{level} not found! Falling back to generated.");
                CurrentLevelData = LevelGenerator.GenerateLevel(level, world);
            }

            // Build grid
            int w = CurrentLevelData.gridWidth;
            int h = CurrentLevelData.gridHeight;
            Grid = new GridCell[w, h];
            for (int x = 0; x < w; x++)
                for (int y = 0; y < h; y++)
                    Grid[x, y] = new GridCell();

            // Apply cell data
            if (CurrentLevelData.cells != null)
            {
                foreach (CellData cd in CurrentLevelData.cells)
                {
                    if (cd.x < 0 || cd.x >= w || cd.y < 0 || cd.y >= h) continue;
                    GridCell cell    = Grid[cd.x, cd.y];
                    cell.brickType   = cd.brickType;
                    cell.brickHealth = cd.health > 0 ? cd.health : DefaultHealth(cd.brickType);
                    cell.redirectDir = cd.redirectDir;
                    cell.isSolid     = cd.brickType != BrickType.None;
                }
            }

            // Mark drain cells
            if (CurrentLevelData.drains != null)
            {
                foreach (DrainData dd in CurrentLevelData.drains)
                {
                    if (dd.x < 0 || dd.x >= w || dd.y < 0 || dd.y >= h) continue;
                    Grid[dd.x, dd.y].isDrain = true;
                }
            }

            // Mark princess cell
            if (CurrentLevelData.princess != null)
            {
                int px = CurrentLevelData.princess.x;
                int py = CurrentLevelData.princess.y;
                if (px >= 0 && px < w && py >= 0 && py < h)
                    Grid[px, py].isPrincess = true;
            }

            // Position camera to centre the grid
            CentreCamera(w, h);

            // Set up subsystems
            BrickManager?.InitLevel(CurrentLevelData, Grid);
            FluidSimulator?.InitLevel(CurrentLevelData, Grid);
            FluidRenderer?.InitLevel(CurrentLevelData, Grid, FluidSimulator);

            // Subscribe to fluid events
            if (FluidSimulator != null)
            {
                FluidSimulator.OnAllFluidDrained     = OnAllFluidDrained;
                FluidSimulator.OnFluidReachedPrincess = OnFluidReachedPrincess;
            }

            // Spawn princess at her cell
            PlacePrincess();

            // Spawn drain visuals
            SpawnDrainVisuals();

            // Spawn platform under princess
            SpawnPlatform();

            IsLevelActive = true;
            Debug.Log($"[LevelManager] Loaded level {world}-{level} ({w}×{h}).");
        }

        // ----------------------------------------------------------
        //  Unload
        // ----------------------------------------------------------
        private void UnloadCurrentLevel()
        {
            IsLevelActive = false;

            FluidSimulator?.Reset();
            BrickManager?.Reset();
            FluidRenderer?.Reset();

            if (_platformGO != null) { Destroy(_platformGO); _platformGO = null; }
            if (_drainGOs   != null) { foreach (var g in _drainGOs) Destroy(g); _drainGOs = null; }

            Grid = null;
            CurrentLevelData = null;
        }

        // ----------------------------------------------------------
        //  Event handlers from FluidSimulator
        // ----------------------------------------------------------
        private void OnAllFluidDrained()
        {
            if (!IsLevelActive) return;
            IsLevelActive = false;
            StartCoroutine(WinSequence());
        }

        private void OnFluidReachedPrincess()
        {
            if (!IsLevelActive) return;
            IsLevelActive = false;
            Princess?.SetState(PrincessController.PrincessState.Dead);
            StartCoroutine(LoseSequence());
        }

        private IEnumerator WinSequence()
        {
            Princess?.SetState(PrincessController.PrincessState.Saved);
            yield return new WaitForSecondsRealtime(1.2f);
            GameManager.Instance?.TriggerWin();
        }

        private IEnumerator LoseSequence()
        {
            yield return new WaitForSecondsRealtime(2.0f);
            GameManager.Instance?.TriggerLoss();
        }

        // ----------------------------------------------------------
        //  Coordinate helpers
        // ----------------------------------------------------------
        /// <summary>Converts grid (x,y) to world-space centre position.</summary>
        public Vector3 CellToWorld(int x, int y)
        {
            float ox = -CurrentLevelData.gridWidth  * CELL_SIZE * 0.5f;
            float oy = -CurrentLevelData.gridHeight * CELL_SIZE * 0.5f;
            return new Vector3(ox + (x + 0.5f) * CELL_SIZE,
                               oy + (y + 0.5f) * CELL_SIZE, 0f);
        }

        /// <summary>Converts world position to grid coords (clamped).</summary>
        public Vector2Int WorldToCell(Vector3 world)
        {
            float ox = -CurrentLevelData.gridWidth  * CELL_SIZE * 0.5f;
            float oy = -CurrentLevelData.gridHeight * CELL_SIZE * 0.5f;
            int gx = Mathf.FloorToInt((world.x - ox) / CELL_SIZE);
            int gy = Mathf.FloorToInt((world.y - oy) / CELL_SIZE);
            return new Vector2Int(
                Mathf.Clamp(gx, 0, CurrentLevelData.gridWidth  - 1),
                Mathf.Clamp(gy, 0, CurrentLevelData.gridHeight - 1));
        }

        // ----------------------------------------------------------
        //  Scene setup helpers
        // ----------------------------------------------------------
        private void PlacePrincess()
        {
            if (Princess == null || CurrentLevelData.princess == null) return;
            Princess.transform.position = CellToWorld(
                CurrentLevelData.princess.x, CurrentLevelData.princess.y);
            Princess.SetState(PrincessController.PrincessState.Idle);
        }

        private void SpawnPlatform()
        {
            if (CurrentLevelData.princess == null) return;

            _platformGO = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _platformGO.name = "PrincessPlatform";
            _platformGO.transform.SetParent(transform);

            // Platform: one cell wide, quarter-cell tall, under princess
            Vector3 centre = CellToWorld(CurrentLevelData.princess.x, CurrentLevelData.princess.y);
            _platformGO.transform.position = centre - new Vector3(0, CELL_SIZE * 0.4f, 0);
            _platformGO.transform.localScale = new Vector3(CELL_SIZE * 1.2f, CELL_SIZE * 0.2f, 0.1f);

            // Use a simple material
            MeshRenderer mr = _platformGO.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                Material m = new Material(Shader.Find("Sprites/Default"));
                m.color = new Color(0.6f, 0.5f, 0.3f);
                mr.material = m;
            }

            // Remove collider (visual only)
            Destroy(_platformGO.GetComponent<Collider>());
        }

        private void SpawnDrainVisuals()
        {
            if (CurrentLevelData.drains == null || CurrentLevelData.drains.Length == 0) return;
            _drainGOs = new GameObject[CurrentLevelData.drains.Length];

            for (int i = 0; i < CurrentLevelData.drains.Length; i++)
            {
                DrainData dd = CurrentLevelData.drains[i];
                GameObject go = new GameObject($"Drain_{i}");
                go.transform.SetParent(transform);
                go.transform.position = CellToWorld(dd.x, dd.y);

                // Draw a simple downward-pointing arrow
                MeshFilter mf = go.AddComponent<MeshFilter>();
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mf.mesh = BuildArrowMesh();

                Material mat = new Material(Shader.Find("Sprites/Default"));
                mat.color = new Color(0.3f, 0.9f, 0.3f, 0.7f);
                mr.material = mat;

                _drainGOs[i] = go;
            }
        }

        private Mesh BuildArrowMesh()
        {
            float s = CELL_SIZE * 0.3f;
            Vector3[] v = {
                new(-s*0.4f,  s*0.3f, 0), new(s*0.4f,  s*0.3f, 0),
                new( s*0.4f, -s*0.1f, 0), new(s,       -s*0.1f, 0),
                new( 0,      -s*0.5f, 0), new(-s,      -s*0.1f, 0),
                new(-s*0.4f, -s*0.1f, 0)
            };
            int[] t = { 0,1,2,  0,2,6,  2,3,4,  2,4,5,  2,5,6 };
            Vector2[] uv = new Vector2[v.Length];
            for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(v[i].x/s*0.5f+0.5f, v[i].y/s*0.5f+0.5f);
            Mesh m = new Mesh { vertices=v, uv=uv, triangles=t };
            m.RecalculateNormals();
            return m;
        }

        private void CentreCamera(int gridW, int gridH)
        {
            Camera cam = Camera.main;
            if (cam == null) return;

            float totalW = gridW * CELL_SIZE;
            float totalH = gridH * CELL_SIZE;

            // Set orthographic size so entire grid fits with padding
            float padding = 1.2f;
            float aspect  = (float)Screen.width / Screen.height;
            float sizeH   = (totalH * padding) * 0.5f;
            float sizeW   = (totalW * padding) * 0.5f / aspect;

            cam.orthographicSize = Mathf.Max(sizeH, sizeW);
            cam.transform.position = new Vector3(0, 0, -10f);
        }

        private int DefaultHealth(BrickType t)
        {
            switch (t)
            {
                case BrickType.Strong:    return 2;
                case BrickType.Metal:     return 999;
                case BrickType.Glass:     return 1;
                case BrickType.Explosive: return 1;
                case BrickType.Redirect:  return 999;
                default:                  return 1;
            }
        }
    }
}
