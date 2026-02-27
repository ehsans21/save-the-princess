using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using SaveThePrincess;

namespace SaveThePrincess
{
    // ============================================================
    //  BrickManager  –  owns the full brick grid.
    //  Handles: spawning bricks from LevelData, processing taps,
    //  explosive chain reactions, acid dissolution, and
    //  synchronising the GridCell solid-flag with FluidSimulator.
    // ============================================================
    public class BrickManager : MonoBehaviour
    {
        // ----------------------------------------------------------
        //  Inspector references
        // ----------------------------------------------------------
        [Header("References")]
        public FluidSimulator FluidSimulator;
        public ParticlePool   ParticlePool;

        [Header("Brick prefab – must have Brick + MeshRenderer components")]
        public Brick BrickPrefab;

        // ----------------------------------------------------------
        //  State
        // ----------------------------------------------------------
        private Brick[,]    _bricks;     // null = no brick at that cell
        private GridCell[,] _grid;
        private int         _width, _height;

        // Tracks how many taps have been used this level
        public int TapsUsed { get; private set; }

        // ----------------------------------------------------------
        //  Initialise
        // ----------------------------------------------------------
        public void InitLevel(LevelData data, GridCell[,] grid)
        {
            _grid   = grid;
            _width  = data.gridWidth;
            _height = data.gridHeight;
            TapsUsed = 0;

            _bricks = new Brick[_width, _height];

            // Spawn brick GameObjects for every CellData
            if (data.cells != null)
            {
                foreach (CellData cd in data.cells)
                {
                    if (cd.brickType == BrickType.None) continue;
                    SpawnBrick(cd.x, cd.y, cd.brickType, cd.redirectDir);
                }
            }

            Debug.Log($"[BrickManager] Level loaded. {CountBricks()} bricks.");
        }

        public void Reset()
        {
            // Destroy all child brick GOs
            for (int x = 0; x < _width; x++)
                for (int y = 0; y < _height; y++)
                    if (_bricks[x, y] != null)
                        Destroy(_bricks[x, y].gameObject);

            _bricks = null;
            TapsUsed = 0;
        }

        // ----------------------------------------------------------
        //  Tap input from Brick.OnMouseDown()
        // ----------------------------------------------------------
        public void TapBrick(int x, int y)
        {
            if (!InBounds(x, y)) return;
            GridCell cell = _grid[x, y];

            if (!cell.isSolid) return;
            if (cell.brickType == BrickType.Metal) return; // unbreakable

            // Redirect bricks: tap rotates them, doesn't break
            if (cell.brickType == BrickType.Redirect)
            {
                RotateRedirect(x, y);
                GameManager.Instance?.RegisterMove();
                return;
            }

            TapsUsed++;
            GameManager.Instance?.RegisterMove();

            // Damage the brick
            cell.brickHealth--;

            if (cell.brickHealth <= 0)
                DestroyBrick(x, y);
            else
                _bricks[x, y]?.OnHit(cell.brickHealth);

            // Special: Glass breaks in one tap always (health already decremented)
            // (handled above via health reaching 0)

            // Spawn crack particles
            ParticlePool?.SpawnCrack(FluidSimulator.CellToWorld(x, y));
        }

        // ----------------------------------------------------------
        //  Destroy a brick (called by tap, explosion, or acid)
        // ----------------------------------------------------------
        public void DestroyBrick(int x, int y, bool fromAcid = false, bool fromExplosion = false)
        {
            if (!InBounds(x, y)) return;
            GridCell cell = _grid[x, y];
            if (!cell.isSolid) return;

            BrickType type = cell.brickType;

            // Update grid cell
            cell.isSolid     = false;
            cell.brickType   = BrickType.None;
            cell.brickHealth = 0;

            // Remove GameObject
            if (_bricks[x, y] != null)
            {
                StartCoroutine(DestroyWithEffect(_bricks[x, y], type, x, y));
                _bricks[x, y] = null;
            }

            // Tell fluid simulator this cell is now passable
            FluidSimulator?.OnBrickDestroyed(x, y);

            // Chain explosion for Explosive bricks
            if (type == BrickType.Explosive && !fromExplosion)
                StartCoroutine(ChainExplosion(x, y));

            // SFX
            string sfxKey = type == BrickType.Glass     ? "glass_break"
                          : type == BrickType.Explosive ? "explosion"
                          : fromAcid                    ? "reaction"
                                                        : "brick_break";
            GameManager.Instance?.AudioManager?.PlaySFXAtPosition(sfxKey,
                FluidSimulator.CellToWorld(x, y));
        }

        // ----------------------------------------------------------
        //  Acid corrosion (called by FluidSimulator)
        // ----------------------------------------------------------
        // (The actual check is inside FluidSimulator; it calls DestroyBrick here)

        // ----------------------------------------------------------
        //  Redirect rotation
        // ----------------------------------------------------------
        private void RotateRedirect(int x, int y)
        {
            GridCell cell = _grid[x, y];
            cell.redirectDir = (RedirectDir)(((int)cell.redirectDir + 1) % 4);
            _bricks[x, y]?.Rotate();
        }

