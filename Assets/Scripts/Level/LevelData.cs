using System;
using System.Collections.Generic;
using UnityEngine;

// ============================================================
//  LevelData.cs  –  all serialisable data structures for levels
// ============================================================

namespace SaveThePrincess
{
    // ----------------------------------------------------------
    //  Enumerations
    // ----------------------------------------------------------

    public enum FluidType
    {
        None    = 0,
        Water   = 1,    // World 1 – normal flow, blue
        Lava    = 2,    // World 2 – slow, orange/red, glows
        Oil     = 3,    // World 3 – fast horizontal spread, black
        Acid    = 4,    // World 4 – dissolves Normal/Glass bricks, green
        Mixed   = 5     // World 5 – two fluids that react
    }

    public enum BrickType
    {
        None      = 0,   // Empty / air
        Normal    = 1,   // 1 tap to break
        Strong    = 2,   // 2 taps (cracks visually on first tap)
        Metal     = 3,   // Unbreakable permanent wall
        Explosive = 4,   // Destroys all 8 neighbours on tap
        Glass     = 5,   // Breaks on first tap; fluid is visible through it
        Redirect  = 6    // Rotatable arrow that deflects fluid direction
    }

    public enum RedirectDir
    {
        Right = 0,
        Down  = 1,
        Left  = 2,
        Up    = 3
    }

    // ----------------------------------------------------------
    //  Per-cell data stored in the level JSON
    // ----------------------------------------------------------
    [Serializable]
    public class CellData
    {
        public int       x;
        public int       y;
        public BrickType brickType   = BrickType.Normal;
        public int       health      = 1;          // overridden by BrickType defaults
        public RedirectDir redirectDir = RedirectDir.Right;
    }

    // ----------------------------------------------------------
    //  Fluid source: spawns fluid continuously until exhausted
    // ----------------------------------------------------------
    [Serializable]
    public class FluidSourceData
    {
        public int       x;
        public int       y;
        public FluidType fluidType  = FluidType.Water;
        public float     rate       = 0.15f;   // fluid units per second
        public float     total      = 5f;      // total fluid to emit (<=0 = infinite)
    }

    // ----------------------------------------------------------
    //  Princess spawn information
    // ----------------------------------------------------------
    [Serializable]
    public class PrincessData
    {
        public int x;
        public int y;
    }

    // ----------------------------------------------------------
    //  Drain cell: fluid that reaches here is removed (win condition)
    // ----------------------------------------------------------
    [Serializable]
    public class DrainData
    {
        public int x;
        public int y;
    }

    // ----------------------------------------------------------
    //  Top-level level definition
    // ----------------------------------------------------------
    [Serializable]
    public class LevelData
    {
        public int    levelNumber;       // 1-based within its world
        public int    worldNumber;       // 1-5
        public int    gridWidth;
        public int    gridHeight;

        public CellData[]        cells;
        public FluidSourceData[] fluidSources;
        public PrincessData      princess;
        public DrainData[]       drains;

        /// <summary>
        /// Par score: [0]=moves for 3 stars, [1]=moves for 2 stars.
        /// Any higher move count = 1 star.
        /// </summary>
        public int[] starThresholds = { 3, 6 };

        /// <summary>Maximum allowed moves before instant-fail (0 = unlimited).</summary>
        public int maxMoves = 0;
    }

    // ----------------------------------------------------------
    //  Wrapper for JSON array (Unity JsonUtility needs a root object)
    // ----------------------------------------------------------
    [Serializable]
    public class LevelCollection
    {
        public LevelData[] levels;
    }

    // ----------------------------------------------------------
    //  Runtime cell state (not serialised – created from LevelData)
    // ----------------------------------------------------------
    public class GridCell
    {
        public BrickType  brickType;
        public int        brickHealth;      // taps remaining to break
        public RedirectDir redirectDir;
        public bool       isSolid;          // true when brick blocks fluid
        public bool       isDrain;          // fluid is removed if it enters here
        public bool       isPrincess;       // princess stands here

        // Fluid state
        public float     fluidAmount;       // 0..1
        public FluidType fluidType;
        public bool      settled;           // optimisation: skip stable cells

        // Acid interaction
        public float     acidDamage;        // cumulative acid exposure on this brick

        public void Reset()
        {
            fluidAmount = 0f;
            fluidType   = FluidType.None;
            settled     = false;
            acidDamage  = 0f;
        }
    }

    // ----------------------------------------------------------
    //  Colour palette per fluid type (used by renderer + shaders)
    // ----------------------------------------------------------
    public static class FluidColors
    {
        public static Color GetColor(FluidType t)
        {
            switch (t)
            {
                case FluidType.Water: return new Color(0.20f, 0.55f, 0.95f, 0.85f);
                case FluidType.Lava:  return new Color(0.95f, 0.35f, 0.05f, 1.00f);
                case FluidType.Oil:   return new Color(0.10f, 0.09f, 0.12f, 0.95f);
                case FluidType.Acid:  return new Color(0.18f, 0.90f, 0.18f, 0.88f);
                case FluidType.Mixed: return new Color(0.70f, 0.10f, 0.80f, 0.90f);
                default:              return Color.clear;
            }
        }

        public static Color GetEmissive(FluidType t)
        {
            switch (t)
            {
                case FluidType.Lava:  return new Color(1.00f, 0.50f, 0.00f, 1f) * 1.5f;
                case FluidType.Acid:  return new Color(0.00f, 0.80f, 0.00f, 1f) * 0.6f;
                default:              return Color.black;
            }
        }

        /// <summary>Flow speed multiplier per fluid type.</summary>
        public static float GetViscosity(FluidType t)
        {
            switch (t)
            {
                case FluidType.Water: return 1.0f;
                case FluidType.Lava:  return 0.35f;
                case FluidType.Oil:   return 1.6f;
                case FluidType.Acid:  return 0.90f;
                case FluidType.Mixed: return 1.2f;
                default:              return 1.0f;
            }
        }

        /// <summary>Horizontal spread bias (>1 spreads wide, <1 prefers vertical).</summary>
        public static float GetSpreadBias(FluidType t)
        {
            switch (t)
            {
                case FluidType.Oil:  return 2.5f;
                case FluidType.Lava: return 0.5f;
                default:             return 1.0f;
            }
        }
    }

    // ----------------------------------------------------------
    //  Brick visual colours
    // ----------------------------------------------------------
    public static class BrickColors
    {
        public static Color GetColor(BrickType t, int health = 1)
        {
            switch (t)
            {
                case BrickType.Normal:    return health > 1
                                            ? new Color(0.72f, 0.55f, 0.35f)   // cracked
                                            : new Color(0.85f, 0.68f, 0.45f);  // intact
                case BrickType.Strong:    return new Color(0.50f, 0.40f, 0.28f);
                case BrickType.Metal:     return new Color(0.55f, 0.58f, 0.65f);
                case BrickType.Explosive: return new Color(0.90f, 0.25f, 0.10f);
                case BrickType.Glass:     return new Color(0.75f, 0.90f, 1.00f, 0.55f);
                case BrickType.Redirect:  return new Color(0.30f, 0.75f, 0.45f);
                default:                  return Color.clear;
            }
        }
    }
}