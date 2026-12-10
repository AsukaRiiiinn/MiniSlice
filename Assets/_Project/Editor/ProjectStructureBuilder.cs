using System.IO;
using UnityEditor;
using UnityEngine;

namespace MiniSlice.EditorTools
{
    /// <summary>
    /// 一键初始化工程骨架：目录结构 + 程序集定义（asmdef）。
    /// 菜单：Tools/MiniSlice
    /// 可重复执行，已存在的内容会跳过。
    /// </summary>
    public static class ProjectStructureBuilder
    {
        private const string Root = "Assets/_Project";
        private const string KeepFileName = ".gitkeep";

        // ────────────────────────────── 目录清单 ──────────────────────────────
        private static readonly string[] Folders =
        {
            // 代码
            Root + "/Scripts/Core/Framework",
            Root + "/Scripts/Core/Utils",
            Root + "/Scripts/Core/Extensions",
            Root + "/Scripts/Data/Config",
            Root + "/Scripts/Data/Runtime",
            Root + "/Scripts/Gameplay/Character",
            Root + "/Scripts/Gameplay/Combat",
            Root + "/Scripts/Gameplay/Enemy",
            Root + "/Scripts/Gameplay/Camera",
            Root + "/Scripts/UI/Framework",
            Root + "/Scripts/UI/Views",
            Root + "/Scripts/App",
            Root + "/Scripts/HotUpdate",
            Root + "/Editor/Tools",
            // 资源
            Root + "/Art/Characters",
            Root + "/Art/Environment",
            Root + "/Art/VFX",
            Root + "/Art/UI/Sprites",
            Root + "/Art/UI/Atlas",
            Root + "/Art/UI/Fonts",
            Root + "/Art/Shared",
            Root + "/Audio/Music",
            Root + "/Audio/SFX",
            Root + "/Scenes",
            Root + "/Config",
            Root + "/Settings",
            Root + "/Resources",
            // 第三方（Assets 根级，不放进 _Project）
            "Assets/ThirdParty",
            "Assets/Plugins",
            // 工程文档（Assets 之外）
            "Docs",
            "Tools"
        };

        // ────────────────────────────── 程序集定义 ──────────────────────────────
        private sealed class AsmDefInfo
        {
            public string Dir;
            public string Name;
            public string[] Refs;
            public bool EditorOnly;
            public bool AutoReferenced;

            public string FullPath => Dir + "/" + Name + ".asmdef";
        }

        /// <summary>依赖方向：App → Gameplay/UI → Data → Core，禁止反向。</summary>
        private static readonly AsmDefInfo[] Assemblies =
        {
            new AsmDefInfo
            {
                Dir = Root + "/Scripts/Core",
                Name = "MiniSlice.Core",
                Refs = new string[0],
                AutoReferenced = false
            },
            new AsmDefInfo
            {
                Dir = Root + "/Scripts/Data",
                Name = "MiniSlice.Data",
                Refs = new[] { "MiniSlice.Core" },
                AutoReferenced = false
            },
            new AsmDefInfo
            {
                Dir = Root + "/Scripts/Gameplay",
                Name = "MiniSlice.Gameplay",
                Refs = new[] { "MiniSlice.Core", "MiniSlice.Data" },
                AutoReferenced = false
            },
            new AsmDefInfo
            {
                Dir = Root + "/Scripts/UI",
                Name = "MiniSlice.UI",
                Refs = new[] { "MiniSlice.Core", "MiniSlice.Data" },
                AutoReferenced = false
            },
            new AsmDefInfo
            {
                Dir = Root + "/Scripts/App",
                Name = "MiniSlice.App",
                Refs = new[] { "MiniSlice.Core", "MiniSlice.Data", "MiniSlice.Gameplay", "MiniSlice.UI" },
                AutoReferenced = false
            },
            new AsmDefInfo
            {
                Dir = Root + "/Editor",
                Name = "MiniSlice.Editor",
                Refs = new[] { "MiniSlice.Core", "MiniSlice.Data", "MiniSlice.Gameplay", "MiniSlice.UI" },
                EditorOnly = true,
                AutoReferenced = true
            }
        };

