using UnityEngine;

namespace CaracolasGames.AfterimageFX
{
    /// <summary>
    /// Shader property contract used by the fade. A compatible shader declares a Color property
    /// named <c>_GhostColor</c> and uses its alpha as opacity (see the included
    /// "Caracolas Games/Afterimage FX/Ghost Unlit" shader).
    /// </summary>
    public static class AfterimageShaderProperties
    {
        /// <summary>Name of the color property written by the fade.</summary>
        public const string GhostColorName = "_GhostColor";

        /// <summary>Cached ID of <see cref="GhostColorName"/>.</summary>
        public static readonly int GhostColor = Shader.PropertyToID(GhostColorName);

        /// <summary>
        /// True when <paramref name="material"/> exposes the fade property. Materials without it
        /// still render, but do not fade.
        /// </summary>
        public static bool SupportsFade(Material material)
        {
            return material != null && material.HasProperty(GhostColor);
        }
    }
}
