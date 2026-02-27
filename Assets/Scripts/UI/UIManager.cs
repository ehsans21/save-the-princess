using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using System.Collections.Generic;
using SaveThePrincess;

namespace SaveThePrincess
{
    // ============================================================
    //  UIManager  –  owns ALL UI screens and drives transitions.
    //
    //  All UI is built procedurally using Unity's uGUI system.
    //  No external prefabs required – everything is created at
    //  runtime from code.
    //
    //  Screens managed:
    //    • Splash
    //    • Main Menu (world map)
    //    • Level Select (per world)
    //    • Gameplay HUD
    //    • Pause overlay
    //    • Win screen
    //    • Lose screen
    // ============================================================
    public class UIManager : MonoBehaviour
    {
        // ----------------------------------------------------------
        //  Canvas reference (created in Awake)
        // ----------------------------------------------------------
        private Canvas    _canvas;
        private Transform _uiRoot;

        // Screen containers
        private GameObject _splashScreen;
        private GameObject _mainMenuScreen;
        private GameObject _levelSelectScreen;
        private GameObject _gameplayHUD;
        private GameObject _pauseOverlay;
        private GameObject _winScreen;
        private GameObject _loseScreen;

        // HUD elements (updated during gameplay)
        private Text       _movesText;
        private Text       _worldLevelText;

        // Star display on win screen
        private Image[]    _winStars = new Image[3];

        // Reusable style sizes
        private const float BTN_W  = 260f;
        private const float BTN_H  = 70f;
        private const float TITLE_SIZE = 48f;
        private const float LABEL_SIZE = 26f;

        // ----------------------------------------------------------
        //  Awake – build full UI hierarchy
        // ----------------------------------------------------------
        private void Awake()
        {
            BuildCanvas();
            BuildAllScreens();
            HideAll();
        }

        // ----------------------------------------------------------
        //  Screen transitions
        // ----------------------------------------------------------
        public void ShowSplash()        { HideAll(); ShowScreen(_splashScreen);
                                          StartCoroutine(AutoAdvanceSplash()); }
        public void ShowMainMenu()      { HideAll(); ShowScreen(_mainMenuScreen); }
        public void ShowLevelSelect(int world) { HideAll(); PopulateLevelSelect(world);
                                                 ShowScreen(_levelSelectScreen); }
        public void ShowGameplay()      { HideAll(); ShowScreen(_gameplayHUD); }
        public void ShowPauseOverlay(bool show) { _pauseOverlay?.SetActive(show); }

        public void ShowWinScreen(int stars, int world, int level)
        {
            HideAll();
            ConfigureWinScreen(stars, world, level);
            ShowScreen(_winScreen);
        }

        public void ShowLoseScreen(int world, int level)
        {
            HideAll();
            ConfigureLoseScreen(world, level);
            ShowScreen(_loseScreen);
        }

        // ----------------------------------------------------------
        //  HUD updates (called during gameplay)
        // ----------------------------------------------------------
        public void UpdateMoveCount(int moves)
        {
            if (_movesText != null) _movesText.text = $"Moves: {moves}";
        }

        // ----------------------------------------------------------
        //  Canvas bootstrap
        // ----------------------------------------------------------
        private void BuildCanvas()
        {
            GameObject canvasGO = new GameObject("UICanvas");
            canvasGO.transform.SetParent(transform);
            _canvas = canvasGO.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 100;

            CanvasScaler scaler = canvasGO.AddComponent<CanvasScaler>();
            scaler.uiScaleMode            = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution    = new Vector2(1080, 1920);
            scaler.screenMatchMode        = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight     = 0.5f;

            canvasGO.AddComponent<GraphicRaycaster>();
            _uiRoot = canvasGO.transform;

            // Safe area handler
            SafeAreaHandler safe = canvasGO.AddComponent<SafeAreaHandler>();
        }