        // ────────────────────────────── 菜单入口 ──────────────────────────────
        [MenuItem("Tools/MiniSlice/一键初始化（目录 + 程序集）", priority = 1)]
        public static void InitializeAll()
        {
            CreateFolders();
            CreateAssemblies();
            AssetDatabase.Refresh();
            Debug.Log("[MiniSlice] 初始化完成：目录 + 程序集定义已就绪。");
        }

        [MenuItem("Tools/MiniSlice/① 仅创建目录", priority = 20)]
        public static void CreateFolders()
        {
            int created = 0;
            foreach (string folder in Folders)
            {
                if (Directory.Exists(folder)) continue;

                Directory.CreateDirectory(folder);
                created++;

                // 空目录 git 不收录，放一个 .gitkeep 占位（Unity 会忽略点开头的文件）
                string keep = folder + "/" + KeepFileName;
                if (!File.Exists(keep)) File.WriteAllText(keep, string.Empty);
            }

            AssetDatabase.Refresh();
            Debug.Log($"[MiniSlice] 创建目录 {created} 个。");
        }

        [MenuItem("Tools/MiniSlice/② 仅创建程序集定义", priority = 21)]
        public static void CreateAssemblies()
        {
            int created = 0;
            foreach (AsmDefInfo info in Assemblies)
            {
                string path = info.FullPath;
                if (File.Exists(path))
                {
                    Debug.Log($"[MiniSlice] 已存在，跳过：{path}");
                    continue;
                }

                Directory.CreateDirectory(info.Dir);
                File.WriteAllText(path, BuildJson(info));
                AssetDatabase.ImportAsset(path);
                created++;
            }

            AssetDatabase.Refresh();
            Debug.Log($"[MiniSlice] 创建程序集定义 {created} 个。首次创建会触发一次编译，属正常现象。");
        }

        [MenuItem("Tools/MiniSlice/清理 .gitkeep 占位文件", priority = 60)]
        public static void CleanKeepFiles()
        {
            if (!EditorUtility.DisplayDialog("清理占位文件",
                    $"将删除 Assets 下所有 {KeepFileName} 文件，确定吗？", "删除", "取消"))
                return;

            string[] files = Directory.GetFiles("Assets", KeepFileName, SearchOption.AllDirectories);
            foreach (string file in files) File.Delete(file);

            AssetDatabase.Refresh();
            Debug.Log($"[MiniSlice] 清理占位文件 {files.Length} 个。");
        }

        // ────────────────────────────── 内部实现 ──────────────────────────────
        private static string BuildJson(AsmDefInfo info)
        {
            string refs = info.Refs == null || info.Refs.Length == 0
                ? string.Empty
                : "\"" + string.Join("\", \"", info.Refs) + "\"";
            string platforms = info.EditorOnly ? "[\"Editor\"]" : "[]";

            return
                "{\n" +
                "    \"name\": \"" + info.Name + "\",\n" +
                "    \"rootNamespace\": \"" + info.Name + "\",\n" +
                "    \"references\": [" + refs + "],\n" +
                "    \"includePlatforms\": " + platforms + ",\n" +
                "    \"excludePlatforms\": [],\n" +
                "    \"allowUnsafeCode\": false,\n" +
                "    \"overrideReferences\": false,\n" +
                "    \"precompiledReferences\": [],\n" +
                "    \"autoReferenced\": " + (info.AutoReferenced ? "true" : "false") + ",\n" +
                "    \"defineConstraints\": [],\n" +
                "    \"versionDefines\": [],\n" +
                "    \"noEngineReferences\": false\n" +
                "}\n";
        }
    }
}