        // ----------------------------------------------------------
        //  Explosion chain reaction
        // ----------------------------------------------------------
        private IEnumerator ChainExplosion(int cx, int cy)
        {
            yield return new WaitForSeconds(0.05f);

            ParticlePool?.SpawnExplosion(FluidSimulator.CellToWorld(cx, cy));
            GameManager.Instance?.AudioManager?.PlaySFXAtPosition("explosion",
                FluidSimulator.CellToWorld(cx, cy));

            // Destroy all 8 neighbours
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    if (dx == 0 && dy == 0) continue;
                    int nx = cx + dx, ny = cy + dy;
                    if (!InBounds(nx, ny)) continue;
                    if (_grid[nx, ny].isSolid && _grid[nx, ny].brickType != BrickType.Metal)
                    {
                        yield return new WaitForSeconds(0.03f);
                        DestroyBrick(nx, ny, fromExplosion: true);
                    }
                }
            }
        }

        // ----------------------------------------------------------
        //  Destroy with small scale-out animation
        // ----------------------------------------------------------
        private IEnumerator DestroyWithEffect(Brick brick, BrickType type, int x, int y)
        {
            float t = 0f, dur = 0.15f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float s = Mathf.Lerp(1f, 0f, t / dur);
                if (brick != null) brick.transform.localScale = Vector3.one * s;
                yield return null;
            }
            if (brick != null) Destroy(brick.gameObject);

            // Spawn debris particles
            ParticlePool?.SpawnDebris(FluidSimulator.CellToWorld(x, y),
                                      BrickColors.GetColor(type));
        }

        // ----------------------------------------------------------
        //  Spawn a brick GO and sync the grid cell
        // ----------------------------------------------------------
        private void SpawnBrick(int x, int y, BrickType type, RedirectDir dir = RedirectDir.Right)
        {
            if (!InBounds(x, y)) return;
            if (BrickPrefab == null)
            {
                CreateBrickGO(x, y, type, dir);
                return;
            }

            Vector3 pos = FluidSimulator != null
                          ? FluidSimulator.CellToWorld(x, y)
                          : new Vector3(x * LevelManager.CELL_SIZE, y * LevelManager.CELL_SIZE, 0f);

            Brick b = Instantiate(BrickPrefab, pos, Quaternion.identity, transform);
            int   h = DefaultHealth(type);
            b.Init(x, y, type, h, dir, this);
            _bricks[x, y] = b;

            // Sync grid cell
            GridCell cell    = _grid[x, y];
            cell.brickType   = type;
            cell.brickHealth = h;
            cell.redirectDir = dir;
            cell.isSolid     = true;
        }

        /// <summary>Creates a brick using primitive shapes when no prefab is set.</summary>
        private void CreateBrickGO(int x, int y, BrickType type, RedirectDir dir)
        {
            float cs  = LevelManager.CELL_SIZE;
            Vector3 pos = new Vector3(x * cs + cs * 0.5f, y * cs + cs * 0.5f, 0f);

            GameObject go = new GameObject($"Brick_{x}_{y}");
            go.transform.SetParent(transform);
            go.transform.localPosition = pos;

            // Add a SpriteRenderer as fallback
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = CreateBrickSprite(type);
            sr.color  = BrickColors.GetColor(type);

            // Add collider for tap detection
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.size = new Vector3(cs * 0.9f, cs * 0.9f, 0.1f);

            // Attach a simplified brick component using a helper MonoBehaviour
            BrickClickProxy proxy = go.AddComponent<BrickClickProxy>();
            proxy.Init(x, y, this);

            int h = DefaultHealth(type);
            _grid[x, y].brickType   = type;
            _grid[x, y].brickHealth = h;
            _grid[x, y].redirectDir = dir;
            _grid[x, y].isSolid     = true;
        }

        private Sprite CreateBrickSprite(BrickType type)
        {
            // Generate a 16×16 solid sprite as placeholder
            Texture2D tex = new Texture2D(16, 16);
            Color     c   = BrickColors.GetColor(type);
            for (int i = 0; i < 16; i++)
                for (int j = 0; j < 16; j++)
                    tex.SetPixel(i, j, c);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 16, 16),
                                 Vector2.one * 0.5f, 16f / LevelManager.CELL_SIZE);
        }

        // ----------------------------------------------------------
        //  Helpers
        // ----------------------------------------------------------
        private int DefaultHealth(BrickType t)
        {
            switch (t)
            {
                case BrickType.Strong:    return 2;
                case BrickType.Metal:     return 999;
                case BrickType.Glass:     return 1;
                case BrickType.Explosive: return 1;
                case BrickType.Redirect:  return 999; // redirect never breaks
                default:                  return 1;
            }
        }

        private bool InBounds(int x, int y)
        {
            return _bricks != null && x >= 0 && x < _width && y >= 0 && y < _height;
        }

        private int CountBricks()
        {
            int c = 0;
            for (int x = 0; x < _width; x++)
                for (int y = 0; y < _height; y++)
                    if (_bricks[x, y] != null) c++;
            return c;
        }
    }

    // ============================================================
    //  BrickClickProxy  –  used when no Brick prefab is set;
    //  handles mouse/touch input on procedurally created brick GOs.
    // ============================================================
    public class BrickClickProxy : MonoBehaviour
    {
        private int          _x, _y;
        private BrickManager _mgr;

        public void Init(int x, int y, BrickManager mgr) { _x=x; _y=y; _mgr=mgr; }

        private void OnMouseDown()
        {
            if (GameManager.Instance?.CurrentState == GameManager.GameState.Playing)
                _mgr.TapBrick(_x, _y);
        }
    }
}