        // ----------------------------------------------------------
        //  Build all screen GameObjects
        // ----------------------------------------------------------
        private void BuildAllScreens()
        {
            _splashScreen       = BuildSplashScreen();
            _mainMenuScreen     = BuildMainMenuScreen();
            _levelSelectScreen  = BuildLevelSelectScreen();
            _gameplayHUD        = BuildGameplayHUD();
            _pauseOverlay       = BuildPauseOverlay();
            _winScreen          = BuildWinScreen();
            _loseScreen         = BuildLoseScreen();
        }

        // ----------------------------------------------------------
        //  SPLASH SCREEN
        // ----------------------------------------------------------
        private GameObject BuildSplashScreen()
        {
            var go = MakePanel("SplashScreen", new Color(0.05f, 0.05f, 0.15f));

            // Game title
            MakeText(go.transform, "Save the Princess",
                     Vector2.zero, new Vector2(900f, 120f), 64f,
                     Color.white, FontStyle.Bold, AnchorPreset.MiddleCenter, new Vector2(0, 80f));

            // Tagline
            MakeText(go.transform, "Break bricks. Drain the fluid. Save her!",
                     Vector2.zero, new Vector2(800f, 60f), 28f,
                     new Color(0.8f, 0.8f, 1.0f), FontStyle.Normal,
                     AnchorPreset.MiddleCenter, new Vector2(0, -10f));

            // Loading indicator
            MakeText(go.transform, "Loading...",
                     Vector2.zero, new Vector2(400f, 50f), 22f,
                     new Color(0.6f, 0.6f, 0.6f), FontStyle.Normal,
                     AnchorPreset.MiddleCenter, new Vector2(0, -160f));

            return go;
        }

        private IEnumerator AutoAdvanceSplash()
        {
            yield return new WaitForSeconds(2.5f);
            GameManager.Instance?.ChangeState(GameManager.GameState.MainMenu);
            ShowMainMenu();
        }

        // ----------------------------------------------------------
        //  MAIN MENU
        // ----------------------------------------------------------
        private GameObject BuildMainMenuScreen()
        {
            var go = MakePanel("MainMenu", new Color(0.06f, 0.08f, 0.20f));

            MakeText(go.transform, "Save the Princess",
                     Vector2.zero, new Vector2(900f, 100f), TITLE_SIZE,
                     Color.white, FontStyle.Bold, AnchorPreset.MiddleCenter, new Vector2(0, 350f));

            // World buttons
            string[] worldNames = { "World 1: Water",  "World 2: Lava",
                                     "World 3: Oil",    "World 4: Acid",
                                     "World 5: Mixed" };
            Color[] worldColors = {
                new Color(0.2f, 0.5f, 0.9f),
                new Color(0.9f, 0.3f, 0.1f),
                new Color(0.1f, 0.1f, 0.1f),
                new Color(0.2f, 0.7f, 0.2f),
                new Color(0.6f, 0.1f, 0.7f)
            };

            for (int i = 0; i < 5; i++)
            {
                int worldNum = i + 1;
                float yPos   = 180f - i * 95f;
                MakeButton(go.transform, worldNames[i], worldColors[i],
                           BTN_W, BTN_H, new Vector2(0, yPos),
                           () => GameManager.Instance?.GoToLevelSelect(worldNum));
            }

            // Settings placeholder
            MakeButton(go.transform, "Reset Progress", new Color(0.5f, 0.2f, 0.2f),
                       BTN_W * 0.6f, BTN_H * 0.7f, new Vector2(0, -310f),
                       () => GameManager.Instance?.ProgressManager?.ResetAllProgress());

            return go;
        }

        // ----------------------------------------------------------
        //  LEVEL SELECT
        // ----------------------------------------------------------
        private GameObject BuildLevelSelectScreen()
        {
            var go = MakePanel("LevelSelect", new Color(0.05f, 0.07f, 0.18f));
            // Title text (updated when world changes)
            MakeText(go.transform, "Select Level",
                     Vector2.zero, new Vector2(800f, 80f), TITLE_SIZE,
                     Color.white, FontStyle.Bold, AnchorPreset.MiddleCenter, new Vector2(0, 400f));

            // Back button
            MakeButton(go.transform, "← Back", new Color(0.3f, 0.3f, 0.4f),
                       140f, 60f, new Vector2(-400f, 400f),
                       () => GameManager.Instance?.GoToMainMenu());

            // Placeholder: buttons are created in PopulateLevelSelect()
            return go;
        }

