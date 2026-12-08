using UnityEngine;
#if ENABLE_INPUT_SYSTEM && AFTERIMAGE_FX_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace CaracolasGames.AfterimageFX.Samples
{
    /// <summary>
    /// Buyer demo: on-screen panel and keyboard shortcuts that drive Afterimage FX only through its public
    /// API (Spawn, Play/Stop, Dash, SetProfile, SetIntensity, ClearGhosts) and simulate the character's speed.
    /// Uses IMGUI so it needs no UI package and works with either input backend.
    /// </summary>
    [AddComponentMenu("Caracolas Games/Afterimage FX/Samples/Afterimage Demo UI")]
    public sealed class AfterimageDemoUI : MonoBehaviour
    {
        [Header("Hero")]
        [SerializeField] private AfterimageController hero;
        [SerializeField] private SpeedAfterimageTrigger heroSpeedTrigger;
        [SerializeField] private AfterimageDashTrigger heroDash;
        [SerializeField] private DemoMover heroMover;

        [Header("Presets")]
        [SerializeField] private AfterimageProfile[] presets = new AfterimageProfile[0];
        [SerializeField] private string[] presetNotes = new string[0];

        [Header("Compare row")]
        [SerializeField] private GameObject compareRoot;
        [SerializeField] private DemoMover[] compareMovers = new DemoMover[0];
        [SerializeField] private AfterimageController[] compareControllers = new AfterimageController[0];

        [Header("Settings")]
        [SerializeField, Range(0f, 14f)] private float speed = 4f;
        [SerializeField, Min(0.05f)] private float dashSeconds = 0.35f;
        [SerializeField] private bool showHelp = true;

        private int _preset;
        private bool _trail;
        private GUIStyle _box, _title, _small, _selected;

        /// <summary>Simulated running speed in m/s (applied to every mover).</summary>
        public float Speed
        {
            get => speed;
            set => speed = float.IsNaN(value) ? 0f : Mathf.Clamp(value, 0f, 14f);
        }

        /// <summary>Index of the hero's preset.</summary>
        public int PresetIndex => _preset;

        /// <summary>True while the compare row is shown.</summary>
        public bool Comparing => compareRoot != null && compareRoot.activeSelf;

        // ---- actions (also used by the tests) ---------------------------------------

        /// <summary>One ghost now.</summary>
        public void SpawnOne() => hero.Spawn();

        /// <summary>Continuous trail on/off.</summary>
        public void SetTrail(bool on)
        {
            _trail = on;
            if (on)
            {
                hero.Play();
            }
            else
            {
                hero.Stop();
            }
        }

        /// <summary>Timed dash.</summary>
        public void Dash()
        {
            if (heroDash != null)
            {
                heroDash.Dash(dashSeconds);
            }
        }

        /// <summary>Switch the hero to preset <paramref name="index"/>.</summary>
        public void SelectPreset(int index)
        {
            if (index < 0 || index >= presets.Length || presets[index] == null)
            {
                return;
            }

            _preset = index;
            hero.SetProfile(presets[index]);
        }

        /// <summary>Show or hide the four-preset comparison row.</summary>
        public void SetCompare(bool on)
        {
            if (compareRoot != null)
            {
                compareRoot.SetActive(on);
            }
        }

        // ---- Unity -------------------------------------------------------------------

        private void Start()
        {
            if (hero != null && presets.Length > 0)
            {
                int found = System.Array.IndexOf(presets, hero.Profile);
                SelectPreset(found >= 0 ? found : 0);
            }
        }

        private void Update()
        {
            HandleKeys();

            if (heroMover != null)
            {
                heroMover.Speed = speed;
            }

            foreach (DemoMover m in compareMovers)
            {
                if (m != null)
                {
                    m.Speed = speed;
                }
            }
        }

        private void HandleKeys()
        {
            if (hero == null)
            {
                return;
            }

            if (Pressed(Key.Spawn)) SpawnOne();
            if (Pressed(Key.Trail)) SetTrail(!_trail);
            if (Pressed(Key.Dash)) Dash();
            if (Pressed(Key.Clear)) hero.ClearGhosts();
            if (Pressed(Key.Compare)) SetCompare(!Comparing);
            if (Pressed(Key.Help)) showHelp = !showHelp;
            if (Pressed(Key.IntensityDown)) hero.SetIntensity(hero.Intensity - 0.1f);
            if (Pressed(Key.IntensityUp)) hero.SetIntensity(hero.Intensity + 0.1f);
            for (int i = 0; i < 4; i++)
            {
                if (Pressed(Key.Preset1 + i)) SelectPreset(i);
            }

            if (Held(Key.SpeedUp)) Speed += 6f * Time.unscaledDeltaTime;
            if (Held(Key.SpeedDown)) Speed -= 6f * Time.unscaledDeltaTime;
        }

        // ---- GUI ---------------------------------------------------------------------

        private void OnGUI()
        {
            if (hero == null)
            {
                return;
            }

            EnsureStyles();
            float scale = Mathf.Max(1f, Screen.height / 1080f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            GUILayout.BeginArea(new Rect(12f, 12f, 340f, 1000f));
            GUILayout.BeginVertical(_box);
            GUILayout.Label("Afterimage FX – Demo", _title);
            GUILayout.Label("Character: procedural placeholder mannequin (no third-party assets). Replace it with your own rigged character.", _small);

            GUILayout.Space(6f);
            GUILayout.Label("Trigger the effect", _title);
            if (GUILayout.Button("Spawn one ghost  [Space]"))
            {
                SpawnOne();
            }

            bool trail = GUILayout.Toggle(_trail, " Continuous trail  [T]");
            if (trail != _trail)
            {
                SetTrail(trail);
            }

            if (GUILayout.Button($"Dash {dashSeconds:0.##} s  [D]"))
            {
                Dash();
            }

            GUILayout.Label($"Simulated speed: {speed:0.0} m/s  [↑ / ↓]");
            Speed = GUILayout.HorizontalSlider(speed, 0f, 14f);
            if (heroSpeedTrigger != null)
            {
                GUILayout.Label($"Speed trigger: {(heroSpeedTrigger.IsActive ? "ON" : "off")} (measured {heroSpeedTrigger.CurrentSpeed:0.0} m/s; on above 6, off below 4.5)", _small);
            }

            if (heroDash != null && heroDash.IsDashing)
            {
                GUILayout.Label("Dashing…", _small);
            }

            GUILayout.Space(6f);
            GUILayout.Label("Preset  [1–4]", _title);
            GUILayout.BeginHorizontal();
            for (int i = 0; i < presets.Length; i++)
            {
                if (presets[i] != null && GUILayout.Button(ShortName(presets[i].name), i == _preset ? _selected : GUI.skin.button))
                {
                    SelectPreset(i);
                }
            }

            GUILayout.EndHorizontal();
            if (_preset < presetNotes.Length)
            {
                GUILayout.Label(presetNotes[_preset], _small);
            }

            GUILayout.Label($"Intensity: {hero.Intensity:0.0}  [Q / E]");
            hero.SetIntensity(GUILayout.HorizontalSlider(hero.Intensity, 0f, 1f));

            GUILayout.Space(6f);
            if (GUILayout.Button("Clear ghosts  [C]"))
            {
                hero.ClearGhosts();
            }

            bool compare = GUILayout.Toggle(Comparing, " Compare the four presets  [V]");
            if (compare != Comparing)
            {
                SetCompare(compare);
            }

            showHelp = GUILayout.Toggle(showHelp, " How this is set up  [H]");
            GUILayout.Label($"Hero ghosts: {hero.ActiveGhostCount}  ·  pieces per ghost: {hero.LastCapturedPieceCount}", _small);
            GUILayout.EndVertical();
            GUILayout.EndArea();

            if (showHelp)
            {
                DrawHelp(scale);
            }

            if (Comparing)
            {
                DrawCompareLabels(scale);
            }

            GUI.matrix = Matrix4x4.identity;
        }

        private void DrawHelp(float scale)
        {
            float w = 400f;
            GUILayout.BeginArea(new Rect(Screen.width / scale - w - 12f, 12f, w, 1000f));
            GUILayout.BeginVertical(_box);
            GUILayout.Label("How the hero is set up", _title);
            GUILayout.Label(
                "Select 'Hero' in the Hierarchy to see these components:\n\n" +
                "• Afterimage Controller – Target Renderer: Torso. Additional Renderers: legs and arms. " +
                "Static Renderers: Head (rigid mesh). Profile: the selected preset.\n" +
                "• Speed Afterimage Trigger – measures the Hero Transform; ghosts above 6 m/s, stop below 4.5.\n" +
                "• Afterimage Dash Trigger – Dash Profile: Speed Dash; this panel calls Dash(seconds).\n" +
                "• Demo Mover / Demo Mannequin Animator – stand-ins for your movement and animation. " +
                "Afterimage FX never reads them.\n\n" +
                "This panel only calls the public API: Spawn, Play/Stop, Dash, SetProfile, SetIntensity, ClearGhosts.\n\n" +
                "Your character: Tools > Caracolas Games > Afterimage FX > Setup Wizard.", _small);
            GUILayout.EndVertical();
            GUILayout.EndArea();
        }

        private void DrawCompareLabels(float scale)
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                return;
            }

            for (int i = 0; i < compareControllers.Length; i++)
            {
                AfterimageController c = compareControllers[i];
                if (c == null || !c.isActiveAndEnabled)
                {
                    continue;
                }

                Vector3 sp = cam.WorldToScreenPoint(c.transform.position + Vector3.up * 2.3f);
                if (sp.z <= 0f)
                {
                    continue;
                }

                var rect = new Rect(sp.x / scale - 70f, (Screen.height - sp.y) / scale - 12f, 140f, 22f);
                GUI.Label(rect, ShortName(c.Profile.name), _selected);
            }
        }

        private void EnsureStyles()
        {
            if (_box != null)
            {
                return;
            }

            _box = new GUIStyle(GUI.skin.box) { padding = new RectOffset(10, 10, 8, 10), alignment = TextAnchor.UpperLeft };
            _title = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, fontSize = 15 };
            _small = new GUIStyle(GUI.skin.label) { wordWrap = true, fontSize = 12 };
            _selected = new GUIStyle(GUI.skin.button) { fontStyle = FontStyle.Bold };
            _selected.normal.textColor = new Color(0.4f, 0.9f, 1f);
            _selected.alignment = TextAnchor.MiddleCenter;
        }

        private static string ShortName(string name)
        {
            const string prefix = "AfterimageProfile_";
            return name.StartsWith(prefix) ? name.Substring(prefix.Length) : name;
        }

        // ---- input (Input System package or legacy Input Manager) ---------------------

        private enum Key
        {
            Spawn, Trail, Dash, Clear, Compare, Help, IntensityDown, IntensityUp,
            SpeedUp, SpeedDown, Preset1, Preset2, Preset3, Preset4,
        }

