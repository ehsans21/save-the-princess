using UnityEngine;
using System;
using SaveThePrincess;

namespace SaveThePrincess
{
    // ============================================================
    //  GameManager  –  singleton that owns the top-level game state
    //  machine and acts as the coordination hub for all subsystems.
    //
    //  Place this on a persistent "GameManager" GameObject in your
    //  Bootstrap scene (the first scene loaded).  Drag all
    //  subsystem references into the Inspector slots.
    // ============================================================
    public class GameManager : MonoBehaviour
    {
        // ----------------------------------------------------------
        //  Singleton
        // ----------------------------------------------------------
        public static GameManager Instance { get; private set; }

        // ----------------------------------------------------------
        //  Game state
        // ----------------------------------------------------------
        public enum GameState
        {
            Splash,       // Initial splash screen
            MainMenu,     // World-map / main menu
            LevelSelect,  // Level grid for a world
            Playing,      // Active gameplay
            Paused,       // Gameplay paused
            Won,          // Level cleared
            Lost          // Princess died
        }

        public GameState CurrentState { get; private set; } = GameState.Splash;

        /// <summary>Fired whenever the state changes.</summary>
        public static event Action<GameState> OnStateChanged;

        // ----------------------------------------------------------
        //  Subsystem references (drag into Inspector)
        // ----------------------------------------------------------
        [Header("Core Subsystems")]
        public LevelManager       LevelManager;
        public UIManager          UIManager;
        public AudioManager       AudioManager;
        public ProgressManager    ProgressManager;
        public FluidSimulator     FluidSimulator;
        public BrickManager       BrickManager;
        public FluidRenderer      FluidRenderer;
        public PrincessController Princess;
        public ParticlePool       ParticlePool;
        public BackgroundRenderer BackgroundRenderer;

        // ----------------------------------------------------------
        //  Current level tracking
        // ----------------------------------------------------------
        public int CurrentWorld { get; private set; } = 1;
        public int CurrentLevel { get; private set; } = 1;
        public int MovesUsed    { get; private set; } = 0;

        // ----------------------------------------------------------
        //  Unity lifecycle
        // ----------------------------------------------------------
        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            // Android performance settings
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Screen.orientation  = ScreenOrientation.Portrait;

            // Ensure quality settings are mobile-friendly
            QualitySettings.vSyncCount = 0;
        }

        private void Start()
        {
            ProgressManager?.Initialize();
            AudioManager?.Initialize();
            LevelLoader.LoadAllLevels();

            ChangeState(GameState.Splash);
            UIManager?.ShowSplash();
        }

        // ----------------------------------------------------------
        //  State machine
        // ----------------------------------------------------------
        public void ChangeState(GameState newState)
        {
            GameState prev = CurrentState;
            CurrentState   = newState;

            Debug.Log($"[GameManager] {prev} → {newState}");

            switch (newState)
            {
                case GameState.Playing:
                    Time.timeScale = 1f;
                    break;

                case GameState.Paused:
                    Time.timeScale = 0f;
                    break;

                case GameState.Won:
                case GameState.Lost:
                    Time.timeScale = 0f;
                    AudioManager?.StopBackgroundMusic();
                    break;

                case GameState.MainMenu:
                case GameState.LevelSelect:
                case GameState.Splash:
                    Time.timeScale = 1f;
                    break;
            }

            OnStateChanged?.Invoke(newState);
        }

        // ----------------------------------------------------------
        //  Level control
        // ----------------------------------------------------------
        /// <summary>Starts (or restarts) a specific level.</summary>
        public void StartLevel(int world, int level)
        {
            CurrentWorld = world;
            CurrentLevel = level;
            MovesUsed    = 0;

            // Load level geometry & fluid
            LevelManager?.LoadLevel(world, level);

            // Background & music
            BackgroundRenderer?.SetWorld(world);
            AudioManager?.PlayBackgroundMusic(world);

            ChangeState(GameState.Playing);
            UIManager?.ShowGameplay();
        }

        /// <summary>Called by BrickManager after every valid tap.</summary>
        public void RegisterMove()
        {
            if (CurrentState != GameState.Playing) return;
            MovesUsed++;
            UIManager?.UpdateMoveCount(MovesUsed);
        }

        // ----------------------------------------------------------
        //  Win / Lose
        // ----------------------------------------------------------
        public void TriggerWin()
        {
            if (CurrentState != GameState.Playing) return;

            int stars = CalculateStars();
            ProgressManager?.SaveLevelResult(CurrentWorld, CurrentLevel, stars, MovesUsed);

            AudioManager?.PlaySFX("win");
            Princess?.SetState(PrincessController.PrincessState.Saved);

            ChangeState(GameState.Won);
            UIManager?.ShowWinScreen(stars, CurrentWorld, CurrentLevel);
        }

        public void TriggerLoss()
        {
            if (CurrentState != GameState.Playing) return;

            AudioManager?.PlaySFX("lose");
            Princess?.SetState(PrincessController.PrincessState.Dead);

            ChangeState(GameState.Lost);
            UIManager?.ShowLoseScreen(CurrentWorld, CurrentLevel);
        }

        // ----------------------------------------------------------
        //  Navigation helpers called by UI buttons
        // ----------------------------------------------------------
        public void RestartLevel()    => StartLevel(CurrentWorld, CurrentLevel);

        public void LoadNextLevel()
        {
            int nw = CurrentWorld, nl = CurrentLevel + 1;
            if (nl > 20) { nl = 1; nw++; }
            if (nw > 5)  { GoToMainMenu(); return; }
            if (!(ProgressManager?.IsLevelUnlocked(nw, nl) ?? true)) { GoToMainMenu(); return; }
            StartLevel(nw, nl);
        }

        public void GoToMainMenu()
        {
            FluidSimulator?.Reset();
            BrickManager?.Reset();
            FluidRenderer?.Reset();
            ChangeState(GameState.MainMenu);
            UIManager?.ShowMainMenu();
        }

        public void GoToLevelSelect(int world)
        {
            ChangeState(GameState.LevelSelect);
            UIManager?.ShowLevelSelect(world);
        }

        public void TogglePause()
        {
            if (CurrentState == GameState.Playing)
            {
                ChangeState(GameState.Paused);
                UIManager?.ShowPauseOverlay(true);
            }
            else if (CurrentState == GameState.Paused)
            {
                ChangeState(GameState.Playing);
                UIManager?.ShowPauseOverlay(false);
            }
        }

        // ----------------------------------------------------------
        //  Hint system (shows one breakable brick that should be tapped)
        // ----------------------------------------------------------
        public void UseHint()
        {
            // Simple hint: flash the first breakable brick adjacent to a fluid cell
            // The actual visual is handled by BrickManager
            Debug.Log("[GameManager] Hint used.");
            // TODO: deduct hint tokens from ProgressManager
        }

        // ----------------------------------------------------------
        //  Private helpers
        // ----------------------------------------------------------
        private int CalculateStars()
        {
            if (LevelManager?.CurrentLevelData == null) return 1;
            int[] thr = LevelManager.CurrentLevelData.starThresholds;
            if (thr == null || thr.Length < 2) return 1;

            if (MovesUsed <= thr[0]) return 3;
            if (MovesUsed <= thr[1]) return 2;
            return 1;
        }
    }
}