        private void PopulateLevelSelect(int world)
        {
            // Remove existing buttons
            foreach (Transform child in _levelSelectScreen.transform)
            {
                if (child.name.StartsWith("LvlBtn_")) Destroy(child.gameObject);
            }

            int cols = 5, rows = 4;
            float startX = -280f, startY = 250f;
            float gapX = 120f, gapY = 110f;

            for (int l = 1; l <= 20; l++)
            {
                int row = (l - 1) / cols;
                int col = (l - 1) % cols;
                float x = startX + col * gapX;
                float y = startY - row * gapY;

                bool unlocked = GameManager.Instance?.ProgressManager?.IsLevelUnlocked(world, l) ?? false;
                int  stars    = GameManager.Instance?.ProgressManager?.GetStars(world, l) ?? 0;

                Color btnColor = unlocked
                                 ? new Color(0.25f, 0.55f, 0.95f)
                                 : new Color(0.25f, 0.25f, 0.30f);

                int capturedL = l, capturedW = world;
                var btn = MakeButton(_levelSelectScreen.transform,
                                     unlocked ? l.ToString() : "🔒",
                                     btnColor, 100f, 90f, new Vector2(x, y),
                                     unlocked
                                         ? () => GameManager.Instance?.StartLevel(capturedW, capturedL)
                                         : (System.Action)(() => {}));
                btn.name = $"LvlBtn_{l}";

                // Star row under each button
                if (unlocked && stars > 0)
                {
                    for (int s = 0; s < 3; s++)
                    {
                        var star = MakeImage(_levelSelectScreen.transform,
                                             s < stars ? new Color(1f, 0.85f, 0f) : new Color(0.3f, 0.3f, 0.3f),
                                             20f, 20f,
                                             new Vector2(x - 20f + s * 20f, y - 48f));
                        star.name = $"LvlBtn_{l}";
                    }
                }
            }
        }

        // ----------------------------------------------------------
        //  GAMEPLAY HUD
        // ----------------------------------------------------------
        private GameObject BuildGameplayHUD()
        {
            var go = new GameObject("GameplayHUD");
            go.transform.SetParent(_uiRoot);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;

            // Pause button (top-left)
            MakeButton(go.transform, "II", new Color(0.2f, 0.2f, 0.3f, 0.8f),
                       80f, 80f, Vector2.zero,
                       () => GameManager.Instance?.TogglePause(),
                       AnchorPreset.TopLeft, new Vector2(60f, -50f));

            // World-Level label (top-centre)
            _worldLevelText = MakeText(go.transform, "W1 - L1",
                                        Vector2.zero, new Vector2(300f, 60f), LABEL_SIZE,
                                        Color.white, FontStyle.Bold,
                                        AnchorPreset.TopCenter, new Vector2(0f, -45f));

            // Moves counter (top-right)
            _movesText = MakeText(go.transform, "Moves: 0",
                                   Vector2.zero, new Vector2(220f, 60f), LABEL_SIZE,
                                   Color.white, FontStyle.Normal,
                                   AnchorPreset.TopRight, new Vector2(-60f, -45f));

            // Hint button (bottom-right)
            MakeButton(go.transform, "Hint", new Color(0.7f, 0.65f, 0.1f, 0.85f),
                       110f, 70f, Vector2.zero,
                       () => GameManager.Instance?.UseHint(),
                       AnchorPreset.BottomRight, new Vector2(-70f, 60f));

            return go;
        }

