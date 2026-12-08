using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CaracolasGames.AfterimageFX.Editor
{
    /// <summary>
    /// Step-by-step setup for a character: pick the root, confirm the renderers, choose a profile and the
    /// triggers, review, apply. Only adds or configures components (one Undo step); it never creates, moves or
    /// deletes GameObjects and never creates or edits assets.
    /// </summary>
    internal sealed class AfterimageSetupWizard : EditorWindow
    {
        private const string MenuPath = "Tools/Caracolas Games/Afterimage FX/Setup Wizard";

        private GameObject _root;
        private GameObject _scannedRoot;
        private bool _includeInactive;
        private readonly List<SkinnedMeshRenderer> _skinned = new List<SkinnedMeshRenderer>();
        private readonly List<MeshRenderer> _statics = new List<MeshRenderer>();
        private readonly List<bool> _skinnedPick = new List<bool>();
        private readonly List<bool> _staticPick = new List<bool>();

        private AfterimageProfile _profile;
        private bool _playOnEnable;
        private bool _speed;
        private SpeedAfterimageTrigger.SpeedSource _speedSource = SpeedAfterimageTrigger.SpeedSource.MeasureTransform;
        private bool _dash;
        private AfterimageProfile _dashProfile;
        private bool _bridge;
        private GameObject _bridgeObject;

        private AfterimageProfile[] _presets = new AfterimageProfile[0];
        private Vector2 _scroll;
        private readonly List<string> _errors = new List<string>();
        private readonly List<string> _warnings = new List<string>();

        [MenuItem(MenuPath)]
        private static void OpenFromMenu()
        {
            Open(Selection.activeGameObject);
        }

        [MenuItem("GameObject/Caracolas Games/Afterimage FX Setup Wizard", false, 20)]
        private static void OpenFromHierarchy()
        {
            Open(Selection.activeGameObject);
        }

        /// <summary>Open the wizard for <paramref name="root"/> (may be null).</summary>
        public static void Open(GameObject root)
        {
            var window = GetWindow<AfterimageSetupWizard>(true, "Afterimage FX Setup", true);
            window.minSize = new Vector2(420f, 480f);
            window.SetRoot(root);
        }

        private void OnEnable()
        {
            LoadPresets();
        }

        private void OnFocus()
        {
            LoadPresets();
        }

        private void LoadPresets()
        {
            string[] guids = AssetDatabase.FindAssets("t:" + nameof(AfterimageProfile));
            _presets = new AfterimageProfile[guids.Length];
            for (int i = 0; i < guids.Length; i++)
            {
                _presets[i] = AssetDatabase.LoadAssetAtPath<AfterimageProfile>(AssetDatabase.GUIDToAssetPath(guids[i]));
            }
        }

        private void SetRoot(GameObject root)
        {
            _root = root;
            Scan();

            AfterimageController existing = root != null ? root.GetComponent<AfterimageController>() : null;
            _profile = existing != null && !existing.UsesDefaultProfile ? existing.Profile : _profile;
            _speed = root != null && root.GetComponent<SpeedAfterimageTrigger>() != null;
            _dash = root != null && root.GetComponent<AfterimageDashTrigger>() != null;
            Animator animator = AfterimageSetup.FindAnimator(root);
            _bridgeObject = animator != null ? animator.gameObject : null;
            _bridge = root != null && root.GetComponentInChildren<AfterimageAnimationEventBridge>(true) != null;
        }

        private void Scan()
        {
            _scannedRoot = _root;
            AfterimageSetup.FindCandidates(_root, _includeInactive, _skinned, _statics);

            // Pre-tick what the existing controller already uses, or everything for a new setup.
            AfterimageController existing = _root != null ? _root.GetComponent<AfterimageController>() : null;
            _skinnedPick.Clear();
            foreach (SkinnedMeshRenderer r in _skinned)
            {
                _skinnedPick.Add(existing == null || existing.TargetRenderer == r || Contains(existing.AdditionalRenderers, r));
            }

            _staticPick.Clear();
            foreach (MeshRenderer r in _statics)
            {
                _staticPick.Add(existing != null && Contains(existing.StaticRenderers, r));
            }

            if (existing != null)
            {
                for (int i = 0; i < _skinned.Count; i++)
                {
                    _skinnedPick[i] &= !existing.IsIgnored(_skinned[i]);
                }
            }
        }

        private void OnGUI()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            Header("1. Character");
            GameObject root = (GameObject)EditorGUILayout.ObjectField("Root", _root, typeof(GameObject), true);
            if (root != _root)
            {
                SetRoot(root);
            }

            if (_root == null)
            {
                EditorGUILayout.HelpBox("Select the character's root GameObject (in a scene or in Prefab Mode).", MessageType.Info);
                EditorGUILayout.EndScrollView();
                return;
            }

            if (_scannedRoot != _root)
            {
                Scan();
            }

            Header("2. Renderers to capture");
            bool inactive = EditorGUILayout.Toggle("Include Inactive", _includeInactive);
            if (inactive != _includeInactive)
            {
                _includeInactive = inactive;
                Scan();
            }

            DrawPicks("Skinned (first ticked = Target Renderer / pivot)", _skinned, _skinnedPick);
            DrawPicks("Static (MeshFilter + MeshRenderer, optional)", _statics, _staticPick);
            if (_skinned.Count == 0 && _statics.Count == 0)
            {
                EditorGUILayout.HelpBox("No renderers found under the root.", MessageType.Warning);
            }

            if (GUILayout.Button("Rescan", GUILayout.Width(80f)))
            {
                Scan();
            }

            Header("3. Look");
            _profile = (AfterimageProfile)EditorGUILayout.ObjectField("Profile", _profile, typeof(AfterimageProfile), false);
            DrawPresetButtons(p => _profile = p);
            _playOnEnable = EditorGUILayout.Toggle(new GUIContent("Play On Enable", "Continuous trail from the start (off = triggers or your scripts decide)."), _playOnEnable);

            Header("4. Triggers (optional)");
            _speed = EditorGUILayout.ToggleLeft("Speed Trigger – ghosts while moving fast", _speed);
            if (_speed)
            {
                EditorGUI.indentLevel++;
                _speedSource = (SpeedAfterimageTrigger.SpeedSource)EditorGUILayout.EnumPopup("Speed Source", _speedSource);
                EditorGUI.indentLevel--;
            }

            _dash = EditorGUILayout.ToggleLeft("Dash Trigger – BeginDash / EndDash / Dash(seconds)", _dash);
            if (_dash)
            {
                EditorGUI.indentLevel++;
                _dashProfile = (AfterimageProfile)EditorGUILayout.ObjectField("Dash Profile", _dashProfile, typeof(AfterimageProfile), false);
                EditorGUI.indentLevel--;
            }

            _bridge = EditorGUILayout.ToggleLeft("Animation Event Bridge – call Afterimage FX from clips", _bridge);
            if (_bridge)
            {
                EditorGUI.indentLevel++;
                _bridgeObject = (GameObject)EditorGUILayout.ObjectField(new GUIContent("On GameObject", "The one with the Animator. Empty = root."), _bridgeObject, typeof(GameObject), true);
                EditorGUI.indentLevel--;
            }

            Header("5. Review");
            AfterimageSetupOptions options = BuildOptions();
            AfterimageSetup.Validate(options, _errors, _warnings);
            foreach (string e in _errors)
            {
                EditorGUILayout.HelpBox(e, MessageType.Error);
            }

            foreach (string w in _warnings)
            {
                EditorGUILayout.HelpBox(w, MessageType.Warning);
            }

            EditorGUILayout.HelpBox(Summary(options), MessageType.None);

            EditorGUILayout.EndScrollView();

            using (new EditorGUI.DisabledScope(_errors.Count > 0))
            {
                if (GUILayout.Button("Apply", GUILayout.Height(30f)))
                {
                    AfterimageController controller = AfterimageSetup.Apply(options);
                    if (controller != null)
                    {
                        Selection.activeGameObject = controller.gameObject;
                        ShowNotification(new GUIContent("Applied. Ctrl+Z undoes it."));
                    }
                }
            }
        }

        private AfterimageSetupOptions BuildOptions()
        {
            var o = new AfterimageSetupOptions
            {
                Root = _root,
                Profile = _profile,
                PlayOnEnable = _playOnEnable,
                AddSpeedTrigger = _speed,
                SpeedSource = _speedSource,
                AddDashTrigger = _dash,
                DashProfile = _dashProfile,
                AddAnimationEventBridge = _bridge,
                BridgeObject = _bridgeObject,
            };

            for (int i = 0; i < _skinned.Count; i++)
            {
                if (_skinnedPick[i])
                {
                    o.SkinnedRenderers.Add(_skinned[i]);
                }
            }

            for (int i = 0; i < _statics.Count; i++)
            {
                if (_staticPick[i])
                {
                    o.StaticRenderers.Add(_statics[i]);
                }
            }

            return o;
        }

        private static string Summary(AfterimageSetupOptions o)
        {
            if (o.Root == null)
            {
                return string.Empty;
            }

            bool hasController = o.Root.GetComponent<AfterimageController>() != null;
            var lines = new List<string>
            {
                $"{(hasController ? "Configure the existing" : "Add an")} Afterimage Controller on '{o.Root.name}'.",
                $"Capture {o.SkinnedRenderers.Count} skinned + {o.StaticRenderers.Count} static renderer(s) as one ghost (lists are replaced by this selection).",
                o.Profile != null ? $"Profile: {o.Profile.name}." : "Profile: unchanged.",
            };

            if (o.AddSpeedTrigger)
            {
                lines.Add($"Speed Trigger ({o.SpeedSource}) on '{o.Root.name}'.");
            }

            if (o.AddDashTrigger)
            {
                lines.Add($"Dash Trigger on '{o.Root.name}'{(o.DashProfile != null ? $" with {o.DashProfile.name} while dashing" : string.Empty)}.");
            }

            if (o.AddAnimationEventBridge)
            {
                lines.Add($"Animation Event Bridge on '{(o.BridgeObject != null ? o.BridgeObject.name : o.Root.name)}'.");
            }

            lines.Add("Existing components are reused, never duplicated. No GameObject or asset is created, moved or deleted.");
            return string.Join("\n", lines);
        }

        private void DrawPresetButtons(System.Action<AfterimageProfile> pick)
        {
            if (_presets.Length == 0)
            {
                return;
            }

            const int perRow = 3;
            for (int i = 0; i < _presets.Length; i += perRow)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Space(EditorGUIUtility.labelWidth);
                    for (int j = i; j < i + perRow && j < _presets.Length; j++)
                    {
                        AfterimageProfile p = _presets[j];
                        if (p != null && GUILayout.Button(ShortName(p.name), EditorStyles.miniButton))
                        {
                            pick(p);
                        }
                    }
                }
            }
        }

        private static string ShortName(string name)
        {
            const string prefix = "AfterimageProfile_";
            return name.StartsWith(prefix) ? name.Substring(prefix.Length) : name;
        }

        private void DrawPicks<T>(string title, List<T> found, List<bool> pick) where T : Renderer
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

                string label = AnimationUtility.CalculateTransformPath(r.transform, _root.transform);
                if (string.IsNullOrEmpty(label))
                {
                    label = r.name + " (root)";
                }

                if (!r.enabled || !r.gameObject.activeInHierarchy)
                {
                    label += "  (disabled: skipped until enabled)";
                }

                pick[i] = EditorGUILayout.ToggleLeft(label, pick[i]);
            }
        }

        private static bool Contains<T>(IReadOnlyList<T> list, T item) where T : Object
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == item)
                {
                    return true;
                }
            }

            return false;
        }

        private static void Header(string text)
        {
            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField(text, EditorStyles.boldLabel);
        }
    }
}
