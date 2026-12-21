using System.Collections.Generic;
using System.IO;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace MiniSlice.TestScripts.W3
{
    /// <summary>
    /// W3-D5 补做实验：**故意复现** AssetBundle 的两个坑。
    ///
    ///   ① 正常流程（先依赖后主包）→ 红色立方体
    ///   ② 依赖丢失（不加载 shared）→ 材质为空，立方体变品红
    ///   ③ Unload(true) 后变紫 → 材质被销毁，实例还在
    ///
    /// 用法：
    ///   1. 菜单 Tools → MiniSlice → 生成踩坑资源并打包（自动创建 M_PitfallRed + P_PitfallCube 并打成两个包）
    ///   2. Play，右键组件依次点 ①②③，看 Scene 里的立方体颜色
    /// </summary>
    public sealed class AssetBundlePitfallLab : MonoBehaviour
    {
        private const string OutputDirName = "AssetBundles";
        private const string SharedBundleName = "pitfall_shared";
        private const string PrefabBundleName = "pitfall_prefab";
        private const string MaterialPath = "Assets/_Project/Art/Pitfall/M_PitfallRed.mat";
        private const string PrefabPath = "Assets/_Project/Art/Pitfall/P_PitfallCube.prefab";

        [SerializeField] private string _outputDir = OutputDirName;

        private readonly List<GameObject> _instances = new List<GameObject>();
        private AssetBundle _sharedBundle;
        private AssetBundle _prefabBundle;
        private AssetBundle _manifestBundle;

        private string OutputPath => Path.GetFullPath(Path.Combine(Application.dataPath, "..", _outputDir));

        // ───────────────────── 三个演示 ─────────────────────

        [ContextMenu("① 正常流程（先依赖后主包）")]
        public void RunNormal() => Run(loadShared: true, unloadShared: false, x: -2f);

        [ContextMenu("② 依赖丢失（不加载 shared）")]
        public void RunMissingDependency() => Run(loadShared: false, unloadShared: false, x: 0f);

        [ContextMenu("③ Unload(true) 导致变紫")]
        public void RunUnloadTrue() => Run(loadShared: true, unloadShared: true, x: 2f);

        [ContextMenu("清理所有实例和包")]
        public void Cleanup()
        {
            for (int i = 0; i < _instances.Count; i++)
            {
                if (_instances[i] != null) Destroy(_instances[i]);
            }
            _instances.Clear();

            if (_sharedBundle != null) { _sharedBundle.Unload(true); _sharedBundle = null; }
            if (_prefabBundle != null) { _prefabBundle.Unload(true); _prefabBundle = null; }
            if (_manifestBundle != null) { _manifestBundle.Unload(true); _manifestBundle = null; }
        }

        private void Run(bool loadShared, bool unloadShared, float x)
        {
            Cleanup();

            string dir = OutputPath;
            string prefabFile = Path.Combine(dir, PrefabBundleName);

            if (!File.Exists(prefabFile))
            {
                Debug.LogError($"[Pitfall] 找不到包：{prefabFile}。先执行 Tools → MiniSlice → 生成踩坑资源并打包", this);
                return;
            }

            if (loadShared)
            {
                _sharedBundle = AssetBundle.LoadFromFile(Path.Combine(dir, SharedBundleName));
                if (_sharedBundle == null)
                {
                    Debug.LogError("[Pitfall] shared 包加载失败", this);
                    return;
                }
            }

            _prefabBundle = AssetBundle.LoadFromFile(prefabFile);
            if (_prefabBundle == null)
            {
                Debug.LogError("[Pitfall] prefab 包加载失败", this);
                return;
            }

            string[] deps = GetDependencies(dir);
            Debug.Log($"[Pitfall] {PrefabBundleName} 的依赖：{(deps.Length == 0 ? "（无）" : string.Join(", ", deps))}", this);

            if (!loadShared && deps.Length > 0)
                Debug.Log("[Pitfall] 你故意没加载依赖 —— 看立方体的材质是不是空的", this);

            GameObject prefab = _prefabBundle.LoadAsset<GameObject>("P_PitfallCube");
            if (prefab == null)
            {
                Debug.LogError("[Pitfall] 包内找不到 P_PitfallCube", this);
                return;
            }

            GameObject go = Instantiate(prefab, new Vector3(x, 0f, 0f), Quaternion.identity);
            _instances.Add(go);

            Renderer renderer = go.GetComponent<Renderer>();
            Debug.Log($"[Pitfall] 实例材质 = " +
                      $"{(renderer != null && renderer.sharedMaterial != null ? renderer.sharedMaterial.name : "<null>（会变品红）")}", this);

            if (unloadShared && _sharedBundle != null)
            {
                _sharedBundle.Unload(true);
                _sharedBundle = null;
                Debug.Log("[Pitfall] 已 Unload(true) shared —— 材质资源被销毁，实例应该变紫；" +
                          "此时实例本身还活着（这就是坑）", this);
            }
        }

        // ───────────────────── 依赖查询（走 AssetBundleManifest） ─────────────────────

        private string[] GetDependencies(string dir)
        {
            // 依赖信息在「平台名」那个 manifest 包里，不在 AssetBundle 实例上
            string manifestPath = Path.Combine(dir, GetPlatformName());
            if (!File.Exists(manifestPath))
            {
                Debug.LogWarning($"[Pitfall] 找不到 manifest：{manifestPath}（先重新打包）", this);
                return new string[0];
            }

            _manifestBundle = AssetBundle.LoadFromFile(manifestPath);
            if (_manifestBundle == null) return new string[0];

            AssetBundleManifest manifest = _manifestBundle.LoadAsset<AssetBundleManifest>("AssetBundleManifest");
            if (manifest == null) return new string[0];

            return manifest.GetAllDependencies(PrefabBundleName);
        }

        private static string GetPlatformName()
        {
#if UNITY_EDITOR
            return UnityEditor.EditorUserBuildSettings.activeBuildTarget.ToString();
#else
            if (Application.platform == RuntimePlatform.Android) return "Android";
            if (Application.platform == RuntimePlatform.IPhonePlayer) return "iOS";
            return "StandaloneWindows64";
#endif
        }

        // ───────────────────── 编辑器：生成资源 + 打包 ─────────────────────

#if UNITY_EDITOR
        [MenuItem("Tools/MiniSlice/生成踩坑资源并打包")]
        public static void BuildPitfallBundles()
        {
            EnsureFolder(MaterialPath);
            EnsureFolder(PrefabPath);

            // 1) 材质
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null)
            {
                Debug.LogError("[Pitfall] 找不到可用 shader");
                return;
            }

            if (File.Exists(MaterialPath)) AssetDatabase.DeleteAsset(MaterialPath);
            Material material = new Material(shader);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.red);
            if (material.HasProperty("_Color")) material.SetColor("_Color", Color.red);
            AssetDatabase.CreateAsset(material, MaterialPath);

            // 2) 立方体 prefab，引用上面的材质
            if (File.Exists(PrefabPath)) AssetDatabase.DeleteAsset(PrefabPath);
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.GetComponent<Renderer>().sharedMaterial = material;
            PrefabUtility.SaveAsPrefabAsset(cube, PrefabPath);
            Object.DestroyImmediate(cube);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // 3) 打成两个包：shared 与 prefab —— prefab 会依赖 shared
            string outputDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", OutputDirName));
            if (!Directory.Exists(outputDir)) Directory.CreateDirectory(outputDir);

            AssetBundleBuild[] builds =
            {
                new AssetBundleBuild
                {
                    assetBundleName = SharedBundleName,
                    assetNames = new string[] { MaterialPath }
                },
                new AssetBundleBuild
                {
                    assetBundleName = PrefabBundleName,
                    assetNames = new string[] { PrefabPath }
                }
            };

            AssetBundleManifest manifest = BuildPipeline.BuildAssetBundles(
                outputDir, builds, BuildAssetBundleOptions.None, EditorUserBuildSettings.activeBuildTarget);

            if (manifest == null)
            {
                Debug.LogError("[Pitfall] 打包失败");
                return;
            }

            string[] deps = manifest.GetAllDependencies(PrefabBundleName);
            Debug.Log($"[Pitfall] 打包完成。{PrefabBundleName} 的依赖 = " +
                      $"{(deps.Length == 0 ? "（无）" : string.Join(", ", deps))}", null);
        }

        private static void EnsureFolder(string assetFilePath)
        {
            string folder = Path.GetDirectoryName(assetFilePath);
            if (folder != null && !Directory.Exists(folder)) Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
        }
#endif
    }
}
