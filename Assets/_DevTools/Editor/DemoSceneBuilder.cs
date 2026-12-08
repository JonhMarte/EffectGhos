using System.Collections.Generic;
using CaracolasGames.AfterimageFX.Samples;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering.Universal;

namespace CaracolasGames.AfterimageFX.DevTools
{
    /// <summary>
    /// Development-only generator of the buyer demo scene and its placeholder mannequin (NOT shipped; the
    /// generated scene, meshes and materials are). The mannequin is built here from code: no third-party
    /// model or license involved.
    /// </summary>
    public static class DemoSceneBuilder
    {
        private const string Root = "Assets/CaracolasGames/AfterimageFX";
        public const string DemoScene = Root + "/Samples/Scenes/AfterimageFX_Demo.unity";
        private const string CharacterFolder = Root + "/Samples/Characters/PlaceholderMannequin";
        private const string SettingsFolder = Root + "/Samples/Settings";
        private const string VolumePath = SettingsFolder + "/AfterimageFX_Demo_Volume.asset";

        private static readonly string[] PresetNames = { "ClassicFighter", "CyberHologram", "ShadowNinja", "SpeedDash" };

        private static readonly string[] PresetNotes =
        {
            "Classic Fighter – short warm trail, alpha blend. Melee moves.",
            "Cyber Hologram – additive cyan with Fresnel rim and glow (Bloom).",
            "Shadow Ninja – dark solid silhouettes (depth prepass hides inner faces).",
            "Speed Dash – very frequent, short, pale additive streak.",
        };

        // Limb dimensions (metres).
        private const float TorsoLength = 0.7f, LegLength = 0.92f, ArmLength = 0.72f;
        private const int TorsoBones = 3, LimbBones = 2;

        private struct Mannequin
        {
            public GameObject Root;
            public Transform Hips;
            public SkinnedMeshRenderer Torso, LegL, LegR, ArmL, ArmR;
            public Transform KneeL, KneeR, ElbowL, ElbowR;
            public MeshRenderer Head;
        }

