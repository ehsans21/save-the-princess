using UnityEngine;
using System.Collections.Generic;
using SaveThePrincess;

namespace SaveThePrincess
{
    // ============================================================
    //  ParticlePool  –  object pool for FluidParticle instances.
    //
    //  Instead of Instantiate/Destroy every frame, we maintain
    //  a stack of inactive particles and recycle them.
    //  Pre-warmed with POOL_SIZE particles at Start().
    //
    //  Public spawn helpers:
    //    SpawnSplash   – fluid hitting a surface
    //    SpawnDebris   – brick breaking
    //    SpawnExplosion– explosive brick chain
    //    SpawnCrack    – single-tap crack effect
    //    SpawnLavaDrip – lava ambient drip
    // ============================================================
    public class ParticlePool : MonoBehaviour
    {
        // ----------------------------------------------------------
        //  Settings
        // ----------------------------------------------------------
        [Header("Pool settings")]
        [Tooltip("Pre-warmed particle count")]
        public int PoolSize = 80;

        // ----------------------------------------------------------
        //  Private state
        // ----------------------------------------------------------
        private readonly Stack<FluidParticle> _inactive = new Stack<FluidParticle>();
        private int _spawnCount = 0;

        // ----------------------------------------------------------
        //  Initialise pool
        // ----------------------------------------------------------
        private void Start()
        {
            for (int i = 0; i < PoolSize; i++)
                _inactive.Push(CreateParticle());
        }

        // ----------------------------------------------------------
        //  Spawn helpers
        // ----------------------------------------------------------

        /// <summary>Fluid splash: several droplets in random directions.</summary>
        public void SpawnSplash(Vector3 pos, FluidType ft, int count = 6)
        {
            Color c = FluidColors.GetColor(ft);
            Color ce = new Color(c.r * 0.5f, c.g * 0.5f, c.b * 0.5f, 0f);

            for (int i = 0; i < count; i++)
            {
                float angle = Random.Range(100f, 260f) * Mathf.Deg2Rad;
                float speed = Random.Range(1.0f, 2.5f);
                Vector3 vel = new Vector3(Mathf.Cos(angle) * speed, Mathf.Sin(angle) * speed, 0f);
                Get()?.Spawn(pos, vel, c, ce, Random.Range(0.4f, 0.8f),
                              Random.Range(0.05f, 0.10f), 0.01f, this);
            }
        }

        /// <summary>Brick debris: small coloured chips flying outward.</summary>
        public void SpawnDebris(Vector3 pos, Color color, int count = 8)
        {
            Color end = new Color(color.r * 0.3f, color.g * 0.3f, color.b * 0.3f, 0f);
            for (int i = 0; i < count; i++)
            {
                float angle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
                float speed = Random.Range(0.8f, 2.2f);
                Vector3 vel = new Vector3(Mathf.Cos(angle) * speed, Mathf.Sin(angle) * speed, 0f);
                Get()?.Spawn(pos, vel, color, end, Random.Range(0.3f, 0.6f),
                              Random.Range(0.04f, 0.09f), 0.01f, this);
            }
        }

        /// <summary>Explosion burst: many sparks in 360°.</summary>
        public void SpawnExplosion(Vector3 pos, int count = 20)
        {
            Color startC = new Color(1f, 0.6f, 0.1f);
            Color endC   = new Color(0.3f, 0.1f, 0.0f, 0f);
            for (int i = 0; i < count; i++)
            {
                float angle = (i / (float)count) * Mathf.PI * 2f;
                float jitter = Random.Range(0.85f, 1.15f);
                float speed  = Random.Range(1.5f, 4.0f) * jitter;
                Vector3 vel  = new Vector3(Mathf.Cos(angle) * speed, Mathf.Sin(angle) * speed, 0f);
                Get()?.Spawn(pos, vel, startC, endC, Random.Range(0.5f, 1.0f),
                              Random.Range(0.06f, 0.12f), 0.01f, this);
            }
        }

        /// <summary>Single crack: a few small grey chips.</summary>
        public void SpawnCrack(Vector3 pos)
        {
            Color c = new Color(0.55f, 0.45f, 0.35f);
            SpawnDebris(pos, c, 4);
        }

        /// <summary>Lava drip: a single glowing orange drop falling.</summary>
        public void SpawnLavaDrip(Vector3 pos)
        {
            Color c = new Color(0.95f, 0.40f, 0.05f);
            Color e = new Color(0.40f, 0.10f, 0.00f, 0f);
            Get()?.Spawn(pos, new Vector3(Random.Range(-0.3f, 0.3f), -1.0f, 0f),
                          c, e, Random.Range(0.6f, 1.0f),
                          Random.Range(0.04f, 0.08f), 0.01f, this);
        }

        // ----------------------------------------------------------
        //  Pool get/return
        // ----------------------------------------------------------
        private FluidParticle Get()
        {
            FluidParticle p = _inactive.Count > 0 ? _inactive.Pop() : CreateParticle();
            p.gameObject.SetActive(true);
            return p;
        }

        public void ReturnParticle(FluidParticle p)
        {
            if (p == null) return;
            p.gameObject.SetActive(false);
            _inactive.Push(p);
        }

        public void ReturnAll()
        {
            FluidParticle[] all = GetComponentsInChildren<FluidParticle>(includeInactive: true);
            foreach (var p in all) ReturnParticle(p);
        }

        // ----------------------------------------------------------
        //  Factory
        // ----------------------------------------------------------
        private FluidParticle CreateParticle()
        {
            GameObject go = new GameObject($"Particle_{_spawnCount++}");
            go.transform.SetParent(transform);
            FluidParticle p = go.AddComponent<FluidParticle>();
            go.SetActive(false);
            return p;
        }
    }
}
