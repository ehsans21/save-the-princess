using UnityEngine;
using System.Collections.Generic;
using SaveThePrincess;

namespace SaveThePrincess
{
    // ============================================================
    //  FluidSimulator  –  cellular-automaton fluid physics
    //
    //  The grid is updated at SIMULATION_HZ ticks per second
    //  (independent of render framerate).  Each tick:
    //    1. Fluid flows downward (gravity)
    //    2. Fluid equalises horizontally (pressure)
    //    3. Fluid-specific behaviours (acid corrosion, oil spread)
    //    4. Win/lose conditions are tested
    //
    //  Algorithm adapted from:
    //  "Simple 2D Water" by w-shadow.com – extended for multiple
    //  fluid types, redirect bricks, and drain cells.
    // ============================================================
    public class FluidSimulator : MonoBehaviour
    {
        // ----------------------------------------------------------
        //  Constants
        // ----------------------------------------------------------
        private const float MAX_FLUID        = 1.00f;
        private const float MAX_COMPRESSION  = 0.02f;   // slight over-fill for pressure
        private const float MIN_FLUID        = 0.005f;  // below this: treat as empty
        private const float MIN_FLOW         = 0.003f;  // ignore flows smaller than this
        private const float SIMULATION_HZ    = 12f;     // physics ticks per second

        private const float ACID_CORRODE_RATE   = 0.08f;  // acid damage per second to bricks
        private const float ACID_CORRODE_THRESH = 1.0f;   // total damage to dissolve a Normal brick

        // ----------------------------------------------------------
        //  Public state
        // ----------------------------------------------------------
        [Header("References")]
        public BrickManager BrickManager;
        public ParticlePool ParticlePool;

        public GridCell[,] Grid     { get; private set; }
        public int          Width   { get; private set; }
        public int          Height  { get; private set; }

        // Called when all fluid has drained (no fluid left anywhere)
        public System.Action OnAllFluidDrained;
        // Called when fluid touches the princess cell
        public System.Action OnFluidReachedPrincess;

        // ----------------------------------------------------------
        //  Private state
        // ----------------------------------------------------------
        private List<FluidSourceData> _sources    = new List<FluidSourceData>();
        private float[]               _sourceEmit;    // accumulated emit per source
        private Vector2Int            _princessCell;

        private float   _simTimer;
        private float   _simStep;
        private bool    _isRunning;

        // Scratch buffers to avoid per-tick allocation
        private float[,] _newAmount;
        private FluidType[,] _newType;

        // Tracks which cells are "active" (have fluid or are adjacent to fluid)
        private HashSet<Vector2Int> _activeCells = new HashSet<Vector2Int>();

        // ----------------------------------------------------------
        //  Initialise from a LevelData
        // ----------------------------------------------------------
        public void InitLevel(LevelData data, GridCell[,] grid)
        {
            Width      = data.gridWidth;
            Height     = data.gridHeight;
            Grid       = grid;
            _simStep   = 1f / SIMULATION_HZ;
            _simTimer  = 0f;

            _newAmount = new float[Width, Height];
            _newType   = new FluidType[Width, Height];

            // Store fluid sources
            _sources.Clear();
            if (data.fluidSources != null)
                _sources.AddRange(data.fluidSources);
            _sourceEmit = new float[_sources.Count];

            // Cache princess position
            _princessCell = data.princess != null
                            ? new Vector2Int(data.princess.x, data.princess.y)
                            : new Vector2Int(-1, -1);

            _activeCells.Clear();
            _isRunning = true;

            Debug.Log($"[FluidSimulator] Initialised {Width}×{Height} grid.");
        }

        public void Reset()
        {
            _isRunning = false;
            _activeCells.Clear();
            _sources.Clear();
        }

        // ----------------------------------------------------------
        //  Unity Update – drive simulation at fixed rate
        // ----------------------------------------------------------
        private void Update()
        {
            if (!_isRunning || Grid == null) return;
            if (GameManager.Instance != null &&
                GameManager.Instance.CurrentState != GameManager.GameState.Playing) return;

            _simTimer += Time.deltaTime;
            while (_simTimer >= _simStep)
            {
                _simTimer -= _simStep;
                SimulationTick(_simStep);
            }
        }

        // ----------------------------------------------------------
        //  Single simulation tick
        // ----------------------------------------------------------
        private void SimulationTick(float dt)
        {
            EmitFromSources(dt);
            SimulateFlow(dt);
            ApplyFluidSpecials(dt);
            CheckWinLose();
        }