        [MenuItem("Tools/Afterimage FX Dev/Create Demo Scene")]
        public static void Build()
        {
            EnsureFolder(CharacterFolder);
            EnsureFolder(SettingsFolder);

            // Assets first (they survive NewScene once saved), then reload them by path.
            CreateLit(CharacterFolder + "/Mannequin_Body.mat", new Color(0.32f, 0.42f, 0.55f));
            CreateLit(CharacterFolder + "/Mannequin_Limbs.mat", new Color(0.2f, 0.25f, 0.32f));
            CreateLit(CharacterFolder + "/Mannequin_Head.mat", new Color(0.85f, 0.82f, 0.78f));
            CreateLit(SettingsFolder + "/Demo_Ground.mat", new Color(0.16f, 0.17f, 0.19f));
            SaveMesh(BuildLimbMesh("Mannequin_Torso", TorsoLength, 0.2f, 0.24f, TorsoBones), CharacterFolder + "/Mannequin_Torso.asset");
            SaveMesh(BuildLimbMesh("Mannequin_Leg", LegLength, 0.1f, 0.07f, LimbBones), CharacterFolder + "/Mannequin_Leg.asset");
            SaveMesh(BuildLimbMesh("Mannequin_Arm", ArmLength, 0.075f, 0.055f, LimbBones), CharacterFolder + "/Mannequin_Arm.asset");
            CreateVolumeProfile();
            AssetDatabase.SaveAssets();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            var presets = new AfterimageProfile[PresetNames.Length];
            for (int i = 0; i < presets.Length; i++)
            {
                presets[i] = AssetDatabase.LoadAssetAtPath<AfterimageProfile>($"{Root}/Presets/AfterimageProfile_{PresetNames[i]}.asset");
            }

            AfterimageProfile speedDash = presets[3];

            // Camera, light, ground, post-processing.
            Camera cam = Camera.main;
            cam.transform.position = new Vector3(0f, 9.5f, -12.5f);
            cam.transform.LookAt(new Vector3(0f, 0.5f, 3.5f));
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.position = new Vector3(0f, 0f, 4f);
            ground.transform.localScale = new Vector3(2.2f, 1f, 1.8f);
            ground.GetComponent<MeshRenderer>().sharedMaterial = Load<Material>(SettingsFolder + "/Demo_Ground.mat");

            var volumeGo = new GameObject("Global Volume (Bloom for glow presets)");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = Load<VolumeProfile>(VolumePath);

            // Hero.
            Mannequin hero = BuildMannequin("Hero", new Vector3(-7f, 0f, 0f));
            DemoMover heroMover = AddMover(hero, 4f);
            AfterimageController heroController = AddController(hero, presets[0], playOnEnable: false);

            var speed = hero.Root.AddComponent<SpeedAfterimageTrigger>();
            Set(speed, so =>
            {
                so.FindProperty("controller").objectReferenceValue = heroController;
                so.FindProperty("source").enumValueIndex = (int)SpeedAfterimageTrigger.SpeedSource.MeasureTransform;
                so.FindProperty("startSpeed").floatValue = 6f;
                so.FindProperty("stopSpeed").floatValue = 4.5f;
            });

            var dash = hero.Root.AddComponent<AfterimageDashTrigger>();
            Set(dash, so =>
            {
                so.FindProperty("controller").objectReferenceValue = heroController;
                so.FindProperty("dashProfile").objectReferenceValue = speedDash;
            });

            // Compare row (hidden until V): one mannequin per preset, each on its own lane, trail always on.
            var compareRoot = new GameObject("Compare Row (press V)");
            var compareMovers = new List<Object>();
            var compareControllers = new List<Object>();
            for (int i = 0; i < presets.Length; i++)
            {
                Mannequin m = BuildMannequin($"Compare - {PresetNames[i]}", new Vector3(-7f, 0f, 3f + i * 2.2f));
                m.Root.transform.SetParent(compareRoot.transform, true);
                compareMovers.Add(AddMover(m, 4f));
                compareControllers.Add(AddController(m, presets[i], playOnEnable: true));
            }

            compareRoot.SetActive(false);

            // UI.
            var uiGo = new GameObject("Demo UI (on-screen controls)");
            var ui = uiGo.AddComponent<AfterimageDemoUI>();
            Set(ui, so =>
            {
                so.FindProperty("hero").objectReferenceValue = heroController;
                so.FindProperty("heroSpeedTrigger").objectReferenceValue = speed;
                so.FindProperty("heroDash").objectReferenceValue = dash;
                so.FindProperty("heroMover").objectReferenceValue = heroMover;
                SetArray(so.FindProperty("presets"), presets);
                SerializedProperty notes = so.FindProperty("presetNotes");
                notes.arraySize = PresetNotes.Length;
                for (int i = 0; i < PresetNotes.Length; i++)
                {
                    notes.GetArrayElementAtIndex(i).stringValue = PresetNotes[i];
                }

                so.FindProperty("compareRoot").objectReferenceValue = compareRoot;
                SetArray(so.FindProperty("compareMovers"), compareMovers.ToArray());
                SetArray(so.FindProperty("compareControllers"), compareControllers.ToArray());
            });

            EditorSceneManager.SaveScene(scene, DemoScene);
            Debug.Log("[Afterimage FX Dev] Demo scene created: " + DemoScene);
        }

        public const string BenchmarkScene = "Assets/_DevTools/Scenes/AfterimageFX_Benchmark.unity";
        private const string BenchmarkPrefab = "Assets/_DevTools/Benchmark/BenchmarkMannequin.prefab";

