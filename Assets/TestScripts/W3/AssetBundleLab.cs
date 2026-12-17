using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace MiniSlice.TestScripts.W3
{
    /// <summary>
    /// W3-D4 实验：AssetBundle 的打包 / 加载 / 依赖 / 卸载。
    ///
    /// 用法：
    ///   1. 菜单 Tools → MiniSlice → 打包测试AB（生成到项目根 AssetBundles/）
    ///   2. Play，右键组件依次点：加载 Manifest → 加载主包 → 列资源 → 看依赖 → Unload
    ///
    /// 四件事要亲眼看到：
    ///   · BuildPipeline 产出的不止 .ab 文件，还有「同名的 manifest」
    ///   · AssetBundleManifest 里能查到 GetAllDependencies(name)
    ///   · Unload(true) 会连带把 Asset 销毁（贴图变紫、模型丢失）
    ///   · Unload(false) 只卸载 bundle 容器，资源还在内存里
    /// </summary>
    public sealed class AssetBundleLab : MonoBehaviour
    {
        [Header("路径")]
        [Tooltip("相对项目根的输出目录")]
        [SerializeField] private string _outputDir = "AssetBundles";

        [Tooltip("要加载的包名（不带 .ab 后缀）")]
        [SerializeField] private string _bundleName = "characters";

        private AssetBundle _manifestBundle;
        private AssetBundleManifest _manifest;
        private AssetBundle _bundle;
        private readonly List<GameObject> _instances = new List<GameObject>();

        private string OutputPath => Path.GetFullPath(Path.Combine(Application.dataPath, "..", _outputDir));

        // ───────────────────── 运行时：加载 ─────────────────────

        [ContextMenu("1. 加载 Manifest")]
        public void LoadManifestOfPlatform()
        {
            // AssetBundleManifest 的包名是「平台名」：StandaloneWindows64 / Android / iOS ...
            string platform = GetPlatformName();
            string path = Path.Combine(OutputPath, platform);

            if (!File.Exists(path))
            {
                Debug.LogError($"[AB] 找不到 platform manifest：{path}。先执行 Tools → MiniSlice → 打包测试AB", this);
                return;
            }

            _manifestBundle = AssetBundle.LoadFromFile(path);
            if (_manifestBundle == null)
            {
                Debug.LogError($"[AB] Manifest 加载失败：{path}", this);
                return;
            }

            _manifest = _manifestBundle.LoadAsset<AssetBundleManifest>("AssetBundleManifest");
            Debug.Log($"[AB] Manifest 加载成功，平台={platform}，包含 {_manifest.GetAllAssetBundles().Length} 个包", this);

            foreach (string name in _manifest.GetAllAssetBundles())
            {
                string[] deps = _manifest.GetAllDependencies(name);
                Debug.Log($"   · {name}   依赖 [{string.Join(", ", deps)}]", this);
            }
        }

        [ContextMenu("2. 加载指定包")]
        public void LoadMainBundle()
        {
            string path = Path.Combine(OutputPath, _bundleName);

            if (!File.Exists(path))
            {
                Debug.LogError($"[AB] 找不到包：{path}（路径不对，或包名不带 .ab 后缀？）", this);
                return;
            }

            // 依赖要**先加载**，否则 LoadAsset 可能拿到空引用
            if (_manifest != null)
            {
                foreach (string dep in _manifest.GetAllDependencies(_bundleName))
                {
                    if (AssetBundle.LoadFromFile(Path.Combine(OutputPath, dep)) == null)
                        Debug.LogError($"[AB] 依赖包加载失败：{dep}", this);
                }
            }

            _bundle = AssetBundle.LoadFromFile(path);
            if (_bundle == null)
            {
                Debug.LogError($"[AB] 包加载失败：{path}", this);
                return;
            }

            Debug.Log($"[AB] 已加载 {_bundleName}，内含 {_bundle.GetAllAssetNames().Length} 个资源", this);
        }

        [ContextMenu("3. 列出包内资源")]
        public void ListAssets()
        {
            if (_bundle == null)
            {
                Debug.LogWarning("[AB] 还没有加载包", this);
                return;
            }

            string[] names = _bundle.GetAllAssetNames();
            for (int i = 0; i < names.Length; i++)
                Debug.Log($"   {i}: {names[i]}", this);
        }

        [ContextMenu("4. 打印依赖关系")]
        public void PrintDependencies()
        {
            if (_manifest == null)
            {
                Debug.LogWarning("[AB] 先加载 Manifest", this);
                return;
            }

            string[] deps = _manifest.GetAllDependencies(_bundleName);
            Debug.Log($"[AB] {_bundleName} 的直接依赖：{(deps.Length == 0 ? "（无）" : string.Join(", ", deps))}", this);
        }

        [ContextMenu("5. Instantiate 一个对象")]
        public void InstantiateOne()
        {
            if (_bundle == null)
            {
                Debug.LogWarning("[AB] 还没有加载包", this);
                return;
            }

            UnityEngine.Object[] all = _bundle.LoadAllAssets();
            GameObject prefab = null;

            for (int i = 0; i < all.Length; i++)
            {
                prefab = all[i] as GameObject;
                if (prefab != null) break;
            }

            if (prefab == null)
            {
                Debug.LogWarning("[AB] 包里没有 GameObject，无法 Instantiate（可能只打了模型/动画）", this);
                return;
            }

            GameObject go = Instantiate(prefab, Vector3.zero, Quaternion.identity);
            _instances.Add(go);
            Debug.Log($"[AB] 已实例化 {prefab.name}", this);
        }

        // ───────────────────── 运行时：卸载 ─────────────────────

        [ContextMenu("6. Unload(false)：容器卸载，资源保留")]
        public void UnloadFalse()
        {
            if (_bundle == null) return;

            _bundle.Unload(false);
            _bundle = null;
            Debug.Log("[AB] Unload(false)：bundle 容器卸载，但已 Load 出来的 Asset 仍有效", this);
        }

        [ContextMenu("7. Unload(true)：连资源一起删")]
        public void UnloadTrue()
        {
            if (_bundle == null) return;

            _bundle.Unload(true);
            _bundle = null;
            Debug.Log("[AB] Unload(true)：bundle 和它加载出的 Asset 一起销毁 —— 已实例化的对象会变紫/丢失", this);
        }

        private static string GetPlatformName()
        {
#if UNITY_EDITOR
            return EditorUserBuildSettings.activeBuildTarget.ToString();
#else
            // 真机上用平台名（StandaloneWindows64 / Android / iOS…）
            // 这里只做 lab，简化成当前平台
            return Application.platform == RuntimePlatform.Android ? "Android" : "StandaloneWindows64";
#endif
        }

        // ───────────────────── 编辑器：打包 ─────────────────────

#if UNITY_EDITOR
        [MenuItem("Tools/MiniSlice/打包测试AB")]
        public static void BuildTestBundles()
        {
            string outputDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "AssetBundles"));
            if (!Directory.Exists(outputDir)) Directory.CreateDirectory(outputDir);

            // 把两个 Mixamo 动画打成一个包。用 AssetBundleBuild 显式指定，方便看清楚在打什么
            AssetBundleBuild[] builds =
            {
                new AssetBundleBuild
                {
                    assetBundleName = "characters",
                    assetNames = new[]
                    {
                        "Assets/_Project/Art/Characters/Idle.fbx",
                        "Assets/_Project/Art/Characters/Fast Run.fbx"
                    }
                }
            };

            BuildTarget target = EditorUserBuildSettings.activeBuildTarget;
            AssetBundleManifest manifest = BuildPipeline.BuildAssetBundles(
                outputDir, builds, BuildAssetBundleOptions.None, target);

            if (manifest == null)
            {
                Debug.LogError("[AB] 打包失败，看 Console 上面的错误");
                return;
            }

            Debug.Log($"[AB] 打包完成：{outputDir}，平台={target}，" +
                      $"共 {manifest.GetAllAssetBundles().Length} 个包");
        }

        [MenuItem("Tools/MiniSlice/清空测试AB")]
        public static void ClearTestBundles()
        {
            string outputDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "AssetBundles"));
            if (!Directory.Exists(outputDir))
            {
                Debug.Log("[AB] 目录不存在，无需清理");
                return;
            }

            Directory.Delete(outputDir, true);
            Debug.Log($"[AB] 已清空 {outputDir}");
        }
#endif
    }
}