        // ----------------------------------------------------------
        //  PAUSE OVERLAY
        // ----------------------------------------------------------
        private GameObject BuildPauseOverlay()
        {
            var go = MakePanel("PauseOverlay", new Color(0, 0, 0, 0.7f));

            MakeText(go.transform, "PAUSED",
                     Vector2.zero, new Vector2(600f, 100f), TITLE_SIZE,
                     Color.white, FontStyle.Bold, AnchorPreset.MiddleCenter, new Vector2(0, 150f));

            MakeButton(go.transform, "Resume",  new Color(0.2f, 0.7f, 0.3f), BTN_W, BTN_H, new Vector2(0,  30f),
                       () => GameManager.Instance?.TogglePause());
            MakeButton(go.transform, "Restart", new Color(0.7f, 0.5f, 0.1f), BTN_W, BTN_H, new Vector2(0, -70f),
                       () => { GameManager.Instance?.TogglePause(); GameManager.Instance?.RestartLevel(); });
            MakeButton(go.transform, "Menu",    new Color(0.5f, 0.2f, 0.2f), BTN_W, BTN_H, new Vector2(0,-170f),
                       () => { GameManager.Instance?.TogglePause(); GameManager.Instance?.GoToMainMenu(); });

            go.SetActive(false);
            return go;
        }

        // ----------------------------------------------------------
        //  WIN SCREEN
        // ----------------------------------------------------------
        private GameObject BuildWinScreen()
        {
            var go = MakePanel("WinScreen", new Color(0.05f, 0.18f, 0.08f, 0.95f));

            MakeText(go.transform, "Level Complete!",
                     Vector2.zero, new Vector2(800f, 100f), TITLE_SIZE,
                     new Color(0.9f, 1f, 0.4f), FontStyle.Bold,
                     AnchorPreset.MiddleCenter, new Vector2(0, 250f));

            // Star row
            for (int i = 0; i < 3; i++)
            {
                float xPos = -110f + i * 110f;
                _winStars[i] = MakeImage(go.transform, new Color(0.4f, 0.4f, 0.4f),
                                          80f, 80f, new Vector2(xPos, 120f));
            }

            MakeButton(go.transform, "Next Level", new Color(0.3f, 0.7f, 0.3f), BTN_W, BTN_H, new Vector2(0, -30f),
                       () => GameManager.Instance?.LoadNextLevel());
            MakeButton(go.transform, "Retry",      new Color(0.7f, 0.55f, 0.1f), BTN_W, BTN_H, new Vector2(0,-120f),
                       () => GameManager.Instance?.RestartLevel());
            MakeButton(go.transform, "Menu",       new Color(0.4f, 0.3f, 0.3f), BTN_W, BTN_H, new Vector2(0,-210f),
                       () => GameManager.Instance?.GoToMainMenu());

            return go;
        }

        private void ConfigureWinScreen(int stars, int world, int level)
        {
            Color gold  = new Color(1f, 0.85f, 0f);
            Color grey  = new Color(0.3f, 0.3f, 0.3f);
            for (int i = 0; i < 3; i++)
                if (_winStars[i] != null)
                    _winStars[i].color = (i < stars) ? gold : grey;
        }

        // ----------------------------------------------------------
        //  LOSE SCREEN
        // ----------------------------------------------------------
        private GameObject BuildLoseScreen()
        {
            var go = MakePanel("LoseScreen", new Color(0.15f, 0.04f, 0.04f, 0.95f));

            MakeText(go.transform, "Oh no...",
                     Vector2.zero, new Vector2(700f, 100f), TITLE_SIZE,
                     new Color(1f, 0.4f, 0.3f), FontStyle.Bold,
                     AnchorPreset.MiddleCenter, new Vector2(0, 200f));
            MakeText(go.transform, "The princess was swept away!",
                     Vector2.zero, new Vector2(700f, 60f), LABEL_SIZE,
                     Color.white, FontStyle.Normal,
                     AnchorPreset.MiddleCenter, new Vector2(0, 120f));

            MakeButton(go.transform, "Try Again", new Color(0.8f, 0.3f, 0.2f), BTN_W, BTN_H, new Vector2(0,   0f),
                       () => GameManager.Instance?.RestartLevel());
            MakeButton(go.transform, "Menu",      new Color(0.4f, 0.3f, 0.3f), BTN_W, BTN_H, new Vector2(0,-100f),
                       () => GameManager.Instance?.GoToMainMenu());

            return go;
        }