        /// <summary>
        /// Dev-only benchmark scene: one mannequin prefab (same rig as the demo) instantiated N times by
        /// <see cref="AfterimageBenchmark"/>. Requires <see cref="Build"/> to have created the mannequin assets.
        /// </summary>
        [MenuItem("Tools/Afterimage FX Dev/Create Benchmark Scene")]
        public static void BuildBenchmark()
        {
            EnsureFolder("Assets/_DevTools/Benchmark");
            EnsureFolder("Assets/_DevTools/Scenes");

            var presets = new AfterimageProfile[PresetNames.Length];
            for (int i = 0; i < presets.Length; i++)
            {
                presets[i] = Load<AfterimageProfile>($"{Root}/Presets/AfterimageProfile_{PresetNames[i]}.asset");
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // Prefab: a demo mannequin with mover, animator and a stopped controller (the benchmark calls Play).
            Mannequin m = BuildMannequin("Benchmark Mannequin", Vector3.zero);
            AddMover(m, 4f);
            AddController(m, presets[0], playOnEnable: false);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(m.Root, BenchmarkPrefab);
            Object.DestroyImmediate(m.Root);

            Camera cam = Camera.main;
            cam.transform.position = new Vector3(0f, 14f, -10f);
            cam.transform.LookAt(new Vector3(0f, 0f, 5f));

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.position = new Vector3(0f, 0f, 6f);
            ground.transform.localScale = new Vector3(2.5f, 1f, 2f);
            ground.GetComponent<MeshRenderer>().sharedMaterial = Load<Material>(SettingsFolder + "/Demo_Ground.mat");

            var bench = new GameObject("Benchmark").AddComponent<AfterimageBenchmark>();
            Set(bench, so =>
            {
                so.FindProperty("characterPrefab").objectReferenceValue = prefab;
                SetArray(so.FindProperty("presets"), presets);
            });

            EditorSceneManager.SaveScene(scene, BenchmarkScene);
            Debug.Log("[Afterimage FX Dev] Benchmark scene created: " + BenchmarkScene);
        }

        // ---- mannequin -----------------------------------------------------------------

        private static Mannequin BuildMannequin(string name, Vector3 position)
        {
            Material body = Load<Material>(CharacterFolder + "/Mannequin_Body.mat");
            Material limbs = Load<Material>(CharacterFolder + "/Mannequin_Limbs.mat");
            Material headMat = Load<Material>(CharacterFolder + "/Mannequin_Head.mat");
            Mesh torsoMesh = Load<Mesh>(CharacterFolder + "/Mannequin_Torso.asset");
            Mesh legMesh = Load<Mesh>(CharacterFolder + "/Mannequin_Leg.asset");
            Mesh armMesh = Load<Mesh>(CharacterFolder + "/Mannequin_Arm.asset");

            var m = new Mannequin { Root = new GameObject(name) };
            m.Root.transform.SetPositionAndRotation(position, Quaternion.LookRotation(Vector3.right));

            var hips = new GameObject("Hips").transform;
            hips.SetParent(m.Root.transform, false);
            hips.localPosition = new Vector3(0f, LegLength + 0.05f, 0f);
            m.Hips = hips;

            Quaternion down = Quaternion.Euler(0f, 0f, 180f); // limbs hang along -Y
            Transform[] torsoBones;
            m.Torso = CreateLimb(hips, "Torso", Vector3.zero, Quaternion.identity, torsoMesh, TorsoBones, TorsoLength, body, out torsoBones);
            m.LegL = CreateLimb(hips, "Leg L", new Vector3(-0.12f, 0f, 0f), down, legMesh, LimbBones, LegLength, limbs, out Transform[] legL);
            m.LegR = CreateLimb(hips, "Leg R", new Vector3(0.12f, 0f, 0f), down, legMesh, LimbBones, LegLength, limbs, out Transform[] legR);
            m.ArmL = CreateLimb(hips, "Arm L", new Vector3(-0.3f, 0.62f, 0f), down, armMesh, LimbBones, ArmLength, limbs, out Transform[] armL);
            m.ArmR = CreateLimb(hips, "Arm R", new Vector3(0.3f, 0.62f, 0f), down, armMesh, LimbBones, ArmLength, limbs, out Transform[] armR);
            m.KneeL = legL[1];
            m.KneeR = legR[1];
            m.ElbowL = armL[1];
            m.ElbowR = armR[1];

            // Rigid head on the top torso bone: exercises the static MeshRenderer path.
            GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Head (static mesh)";
            Object.DestroyImmediate(head.GetComponent<Collider>());
            Transform top = torsoBones[torsoBones.Length - 1];
            head.transform.SetParent(top, false);
            head.transform.localPosition = new Vector3(0f, TorsoLength - TorsoLength / TorsoBones * (TorsoBones - 1) + 0.17f, 0f);
            head.transform.localScale = Vector3.one * 0.32f;
            m.Head = head.GetComponent<MeshRenderer>();
            m.Head.sharedMaterial = headMat;

            var animator = m.Root.AddComponent<DemoMannequinAnimator>();
            Set(animator, so =>
            {
                so.FindProperty("hips").objectReferenceValue = m.Hips;
                so.FindProperty("legL").objectReferenceValue = m.LegL.transform;
                so.FindProperty("legR").objectReferenceValue = m.LegR.transform;
                so.FindProperty("kneeL").objectReferenceValue = m.KneeL;
                so.FindProperty("kneeR").objectReferenceValue = m.KneeR;
                so.FindProperty("armL").objectReferenceValue = m.ArmL.transform;
                so.FindProperty("armR").objectReferenceValue = m.ArmR.transform;
                so.FindProperty("elbowL").objectReferenceValue = m.ElbowL;
                so.FindProperty("elbowR").objectReferenceValue = m.ElbowR;
            });

            return m;
        }

        private static DemoMover AddMover(Mannequin m, float speed)
        {
            var mover = m.Root.AddComponent<DemoMover>();
            Set(mover, so => so.FindProperty("speed").floatValue = speed);
            Set(m.Root.GetComponent<DemoMannequinAnimator>(), so => so.FindProperty("mover").objectReferenceValue = mover);
            return mover;
        }

        private static AfterimageController AddController(Mannequin m, AfterimageProfile profile, bool playOnEnable)
        {
            var c = m.Root.AddComponent<AfterimageController>();
            Set(c, so =>
            {
                so.FindProperty("targetRenderer").objectReferenceValue = m.Torso;
                SetArray(so.FindProperty("additionalRenderers"), new Object[] { m.LegL, m.LegR, m.ArmL, m.ArmR });
                SetArray(so.FindProperty("staticRenderers"), new Object[] { m.Head });
                so.FindProperty("profile").objectReferenceValue = profile;
                so.FindProperty("playOnEnable").boolValue = playOnEnable;
            });
            return c;
        }

        private static SkinnedMeshRenderer CreateLimb(Transform parent, string name, Vector3 localPos, Quaternion localRot,
            Mesh mesh, int boneCount, float length, Material material, out Transform[] bones)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(localPos, localRot);

            float segment = length / boneCount;
            bones = new Transform[boneCount];
            Transform p = go.transform;
            for (int b = 0; b < boneCount; b++)
            {
                var bone = new GameObject($"{name} Bone{b}").transform;
                bone.SetParent(p, false);
                bone.localPosition = b == 0 ? Vector3.zero : new Vector3(0f, segment, 0f);
                bones[b] = bone;
                p = bone;
            }

            var smr = go.AddComponent<SkinnedMeshRenderer>();
            smr.bones = bones;
            smr.rootBone = bones[0];
            smr.sharedMesh = mesh;
            smr.sharedMaterial = material;
            smr.updateWhenOffscreen = true;
            return smr;
        }

