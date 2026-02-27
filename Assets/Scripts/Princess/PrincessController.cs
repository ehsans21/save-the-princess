using UnityEngine;
using System.Collections;
using SaveThePrincess;

namespace SaveThePrincess
{
    // ============================================================
    //  PrincessController  –  manages princess states, animation
    //  triggers, and coordinates with PrincessRenderer.
    // ============================================================
    public class PrincessController : MonoBehaviour
    {
        // ----------------------------------------------------------
        //  State machine
        // ----------------------------------------------------------
        public enum PrincessState
        {
            Idle,    // gentle breathing cycle
            Scared,  // shaking, wide eyes, when fluid is near
            Saved,   // jumps & cheers after all fluid drained
            Dead     // dramatic fade; no gore
        }

        public PrincessState CurrentState { get; private set; } = PrincessState.Idle;

        // ----------------------------------------------------------
        //  References
        // ----------------------------------------------------------
        private PrincessRenderer _renderer;

        // ----------------------------------------------------------
        //  Animation parameters (read by PrincessRenderer)
        // ----------------------------------------------------------
        public float BreathPhase    { get; private set; }  // 0..2π idle breathing
        public float ShakeOffset    { get; private set; }  // -1..1 scared X shake
        public bool  IsScared       { get; private set; }
        public float SavedJumpY     { get; private set; }  // 0..1 jump arc
        public float ArmWave        { get; private set; }  // 0..1 arm wave angle
        public float DeathFade      { get; private set; }  // 0..1 fade-to-black
        public float EyeOpenness    { get; private set; } = 1f;  // 0=closed 1=open
        public float BrowRaise      { get; private set; }  // 0..1 scared eyebrow lift

        // ----------------------------------------------------------
        //  Private timers
        // ----------------------------------------------------------
        private float _breathTimer;
        private float _scaredTimer;
        private float _savedTimer;
        private float _deathTimer;

        private const float BREATH_PERIOD  = 2.8f;    // seconds per breath
        private const float SHAKE_FREQ     = 18f;     // Hz
        private const float SHAKE_AMPLITUDE = 0.05f;  // world units
        private const float SAVED_JUMP_DUR  = 1.2f;
        private const float DEATH_DUR       = 2.0f;

        // ----------------------------------------------------------
        //  Unity lifecycle
        // ----------------------------------------------------------
        private void Awake()
        {
            _renderer = GetComponent<PrincessRenderer>();
            EyeOpenness = 1f;
        }

        private void Update()
        {
            switch (CurrentState)
            {
                case PrincessState.Idle:   UpdateIdle();   break;
                case PrincessState.Scared: UpdateScared(); break;
                case PrincessState.Saved:  UpdateSaved();  break;
                case PrincessState.Dead:   UpdateDead();   break;
            }
        }

        // ----------------------------------------------------------
        //  State transitions
        // ----------------------------------------------------------
        public void SetState(PrincessState newState)
        {
            if (CurrentState == newState) return;
            CurrentState = newState;

            switch (newState)
            {
                case PrincessState.Idle:
                    IsScared    = false;
                    DeathFade   = 0f;
                    SavedJumpY  = 0f;
                    _savedTimer = 0f;
                    _deathTimer = 0f;
                    break;

                case PrincessState.Scared:
                    IsScared    = true;
                    _scaredTimer = 0f;
                    EyeOpenness  = 1f;
                    break;

                case PrincessState.Saved:
                    IsScared   = false;
                    _savedTimer = 0f;
                    GameManager.Instance?.AudioManager?.PlaySFX("princess_save");
                    break;

                case PrincessState.Dead:
                    IsScared   = false;
                    _deathTimer = 0f;
                    GameManager.Instance?.AudioManager?.PlaySFX("lose");
                    StartCoroutine(DeathCoroutine());
                    break;
            }
        }

        /// <summary>Called by FluidSimulator when fluid is near (not touching).</summary>
        public void SetScared(bool scared)
        {
            if (CurrentState == PrincessState.Dead || CurrentState == PrincessState.Saved) return;

            if (scared && CurrentState != PrincessState.Scared)
            {
                SetState(PrincessState.Scared);
                GameManager.Instance?.AudioManager?.PlaySFX("scared");
            }
            else if (!scared && CurrentState == PrincessState.Scared)
            {
                SetState(PrincessState.Idle);
            }
        }

        // ----------------------------------------------------------
        //  Per-state update functions
        // ----------------------------------------------------------
        private void UpdateIdle()
        {
            _breathTimer += Time.deltaTime;
            BreathPhase   = (_breathTimer / BREATH_PERIOD) * Mathf.PI * 2f;

            // Gentle arm sway
            ArmWave = Mathf.Sin(BreathPhase * 0.5f) * 0.08f;

            // Eyes fully open
            EyeOpenness = Mathf.Lerp(EyeOpenness, 1f, Time.deltaTime * 5f);
            BrowRaise   = Mathf.Lerp(BrowRaise,   0f, Time.deltaTime * 5f);
            ShakeOffset = 0f;
        }

        private void UpdateScared()
        {
            _scaredTimer += Time.deltaTime;
            _breathTimer += Time.deltaTime;

            // Rapid horizontal shake
            ShakeOffset = Mathf.Sin(_scaredTimer * SHAKE_FREQ * Mathf.PI * 2f) * SHAKE_AMPLITUDE;

            // Wide eyes + raised brows
            EyeOpenness = Mathf.Lerp(EyeOpenness, 1.4f, Time.deltaTime * 8f);
            BrowRaise   = Mathf.Lerp(BrowRaise,   1.0f, Time.deltaTime * 8f);

            // Arms slightly raised
            ArmWave = Mathf.Sin(_scaredTimer * 6f) * 0.25f;
        }

        private void UpdateSaved()
        {
            _savedTimer += Time.deltaTime;

            // Jump arc: parabolic up-and-down
            float t = Mathf.Clamp01(_savedTimer / SAVED_JUMP_DUR);
            SavedJumpY = Mathf.Sin(t * Mathf.PI) * 0.3f;  // 0.3 world units peak height

            // Arm wave: big celebration wave
            ArmWave = Mathf.Sin(_savedTimer * 10f) * 0.6f;

            // Big smile via eye openness (renderer interprets)
            EyeOpenness = 0.7f;  // squinted happy eyes
            BrowRaise   = 0f;
            ShakeOffset = 0f;

            // After jump completes: settle back to idle-ish state
            if (_savedTimer > SAVED_JUMP_DUR + 0.5f)
            {
                _savedTimer = 0f; // loop the saved animation
            }
        }

        private void UpdateDead()
        {
            // Driven by coroutine; nothing to do in Update
        }

        // ----------------------------------------------------------
        //  Death coroutine – handles slump + screen fade
        // ----------------------------------------------------------
        private IEnumerator DeathCoroutine()
        {
            // Phase 1: slump over 0.8s
            float t = 0f;
            while (t < 0.8f)
            {
                t += Time.deltaTime;
                _deathTimer = t;
                yield return null;
            }

            // Phase 2: fade screen to black over 1.2s
            t = 0f;
            while (t < 1.2f)
            {
                t += Time.deltaTime;
                DeathFade = t / 1.2f;
                yield return null;
            }

            DeathFade = 1f;
            // GameManager already triggers the Lose screen from its own callback
        }

        // ----------------------------------------------------------
        //  Helper: world position of the princess (used by camera)
        // ----------------------------------------------------------
        public Vector3 WorldPosition => transform.position;
    }
}
