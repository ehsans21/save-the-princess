using UnityEngine;
using System.Collections.Generic;

namespace SaveThePrincess
{
    // ============================================================
    //  ProgressManager  –  saves/loads all player progress via
    //  Unity's PlayerPrefs.  Also tracks collected stars and
    //  handles level-unlock logic.
    // ============================================================
    public class ProgressManager : MonoBehaviour
    {
        // ----------------------------------------------------------
        //  PlayerPrefs key helpers
        // ----------------------------------------------------------
        private const string KEY_STARS       = "stars_w{0}_l{1}";
        private const string KEY_MOVES       = "moves_w{0}_l{1}";
        private const string KEY_UNLOCKED    = "unlk_w{0}_l{1}";
        private const string KEY_TOTAL_STARS = "total_stars";

        // ----------------------------------------------------------
        //  Initialisation
        // ----------------------------------------------------------
        public void Initialize()
        {
            // Always unlock World 1, Level 1
            UnlockLevel(1, 1);
            Debug.Log($"[ProgressManager] Total stars: {GetTotalStars()}");
        }

        // ----------------------------------------------------------
        //  Unlock
        // ----------------------------------------------------------
        public void UnlockLevel(int world, int level)
        {
            PlayerPrefs.SetInt(string.Format(KEY_UNLOCKED, world, level), 1);
            PlayerPrefs.Save();
        }

        public bool IsLevelUnlocked(int world, int level)
        {
            // World 1, Level 1 is always unlocked
            if (world == 1 && level == 1) return true;
            return PlayerPrefs.GetInt(string.Format(KEY_UNLOCKED, world, level), 0) == 1;
        }

        // ----------------------------------------------------------
        //  Save a completed level result
        // ----------------------------------------------------------
        public void SaveLevelResult(int world, int level, int stars, int moves)
        {
            string starsKey = string.Format(KEY_STARS, world, level);
            string movesKey = string.Format(KEY_MOVES, world, level);

            int oldStars = PlayerPrefs.GetInt(starsKey, 0);

            // Only save if improvement
            if (stars > oldStars)
            {
                // Adjust total star count
                int total = PlayerPrefs.GetInt(KEY_TOTAL_STARS, 0);
                total += (stars - oldStars);
                PlayerPrefs.SetInt(KEY_TOTAL_STARS, total);
                PlayerPrefs.SetInt(starsKey, stars);
            }

            // Save best (lowest) move count
            int oldMoves = PlayerPrefs.GetInt(movesKey, int.MaxValue);
            if (moves < oldMoves)
                PlayerPrefs.SetInt(movesKey, moves);

            PlayerPrefs.Save();

            // Unlock next level
            UnlockNextLevel(world, level);

            // Unlock bonus levels if enough stars
            CheckBonusUnlocks();
        }

        // ----------------------------------------------------------
        //  Star getters
        // ----------------------------------------------------------
        public int GetStars(int world, int level)
        {
            return PlayerPrefs.GetInt(string.Format(KEY_STARS, world, level), 0);
        }

        public int GetBestMoves(int world, int level)
        {
            int v = PlayerPrefs.GetInt(string.Format(KEY_MOVES, world, level), 0);
            return v == int.MaxValue ? 0 : v;
        }

        public int GetTotalStars()
        {
            return PlayerPrefs.GetInt(KEY_TOTAL_STARS, 0);
        }

        /// <summary>Returns total stars collected in a given world.</summary>
        public int GetWorldStars(int world)
        {
            int total = 0;
            for (int l = 1; l <= 20; l++)
                total += GetStars(world, l);
            return total;
        }

        // ----------------------------------------------------------
        //  Internal helpers
        // ----------------------------------------------------------
        private void UnlockNextLevel(int world, int level)
        {
            int nextLevel = level + 1;
            int nextWorld = world;

            if (nextLevel > 20)
            {
                nextLevel = 1;
                nextWorld++;
                if (nextWorld > 5) return; // game complete
            }

            UnlockLevel(nextWorld, nextLevel);
        }

        /// <summary>
        /// Bonus levels (level 21 in each world) unlock when player
        /// has collected 3×N stars in that world.
        /// </summary>
        private void CheckBonusUnlocks()
        {
            for (int w = 1; w <= 5; w++)
            {
                int ws = GetWorldStars(w);
                if (ws >= 45) // 15×3 = 45 stars out of 20 levels
                    UnlockLevel(w, 21);
            }
        }

        // ----------------------------------------------------------
        //  Full reset (used by a debug "Reset Progress" button)
        // ----------------------------------------------------------
        public void ResetAllProgress()
        {
            PlayerPrefs.DeleteAll();
            UnlockLevel(1, 1);
            PlayerPrefs.Save();
            Debug.Log("[ProgressManager] All progress reset.");
        }
    }
}