        private void ConfigureLoseScreen(int world, int level) { /* could show level name etc. */ }

        // ----------------------------------------------------------
        //  Helpers – show/hide
        // ----------------------------------------------------------
        private void HideAll()
        {
            _splashScreen?     .SetActive(false);
            _mainMenuScreen?   .SetActive(false);
            _levelSelectScreen?.SetActive(false);
            _gameplayHUD?      .SetActive(false);
            _pauseOverlay?     .SetActive(false);
            _winScreen?        .SetActive(false);
            _loseScreen?       .SetActive(false);
        }

        private void ShowScreen(GameObject screen) => screen?.SetActive(true);

        // ----------------------------------------------------------
        //  uGUI factory helpers
        // ----------------------------------------------------------

        private enum AnchorPreset
        {
            MiddleCenter, TopLeft, TopCenter, TopRight,
            BottomRight, BottomLeft
        }

        private GameObject MakePanel(string name, Color bg)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_uiRoot);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;

            var img = go.AddComponent<Image>();
            img.color = bg;
            return go;
        }

        private Text MakeText(Transform parent, string content,
                               Vector2 anchorPos, Vector2 size, float fontSize,
                               Color color, FontStyle style,
                               AnchorPreset anchor = AnchorPreset.MiddleCenter,
                               Vector2 offset = default)
        {
            var go = new GameObject("Text_" + content.Substring(0, Mathf.Min(content.Length, 12)));
            go.transform.SetParent(parent);

            var rt = go.AddComponent<RectTransform>();
            ApplyAnchor(rt, anchor, offset);
            rt.sizeDelta = size;

            var txt = go.AddComponent<Text>();
            txt.text       = content;
            txt.fontSize   = (int)fontSize;
            txt.color      = color;
            txt.fontStyle  = style;
            txt.alignment  = TextAnchor.MiddleCenter;
            txt.font       = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return txt;
        }

        private GameObject MakeButton(Transform parent, string label, Color bgColor,
                                       float w, float h, Vector2 anchoredPos,
                                       System.Action onClick,
                                       AnchorPreset anchor = AnchorPreset.MiddleCenter,
                                       Vector2 offset = default)
        {
            var go = new GameObject("Btn_" + label);
            go.transform.SetParent(parent);

            var rt = go.AddComponent<RectTransform>();
            ApplyAnchor(rt, anchor, offset != default ? offset : anchoredPos);
            rt.sizeDelta = new Vector2(w, h);

            var img = go.AddComponent<Image>();
            img.color = bgColor;

            var btn = go.AddComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.highlightedColor = bgColor * 1.15f;
            cb.pressedColor     = bgColor * 0.75f;
            btn.colors = cb;
            if (onClick != null) btn.onClick.AddListener(() => onClick());

            // Label
            MakeText(go.transform, label, Vector2.zero, new Vector2(w - 10f, h - 8f),
                     Mathf.Min(26f, h * 0.45f), Color.white, FontStyle.Bold);

            return go;
        }

        private Image MakeImage(Transform parent, Color color, float w, float h, Vector2 pos)
        {
            var go = new GameObject("Img");
            go.transform.SetParent(parent);
            var rt = go.AddComponent<RectTransform>();
            ApplyAnchor(rt, AnchorPreset.MiddleCenter, pos);
            rt.sizeDelta = new Vector2(w, h);
            var img = go.AddComponent<Image>();
            img.color = color;
            return img;
        }

        private void ApplyAnchor(RectTransform rt, AnchorPreset preset, Vector2 offset)
        {
            switch (preset)
            {
                case AnchorPreset.MiddleCenter:
                    rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); break;
                case AnchorPreset.TopLeft:
                    rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); break;
                case AnchorPreset.TopCenter:
                    rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f); break;
                case AnchorPreset.TopRight:
                    rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f); break;
                case AnchorPreset.BottomRight:
                    rt.anchorMin = rt.anchorMax = new Vector2(1f, 0f); break;
                case AnchorPreset.BottomLeft:
                    rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f); break;
            }
            rt.anchoredPosition = offset;
        }
    }
}
