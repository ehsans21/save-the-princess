using UnityEngine;

namespace SaveThePrincess
{
    // ============================================================
    //  SafeAreaHandler  –  adjusts a RectTransform to respect the
    //  device's safe area (notches, home-bar, rounded corners).
    //
    //  Attach this MonoBehaviour to the Canvas root or any panel
    //  that should respect safe areas.  It applies the inset once
    //  on Awake and again whenever the screen orientation changes.
    //
    //  Usage:
    //    Add to the Canvas GameObject via UIManager.BuildCanvas().
    //    Works on Android API 28+ (Display Cutout support).
    // ============================================================
    [RequireComponent(typeof(RectTransform))]
    public class SafeAreaHandler : MonoBehaviour
    {
        private RectTransform _panel;
        private Rect          _lastSafeArea = Rect.zero;
        private Vector2Int    _lastScreenSize;
        private ScreenOrientation _lastOrientation;

        // ----------------------------------------------------------
        //  Unity lifecycle
        // ----------------------------------------------------------
        private void Awake()
        {
            _panel = GetComponent<RectTransform>();
            ApplySafeArea();
        }

        private void Update()
        {
            // Re-apply if screen dimensions or orientation have changed
            // (e.g., split-screen mode, external display)
            if (Screen.safeArea        != _lastSafeArea     ||
                Screen.width           != _lastScreenSize.x ||
                Screen.height          != _lastScreenSize.y ||
                Screen.orientation     != _lastOrientation)
            {
                ApplySafeArea();
            }
        }

        // ----------------------------------------------------------
        //  Apply safe-area inset to this RectTransform
        // ----------------------------------------------------------
        private void ApplySafeArea()
        {
            Rect safe = Screen.safeArea;

            _lastSafeArea    = safe;
            _lastScreenSize  = new Vector2Int(Screen.width, Screen.height);
            _lastOrientation = Screen.orientation;

            // Convert safe area pixel coords to normalised anchors
            float screenW = Screen.width;
            float screenH = Screen.height;

            Vector2 anchorMin = new Vector2(safe.x     / screenW, safe.y     / screenH);
            Vector2 anchorMax = new Vector2((safe.x + safe.width)  / screenW,
                                            (safe.y + safe.height) / screenH);

            // Clamp to 0..1 to avoid floating-point edge cases
            anchorMin.x = Mathf.Clamp01(anchorMin.x);
            anchorMin.y = Mathf.Clamp01(anchorMin.y);
            anchorMax.x = Mathf.Clamp01(anchorMax.x);
            anchorMax.y = Mathf.Clamp01(anchorMax.y);

            _panel.anchorMin = anchorMin;
            _panel.anchorMax = anchorMax;

            // Reset offset so panel fills exactly the anchor rectangle
            _panel.offsetMin = Vector2.zero;
            _panel.offsetMax = Vector2.zero;

            Debug.Log($"[SafeArea] Applied: min={anchorMin}, max={anchorMax}  " +
                      $"(screen {screenW}×{screenH}, safe {safe})");
        }
    }
}
