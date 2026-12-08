using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CaracolasGames.AfterimageFX.Editor
{
    /// <summary>What <see cref="AfterimageSetup.Apply"/> should configure on a character.</summary>
    public sealed class AfterimageSetupOptions
    {
        /// <summary>Character root that receives the <see cref="AfterimageController"/>.</summary>
        public GameObject Root;

        /// <summary>Skinned renderers to capture. The first one becomes Target Renderer (the pivot).</summary>
        public readonly List<SkinnedMeshRenderer> SkinnedRenderers = new List<SkinnedMeshRenderer>();

        /// <summary>Static MeshRenderer parts to capture.</summary>
        public readonly List<MeshRenderer> StaticRenderers = new List<MeshRenderer>();

        /// <summary>Profile to assign. Null keeps the controller's current profile.</summary>
        public AfterimageProfile Profile;

        /// <summary>Value of Play On Enable.</summary>
        public bool PlayOnEnable;

        /// <summary>Add (or reuse) a <see cref="SpeedAfterimageTrigger"/> on the root.</summary>
        public bool AddSpeedTrigger;

        /// <summary>Speed source of the speed trigger.</summary>
        public SpeedAfterimageTrigger.SpeedSource SpeedSource = SpeedAfterimageTrigger.SpeedSource.MeasureTransform;

        /// <summary>Add (or reuse) an <see cref="AfterimageDashTrigger"/> on the root.</summary>
        public bool AddDashTrigger;

        /// <summary>Profile used during dashes (optional).</summary>
        public AfterimageProfile DashProfile;

        /// <summary>Add (or reuse) an <see cref="AfterimageAnimationEventBridge"/>.</summary>
        public bool AddAnimationEventBridge;

        /// <summary>GameObject that receives the bridge (the one with the Animator). Null = the root.</summary>
        public GameObject BridgeObject;
    }

    /// <summary>
    /// Editor-side setup used by the Setup Wizard and the custom Inspector. It only adds or configures
    /// Afterimage FX components through <see cref="Undo"/> and <see cref="SerializedObject"/>: it never
    /// creates, moves or deletes GameObjects, and never creates or edits assets. One Apply = one Undo step.
    /// </summary>
    public static class AfterimageSetup
    {
        /// <summary>Name of the Undo group created by <see cref="Apply"/>.</summary>
        public const string UndoName = "Afterimage FX Setup";

        /// <summary>
        /// List skinned and static (MeshFilter + MeshRenderer) renderers under <paramref name="root"/>, in
        /// hierarchy order. Renderers that belong to Afterimage FX ghosts are left out.
        /// </summary>
        public static void FindCandidates(GameObject root, bool includeInactive,
            List<SkinnedMeshRenderer> skinned, List<MeshRenderer> statics)
        {
            skinned?.Clear();
            statics?.Clear();
            if (root == null)
            {
                return;
            }

            if (skinned != null)
            {
                root.GetComponentsInChildren(includeInactive, skinned);
                skinned.RemoveAll(r => r.GetComponentInParent<AfterimageInstance>(true) != null);
            }

            if (statics != null)
            {
                root.GetComponentsInChildren(includeInactive, statics);
                statics.RemoveAll(r => !r.TryGetComponent(out MeshFilter _) ||
                                       r.GetComponentInParent<AfterimageInstance>(true) != null);
            }
        }

        /// <summary>First Animator on the root or its children (where Animation Events are received), or null.</summary>
        public static Animator FindAnimator(GameObject root)
        {
            return root != null ? root.GetComponentInChildren<Animator>(true) : null;
        }

        /// <summary>
        /// Problems that block <see cref="Apply"/> (errors) and things worth knowing (warnings).
        /// </summary>
        /// <returns>True when there are no errors.</returns>
        public static bool Validate(AfterimageSetupOptions options, List<string> errors, List<string> warnings)
        {
            errors.Clear();
            warnings.Clear();

            if (options == null || options.Root == null)
            {
                errors.Add("Choose the character root GameObject.");
                return false;
            }

            if (EditorUtility.IsPersistent(options.Root))
            {
                errors.Add("The root is a prefab asset in the Project window. Open the prefab (Prefab Mode) or select an instance in a scene.");
            }

            if (CountAlive(options.SkinnedRenderers) + CountAlive(options.StaticRenderers) == 0)
            {
                errors.Add("Select at least one renderer to capture.");
            }

            foreach (SkinnedMeshRenderer r in options.SkinnedRenderers)
            {
                WarnOutside(options.Root, r, warnings);
            }

            foreach (MeshRenderer r in options.StaticRenderers)
            {
                WarnOutside(options.Root, r, warnings);
            }

            AfterimageController existing = options.Root.GetComponent<AfterimageController>();
            if (options.Profile == null && (existing == null || existing.UsesDefaultProfile))
            {
                warnings.Add("No profile: the built-in default is used (no material, ghosts will not fade). Pick a preset.");
            }

            if (options.AddAnimationEventBridge)
            {
                GameObject bridge = options.BridgeObject != null ? options.BridgeObject : options.Root;
                if (bridge.GetComponent<Animator>() == null && bridge.GetComponent<Animation>() == null)
                {
                    warnings.Add($"'{bridge.name}' has no Animator or Animation: Animation Events are only received on the GameObject that plays the clip.");
                }

                if (bridge.scene != options.Root.scene)
                {
                    errors.Add("The Animation Event Bridge object must be in the same scene as the root.");
                }
            }

            return errors.Count == 0;
        }

        /// <summary>
        /// Add or reuse the components and assign the selection. Existing Afterimage FX components are reused,
        /// never duplicated. The whole operation is one Undo step.
        /// </summary>
        /// <returns>The configured controller, or null if <see cref="Validate"/> reports errors.</returns>
        public static AfterimageController Apply(AfterimageSetupOptions options)
        {
            var errors = new List<string>();
            if (!Validate(options, errors, new List<string>()))
            {
                Debug.LogError("[Afterimage FX] Setup not applied: " + string.Join(" ", errors));
                return null;
            }

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName(UndoName);
            int group = Undo.GetCurrentGroup();

            GameObject root = options.Root;
            AfterimageController controller = GetOrAdd<AfterimageController>(root);

            var so = new SerializedObject(controller);
            SkinnedMeshRenderer target = null;
            var additional = new List<Object>();
            foreach (SkinnedMeshRenderer r in options.SkinnedRenderers)
            {
                if (r == null)
                {
                    continue;
                }

                if (target == null)
                {
                    target = r;
                }
                else if (r != target && !additional.Contains(r))
                {
                    additional.Add(r);
                }
            }

            var statics = new List<Object>();
            foreach (MeshRenderer r in options.StaticRenderers)
            {
                if (r != null && !statics.Contains(r))
                {
                    statics.Add(r);
                }
            }

            so.FindProperty("targetRenderer").objectReferenceValue = target;
            SetList(so.FindProperty("additionalRenderers"), additional);
            SetList(so.FindProperty("staticRenderers"), statics);
            if (options.Profile != null)
            {
                so.FindProperty("profile").objectReferenceValue = options.Profile;
            }

            so.FindProperty("playOnEnable").boolValue = options.PlayOnEnable;
            so.ApplyModifiedProperties();

            if (options.AddSpeedTrigger)
            {
                var speed = GetOrAdd<SpeedAfterimageTrigger>(root);
                var sso = new SerializedObject(speed);
                sso.FindProperty("controller").objectReferenceValue = controller;
                sso.FindProperty("source").enumValueIndex = (int)options.SpeedSource;
                sso.ApplyModifiedProperties();
            }

            AfterimageDashTrigger dash = null;
            if (options.AddDashTrigger)
            {
                dash = GetOrAdd<AfterimageDashTrigger>(root);
                var dso = new SerializedObject(dash);
                dso.FindProperty("controller").objectReferenceValue = controller;
                if (options.DashProfile != null)
                {
                    dso.FindProperty("dashProfile").objectReferenceValue = options.DashProfile;
                }

                dso.ApplyModifiedProperties();
            }

            if (options.AddAnimationEventBridge)
            {
                GameObject bridgeGo = options.BridgeObject != null ? options.BridgeObject : root;
                var bridge = GetOrAdd<AfterimageAnimationEventBridge>(bridgeGo);
                var bso = new SerializedObject(bridge);
                bso.FindProperty("controller").objectReferenceValue = controller;
                if (dash != null)
                {
                    bso.FindProperty("dashTrigger").objectReferenceValue = dash;
                }

                bso.ApplyModifiedProperties();
            }

            Undo.CollapseUndoOperations(group);
            return controller;
        }

        /// <summary>
        /// Append <paramref name="value"/> to an object-reference array property if it is not there yet.
        /// Call <see cref="SerializedObject.ApplyModifiedProperties"/> afterwards (that records Undo).
        /// </summary>
        /// <returns>False if it was null or already present.</returns>
        public static bool AppendUnique(SerializedProperty list, Object value)
        {
            if (value == null || list == null || !list.isArray)
            {
                return false;
            }

            for (int i = 0; i < list.arraySize; i++)
            {
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == value)
                {
                    return false;
                }
            }

            int index = list.arraySize;
            list.arraySize = index + 1;
            list.GetArrayElementAtIndex(index).objectReferenceValue = value;
            return true;
        }

        /// <summary>Remove null (missing or destroyed) entries from an object-reference array property.</summary>
        /// <returns>Number of entries removed.</returns>
        public static int RemoveNullEntries(SerializedProperty list)
        {
            int removed = 0;
            for (int i = list.arraySize - 1; i >= 0; i--)
            {
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == null)
                {
                    list.DeleteArrayElementAtIndex(i);
                    removed++;
                }
            }

            return removed;
        }

        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            T existing = go.GetComponent<T>();
            return existing != null ? existing : Undo.AddComponent<T>(go);
        }

        private static void SetList(SerializedProperty list, List<Object> values)
        {
            list.arraySize = values.Count;
            for (int i = 0; i < values.Count; i++)
            {
                list.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
        }

        private static int CountAlive<T>(List<T> list) where T : Object
        {
            int n = 0;
            foreach (T item in list)
            {
                if (item != null)
                {
                    n++;
                }
            }

            return n;
        }

        private static void WarnOutside(GameObject root, Renderer r, List<string> warnings)
        {
            if (r != null && !r.transform.IsChildOf(root.transform))
            {
                warnings.Add($"'{r.name}' is not under '{root.name}'. It will be captured wherever it is.");
            }
        }
    }
}
