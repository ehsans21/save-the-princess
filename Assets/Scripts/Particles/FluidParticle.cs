using UnityEngine;
using SaveThePrincess;

namespace SaveThePrincess
{
    // ============================================================
    //  FluidParticle  –  a single pooled particle used for:
    //    • Fluid splashes (when fluid hits a solid)
    //    • Lava drips (falling lava glow spots)
    //    • Brick debris (when a brick is destroyed)
    //    • Explosion sparks
    //
    //  The particle moves under gravity + initial velocity,
    //  fades out over its lifetime, then calls ParticlePool.Return().
    // ============================================================
    public class FluidParticle : MonoBehaviour
    {
        // ----------------------------------------------------------
        //  State
        // ----------------------------------------------------------
        private Vector3    _velocity;
        private float      _lifetime;
        private float      _age;
        private Color      _startColor;
        private Color      _endColor;
        private float      _startSize;
        private float      _endSize;
        private bool       _alive;
        private ParticlePool _pool;

        private MeshRenderer  _mr;
        private Transform     _tr;

        // Gravity constant for particles (separate from physics)
        private const float GRAVITY = -8f;

        // ----------------------------------------------------------
        //  Awake
        // ----------------------------------------------------------
        private void Awake()
        {
            _tr = transform;

            // Build a tiny quad mesh
            MeshFilter mf = gameObject.AddComponent<MeshFilter>();
            _mr = gameObject.AddComponent<MeshRenderer>();

            mf.mesh = BuildQuad(0.06f);

            Material mat = new Material(Shader.Find("Sprites/Default"));
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite",   0);
            mat.renderQueue = 3100;
            _mr.material = mat;
        }

        // ----------------------------------------------------------
        //  Spawn – called by ParticlePool before activation
        // ----------------------------------------------------------
        public void Spawn(Vector3 position, Vector3 velocity,
                          Color startColor, Color endColor,
                          float lifetime, float startSize, float endSize,
                          ParticlePool pool)
        {
            _tr.position  = position;
            _velocity     = velocity;
            _lifetime     = lifetime;
            _age          = 0f;
            _startColor   = startColor;
            _endColor     = endColor;
            _startSize    = startSize;
            _endSize      = endSize;
            _pool         = pool;
            _alive        = true;

            _tr.localScale = Vector3.one * startSize;
            if (_mr != null) _mr.material.color = startColor;
        }

        // ----------------------------------------------------------
        //  Update – physics + fade + return to pool when dead
        // ----------------------------------------------------------
        private void Update()
        {
            if (!_alive) return;

            _age += Time.deltaTime;
            if (_age >= _lifetime)
            {
                _alive = false;
                _pool?.ReturnParticle(this);
                return;
            }

            float t = _age / _lifetime;

            // Physics: gravity + damping
            _velocity.y += GRAVITY * Time.deltaTime;
            _velocity.x *= 1f - Time.deltaTime * 1.5f;   // horizontal drag

            _tr.position = _tr.position + _velocity * Time.deltaTime;

            // Interpolate color and size
            Color c = Color.Lerp(_startColor, _endColor, t);
            c.a     = Mathf.Lerp(1f, 0f, t * t);  // ease-out alpha
            if (_mr != null) _mr.material.color = c;

            float s = Mathf.Lerp(_startSize, _endSize, t);
            _tr.localScale = Vector3.one * s;

            // Slight random rotation for debris effect
            _tr.Rotate(0f, 0f, _velocity.magnitude * 90f * Time.deltaTime);
        }

        // ----------------------------------------------------------
        //  Mesh helper
        // ----------------------------------------------------------
        private Mesh BuildQuad(float half)
        {
            Vector3[] v = {
                new(-half, -half, 0), new(half, -half, 0),
                new( half,  half, 0), new(-half,  half, 0)
            };
            int[]     t = { 0, 1, 2, 0, 2, 3 };
            Vector2[] u = { new(0,0), new(1,0), new(1,1), new(0,1) };
            var m = new Mesh { vertices=v, uv=u, triangles=t };
            m.RecalculateNormals();
            return m;
        }
    }
}
