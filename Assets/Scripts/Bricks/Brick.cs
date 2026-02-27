using UnityEngine;
using SaveThePrincess;

namespace SaveThePrincess
{
    // ============================================================
    //  Brick  –  MonoBehaviour attached to each visible brick GO.
    //  Handles tap input, health, visual feedback and destruction.
    // ============================================================
    [RequireComponent(typeof(MeshFilter))]
    [RequireComponent(typeof(MeshRenderer))]
    public class Brick : MonoBehaviour
    {
        // ----------------------------------------------------------
        //  Public state (set by BrickManager on spawn)
        // ----------------------------------------------------------
        public int       GridX     { get; private set; }
        public int       GridY     { get; private set; }
        public BrickType BrickType { get; private set; }
        public int       Health    { get; private set; }
        public RedirectDir RedirectDir { get; private set; }

        // ----------------------------------------------------------
        //  References
        // ----------------------------------------------------------
        private BrickManager    _manager;
        private MeshRenderer    _renderer;
        private MeshFilter      _filter;
        private Material        _material;

        // ----------------------------------------------------------
        //  Animation state
        // ----------------------------------------------------------
        private float _shakeTimer;
        private float _shakeAmount;
        private Vector3 _basePosition;

        // Scale "pop" on hit
        private float _hitScale;
        private const float HIT_SCALE_DURATION = 0.12f;
        private float _hitScaleTimer;

        // Crack overlay alpha
        private float _crackAlpha;

        // ----------------------------------------------------------
        //  Initialise (called by BrickManager)
        // ----------------------------------------------------------
        public void Init(int x, int y, BrickType type, int health,
                         RedirectDir dir, BrickManager manager)
        {
            GridX       = x;
            GridY       = y;
            BrickType   = type;
            Health      = health;
            RedirectDir = dir;
            _manager    = manager;
            _basePosition = transform.localPosition;

            _renderer  = GetComponent<MeshRenderer>();
            _filter    = GetComponent<MeshFilter>();
            _material  = new Material(_renderer.sharedMaterial);
            _renderer.material = _material;

            GenerateMesh();
            UpdateVisuals();
        }

        // ----------------------------------------------------------
        //  Tap / hit
        // ----------------------------------------------------------
        private void OnMouseDown()
        {
            if (GameManager.Instance == null ||
                GameManager.Instance.CurrentState != GameManager.GameState.Playing) return;

            _manager.TapBrick(GridX, GridY);
        }

        /// <summary>Called by BrickManager after taking damage.</summary>
        public void OnHit(int remainingHealth)
        {
            Health = remainingHealth;

            // Visual pop
            _hitScale      = 1.15f;
            _hitScaleTimer = HIT_SCALE_DURATION;

            // Shake
            _shakeTimer  = 0.25f;
            _shakeAmount = 0.04f;

            UpdateVisuals();

            // SFX
            string sfxKey = BrickType == BrickType.Glass ? "glass_break"
                          : remainingHealth > 0           ? "brick_crack"
                                                          : "brick_break";
            GameManager.Instance?.AudioManager?.PlaySFXAtPosition(sfxKey, transform.position);
        }

        // ----------------------------------------------------------
        //  Redirect rotation (public API for redirect bricks)
        // ----------------------------------------------------------
        public void Rotate()
        {
            RedirectDir = (RedirectDir)(((int)RedirectDir + 1) % 4);
            UpdateVisuals();
        }

        // ----------------------------------------------------------
        //  Unity Update – drive animations
        // ----------------------------------------------------------
        private void Update()
        {
            // Scale pop animation
            if (_hitScaleTimer > 0f)
            {
                _hitScaleTimer -= Time.deltaTime;
                float t = _hitScaleTimer / HIT_SCALE_DURATION;
                _hitScale = Mathf.Lerp(1f, 1.15f, t);
                transform.localScale = Vector3.one * _hitScale;
            }
            else
            {
                transform.localScale = Vector3.one;
            }

            // Shake animation
            if (_shakeTimer > 0f)
            {
                _shakeTimer  -= Time.deltaTime;
                float offsetX = Mathf.Sin(Time.time * 80f) * _shakeAmount * (_shakeTimer / 0.25f);
                transform.localPosition = _basePosition + new Vector3(offsetX, 0f, 0f);
            }
            else
            {
                transform.localPosition = _basePosition;
            }
        }

        // ----------------------------------------------------------
        //  Visuals
        // ----------------------------------------------------------
        private void UpdateVisuals()
        {
            if (_material == null) return;

            Color baseColor = BrickColors.GetColor(BrickType, Health);

            // Crack effect on strong bricks that have been hit
            if (BrickType == BrickType.Strong)
            {
                _crackAlpha = Health < 2 ? 1f : 0f;
                _material.SetFloat("_CrackAlpha", _crackAlpha);
            }

            // Explosive bricks pulse red
            if (BrickType == BrickType.Explosive)
                _material.SetFloat("_PulseSpeed", 2.5f);

            // Lava-glow tint if lava-soaked (just for aesthetics)
            _material.color = baseColor;
            _material.SetInt("_BrickType", (int)BrickType);

            // Redirect arrow direction (passed to shader)
            if (BrickType == BrickType.Redirect)
                _material.SetFloat("_ArrowDir", (float)RedirectDir);
        }

        // ----------------------------------------------------------
        //  Procedural mesh: simple quad with slightly rounded corners
        // ----------------------------------------------------------
        private void GenerateMesh()
        {
            float s  = LevelManager.CELL_SIZE * 0.48f;  // slightly smaller than cell
            float r  = s * 0.12f;                        // corner rounding
            int   cs = 4;                                // corner segments

            var verts   = new System.Collections.Generic.List<Vector3>();
            var uvs     = new System.Collections.Generic.List<Vector2>();
            var tris    = new System.Collections.Generic.List<int>();

            // Build rounded quad via corner arcs
            Vector2[] corners = { new(-s+r,-s+r), new(s-r,-s+r),
                                   new(s-r, s-r), new(-s+r, s-r) };
            float[] startAngles = { 180f, 270f, 0f, 90f };

            for (int c = 0; c < 4; c++)
            {
                for (int i = 0; i <= cs; i++)
                {
                    float angle = (startAngles[c] + (float)i / cs * 90f) * Mathf.Deg2Rad;
                    float vx = corners[c].x + Mathf.Cos(angle) * r;
                    float vy = corners[c].y + Mathf.Sin(angle) * r;
                    verts.Add(new Vector3(vx, vy, 0f));
                    uvs.Add(new Vector2((vx / (2f * s)) + 0.5f, (vy / (2f * s)) + 0.5f));
                }
            }

            // Fan triangulation from centre
            Vector3 centre = Vector3.zero;
            int centreIdx = verts.Count;
            verts.Add(centre);
            uvs.Add(new Vector2(0.5f, 0.5f));

            for (int i = 0; i < verts.Count - 1; i++)
            {
                tris.Add(centreIdx);
                tris.Add(i);
                tris.Add((i + 1) % (verts.Count - 1));
            }

            Mesh mesh = new Mesh();
            mesh.vertices  = verts.ToArray();
            mesh.uv        = uvs.ToArray();
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();

            _filter.mesh = mesh;
        }

        // ----------------------------------------------------------
        //  Clean up
        // ----------------------------------------------------------
        private void OnDestroy()
        {
            if (_material != null)
                Destroy(_material);
        }
    }
}