        // ----------------------------------------------------------
        //  Emit fluid from sources
        // ----------------------------------------------------------
        private void EmitFromSources(float dt)
        {
            for (int i = 0; i < _sources.Count; i++)
            {
                FluidSourceData src = _sources[i];
                if (src.total > 0)
                {
                    _sourceEmit[i] += dt;
                    if (_sourceEmit[i] < 1f / SIMULATION_HZ) continue;
                    _sourceEmit[i] = 0f;
                }

                int x = src.x, y = src.y;
                if (!InBounds(x, y)) continue;

                GridCell cell = Grid[x, y];
                if (cell.isSolid) continue;

                float add = src.rate * dt;
                if (src.total > 0)
                {
                    add  = Mathf.Min(add, src.total);
                    src.total -= add;
                }

                if (cell.fluidType == FluidType.None || cell.fluidType == src.fluidType)
                {
                    cell.fluidType   = src.fluidType;
                    cell.fluidAmount = Mathf.Min(cell.fluidAmount + add, MAX_FLUID + MAX_COMPRESSION);
                    cell.settled     = false;
                    ActivateNeighbours(x, y);
                }
            }
        }

        // ----------------------------------------------------------
        //  Core flow simulation (bottom-up, alternating LR pass)
        // ----------------------------------------------------------
        private bool _leftRight = true;  // alternate direction each tick to remove bias

        private void SimulateFlow(float dt)
        {
            // Copy current state into scratch buffers
            for (int x = 0; x < Width; x++)
                for (int y = 0; y < Height; y++)
                {
                    _newAmount[x, y] = Grid[x, y].fluidAmount;
                    _newType[x, y]   = Grid[x, y].fluidType;
                }

            _leftRight = !_leftRight;

            // Process bottom to top to favour downward flow
            for (int y = 0; y < Height; y++)
            {
                int startX = _leftRight ? 0 : Width - 1;
                int endX   = _leftRight ? Width : -1;
                int stepX  = _leftRight ? 1 : -1;

                for (int x = startX; x != endX; x += stepX)
                {
                    GridCell cell = Grid[x, y];
                    float    amt  = _newAmount[x, y];

                    if (amt < MIN_FLUID) continue;
                    if (cell.isSolid)    continue;

                    FluidType fType  = _newType[x, y];
                    float    visco   = FluidColors.GetViscosity(fType);
                    float    hBias   = FluidColors.GetSpreadBias(fType);

                    // Handle redirect brick – redirect flow direction
                    if (cell.brickType == BrickType.Redirect)
                    {
                        ProcessRedirectCell(x, y, fType, amt, dt, visco);
                        continue;
                    }

                    // === Gravity: flow down ===
                    if (y > 0)
                    {
                        int bx = x, by = y - 1;
                        GridCell below = Grid[bx, by];
                        if (!below.isSolid && IsSameOrEmpty(below.fluidType, fType))
                        {
                            float flow = CalculateDownFlow(_newAmount[bx, by], amt) * visco;
                            flow = Clamp(flow, 0f, Mathf.Min(amt, MAX_FLUID));

                            if (flow >= MIN_FLOW)
                            {
                                _newAmount[x,  y ] -= flow;
                                _newAmount[bx, by] += flow;
                                _newType[bx, by]    = fType;
                                MaybeActivate(bx, by);
                            }
                        }
                    }
                    else
                    {
                        // Bottom of grid – drain if no drain cell, or remove if drain
                        if (Grid[x, y].isDrain || y == 0)
                        {
                            _newAmount[x, y] = 0f;
                            _newType[x, y]   = FluidType.None;
                        }
                    }

                    // Refresh amt after downward flow
                    amt = _newAmount[x, y];
                    if (amt < MIN_FLUID) continue;

                    // === Horizontal equalization ===
                    float hFlow = (MAX_FLUID - amt) * hBias * visco;
                    int[] dirs  = _leftRight ? new[] { -1, 1 } : new[] { 1, -1 };

                    foreach (int dx in dirs)
                    {
                        int nx = x + dx;
                        if (!InBounds(nx, y)) continue;

                        GridCell nbr = Grid[nx, y];
                        if (nbr.isSolid) continue;
                        if (!IsSameOrEmpty(nbr.fluidType, fType)) continue;

                        float diff  = _newAmount[x, y] - _newAmount[nx, y];
                        float flow  = diff * 0.5f * visco * hBias;
                        flow = Clamp(flow, 0f, amt);

                        if (flow >= MIN_FLOW)
                        {
                            _newAmount[x,  y] -= flow;
                            _newAmount[nx, y] += flow;
                            _newType[nx, y]    = fType;
                            MaybeActivate(nx, y);
                        }
                    }

                    // === Upward pressure (slight back-fill) ===
                    if (y < Height - 1)
                    {
                        GridCell above = Grid[x, y + 1];
                        if (!above.isSolid && IsSameOrEmpty(above.fluidType, fType))
                        {
                            float pressure = _newAmount[x, y] - MAX_FLUID;
                            if (pressure > MIN_FLOW)
                            {
                                float flow = Mathf.Min(pressure, MAX_COMPRESSION);
                                _newAmount[x, y    ] -= flow;
                                _newAmount[x, y + 1] += flow;
                                _newType[x, y + 1]    = fType;
                            }
                        }
                    }
                }
            }

            // Commit scratch buffers back to grid
            for (int x = 0; x < Width; x++)
                for (int y = 0; y < Height; y++)
                {
                    GridCell cell = Grid[x, y];
                    float    prev = cell.fluidAmount;
                    cell.fluidAmount = Mathf.Max(0f, _newAmount[x, y]);
                    cell.fluidType   = cell.fluidAmount < MIN_FLUID ? FluidType.None : _newType[x, y];

                    // Drain cells: always empty
                    if (cell.isDrain)
                    {
                        if (cell.fluidAmount > MIN_FLUID && GameManager.Instance != null)
                        {
                            // Spawn splash particle at drain
                            if (ParticlePool != null)
                                ParticlePool.SpawnSplash(CellToWorld(x, y), cell.fluidType);
                        }
                        cell.fluidAmount = 0f;
                        cell.fluidType   = FluidType.None;
                    }

                    // Tiny amounts: snap to zero (avoid infinite micro-flow)
                    if (cell.fluidAmount < MIN_FLUID)
                    {
                        cell.fluidAmount = 0f;
                        cell.fluidType   = FluidType.None;
                    }

                    cell.settled = Mathf.Abs(cell.fluidAmount - prev) < MIN_FLOW * 0.1f;
                }
        }

