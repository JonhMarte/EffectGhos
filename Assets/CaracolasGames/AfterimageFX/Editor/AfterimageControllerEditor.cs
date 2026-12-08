using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CaracolasGames.AfterimageFX.Editor
{
    /// <summary>
    /// Inspector for <see cref="AfterimageController"/>: Capture, Profile, Playback, Triggers and Debug
    /// sections. Every change goes through SerializedObject (Undo, prefab overrides, multi-object editing).
    /// Child renderer discovery shows a checklist; nothing is assigned until the user confirms.
    /// </summary>
    [CustomEditor(typeof(AfterimageController))]
    [CanEditMultipleObjects]
    internal sealed class AfterimageControllerEditor : UnityEditor.Editor
    {
        private const string FoldoutKey = "CaracolasGames.AfterimageFX.Inspector.";

        private SerializedProperty _target, _additional, _statics, _ignored, _bakeScale;
        private SerializedProperty _profile, _intensity, _playOnEnable, _stopMode, _prewarm;

        // Discovery state (single object only).
        private bool _discovering;
        private bool _includeInactive;
        private readonly List<SkinnedMeshRenderer> _skinnedFound = new List<SkinnedMeshRenderer>();
        private readonly List<MeshRenderer> _staticFound = new List<MeshRenderer>();
        private readonly List<bool> _skinnedPick = new List<bool>();
        private readonly List<bool> _staticPick = new List<bool>();

        private readonly List<string> _profileIssues = new List<string>();

        private void OnEnable()
        {
            _target = serializedObject.FindProperty("targetRenderer");
            _additional = serializedObject.FindProperty("additionalRenderers");
            _statics = serializedObject.FindProperty("staticRenderers");
            _ignored = serializedObject.FindProperty("ignoredRenderers");
            _bakeScale = serializedObject.FindProperty("bakeScaleIntoVertices");
            _profile = serializedObject.FindProperty("profile");
            _intensity = serializedObject.FindProperty("intensity");
            _playOnEnable = serializedObject.FindProperty("playOnEnable");
            _stopMode = serializedObject.FindProperty("stopMode");
            _prewarm = serializedObject.FindProperty("prewarm");
        }

        public override bool RequiresConstantRepaint()
        {
            return Application.isPlaying && SessionState.GetBool(FoldoutKey + "Debug", true);
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            if (Section("Capture", true))
            {
                DrawCapture();
            }

            if (Section("Profile", true))
            {
                DrawProfile();
            }

            if (Section("Playback", true))
            {
                EditorGUILayout.PropertyField(_playOnEnable);
                EditorGUILayout.PropertyField(_stopMode);
                EditorGUILayout.PropertyField(_prewarm);
            }

            if (!serializedObject.isEditingMultipleObjects)
            {
                if (Section("Triggers", true))
                {
                    DrawTriggers();
                }

                if (Section("Debug", false))
                {
                    DrawDebug();
                }
            }

            serializedObject.ApplyModifiedProperties();
        }

        // ---- Capture ---------------------------------------------------------------

        private void DrawCapture()
        {
            EditorGUILayout.PropertyField(_target);
            EditorGUILayout.PropertyField(_additional, true);
            EditorGUILayout.PropertyField(_statics, true);
            EditorGUILayout.PropertyField(_ignored, true);
            EditorGUILayout.PropertyField(_bakeScale);

            if (serializedObject.isEditingMultipleObjects)
            {
                return;
            }

            var controller = (AfterimageController)target;
            if (!controller.IsConfigured)
            {
                EditorGUILayout.HelpBox("No renderer assigned: ghosts will not spawn. Assign Target Renderer or use Find Child Renderers.", MessageType.Warning);
            }

            int empty = CountNull(_additional) + CountNull(_statics) + CountNull(_ignored);
            if (empty > 0)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.HelpBox($"{empty} empty or missing entr{(empty == 1 ? "y" : "ies")} in the lists (skipped at capture).", MessageType.Info);
                    if (GUILayout.Button("Remove", GUILayout.Width(70f), GUILayout.Height(38f)))
                    {
                        AfterimageSetup.RemoveNullEntries(_additional);
                        AfterimageSetup.RemoveNullEntries(_statics);
                        AfterimageSetup.RemoveNullEntries(_ignored);
                    }
                }
            }

            int outside = CountOutside(controller);
            if (outside > 0)
            {
                EditorGUILayout.HelpBox($"{outside} assigned renderer(s) are not children of this GameObject. They are captured wherever they are.", MessageType.Info);
            }

            DrawDiscovery(controller);
        }

        private void DrawDiscovery(AfterimageController controller)
        {
            if (!_discovering)
            {
                if (GUILayout.Button("Find Child Renderers…"))
                {
                    _discovering = true;
                    RefreshDiscovery(controller);
                }

                return;
            }

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Unassigned child renderers", EditorStyles.boldLabel);
                bool inactive = EditorGUILayout.Toggle("Include Inactive", _includeInactive);
                if (inactive != _includeInactive)
                {
                    _includeInactive = inactive;
                    RefreshDiscovery(controller);
                }

                if (_skinnedFound.Count == 0 && _staticFound.Count == 0)
                {
                    EditorGUILayout.HelpBox("Nothing new found. Ignored Renderers are never listed.", MessageType.None);
                }

                DrawPickList("Skinned", _skinnedFound, _skinnedPick, controller.transform);
                DrawPickList("Static (MeshFilter + MeshRenderer)", _staticFound, _staticPick, controller.transform);

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("All"))
                    {
                        SetAll(true);
                    }

                    if (GUILayout.Button("None"))
                    {
                        SetAll(false);
                    }

                    GUILayout.FlexibleSpace();
                    using (new EditorGUI.DisabledScope(CountPicked() == 0))
                    {
                        if (GUILayout.Button($"Add Selected ({CountPicked()})"))
                        {
                            AddPicked();
                            _discovering = false;
                        }
                    }

                    if (GUILayout.Button("Cancel"))
                    {
                        _discovering = false;
                    }
                }
            }
        }

        private static void DrawPickList<T>(string title, List<T> found, List<bool> pick, Transform root) where T : Renderer
        {
            if (found.Count == 0)
            {
                return;
            }

            EditorGUILayout.LabelField(title, EditorStyles.miniBoldLabel);
            for (int i = 0; i < found.Count; i++)
            {
                T r = found[i];
                if (r == null)
                {
                    continue;
                }

                string label = AnimationUtility.CalculateTransformPath(r.transform, root);
                if (string.IsNullOrEmpty(label))
                {
                    label = r.name;
                }

                if (!r.enabled || !r.gameObject.activeInHierarchy)
                {
                    label += "  (disabled: skipped until enabled)";
                }

                pick[i] = EditorGUILayout.ToggleLeft(label, pick[i]);
            }
        }

        private void RefreshDiscovery(AfterimageController controller)
        {
            controller.FindUnassignedChildRenderers(_skinnedFound, _includeInactive);
            controller.FindUnassignedChildStaticRenderers(_staticFound, _includeInactive);
            _skinnedFound.RemoveAll(r => r.GetComponentInParent<AfterimageInstance>(true) != null);
            _staticFound.RemoveAll(r => r.GetComponentInParent<AfterimageInstance>(true) != null);

            Fill(_skinnedPick, _skinnedFound.Count);
            Fill(_staticPick, _staticFound.Count);
        }

        private void AddPicked()
        {
            for (int i = 0; i < _skinnedFound.Count; i++)
            {
                if (!_skinnedPick[i] || _skinnedFound[i] == null)
                {
                    continue;
                }

                if (_target.objectReferenceValue == null)
                {
                    _target.objectReferenceValue = _skinnedFound[i];
                }
                else if (_target.objectReferenceValue != _skinnedFound[i])
                {
                    AfterimageSetup.AppendUnique(_additional, _skinnedFound[i]);
                }
            }

            for (int i = 0; i < _staticFound.Count; i++)
            {
                if (_staticPick[i])
                {
                    AfterimageSetup.AppendUnique(_statics, _staticFound[i]);
                }
            }
            // Applied (with Undo) at the end of OnInspectorGUI.
        }

        private void SetAll(bool value)
        {
            for (int i = 0; i < _skinnedPick.Count; i++)
            {
                _skinnedPick[i] = value;
            }

            for (int i = 0; i < _staticPick.Count; i++)
            {
                _staticPick[i] = value;
            }
        }

        private int CountPicked()
        {
            int n = 0;
            foreach (bool b in _skinnedPick)
            {
                n += b ? 1 : 0;
            }

            foreach (bool b in _staticPick)
            {
                n += b ? 1 : 0;
            }

            return n;
        }

        private static void Fill(List<bool> list, int count)
        {
            list.Clear();
            for (int i = 0; i < count; i++)
            {
                list.Add(true);
            }
        }

        // ---- Profile ---------------------------------------------------------------

        private void DrawProfile()
        {
            EditorGUILayout.PropertyField(_profile);
            EditorGUILayout.PropertyField(_intensity);

            if (_profile.hasMultipleDifferentValues)
            {
                return;
            }

            var profile = _profile.objectReferenceValue as AfterimageProfile;
            if (profile == null)
            {
                EditorGUILayout.HelpBox("No profile: the built-in default is used (no material, ghosts will not fade). Assign one of the presets in Presets/.", MessageType.Warning);
                return;
            }

            profile.GetValidationIssues(_profileIssues);
            foreach (string issue in _profileIssues)
            {
                EditorGUILayout.HelpBox(issue, MessageType.Warning);
            }

            EditorGUILayout.LabelField("Summary",
                $"every {profile.SpawnInterval:0.###} s, lives {profile.Duration:0.###} s, ~{profile.EstimatedConcurrentGhosts} alive (max {profile.MaxActiveGhosts})",
                EditorStyles.miniLabel);
        }

        // ---- Triggers --------------------------------------------------------------

        private void DrawTriggers()
        {
            var controller = (AfterimageController)target;
            GameObject go = controller.gameObject;

            DrawTriggerRow<SpeedAfterimageTrigger>(go, "Speed Trigger", "Spawns while the character moves fast.");
            DrawTriggerRow<AfterimageDashTrigger>(go, "Dash Trigger", "BeginDash / EndDash / Dash(seconds) from code or events.");

            AfterimageAnimationEventBridge bridge = FindBridge(controller);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(new GUIContent("Animation Event Bridge", "Receives Animation Events on the Animator's GameObject."),
                    new GUIContent(bridge != null ? $"on '{bridge.name}'" : "none"));
                if (bridge == null && GUILayout.Button("Add", GUILayout.Width(60f)))
                {
                    Animator animator = AfterimageSetup.FindAnimator(go);
                    GameObject host = animator != null ? animator.gameObject : go;
                    var added = Undo.AddComponent<AfterimageAnimationEventBridge>(host);
                    var so = new SerializedObject(added);
                    so.FindProperty("controller").objectReferenceValue = controller;
                    so.ApplyModifiedProperties();
                    EditorGUIUtility.PingObject(host);
                }
            }

            if (GUILayout.Button("Open Setup Wizard"))
            {
                AfterimageSetupWizard.Open(go);
            }
        }

        private static void DrawTriggerRow<T>(GameObject go, string label, string tooltip) where T : Component
        {
            T existing = go.GetComponent<T>();
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(new GUIContent(label, tooltip), new GUIContent(existing != null ? "attached" : "none"));
                if (existing == null && GUILayout.Button("Add", GUILayout.Width(60f)))
                {
                    Undo.AddComponent<T>(go);
                }
            }
        }

        private static AfterimageAnimationEventBridge FindBridge(AfterimageController controller)
        {
            foreach (AfterimageAnimationEventBridge b in controller.GetComponentsInChildren<AfterimageAnimationEventBridge>(true))
            {
                if (b.Controller == controller)
                {
                    return b;
                }
            }

            return null;
        }

        // ---- Debug -----------------------------------------------------------------

        private void DrawDebug()
        {
            var controller = (AfterimageController)target;
            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox("Enter Play Mode to see live state and test buttons.", MessageType.None);
                return;
            }

            AfterimagePoolStats s = controller.Stats;
            EditorGUILayout.LabelField("State", controller.IsPlaying ? "Playing" : "Stopped");
            EditorGUILayout.LabelField("Last Spawn", $"{controller.LastSpawnResult} (capture: {controller.LastCaptureStatus})");
            EditorGUILayout.LabelField("Pieces / Ghost", controller.LastCapturedPieceCount.ToString());
            EditorGUILayout.LabelField("Active / Pooled", $"{s.Active} / {s.Inactive}");
            EditorGUILayout.LabelField("Spawned / Created", $"{controller.SpawnCount} / {s.Created}");
            EditorGUILayout.LabelField("Recycled / Discarded", $"{s.Recycled} / {s.Discarded}");

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Spawn"))
                {
                    controller.Spawn();
                }

                if (GUILayout.Button(controller.IsPlaying ? "Stop" : "Play"))
                {
                    if (controller.IsPlaying)
                    {
                        controller.Stop();
                    }
                    else
                    {
                        controller.Play();
                    }
                }

                if (GUILayout.Button("Clear"))
                {
                    controller.ClearGhosts();
                }
            }
        }

        // ---- helpers ---------------------------------------------------------------

        private static bool Section(string title, bool defaultOpen)
        {
            string key = FoldoutKey + title;
            bool open = SessionState.GetBool(key, defaultOpen);
            bool now = EditorGUILayout.BeginFoldoutHeaderGroup(open, title);
            EditorGUILayout.EndFoldoutHeaderGroup();
            if (now != open)
            {
                SessionState.SetBool(key, now);
            }

            return now;
        }

        private static int CountNull(SerializedProperty list)
        {
            int n = 0;
            for (int i = 0; i < list.arraySize; i++)
            {
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == null)
                {
                    n++;
                }
            }

            return n;
        }

        private static int CountOutside(AfterimageController controller)
        {
            int n = 0;
            Transform root = controller.transform;
            foreach (SkinnedMeshRenderer r in controller.AdditionalRenderers)
            {
                n += r != null && !r.transform.IsChildOf(root) ? 1 : 0;
            }

            foreach (MeshRenderer r in controller.StaticRenderers)
            {
                n += r != null && !r.transform.IsChildOf(root) ? 1 : 0;
            }

            SkinnedMeshRenderer t = controller.TargetRenderer;
            n += t != null && !t.transform.IsChildOf(root) ? 1 : 0;
            return n;
        }
    }
}
