using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace CaracolasGames.AfterimageFX.Editor
{
    /// <summary>
    /// Context menu on <see cref="AfterimageController"/>: finds child SkinnedMeshRenderers (and, optionally,
    /// static MeshRenderers) that are not assigned or ignored, shows them, and adds them only after the user
    /// confirms. Undoable. (Phase 12 replaces these dialogs with a selection list in the custom Inspector.)
    /// </summary>
    internal static class AfterimageRendererDiscovery
    {
        private const string SkinnedMenu = "CONTEXT/AfterimageController/Discover Child Skinned Renderers…";
        private const string StaticMenu = "CONTEXT/AfterimageController/Discover Child Static Renderers…";
        private const int MaxNamesShown = 20;

        [MenuItem(SkinnedMenu)]
        private static void DiscoverSkinned(MenuCommand command)
        {
            var controller = (AfterimageController)command.context;
            var found = new List<SkinnedMeshRenderer>();
            controller.FindUnassignedChildRenderers(found, includeInactive: false);
            if (Confirm(controller, found, "skinned"))
            {
                Undo.RecordObject(controller, "Add Afterimage Renderers");
                foreach (SkinnedMeshRenderer r in found)
                {
                    controller.AddRenderer(r);
                }

                MarkChanged(controller);
            }
        }

        [MenuItem(StaticMenu)]
        private static void DiscoverStatic(MenuCommand command)
        {
            var controller = (AfterimageController)command.context;
            var found = new List<MeshRenderer>();
            controller.FindUnassignedChildStaticRenderers(found, includeInactive: false);
            if (Confirm(controller, found, "static (MeshFilter + MeshRenderer)"))
            {
                Undo.RecordObject(controller, "Add Afterimage Static Renderers");
                foreach (MeshRenderer r in found)
                {
                    controller.AddStaticRenderer(r);
                }

                MarkChanged(controller);
            }
        }

        private static bool Confirm<T>(AfterimageController controller, List<T> found, string kind) where T : Renderer
        {
            if (found.Count == 0)
            {
                EditorUtility.DisplayDialog("Afterimage FX",
                    $"No unassigned {kind} renderers found under this GameObject (renderers on inactive " +
                    "GameObjects and Ignored Renderers are not listed).", "OK");
                return false;
            }

            var message = new StringBuilder();
            message.AppendLine($"Add these {found.Count} {kind} renderer(s) to the ghost?").AppendLine();
            for (int i = 0; i < found.Count && i < MaxNamesShown; i++)
            {
                T r = found[i];
                message.Append("• ").Append(AnimationUtility.CalculateTransformPath(r.transform, controller.transform));
                if (!r.enabled)
                {
                    message.Append("  (disabled: skipped until enabled)");
                }

                message.AppendLine();
            }

            if (found.Count > MaxNamesShown)
            {
                message.AppendLine($"… and {found.Count - MaxNamesShown} more");
            }

            message.AppendLine().Append("Remove any you do not want afterwards, or move them to Ignored Renderers.");
            return EditorUtility.DisplayDialog("Afterimage FX – Discover Child Renderers", message.ToString(), "Add", "Cancel");
        }

        private static void MarkChanged(AfterimageController controller)
        {
            EditorUtility.SetDirty(controller);
            PrefabUtility.RecordPrefabInstancePropertyModifications(controller);
        }
    }
}
