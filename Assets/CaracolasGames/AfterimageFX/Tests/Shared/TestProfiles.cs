using System.Globalization;
using UnityEngine;

namespace CaracolasGames.AfterimageFX.Tests
{
    /// <summary>
    /// Builds profiles in tests that cannot use SerializedObject (Play Mode assemblies), by
    /// overwriting their serialized fields with JsonUtility.
    /// </summary>
    public static class TestProfiles
    {
        public static AfterimageProfile Create(
            Material material,
            float duration = 1f,
            float spawnInterval = 0.05f,
            int maxActiveGhosts = 10,
            AfterimageSaturationPolicy policy = AfterimageSaturationPolicy.RecycleOldest,
            float startOpacity = 1f)
        {
            var profile = ScriptableObject.CreateInstance<AfterimageProfile>();
            profile.name = "Test Profile";
            string materialJson = material != null ? $"{{\"instanceID\":{material.GetInstanceID()}}}" : "{\"instanceID\":0}";
            string json = string.Format(CultureInfo.InvariantCulture,
                "{{\"material\":{0},\"duration\":{1},\"spawnInterval\":{2},\"maxActiveGhosts\":{3},\"saturationPolicy\":{4},\"startOpacity\":{5},\"endOpacity\":0}}",
                materialJson, duration, spawnInterval, maxActiveGhosts, (int)policy, startOpacity);
            JsonUtility.FromJsonOverwrite(json, profile);
            return profile;
        }

        /// <summary>Overwrite serialized fields of any object from a JSON fragment.</summary>
        public static void Overwrite(Object target, string json)
        {
            JsonUtility.FromJsonOverwrite(json, target);
        }
    }
}