        /// <summary>
        /// Capped tube along +Y from 0 to <paramref name="length"/>, skinned to a chain of bones spaced
        /// length / boneCount apart (bone 0 at the origin). Bindposes are relative, so one mesh serves every limb.
        /// </summary>
        private static Mesh BuildLimbMesh(string name, float length, float radiusStart, float radiusEnd, int boneCount)
        {
            const int sides = 14;
            const int ringsPerBone = 5;
            int rings = boneCount * ringsPerBone + 1;
            float segment = length / boneCount;

            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var weights = new List<BoneWeight>();
            var triangles = new List<int>();

            for (int r = 0; r < rings; r++)
            {
                float t = r / (float)(rings - 1);
                float y = length * t;
                float radius = Mathf.Lerp(radiusStart, radiusEnd, t);
                BoneWeight w = WeightAt(y, segment, boneCount);
                for (int s = 0; s < sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides;
                    var n = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    vertices.Add(n * radius + new Vector3(0f, y, 0f));
                    normals.Add(n);
                    weights.Add(w);
                }
            }

            for (int r = 0; r < rings - 1; r++)
            {
                for (int s = 0; s < sides; s++)
                {
                    int a = r * sides + s;
                    int b = r * sides + (s + 1) % sides;
                    triangles.AddRange(new[] { a, a + sides, b, b, a + sides, b + sides });
                }
            }

            // Caps (fans) so the tube is closed.
            AddCap(vertices, normals, weights, triangles, 0, sides, 0f, Vector3.down, WeightAt(0f, segment, boneCount), false);
            AddCap(vertices, normals, weights, triangles, (rings - 1) * sides, sides, length, Vector3.up, WeightAt(length, segment, boneCount), true);

            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.boneWeights = weights.ToArray();
            mesh.SetTriangles(triangles, 0);

            var bindposes = new Matrix4x4[boneCount];
            for (int b = 0; b < boneCount; b++)
            {
                bindposes[b] = Matrix4x4.Translate(new Vector3(0f, -segment * b, 0f));
            }

            mesh.bindposes = bindposes;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static BoneWeight WeightAt(float y, float segment, int boneCount)
        {
            float f = Mathf.Clamp(y / segment, 0f, boneCount - 1f);
            int b0 = Mathf.Min(Mathf.FloorToInt(f), boneCount - 1);
            int b1 = Mathf.Min(b0 + 1, boneCount - 1);
            float w1 = f - b0;
            return new BoneWeight { boneIndex0 = b0, weight0 = 1f - w1, boneIndex1 = b1, weight1 = w1 };
        }

        private static void AddCap(List<Vector3> v, List<Vector3> n, List<BoneWeight> w, List<int> tris,
            int ringStart, int sides, float y, Vector3 normal, BoneWeight weight, bool top)
        {
            int center = v.Count;
            v.Add(new Vector3(0f, y, 0f));
            n.Add(normal);
            w.Add(weight);
            for (int s = 0; s < sides; s++)
            {
                int a = ringStart + s;
                int b = ringStart + (s + 1) % sides;
                if (top)
                {
                    tris.AddRange(new[] { center, b, a });
                }
                else
                {
                    tris.AddRange(new[] { center, a, b });
                }
            }
        }

        // ---- assets --------------------------------------------------------------------

        private static void CreateVolumeProfile()
        {
            AssetDatabase.DeleteAsset(VolumePath);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, VolumePath);
            Bloom bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(0.8f);
            bloom.name = "Bloom";
            AssetDatabase.AddObjectToAsset(bloom, profile);
            EditorUtility.SetDirty(profile);
        }

        private static void SaveMesh(Mesh mesh, string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
            {
                EditorUtility.CopySerialized(mesh, existing); // keep the GUID so references survive
                Object.DestroyImmediate(mesh);
                EditorUtility.SetDirty(existing);
                return;
            }

            AssetDatabase.CreateAsset(mesh, path);
        }

        private static void CreateLit(string path, Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }

            mat.shader = shader;
            mat.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(mat);
        }

        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                throw new System.InvalidOperationException($"[Afterimage FX Dev] Missing asset: {path}");
            }

            return asset;
        }

        private static void Set(Object target, System.Action<SerializedObject> edit)
        {
            var so = new SerializedObject(target);
            edit(so);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetArray(SerializedProperty list, Object[] values)
        {
            list.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                list.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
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
