using CaracolasGames.AfterimageFX.Samples;
using UnityEditor;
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
        private const string SampleMaterials = Root + "/Samples/Materials";
        private const string DevScene = Root + "/Samples/Scenes/Dev_Ghosts.unity";

        [MenuItem("Tools/Afterimage FX Dev/Create Dev Assets")]
        public static void CreateDevAssets()
        {
            EnsureFolder(Root + "/Materials");
            EnsureFolder(SampleMaterials);
            EnsureFolder(Root + "/Samples/Scenes");

            AssetDatabase.DeleteAsset(ObsoleteGhostMaterialPath);
            AssetDatabase.DeleteAsset(ObsoletePhase3Scene);

            Material ghost = CreateGhost(GhostMaterialPath, new Color(0.35f, 0.85f, 1f, 1f));
            Material lower = CreateLit(SampleMaterials + "/Placeholder_Lower.mat", new Color(0.85f, 0.3f, 0.25f));
            Material upper = CreateLit(SampleMaterials + "/Placeholder_Upper.mat", new Color(0.95f, 0.8f, 0.3f));
            AssetDatabase.SaveAssets();

            CreateDevScene(ghost, lower, upper);
            Debug.Log("[Afterimage FX Dev] Dev assets created.");
        }

        /// <summary>Material using the included ghost shader. Fade target: _GhostColor.</summary>
        private static Material CreateGhost(string path, Color color)
        {
            Material mat = LoadOrCreate(path, "Caracolas Games/Afterimage FX/Ghost Unlit");
            mat.SetColor("_GhostColor", color);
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

        private static void CreateDevScene(Material ghost, Material lower, Material upper)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            Camera cam = Camera.main;
            cam.transform.SetPositionAndRotation(new Vector3(0f, 7f, -11f), Quaternion.Euler(30f, 0f, 0f));

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(2.5f, 1f, 1.5f);

            CreateRigWithProbe("Rig A - ghost override material", new Vector3(-4f, 0f, 0f), lower, upper, ghost);
            CreateRigWithProbe("Rig B - original materials", new Vector3(4f, 0f, 0f), lower, upper, null);

            EditorSceneManager.SaveScene(scene, DevScene);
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
