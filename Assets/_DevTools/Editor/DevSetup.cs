using CaracolasGames.AfterimageFX.Editor;
using CaracolasGames.AfterimageFX.Samples;
using CaracolasGames.AfterimageFX.DevTools;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CaracolasGames.AfterimageFX.DevTools
{
    /// <summary>
    /// Development-only generators for test assets. NOT part of the shipped package
    /// (lives outside Assets/CaracolasGames). Run from the menu or with -executeMethod.
    /// </summary>
    public static class DevSetup
    {
        private const string Root = "Assets/CaracolasGames/AfterimageFX";
        public const string GhostMaterialPath = Root + "/Materials/AfterimageGhost_Default.mat";
        private const string ObsoleteGhostMaterialPath = Root + "/Materials/AfterimageGhost_URPUnlit_Provisional.mat";
        private const string ObsoletePhase3Scene = Root + "/Samples/Scenes/Dev_Phase3_Representation.unity";
        private const string DevRoot = "Assets/_DevTools";
        private const string SampleMaterials = DevRoot + "/Materials";
        private const string DevScene = DevRoot + "/Scenes/Dev_Ghosts.unity";
        private const string SampleAnimations = DevRoot + "/Animations";
        private const string DashClipPath = SampleAnimations + "/Dev_DashEvents.anim";
        private const string DashControllerPath = SampleAnimations + "/Dev_DashEvents.controller";

        private const string PresetsFolder = Root + "/Presets";

        private readonly struct PresetSpec
        {
            public readonly string Name;
            public readonly float Interval, Duration, Start, End, Scale;
            public readonly Color Color;
            public readonly AnimationCurve Curve;
            public readonly Vector3 Offset;
            public readonly int MaxGhosts;

            public PresetSpec(string name, float interval, float duration, float start, float end,
                Color color, AnimationCurve curve, Vector3 offset, float scale, int maxGhosts)
            {
                Name = name; Interval = interval; Duration = duration; Start = start; End = end;
                Color = color; Curve = curve; Offset = offset; Scale = scale; MaxGhosts = maxGhosts;
            }
        }

        private static PresetSpec[] PresetSpecs => new[]
        {
            // Short, warm, linear: readable trail for melee moves.
            new PresetSpec("ClassicFighter", 0.06f, 0.30f, 0.60f, 0f, new Color(1f, 0.93f, 0.8f, 1f),
                AnimationCurve.Linear(0f, 0f, 1f, 1f), Vector3.zero, 1f, 6),
            // Cyan, longer, holds then drops; ghosts slightly larger for a projected look.
            new PresetSpec("CyberHologram", 0.10f, 0.60f, 0.50f, 0f, new Color(0.2f, 0.95f, 1f, 1f),
                new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.6f, 0.25f), new Keyframe(1f, 1f)),
                Vector3.zero, 1.03f, 8),
            // Dark, dense, ease-in: solid silhouettes that vanish late.
            new PresetSpec("ShadowNinja", 0.05f, 0.40f, 0.80f, 0f, new Color(0.12f, 0.04f, 0.2f, 1f),
                new AnimationCurve(new Keyframe(0f, 0f, 0f, 0f), new Keyframe(1f, 1f, 2f, 2f)),
                Vector3.zero, 1f, 10),
            // Very frequent, very short, pale: motion streak for dashes.
            new PresetSpec("SpeedDash", 0.03f, 0.25f, 0.50f, 0f, new Color(0.75f, 0.88f, 1f, 1f),
                new AnimationCurve(new Keyframe(0f, 0f, 2f, 2f), new Keyframe(1f, 1f, 0f, 0f)),
                Vector3.zero, 1f, 10),
        };

        [MenuItem("Tools/Afterimage FX Dev/Create Dev Assets")]
        public static void CreateDevAssets()
        {
            EnsureFolder(Root + "/Materials");
            EnsureFolder(SampleMaterials);
            EnsureFolder(Root + "/Samples/Scenes");
            EnsureFolder(DevRoot + "/Scenes");
            EnsureFolder(PresetsFolder);
            EnsureFolder(SampleAnimations);

            AssetDatabase.DeleteAsset(ObsoleteGhostMaterialPath);
            AssetDatabase.DeleteAsset(ObsoletePhase3Scene);

            Material ghost = CreateGhost(GhostMaterialPath, new Color(0.35f, 0.85f, 1f, 1f));
            Material lower = CreateLit(SampleMaterials + "/Placeholder_Lower.mat", new Color(0.85f, 0.3f, 0.25f));
            Material upper = CreateLit(SampleMaterials + "/Placeholder_Upper.mat", new Color(0.95f, 0.8f, 0.3f));

            PresetSpec[] specs = PresetSpecs;
            var presets = new AfterimageProfile[specs.Length];
            for (int i = 0; i < specs.Length; i++)
            {
                presets[i] = CreatePreset(specs[i], CreatePresetMaterial(specs[i]));
            }

            CreateDashAnimation();
            AssetDatabase.SaveAssets();

            CreateDevScene(presets, lower, upper);
            DemoSceneBuilder.Build();
            DemoSceneBuilder.BuildBenchmark();
            Debug.Log("[Afterimage FX Dev] Dev assets created.");
        }

        private static string PresetPath(string name) => $"{PresetsFolder}/AfterimageProfile_{name}.asset";

        private static string[] PresetPaths => System.Array.ConvertAll(PresetSpecs, s => PresetPath(s.Name));

        private static AfterimageProfile CreatePreset(in PresetSpec spec, Material ghost)
        {
            string path = PresetPath(spec.Name);
            var profile = AssetDatabase.LoadAssetAtPath<AfterimageProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<AfterimageProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }

            var so = new SerializedObject(profile);
            so.FindProperty("spawnInterval").floatValue = spec.Interval;
            so.FindProperty("duration").floatValue = spec.Duration;
            so.FindProperty("useUnscaledTime").boolValue = false;
            so.FindProperty("material").objectReferenceValue = ghost;
            so.FindProperty("color").colorValue = spec.Color;
            so.FindProperty("startOpacity").floatValue = spec.Start;
            so.FindProperty("endOpacity").floatValue = spec.End;
            so.FindProperty("fadeCurve").animationCurveValue = spec.Curve;
            so.FindProperty("offset").vector3Value = spec.Offset;
            so.FindProperty("offsetSpace").enumValueIndex = (int)AfterimageOffsetSpace.Local;
            so.FindProperty("scale").floatValue = spec.Scale;
            so.FindProperty("maxActiveGhosts").intValue = spec.MaxGhosts;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(profile);
            return profile;
        }

        /// <summary>Material using the included ghost shader. Fade target: _GhostColor.</summary>
        private static Material CreateGhost(string path, Color color)
        {
            return ConfigureGhost(path, color, AfterimageGhostShaderGUI.GhostBlendMode.Alpha,
                fresnel: false, rim: Color.white, rimPower: 3f, core: 0.35f, glow: 1f, prepass: false);
        }

        /// <summary>One visual material per preset (Materials/AfterimageGhost_&lt;Preset&gt;.mat).</summary>
        private static Material CreatePresetMaterial(in PresetSpec spec)
        {
            string path = $"{Root}/Materials/AfterimageGhost_{spec.Name}.mat";
            var alpha = AfterimageGhostShaderGUI.GhostBlendMode.Alpha;
            var additive = AfterimageGhostShaderGUI.GhostBlendMode.Additive;
            switch (spec.Name)
            {
                case "CyberHologram": // additive, bright rim, see-through core
                    return ConfigureGhost(path, spec.Color, additive, true, new Color(0.6f, 1f, 1f, 1f), 2.5f, 0.25f, 1.5f, false);
                case "ShadowNinja": // solid dark silhouette: depth prepass hides inner faces
                    return ConfigureGhost(path, spec.Color, alpha, false, Color.white, 3f, 0.35f, 1f, true);
                case "SpeedDash": // additive streak with a soft rim
                    return ConfigureGhost(path, spec.Color, additive, true, Color.white, 1.5f, 0.5f, 1.2f, false);
                default: // ClassicFighter: plain alpha blend
                    return ConfigureGhost(path, spec.Color, alpha, false, Color.white, 3f, 0.35f, 1f, false);
            }
        }

        private static Material ConfigureGhost(string path, Color color, AfterimageGhostShaderGUI.GhostBlendMode blend,
            bool fresnel, Color rim, float rimPower, float core, float glow, bool prepass)
        {
            Material mat = LoadOrCreate(path, "Caracolas Games/Afterimage FX/Ghost Unlit");
            mat.SetColor("_GhostColor", color);
            mat.SetFloat("_GlowIntensity", glow);
            mat.SetFloat("_Fresnel", fresnel ? 1f : 0f);
            if (fresnel)
            {
                mat.EnableKeyword("_FRESNEL_ON");
            }
            else
            {
                mat.DisableKeyword("_FRESNEL_ON");
            }

            mat.SetColor("_RimColor", rim);
            mat.SetFloat("_RimPower", rimPower);
            mat.SetFloat("_CoreOpacity", core);
            mat.SetFloat("_ZTest", (float)UnityEngine.Rendering.CompareFunction.LessEqual);
            mat.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Back);
            mat.SetFloat("_DepthPrepass", prepass ? 1f : 0f);
            mat.DisableKeyword("_DEPTHPREPASS_ON"); // stale keyword from the old [Toggle] drawer
            mat.renderQueue = -1; // use the shader's queue (Transparent)
            AfterimageGhostShaderGUI.SetBlendMode(mat, blend);
            AfterimageGhostShaderGUI.SyncPrepass(mat);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateLit(string path, Color color)
        {
            Material mat = LoadOrCreate(path, "Universal Render Pipeline/Lit");
            mat.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material LoadOrCreate(string path, string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }

            return mat;
        }

        private static void CreateDevScene(AfterimageProfile[] presets, Material lower, Material upper)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // NewScene unloads unreferenced objects: reload the assets from disk by path.
            for (int i = 0; i < presets.Length; i++)
            {
                presets[i] = AssetDatabase.LoadAssetAtPath<AfterimageProfile>(PresetPaths[i]);
            }

            lower = AssetDatabase.LoadAssetAtPath<Material>(SampleMaterials + "/Placeholder_Lower.mat");
            upper = AssetDatabase.LoadAssetAtPath<Material>(SampleMaterials + "/Placeholder_Upper.mat");

            Camera cam = Camera.main;
            cam.transform.SetPositionAndRotation(new Vector3(0f, 10f, -15f), Quaternion.Euler(35f, 0f, 0f));

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(2.4f, 1f, 1.2f);

            float spacing = 5f;
            float x0 = -spacing * (presets.Length - 1) * 0.5f;
            for (int i = 0; i < presets.Length; i++)
            {
                GameObject rig = CreateRig($"Rig - {presets[i].name}", new Vector3(x0 + i * spacing, 0f, 2f), lower, upper);
                AddController(rig, presets[i], playOnEnable: true);
            }

            // Keyboard-driven rig: Space, hold Shift, Up/Down, P, C.
            GameObject keyboardRig = CreateRig("Rig - Keyboard (Space / Shift / Up / Down / P / C / D)", new Vector3(0f, 0f, -3f), lower, upper);
            AddController(keyboardRig, presets[0], playOnEnable: false);
            var example = keyboardRig.AddComponent<AfterimageKeyboardExample>();
            var exampleSo = new SerializedObject(example);
            SerializedProperty list = exampleSo.FindProperty("profiles");
            list.arraySize = presets.Length;
            for (int i = 0; i < presets.Length; i++)
            {
                list.GetArrayElementAtIndex(i).objectReferenceValue = presets[i];
            }

            exampleSo.ApplyModifiedPropertiesWithoutUndo();
            AddDashTrigger(keyboardRig, presets[presets.Length - 1]);

            // Speed rigs: speed oscillates 0..8 m/s; trigger starts at 6 and stops below 4.5.
            AfterimageProfile dash = presets[presets.Length - 1];
            GameObject measured = CreateRig("Rig - Speed (Measure Transform)", new Vector3(-7f, 0f, -3f), lower, upper, speedVariation: 4f);
            AddController(measured, dash, playOnEnable: false);
            AddSpeedTrigger(measured, SpeedAfterimageTrigger.SpeedSource.MeasureTransform);

            GameObject external = CreateRig("Rig - Speed (External SetSpeed)", new Vector3(7f, 0f, -3f), lower, upper, speedVariation: 4f);
            AddController(external, dash, playOnEnable: false);
            AddSpeedTrigger(external, SpeedAfterimageTrigger.SpeedSource.External);
            external.AddComponent<DevRigSpeedReporter>();

            // Animator rig: clip events call BeginDash / EndDash / Spawn through the bridge.
            GameObject animated = CreateRig("Rig - Animation Events (Animator)", new Vector3(0f, 0f, -8f), lower, upper);
            AddController(animated, presets[0], playOnEnable: false);
            AddDashTrigger(animated, dash);
            animated.AddComponent<AfterimageAnimationEventBridge>();
            var animator = animated.AddComponent<Animator>();
            animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<AnimatorController>(DashControllerPath);

            CreateMultiRendererRig(new Vector3(7f, 0f, -8f), presets[1], lower, upper);

            EditorSceneManager.SaveScene(scene, DevScene);
        }

        private static GameObject CreateRig(string name, Vector3 position, Material lower, Material upper, float speedVariation = 0f)
        {
            var rigGo = new GameObject(name);
            rigGo.transform.position = position;
            rigGo.AddComponent<SkinnedMeshRenderer>();
            var rig = rigGo.AddComponent<ProceduralSkinnedTestRig>();
            var rigSo = new SerializedObject(rig);
            rigSo.FindProperty("lowerMaterial").objectReferenceValue = lower;
            rigSo.FindProperty("upperMaterial").objectReferenceValue = upper;
            rigSo.FindProperty("pathRadius").floatValue = 1.6f;
            rigSo.FindProperty("speedVariation").floatValue = speedVariation;
            rigSo.ApplyModifiedPropertiesWithoutUndo();

            return rigGo;
        }

        /// <summary>
        /// Character made of several SkinnedMeshRenderers: body (Target Renderer, moves along a path),
        /// cape, hair and sword (Additional), a disabled shield (skipped) and an ignored aura.
        /// </summary>
        private static void CreateMultiRendererRig(Vector3 position, AfterimageProfile profile, Material lower, Material upper)
        {
            GameObject body = CreateRig("Rig - Multi Renderer (skinned body/cape/hair/sword + static helmet/pads)", position, lower, upper);
            AddController(body, profile, playOnEnable: true);

            SkinnedMeshRenderer cape = CreatePart(body, "Cape", new Vector3(0f, 0.3f, -0.35f), 1.5f, 0.12f, upper, lower);
            SkinnedMeshRenderer hair = CreatePart(body, "Hair", new Vector3(0f, 2f, 0f), 0.35f, 0.32f, upper, upper);
            SkinnedMeshRenderer sword = CreatePart(body, "Sword", new Vector3(0.45f, 0.7f, 0.1f), 1.3f, 0.05f, lower, lower);
            SkinnedMeshRenderer shield = CreatePart(body, "Shield (renderer disabled)", new Vector3(-0.45f, 0.8f, 0f), 0.7f, 0.3f, lower, lower);
            shield.enabled = false;
            SkinnedMeshRenderer aura = CreatePart(body, "Aura (ignored)", new Vector3(0f, -0.05f, 0f), 0.1f, 0.8f, upper, upper);

            var so = new SerializedObject(body.GetComponent<AfterimageController>());
            SetList(so.FindProperty("additionalRenderers"), cape, hair, sword, shield, aura);
            SetList(so.FindProperty("ignoredRenderers"), aura);

            // Static parts (Phase 11): helmet, two shoulder pads sharing one mesh, an inactive lantern.
            MeshRenderer helmet = CreateStaticPart(body, "Helmet (static)", PrimitiveType.Sphere, new Vector3(0f, 2.25f, 0f), new Vector3(0.45f, 0.3f, 0.45f), upper);
            MeshRenderer padL = CreateStaticPart(body, "Pad L (static, shared mesh)", PrimitiveType.Cube, new Vector3(-0.3f, 1.6f, 0f), new Vector3(0.2f, 0.12f, 0.3f), lower);
            MeshRenderer padR = CreateStaticPart(body, "Pad R (static, shared mesh)", PrimitiveType.Cube, new Vector3(0.3f, 1.6f, 0f), new Vector3(0.2f, 0.12f, 0.3f), lower);
            MeshRenderer lantern = CreateStaticPart(body, "Lantern (static, inactive)", PrimitiveType.Cylinder, new Vector3(-0.5f, 0.6f, 0.2f), new Vector3(0.15f, 0.15f, 0.15f), upper);
            lantern.gameObject.SetActive(false);
            SetList(so.FindProperty("staticRenderers"), helmet, padL, padR, lantern);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static MeshRenderer CreateStaticPart(GameObject parent, string name, PrimitiveType type,
            Vector3 localPosition, Vector3 localScale, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = localScale;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }

        private static SkinnedMeshRenderer CreatePart(GameObject parent, string name, Vector3 localPosition,
            float height, float radius, Material lower, Material upper)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = localPosition;
            var smr = go.AddComponent<SkinnedMeshRenderer>();
            var rig = go.AddComponent<ProceduralSkinnedTestRig>();
            var so = new SerializedObject(rig);
            so.FindProperty("lowerMaterial").objectReferenceValue = lower;
            so.FindProperty("upperMaterial").objectReferenceValue = upper;
            so.FindProperty("pathRadius").floatValue = 0f; // follows the body
            so.FindProperty("height").floatValue = height;
            so.FindProperty("radius").floatValue = radius;
            so.FindProperty("boneCount").intValue = 3;
            so.ApplyModifiedPropertiesWithoutUndo();
            return smr;
        }

        private static void SetList(SerializedProperty list, params Object[] items)
        {
            list.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++)
            {
                list.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            }
        }

        private static void AddSpeedTrigger(GameObject rigGo, SpeedAfterimageTrigger.SpeedSource source)
        {
            var trigger = rigGo.AddComponent<SpeedAfterimageTrigger>();
            var so = new SerializedObject(trigger);
            so.FindProperty("source").enumValueIndex = (int)source;
            so.FindProperty("startSpeed").floatValue = 6f;
            so.FindProperty("stopSpeed").floatValue = 4.5f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddDashTrigger(GameObject rigGo, AfterimageProfile dashProfile)
        {
            var trigger = rigGo.AddComponent<AfterimageDashTrigger>();
            var so = new SerializedObject(trigger);
            so.FindProperty("dashProfile").objectReferenceValue = dashProfile;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// 2 s looping clip: a strong bend swing with Animation Events. 0.4 s BeginDash, 0.9 s EndDash,
        /// 1.5 s single Spawn. Only animates the test rig's Bend Angle; any Animator Controller works the same.
        /// </summary>
        private static void CreateDashAnimation()
        {
            AssetDatabase.DeleteAsset(DashClipPath);
            AssetDatabase.DeleteAsset(DashControllerPath);

            var clip = new AnimationClip { name = "Dev_DashEvents", frameRate = 30f };
            var curve = new AnimationCurve(
                new Keyframe(0f, 10f), new Keyframe(0.4f, 10f), new Keyframe(0.65f, 70f),
                new Keyframe(0.9f, 10f), new Keyframe(1.5f, 45f), new Keyframe(2f, 10f));
            clip.SetCurve("", typeof(ProceduralSkinnedTestRig), "bendAngle", curve);

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            AnimationUtility.SetAnimationEvents(clip, new[]
            {
                new AnimationEvent { time = 0.4f, functionName = nameof(AfterimageAnimationEventBridge.BeginDashFromAnimationEvent) },
                new AnimationEvent { time = 0.9f, functionName = nameof(AfterimageAnimationEventBridge.EndDashFromAnimationEvent) },
                new AnimationEvent { time = 1.5f, functionName = nameof(AfterimageAnimationEventBridge.SpawnFromAnimationEvent) },
            });

            AssetDatabase.CreateAsset(clip, DashClipPath);
            AnimatorController.CreateAnimatorControllerAtPathWithClip(DashControllerPath, clip);
        }

        private static void AddController(GameObject rigGo, AfterimageProfile profile, bool playOnEnable)
        {
            var controller = rigGo.AddComponent<AfterimageController>();
            var so = new SerializedObject(controller);
            so.FindProperty("targetRenderer").objectReferenceValue = rigGo.GetComponent<SkinnedMeshRenderer>();
            so.FindProperty("profile").objectReferenceValue = profile;
            so.FindProperty("playOnEnable").boolValue = playOnEnable;
            so.ApplyModifiedPropertiesWithoutUndo();
            rigGo.AddComponent<AfterimageDebugOverlay>();
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            int slash = path.LastIndexOf('/');
            string parent = path.Substring(0, slash);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
        }
    }
}
