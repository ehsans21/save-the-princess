# Save the Princess – Unity Project Setup Guide

## Prerequisites

| Tool | Version |
|------|---------|
| Unity Hub | 3.x |
| Unity Editor | 2022.3 LTS (or 2023.x) |
| Android SDK | API 21+ (Android 5.0) |
| JDK | 11 or 17 |
| NDK | r23b or newer (Unity-managed NDK recommended) |

---

## Step 1 – Create a New Unity Project

1. Open **Unity Hub → New Project**
2. Template: **3D (Core)** *(not URP – we use Built-in RP)*
3. Name: `SaveThePrincess`
4. Location: wherever you cloned this repository

> **Why 3D + Built-in?** Our custom shaders (Fluid.shader, Brick.shader)
> target the Built-in Render Pipeline for maximum Android device compatibility.

---

## Step 2 – Import Project Files

Copy all folders from this repository into your Unity project's `Assets/` folder:

```
Assets/
├── Scripts/
│   ├── Core/          ← GameManager, AudioManager, ProgressManager
│   ├── Fluid/         ← FluidSimulator, FluidRenderer
│   ├── Bricks/        ← BrickManager, Brick
│   ├── Princess/      ← PrincessController, PrincessRenderer
│   ├── Level/         ← LevelData, LevelManager, LevelLoader, LevelGenerator
│   ├── UI/            ← UIManager
│   ├── Particles/     ← ParticlePool, FluidParticle
│   └── Utils/         ← ObjectPool, SafeAreaHandler, BackgroundRenderer
├── Shaders/
│   ├── Fluid.shader
│   ├── Brick.shader
│   └── Background.shader
└── Resources/
    └── Levels/
        └── levels.json     ← 100 hand-designed levels
```

Unity will **auto-import** all `.cs` and `.shader` files.

---

## Step 3 – Configure Android Build Settings

1. **File → Build Settings → Android** → click **Switch Platform**
2. Under **Player Settings** (gear icon):

### Resolution & Presentation
- Default Orientation: **Portrait**
- Allow Auto Rotation: ☐ (disable)

### Other Settings
- Package Name: `com.yourcompany.savetheprincess`
- Minimum API Level: **Android 5.0 (API 21)**
- Target API Level: **Latest (API 35)**
- Scripting Backend: **IL2CPP**
- Target Architectures: ✅ ARMv7  ✅ ARM64
- Graphics APIs: Vulkan (first), OpenGLES3 (fallback)
- Internet Access: **Not Required**

### Publishing Settings
- Create a keystore for release builds (optional for development)

---

## Step 4 – Scene Setup (Two Scenes)

### Scene A: `Bootstrap` (first scene)

**Create** → `File → New Scene` → Save as `Assets/Scenes/Bootstrap.unity`

Create one **empty GameObject** called `GameManager` and add:
- `GameManager` component
- `AudioManager` component
- `ProgressManager` component

> This scene loads first and **DontDestroyOnLoad** keeps it alive forever.
> It transitions immediately to the Game scene.

### Scene B: `Game` (main gameplay scene)

**Create** → `File → New Scene` → Save as `Assets/Scenes/Game.unity`

Create the following **GameObjects** in the Hierarchy:

```
Hierarchy
├── Main Camera
│   └── [Camera, AudioListener]
│
├── GameRoot                        ← empty root
│   ├── BrickManager               ← add BrickManager.cs
│   ├── FluidSimulator             ← add FluidSimulator.cs
│   ├── FluidRenderer              ← add FluidRenderer.cs
│   ├── Princess                   ← add PrincessController.cs + PrincessRenderer.cs
│   ├── ParticlePool               ← add ParticlePool.cs (Pool Size = 80)
│   ├── BackgroundRenderer         ← add BackgroundRenderer.cs
│   └── LevelManager               ← add LevelManager.cs
│
└── UICanvas                        ← add UIManager.cs
```

### Wire Inspector References

Select **`LevelManager`** and drag:
- FluidSimulator → `FluidSimulator` slot
- BrickManager   → `BrickManager` slot
- FluidRenderer  → `FluidRenderer` slot
- Princess       → `Princess` slot
- ParticlePool   → `ParticlePool` slot
- BackgroundRenderer → `Background` slot

Select **`FluidSimulator`** and drag:
- BrickManager → `BrickManager` slot
- ParticlePool → `ParticlePool` slot

Select **`BrickManager`** and drag:
- FluidSimulator → `FluidSimulator` slot
- ParticlePool   → `ParticlePool` slot

Select **`FluidRenderer`** — no extra refs needed (receives them via InitLevel).

