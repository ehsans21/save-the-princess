using UnityEngine;
using System.Collections.Generic;

namespace SaveThePrincess
{
    // ============================================================
    //  AudioManager  –  placeholder audio hooks
    //
    //  All Play*() methods are wired up and ready to use; simply
    //  assign AudioClips in the Inspector (or via Resources.Load)
    //  and the calls will work.  Structural comments mark where
    //  each real audio clip should go.
    // ============================================================
    public class AudioManager : MonoBehaviour
    {
        // ----------------------------------------------------------
        //  Inspector-assignable clips
        //  [ AUDIO HOOK – assign clips in Unity Inspector ]
        // ----------------------------------------------------------
        [Header("Background Music")]
        [Tooltip("One track per world; index 0 = main menu")]
        public AudioClip[] worldMusic;          // AUDIO: calm/ambient theme per world

        [Header("UI Sounds")]
        public AudioClip uiTapClip;             // AUDIO: soft UI tap click
        public AudioClip uiBackClip;            // AUDIO: back/cancel whoosh
        public AudioClip starEarnClip;          // AUDIO: cheerful star collect jingle

        [Header("Brick SFX")]
        public AudioClip brickBreakClip;        // AUDIO: stone crumble crack
        public AudioClip brickCrackClip;        // AUDIO: subtle fissure crack (strong brick)
        public AudioClip explosionClip;         // AUDIO: small explosion pop
        public AudioClip glassBreakClip;        // AUDIO: glass shatter

        [Header("Fluid SFX")]
        public AudioClip waterFlowClip;         // AUDIO: continuous water trickle (loop)
        public AudioClip lavaFlowClip;          // AUDIO: thick lava bubbling (loop)
        public AudioClip oilFlowClip;           // AUDIO: viscous oil pour (loop)
        public AudioClip acidFlowClip;          // AUDIO: sizzling acid hiss (loop)
        public AudioClip fluidSplashClip;       // AUDIO: liquid splash impact
        public AudioClip reactionClip;          // AUDIO: chemical reaction sizzle

        [Header("Princess SFX")]
        public AudioClip princessScaredClip;    // AUDIO: gasp / "Help!"
        public AudioClip princessSavedClip;     // AUDIO: cheer / "Yay!" jingle
        public AudioClip princessDeathClip;     // AUDIO: sad melodic sting

        [Header("Win / Lose")]
        public AudioClip winClip;               // AUDIO: triumphant fanfare
        public AudioClip loseClip;              // AUDIO: descending sad tone

        // ----------------------------------------------------------
        //  Audio sources
        // ----------------------------------------------------------
        private AudioSource _musicSource;
        private AudioSource _sfxSource;
        private AudioSource _loopSource;    // for continuous fluid sounds

        // Named SFX map for convenience (maps string keys to clips)
        private Dictionary<string, AudioClip> _sfxMap;

        // ----------------------------------------------------------
        //  Volume settings (0..1) saved to PlayerPrefs
        // ----------------------------------------------------------
        public float MusicVolume
        {
            get => PlayerPrefs.GetFloat("vol_music", 0.75f);
            set { PlayerPrefs.SetFloat("vol_music", value); ApplyVolumes(); }
        }
        public float SfxVolume
        {
            get => PlayerPrefs.GetFloat("vol_sfx", 1.0f);
            set { PlayerPrefs.SetFloat("vol_sfx", value); ApplyVolumes(); }
        }

        // ----------------------------------------------------------
        //  Initialisation
        // ----------------------------------------------------------
        public void Initialize()
        {
            // Create AudioSource components on this GameObject
            _musicSource = gameObject.AddComponent<AudioSource>();
            _musicSource.loop   = true;
            _musicSource.volume = MusicVolume;

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.volume      = SfxVolume;

            _loopSource = gameObject.AddComponent<AudioSource>();
            _loopSource.loop        = true;
            _loopSource.playOnAwake = false;
            _loopSource.volume      = SfxVolume * 0.6f;

            BuildSfxMap();
            Debug.Log("[AudioManager] Initialized.");
        }

        private void BuildSfxMap()
        {
            _sfxMap = new Dictionary<string, AudioClip>
            {
                { "ui_tap",        uiTapClip        },
                { "ui_back",       uiBackClip       },
                { "star",          starEarnClip     },
                { "brick_break",   brickBreakClip   },
                { "brick_crack",   brickCrackClip   },
                { "explosion",     explosionClip    },
                { "glass_break",   glassBreakClip   },
                { "splash",        fluidSplashClip  },
                { "reaction",      reactionClip     },
                { "scared",        princessScaredClip},
                { "win",           winClip          },
                { "lose",          loseClip         },
                { "princess_save", princessSavedClip},
            };
        }

        // ----------------------------------------------------------
        //  Music control
        // ----------------------------------------------------------
        public void PlayBackgroundMusic(int world)
        {
            if (worldMusic == null || world < 0 || world >= worldMusic.Length) return;
            AudioClip clip = worldMusic[world];
            if (clip == null) return;
            if (_musicSource.clip == clip && _musicSource.isPlaying) return;

            _musicSource.clip = clip;
            _musicSource.Play();
            // AUDIO HOOK: fade in over 1 second for smoother transition
        }

        public void StopBackgroundMusic(float fadeTime = 1f)
        {
            // AUDIO HOOK: fade out over fadeTime seconds, then stop
            _musicSource.Stop();
        }

        // ----------------------------------------------------------
        //  One-shot SFX
        // ----------------------------------------------------------
        public void PlaySFX(string key)
        {
            if (_sfxMap == null) return;
            if (_sfxMap.TryGetValue(key, out AudioClip clip) && clip != null)
                _sfxSource.PlayOneShot(clip, SfxVolume);
            // AUDIO HOOK: if clip is null, log a warning so artist knows what's missing
        }

        public void PlaySFXAtPosition(string key, Vector3 pos)
        {
            if (_sfxMap == null) return;
            if (_sfxMap.TryGetValue(key, out AudioClip clip) && clip != null)
                AudioSource.PlayClipAtPoint(clip, pos, SfxVolume);
        }

        // ----------------------------------------------------------
        //  Looping fluid ambient
        // ----------------------------------------------------------
        public void PlayFluidLoop(FluidType fluidType)
        {
            AudioClip clip = GetFluidLoopClip(fluidType);
            if (clip == null) return;
            if (_loopSource.clip == clip && _loopSource.isPlaying) return;
            _loopSource.clip = clip;
            _loopSource.Play();
        }

        public void StopFluidLoop()
        {
            _loopSource.Stop();
        }

        private AudioClip GetFluidLoopClip(FluidType t)
        {
            // AUDIO HOOK: returns the correct ambient loop per fluid type
            switch (t)
            {
                case FluidType.Water: return waterFlowClip;
                case FluidType.Lava:  return lavaFlowClip;
                case FluidType.Oil:   return oilFlowClip;
                case FluidType.Acid:  return acidFlowClip;
                default:              return waterFlowClip;
            }
        }

        // ----------------------------------------------------------
        //  Volume helpers
        // ----------------------------------------------------------
        private void ApplyVolumes()
        {
            if (_musicSource != null) _musicSource.volume = MusicVolume;
            if (_sfxSource   != null) _sfxSource.volume   = SfxVolume;
            if (_loopSource  != null) _loopSource.volume  = SfxVolume * 0.6f;
        }
    }
}
