# Build & Deploy – Save the Princess (Android)

## Quick Start (USB-connected device)

```bash
# 1. Enable USB debugging on your Android device
#    Settings → Developer Options → USB Debugging: ON

# 2. In Unity:
#    File → Build Settings → Android → Switch Platform
#    ☑ Development Build (for first test)
#    Click "Build and Run"

# 3. Unity will compile and push the APK to your device automatically
```

---

## Manual ADB Workflow

```bash
# Verify device is connected
adb devices

# Install APK
adb install -r build/SaveThePrincess.apk

# Launch via ADB
adb shell am start -n com.yourcompany.savetheprincess/com.unity3d.player.UnityPlayerActivity

# View logcat (filter to game logs)
adb logcat -s Unity:V GameManager:V FluidSimulator:V
```

---

## Release Build Checklist

Before submitting to Google Play:

- [ ] Package name set: `com.yourcompany.savetheprincess`
- [ ] Version Code incremented in Player Settings
- [ ] Version Name set (e.g. `1.0.0`)
- [ ] Keystore created and configured (Player Settings → Publishing)
- [ ] IL2CPP scripting backend selected
- [ ] ARM64 architecture ticked (required for Play Store since Aug 2019)
- [ ] Minification enabled (Release mode)
- [ ] Strip Engine Code: enabled
- [ ] Development Build: ☐ (disabled for release)
- [ ] Internet Access: Not Required

### Build the signed APK / AAB

```bash
# Android App Bundle (recommended for Play Store)
# Build Settings → ☑ Build App Bundle (Google Play)
# Output: SaveThePrincess.aab
```

---

## Player Settings Reference

```
Edit → Project Settings → Player → Android tab

Company Name:       YourCompany
Product Name:       Save the Princess
Package Name:       com.yourcompany.savetheprincess
Version:            1.0.0
Bundle Version Code: 1

Resolution:
  Default Orientation: Portrait
  ☐ Use 32-bit Display Buffer

Graphics APIs:
  1. Vulkan
  2. OpenGLES3

Minimum API Level:  Android 5.0 (API 21)
Target API Level:   Automatic (highest installed)

Scripting Backend:  IL2CPP
Api Compatibility:  .NET Standard 2.1
Target Architectures:
  ☑ ARMv7
  ☑ ARM64

Strip Engine Code:  ☑ (release only)
Managed Stripping Level: Medium
```

---

## CI/CD with GitHub Actions (optional)

```yaml
# .github/workflows/android-build.yml
name: Android Build

on: [push]

jobs:
  build:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v3
      - uses: game-ci/unity-builder@v2
        with:
          unityVersion: 2022.3.x
          targetPlatform: Android
          buildName: SaveThePrincess
        env:
          UNITY_LICENSE: ${{ secrets.UNITY_LICENSE }}
          UNITY_EMAIL: ${{ secrets.UNITY_EMAIL }}
          UNITY_PASSWORD: ${{ secrets.UNITY_PASSWORD }}
      - uses: actions/upload-artifact@v3
        with:
          name: Build-Android
          path: build/Android
```

---

## Performance Profiling

```bash
# Connect Unity Profiler to device
# Window → Analysis → Profiler → Connect to Player

# Or use ADB to capture systrace
python systrace.py -t 10 gfx view -o trace.html

# Target metrics for this game:
#   GPU frame time:  < 16.6 ms  (60 fps)
#   Main thread:     < 10 ms
#   Particle count:  < 80 active at once (enforced by pool)
#   DrawCalls/frame: < 20 (5 fluid layers + bricks + UI + BG)
```

---

## Minimum Hardware Targets

| Device Class | Examples | Expected FPS |
|---|---|---|
| Low-end (2017) | Redmi 4A, Moto E4 | 45–60 |
| Mid-range (2019) | Redmi Note 7, Samsung A30 | 60 |
| Flagship (2021+) | Samsung S21, Pixel 6 | 60 locked |

The cellular-automaton simulation at 12 Hz and pooled particles keep
CPU/GPU usage well within reach of low-end Android devices.

---

## Screen Size Support

The game handles screen size via:

1. **Camera orthographic size** – `LevelManager.CentreCamera()` auto-fits
   the grid to the viewport with 20% padding.

2. **Safe area** – `SafeAreaHandler.cs` adjusts the UI Canvas insets
   for notched displays (Galaxy S-series punch-hole, iPhone-style notch
   on Android OEM devices).

3. **Canvas Scaler** – configured at 1080×1920 reference resolution with
   `MatchWidthOrHeight = 0.5` so both tall and wide phones look correct.

Tested reference resolutions: 720×1280, 1080×1920, 1440×3200.