Select **`GameManager`** (in Bootstrap scene or found by reference) and drag all subsystems.

### Camera Settings

Select **Main Camera**:
- Clear Flags: **Solid Color** (black background)
- Projection: **Orthographic**
- Orthographic Size: `6` (LevelManager adjusts this per level)
- Position: `(0, 0, -10)`

---

## Step 5 – Scene Order in Build Settings

1. **File → Build Settings**
2. Click **Add Open Scenes** for both `Bootstrap` and `Game`
3. Ensure order: `Bootstrap` = index 0, `Game` = index 1

**OR** (simpler approach): Use only ONE scene. Move the GameManager GO
into the Game scene and call `DontDestroyOnLoad` as before. The UIManager
will handle showing the splash screen first.

---

## Step 6 – Assign Shaders to Materials (Optional)

The shaders are referenced by name in code (`Shader.Find("SaveThePrincess/Fluid")`).
They will auto-resolve at runtime. However, for Inspector-visible materials:

1. **Assets → Create → Material** → name it `FluidMaterial`
2. Shader: `SaveThePrincess/Fluid`
3. Do the same for `BrickMaterial` (Shader: `SaveThePrincess/Brick`)

---

## Step 7 – Audio Setup (Optional – uses placeholder hooks)

The AudioManager is fully wired; just assign AudioClips in the Inspector:

| Slot | What to put there |
|------|--------------------|
| `worldMusic[0]` | Main menu ambient track |
| `worldMusic[1..5]` | Per-world background music |
| `brickBreakClip` | Stone crumble SFX |
| `waterFlowClip` | Looping water pour |
| `lavaFlowClip` | Looping lava bubbling |
| `winClip` | Fanfare jingle |
| `loseClip` | Sad sting |
| … | See AudioManager.cs for full list |

All Play*() calls work without clips (they silently no-op), so
**the game is fully playable with no audio assets**.

---

## Step 8 – Test in Editor

1. Press **Play** in Unity
2. You should see:
   - Splash screen (auto-advances after 2.5 s)
   - Main menu with 5 world buttons
   - Level select on world click
   - Gameplay with fluid flowing down through breakable bricks
   - Win/Lose screens with star rating

---

## Step 9 – Build & Run on Android

### Development build (USB debugging)
```bash
# In Unity: File → Build Settings
# ✅ Development Build
# ✅ Script Debugging (optional)
# Click "Build and Run"
```

### Release APK
```bash
# Player Settings → Publishing Settings
# Create or select a keystore
# Build Settings → Build (not "Build and Run")
# Output: SaveThePrincess.apk
```

### Install via ADB
```bash
adb install -r SaveThePrincess.apk
```

---

## Project Architecture Diagram

```
GameManager (singleton, DontDestroyOnLoad)
│
├── ProgressManager      → PlayerPrefs save/load
├── AudioManager         → SFX + music hooks
├── LevelManager         → build grid, detect win/lose
│   ├── LevelLoader      → parse levels.json
│   └── LevelGenerator   → procedural fallback
│
├── FluidSimulator       → cellular-automaton physics (12 Hz)
├── FluidRenderer        → dynamic mesh per fluid type (60 fps)
├── BrickManager         → grid of bricks, tap→destroy
├── PrincessController   → state machine (Idle/Scared/Saved/Dead)
├── PrincessRenderer     → procedural mesh drawing
├── BackgroundRenderer   → parallax gradient layers
├── ParticlePool         → object pool → FluidParticle instances
└── UIManager            → all screens (splash/menu/HUD/win/lose)
```

---

## Troubleshooting

| Problem | Fix |
|---------|-----|
| Pink shader / no shader | Ensure Built-in RP is selected (not URP) |
| Fluid not flowing | Check FluidSimulator's references are wired |
| Levels not loading | Verify `levels.json` is in `Assets/Resources/Levels/` |
| Princess invisible | PrincessRenderer.Awake() needs a valid `Shader.Find("Sprites/Default")` |
| Tap not registering | Confirm a Camera with Physics Raycaster or the Brick has a Collider |
| Screen not portrait | Player Settings → Default Orientation → Portrait |

---

## Performance Tips for Android

- **Object Pooling** is already implemented in `ParticlePool`
- **Simulation rate** (12 Hz) is decoupled from render rate (60 fps)
- **Mesh.MarkDynamic()** is set on fluid meshes for GPU streaming hint
- Keep level grid ≤ 12×16 = 192 cells for consistent 60 fps on mid-range devices
- Use **Release** build mode with IL2CPP for ~2–3× faster C# execution vs Mono

---

*Happy saving the princess! 👑*
