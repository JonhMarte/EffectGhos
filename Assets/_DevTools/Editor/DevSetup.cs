using CaracolasGames.AfterimageFX.Samples;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace CaracolasGames.AfterimageFX.DevTools
{
    /// <summary>
    /// Development-only generators for test assets. NOT part of the shipped package
    /// (lives outside Assets/CaracolasGames). Run from the menu or with -executeMethod.
    /// </summary>
    public static class DevSetup
    {
        private const string Root = "Assets/CaracolasGames/AfterimageFX";
        public const string GhostMaterialPath = Root + "/Materials/AfterimageGhost_URPUnlit_Provisional.mat";
        private const string SampleMaterials = Root + "/Samples/Materials";
        private const string Phase3Scene = Root + "/Samples/Scenes/Dev_Phase3_Representation.unity";

        [MenuItem("Tools/Afterimage FX Dev/Create Phase 3 Assets")]
        public static void CreatePhase3Assets()
        {
            EnsureFolder(Root + "/Materials");
            EnsureFolder(SampleMaterials);
            EnsureFolder(Root + "/Samples/Scenes");

            Material ghost = CreateTransparentUnlit(GhostMaterialPath, new Color(0.35f, 0.85f, 1f, 0.45f));
            Material lower = CreateLit(SampleMaterials + "/Placeholder_Lower.mat", new Color(0.85f, 0.3f, 0.25f));
            Material upper = CreateLit(SampleMaterials + "/Placeholder_Upper.mat", new Color(0.95f, 0.8f, 0.3f));
            AssetDatabase.SaveAssets();

            CreatePhase3Scene(ghost, lower, upper);
            Debug.Log("[Afterimage FX Dev] Phase 3 assets created.");
        }

        /// <summary>
        /// URP/Unlit configured as Transparent + Alpha blend. Fade target: _BaseColor (alpha channel).
        /// These are the same values the URP material inspector writes for that setup.
        /// </summary>
        private static Material CreateTransparentUnlit(string path, Color color)
        {
            Material mat = LoadOrCreate(path, "Universal Render Pipeline/Unlit");
            mat.SetFloat("_Surface", 1f);          // Transparent
            mat.SetFloat("_Blend", 0f);            // Alpha
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_Cull", (float)CullMode.Back);
            mat.SetFloat("_AlphaClip", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.SetColor("_BaseColor", color);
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

        private static void CreatePhase3Scene(Material ghost, Material lower, Material upper)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            Camera cam = Camera.main;
            cam.transform.SetPositionAndRotation(new Vector3(0f, 7f, -11f), Quaternion.Euler(30f, 0f, 0f));

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(2.5f, 1f, 1.5f);

            CreateRigWithProbe("Rig A - ghost override material", new Vector3(-4f, 0f, 0f), lower, upper, ghost);
            CreateRigWithProbe("Rig B - original materials", new Vector3(4f, 0f, 0f), lower, upper, null);

            EditorSceneManager.SaveScene(scene, Phase3Scene);
        }

        private static void CreateRigWithProbe(string name, Vector3 position, Material lower, Material upper, Material ghost)
        {
            var rigGo = new GameObject(name);
            rigGo.transform.position = position;
            rigGo.AddComponent<SkinnedMeshRenderer>();
            var rig = rigGo.AddComponent<ProceduralSkinnedTestRig>();
            var rigSo = new SerializedObject(rig);
            rigSo.FindProperty("lowerMaterial").objectReferenceValue = lower;
            rigSo.FindProperty("upperMaterial").objectReferenceValue = upper;
            rigSo.FindProperty("pathRadius").floatValue = 2.5f;
            rigSo.ApplyModifiedPropertiesWithoutUndo();

            var probe = rigGo.AddComponent<CapturePreviewProbe>();
            var probeSo = new SerializedObject(probe);
            probeSo.FindProperty("target").objectReferenceValue = rigGo.GetComponent<SkinnedMeshRenderer>();
            probeSo.FindProperty("overrideMaterial").objectReferenceValue = ghost;
            probeSo.ApplyModifiedPropertiesWithoutUndo();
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
