using UnityEngine;

namespace CaracolasGames.AfterimageFX
{
    /// <summary>
    /// Helpers for objects that Afterimage FX creates at runtime and must destroy itself.
    /// </summary>
    public static class AfterimageObjectUtility
    {
        /// <summary>
        /// Create a mesh meant to receive baked poses. The caller owns it and must release it
        /// with <see cref="SafeDestroy"/>. It is marked DontSave so it never ends up in a scene
        /// or asset by accident, and MarkDynamic because it is rewritten on every capture.
        /// </summary>
        public static Mesh CreateOwnedMesh(string name)
        {
            var mesh = new Mesh
            {
                name = string.IsNullOrEmpty(name) ? "Afterimage Mesh" : name,
                hideFlags = HideFlags.DontSave,
            };
            mesh.MarkDynamic();
            return mesh;
        }

        /// <summary>
        /// Destroy an object with the call that fits the current mode: Destroy in Play Mode,
        /// DestroyImmediate in Edit Mode (where Destroy is not allowed). Null or already
        /// destroyed objects are ignored, so calling it twice is harmless.
        /// </summary>
        public static void SafeDestroy(Object obj)
        {
            if (obj == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Object.Destroy(obj);
            }
            else
            {
                Object.DestroyImmediate(obj);
            }
        }
    }
}