        // ----------------------------------------------------------
        //  Redirect brick: re-route fluid in the arrow direction
        // ----------------------------------------------------------
        private void ProcessRedirectCell(int x, int y, FluidType fType,
                                          float amt, float dt, float visco)
        {
            GridCell cell = Grid[x, y];
            int tx = x, ty = y;

            switch (cell.redirectDir)
            {
                case RedirectDir.Right: tx = x + 1; ty = y;     break;
                case RedirectDir.Left:  tx = x - 1; ty = y;     break;
                case RedirectDir.Up:    tx = x;     ty = y + 1; break;
                case RedirectDir.Down:  tx = x;     ty = y - 1; break;
            }

            if (!InBounds(tx, ty)) return;
            GridCell target = Grid[tx, ty];
            if (target.isSolid) return;
            if (!IsSameOrEmpty(target.fluidType, fType)) return;

            float flow = Mathf.Min(amt, MAX_FLUID) * visco;
            if (flow < MIN_FLOW) return;

            _newAmount[x,  y ] -= flow;
            _newAmount[tx, ty] += flow;
            _newType[tx, ty]    = fType;
            MaybeActivate(tx, ty);
        }

        // ----------------------------------------------------------
        //  Fluid-type special behaviours
        // ----------------------------------------------------------
        private void ApplyFluidSpecials(float dt)
        {
            for (int x = 0; x < Width; x++)
            {
                for (int y = 0; y < Height; y++)
                {
                    GridCell cell = Grid[x, y];

                    // Acid corrodes adjacent Normal / Glass bricks
                    if (cell.fluidType == FluidType.Acid && cell.fluidAmount > 0.1f)
                        ApplyAcidCorrosion(x, y, dt);

                    // Mixed fluid: water+acid or oil+lava reactions
                    if (cell.fluidType == FluidType.Mixed)
                        cell.fluidAmount *= (1f - 0.02f * dt); // slowly dissipates
                }
            }
        }

        private void ApplyAcidCorrosion(int ax, int ay, float dt)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    if (dx == 0 && dy == 0) continue;
                    int nx = ax + dx, ny = ay + dy;
                    if (!InBounds(nx, ny)) continue;

                    GridCell nbr = Grid[nx, ny];
                    if (!nbr.isSolid) continue;
                    if (nbr.brickType == BrickType.Metal) continue;
                    if (nbr.brickType == BrickType.Strong && nbr.brickHealth > 1) continue;

                    nbr.acidDamage += ACID_CORRODE_RATE * dt;

