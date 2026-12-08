using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace CaracolasGames.AfterimageFX.Editor
{
    /// <summary>
    /// Context menu on <see cref="AfterimageController"/>: finds child SkinnedMeshRenderers that are not
    /// assigned or ignored, shows them, and adds them only after the user confirms. Undoable.
    /// (Phase 12 replaces this dialog with a selection list in the custom Inspector.)
    /// </summary>
    internal static class AfterimageRendererDiscovery
    {
        private const string MenuPath = "CONTEXT/AfterimageController/Discover Child Renderers…";
        private const int MaxNamesShown = 20;

        [MenuItem(MenuPath)]
        private static void Discover(MenuCommand command)
        {
            var controller = (AfterimageController)command.context;
            var found = new List<SkinnedMeshRenderer>();
            controller.FindUnassignedChildRenderers(found, includeInactive: false);

            if (found.Count == 0)
            {
                EditorUtility.DisplayDialog("Afterimage FX",
                    "No unassigned SkinnedMeshRenderers found under this GameObject (renderers on inactive " +
                    "GameObjects and Ignored Renderers are not listed).", "OK");
                return;
            }

            var message = new StringBuilder();
            message.AppendLine($"Add these {found.Count} renderer(s) to the ghost?").AppendLine();
            for (int i = 0; i < found.Count && i < MaxNamesShown; i++)
            {
                SkinnedMeshRenderer r = found[i];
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

            message.AppendLine().Append("Remove any you do not want from Additional Renderers afterwards, " +
                                        "or move them to Ignored Renderers.");

            if (!EditorUtility.DisplayDialog("Afterimage FX – Discover Child Renderers", message.ToString(), "Add", "Cancel"))
            {
                return;
            }

            Undo.RecordObject(controller, "Add Afterimage Renderers");
            foreach (SkinnedMeshRenderer r in found)
            {
                controller.AddRenderer(r);
            }

            EditorUtility.SetDirty(controller);
            PrefabUtility.RecordPrefabInstancePropertyModifications(controller);
        }
    }
}