#if ENABLE_INPUT_SYSTEM && AFTERIMAGE_FX_INPUT_SYSTEM
        private static UnityEngine.InputSystem.Controls.KeyControl Control(Key key)
        {
            Keyboard k = Keyboard.current;
            if (k == null)
            {
                return null;
            }

            switch (key)
            {
                case Key.Spawn: return k.spaceKey;
                case Key.Trail: return k.tKey;
                case Key.Dash: return k.dKey;
                case Key.Clear: return k.cKey;
                case Key.Compare: return k.vKey;
                case Key.Help: return k.hKey;
                case Key.IntensityDown: return k.qKey;
                case Key.IntensityUp: return k.eKey;
                case Key.SpeedUp: return k.upArrowKey;
                case Key.SpeedDown: return k.downArrowKey;
                case Key.Preset1: return k.digit1Key;
                case Key.Preset2: return k.digit2Key;
                case Key.Preset3: return k.digit3Key;
                default: return k.digit4Key;
            }
        }

        private static bool Pressed(Key key) => Control(key)?.wasPressedThisFrame ?? false;
        private static bool Held(Key key) => Control(key)?.isPressed ?? false;
#elif ENABLE_LEGACY_INPUT_MANAGER
        private static KeyCode Code(Key key)
        {
            switch (key)
            {
                case Key.Spawn: return KeyCode.Space;
                case Key.Trail: return KeyCode.T;
                case Key.Dash: return KeyCode.D;
                case Key.Clear: return KeyCode.C;
                case Key.Compare: return KeyCode.V;
                case Key.Help: return KeyCode.H;
                case Key.IntensityDown: return KeyCode.Q;
                case Key.IntensityUp: return KeyCode.E;
                case Key.SpeedUp: return KeyCode.UpArrow;
                case Key.SpeedDown: return KeyCode.DownArrow;
                case Key.Preset1: return KeyCode.Alpha1;
                case Key.Preset2: return KeyCode.Alpha2;
                case Key.Preset3: return KeyCode.Alpha3;
                default: return KeyCode.Alpha4;
            }
        }

        private static bool Pressed(Key key) => Input.GetKeyDown(Code(key));
        private static bool Held(Key key) => Input.GetKey(Code(key));
#else
        private static bool Pressed(Key key) => false;
        private static bool Held(Key key) => false;
#endif
    }
}