                    if (nbr.acidDamage >= ACID_CORRODE_THRESH)
                    {
                        // Brick dissolved by acid
                        BrickManager?.DestroyBrick(nx, ny, fromAcid: true);
                    }
                }
            }
        }

        // ----------------------------------------------------------
        //  Win / Lose detection
        // ----------------------------------------------------------
        private bool _warnedPrincess = false;

        private void CheckWinLose()
        {
            // Lose: fluid in or adjacent to princess cell
            if (_princessCell.x >= 0)
            {
                GridCell pc = Grid[_princessCell.x, _princessCell.y];
                if (pc.fluidAmount > MIN_FLUID)
                {
                    if (!_warnedPrincess)
                    {
                        _warnedPrincess = true;
                        OnFluidReachedPrincess?.Invoke();
                    }
                    return;
                }

                // "Scared" threshold: fluid within 2 cells of princess
                bool fluidNear = false;
                for (int dx = -2; dx <= 2 && !fluidNear; dx++)
                    for (int dy = -2; dy <= 2 && !fluidNear; dy++)
                    {
                        int nx = _princessCell.x + dx;
                        int ny = _princessCell.y + dy;
                        if (!InBounds(nx, ny)) continue;
                        if (Grid[nx, ny].fluidAmount > 0.1f) fluidNear = true;
                    }

                GameManager.Instance?.GetComponent<PrincessController>()?.SetScared(fluidNear);
            }

            // Win: no fluid remains anywhere on the grid
            bool anyFluid = false;
            for (int x = 0; x < Width && !anyFluid; x++)
                for (int y = 0; y < Height && !anyFluid; y++)
                    if (Grid[x, y].fluidAmount > MIN_FLUID) anyFluid = true;

            // Also check if all sources are exhausted
            bool sourcesEmpty = true;
            foreach (var src in _sources)
                if (src.total < 0 || src.total > 0.01f) { sourcesEmpty = false; break; }

            if (!anyFluid && sourcesEmpty)
                OnAllFluidDrained?.Invoke();
        }

        // ----------------------------------------------------------
        //  Public API used by BrickManager when a brick is broken
        // ----------------------------------------------------------
        public void OnBrickDestroyed(int x, int y)
        {
            if (!InBounds(x, y)) return;
            // Cell becomes passable; wake up neighbours for next tick
            ActivateNeighbours(x, y);
        }

        /// <summary>Inject fluid directly into a cell (used by Explosive brick blast).</summary>
        public void InjectFluid(int x, int y, FluidType t, float amount)
        {
            if (!InBounds(x, y) || Grid[x, y].isSolid) return;
            Grid[x, y].fluidType    = t;
            Grid[x, y].fluidAmount += amount;
            Grid[x, y].settled      = false;
            ActivateNeighbours(x, y);
        }

        // ----------------------------------------------------------
        //  Helpers
        // ----------------------------------------------------------
        private float CalculateDownFlow(float destAmt, float srcAmt)
        {
            float sum = srcAmt + destAmt;
            float flow;
            if (sum <= MAX_FLUID)
                flow = srcAmt;
            else if (sum < 2f * MAX_FLUID + MAX_COMPRESSION)
                flow = (sum * MAX_FLUID + MAX_COMPRESSION * sum) / (2f * MAX_FLUID + MAX_COMPRESSION) - destAmt;
            else
                flow = (sum + MAX_COMPRESSION) * 0.5f - destAmt;

            return Mathf.Clamp(flow, 0f, Mathf.Min(MAX_FLUID, srcAmt));
        }

        private bool IsSameOrEmpty(FluidType existing, FluidType incoming)
        {
            return existing == FluidType.None || existing == incoming;
        }

        private bool InBounds(int x, int y)
        {
            return x >= 0 && x < Width && y >= 0 && y < Height;
        }

        private float Clamp(float v, float min, float max)
        {
            return v < min ? min : (v > max ? max : v);
        }

        private void ActivateNeighbours(int x, int y)
        {
            MaybeActivate(x,     y    );
            MaybeActivate(x - 1, y    );
            MaybeActivate(x + 1, y    );
            MaybeActivate(x,     y - 1);
            MaybeActivate(x,     y + 1);
        }

        private void MaybeActivate(int x, int y)
        {
            if (InBounds(x, y)) Grid[x, y].settled = false;
        }

        /// <summary>Converts grid coordinates to world-space position.</summary>
        public Vector3 CellToWorld(int x, int y)
        {
            // LevelManager sets the transform; grid (0,0) = world origin
            float cellSize = LevelManager.CELL_SIZE;
            return new Vector3(x * cellSize, y * cellSize, 0f);
        }

        /// <summary>True if there is any fluid on the grid.</summary>
        public bool HasAnyFluid()
        {
            if (Grid == null) return false;
            for (int x = 0; x < Width; x++)
                for (int y = 0; y < Height; y++)
                    if (Grid[x, y].fluidAmount > MIN_FLUID) return true;
            return false;
        }
    }
}
