using UnityEngine;
using System.Collections.Generic;
using SaveThePrincess;

namespace SaveThePrincess
{
    // ============================================================
    //  LevelLoader  –  reads level JSON from Resources/Levels/
    //  and caches the results.  Falls back to LevelGenerator
    //  if no JSON data is found for the requested level.
    // ============================================================
    public static class LevelLoader
    {
        // Cache: key = "world_level" -> LevelData
        private static readonly Dictionary<string, LevelData> _cache
            = new Dictionary<string, LevelData>();

        private static bool _allLoaded = false;

        // ----------------------------------------------------------
        //  Public API
        // ----------------------------------------------------------

        /// <summary>
        /// Returns the LevelData for a given world+level.
        /// Returns null if not found (caller should fall back to generator).
        /// </summary>
        public static LevelData GetLevel(int world, int level)
        {
            string key = $"{world}_{level}";
            if (_cache.TryGetValue(key, out LevelData cached))
                return cached;

            // Lazy-load all levels from JSON
            if (!_allLoaded)
                LoadAllLevels();

            _cache.TryGetValue(key, out LevelData result);
            return result;
        }

        /// <summary>Loads all level JSON files from Resources/Levels/.</summary>
        public static void LoadAllLevels()
        {
            if (_allLoaded) return;
            _allLoaded = true;

            // Try the combined file first
            TextAsset combined = Resources.Load<TextAsset>("Levels/levels");
            if (combined != null)
            {
                ParseAndCache(combined.text);
                Debug.Log($"[LevelLoader] Loaded levels from levels.json. Cache size: {_cache.Count}");
                return;
            }

            // Fallback: look for individual world files  (levels_w1.json, etc.)
            for (int w = 1; w <= 5; w++)
            {
                TextAsset asset = Resources.Load<TextAsset>($"Levels/levels_w{w}");
                if (asset != null) ParseAndCache(asset.text);
            }

            Debug.Log($"[LevelLoader] Loaded {_cache.Count} levels from JSON.");
        }

        // ----------------------------------------------------------
        //  JSON parsing
        // ----------------------------------------------------------
        private static void ParseAndCache(string json)
        {
            if (string.IsNullOrEmpty(json)) return;

            try
            {
                LevelCollection col = JsonUtility.FromJson<LevelCollection>(json);
                if (col?.levels == null) return;

                foreach (LevelData ld in col.levels)
                {
                    string key = $"{ld.worldNumber}_{ld.levelNumber}";
                    _cache[key] = ld;
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[LevelLoader] JSON parse error: {ex.Message}");
            }
        }

        // ----------------------------------------------------------
        //  Force regenerate all levels and return as JSON string
        //  (used by editor tooling or first-run generation)
        // ----------------------------------------------------------
        public static string GenerateAllLevelsJson()
        {
            var levels = new LevelData[100];
            int idx = 0;
            for (int w = 1; w <= 5; w++)
                for (int l = 1; l <= 20; l++)
                    levels[idx++] = LevelGenerator.GenerateLevel(l, w);

            LevelCollection col = new LevelCollection { levels = levels };
            return JsonUtility.ToJson(col, prettyPrint: true);
        }
    }
}
