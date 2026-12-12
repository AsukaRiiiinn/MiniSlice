using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace MiniSlice.TestScripts
{
    /// <summary>
    /// 实验总控面板：把场景里所有带 [ContextMenu] 的方法自动收集成一个按钮列表。
    ///
    /// 目的：把散落的实验脚本收成「一套技术验证工具」，而不是 8 个互不相干的练习。
    ///
    /// 用法：
    ///   1. 新建一个空场景，命名 LabScene
    ///   2. 把各个实验组件（OrderLab / AsyncLab / LoadingLab / SimpleLoadLab / AudioFetch* / DamageNumberSystem ...）挂到任意对象上
    ///   3. 再挂一个 LabHub（本脚本）
    ///   4. Play，左上角会出现按组件分组的按钮
    ///
    /// 注意：这是开发工具，IMGUI 和反射都有分配，不要照搬到业务代码里。
    /// </summary>
    public sealed class LabHub : MonoBehaviour
    {
        private sealed class Entry
        {
            public string Group;
            public string Label;
            public MonoBehaviour Target;
            public MethodInfo Method;
        }

        [Tooltip("面板宽度")]
        [SerializeField] private float _width = 360f;
        [Tooltip("按组件分组时，是否跳过没有 [ContextMenu] 的组件")]
        [SerializeField] private bool _onlyWithMenus = true;

        private readonly List<Entry> _entries = new List<Entry>();
        private readonly Dictionary<string, List<Entry>> _groups = new Dictionary<string, List<Entry>>();
        private readonly List<string> _groupOrder = new List<string>();

        private Vector2 _scroll;
        private string _lastResult = "";
        private int _skipCount;

        private void Start()
        {
            Reload();
        }

        [ContextMenu("刷新按钮列表")]
        public void Reload()
        {
            _entries.Clear();
            _groups.Clear();
            _groupOrder.Clear();
            _skipCount = 0;

            // Unity 6：用不带 FindObjectsSortMode 的重载（带 sortMode 的已标记过时）
            MonoBehaviour[] all = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include);

            foreach (MonoBehaviour behaviour in all)
            {
                if (behaviour == null || ReferenceEquals(behaviour, this)) continue;

                int before = _entries.Count;

                MethodInfo[] methods = behaviour.GetType().GetMethods(
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

                foreach (MethodInfo method in methods)
                {
                    if (method.GetParameters().Length > 0) continue;

                    ContextMenu attribute = method.GetCustomAttribute<ContextMenu>();
                    if (attribute == null) continue;

                    _entries.Add(new Entry
                    {
                        Group = behaviour.GetType().Name,
                        Label = string.IsNullOrWhiteSpace(attribute.menuItem) ? method.Name : attribute.menuItem,
                        Target = behaviour,
                        Method = method
                    });
                }

                if (_entries.Count == before && _onlyWithMenus) _skipCount++;
            }

            // 按组件名分组并排序，保证每次打开顺序一致
            foreach (Entry entry in _entries)
            {
                if (!_groups.TryGetValue(entry.Group, out List<Entry> list))
                {
                    list = new List<Entry>();
                    _groups.Add(entry.Group, list);
                    _groupOrder.Add(entry.Group);
                }
                list.Add(entry);
            }

            _groupOrder.Sort(StringComparer.Ordinal);
            foreach (string group in _groupOrder)
            {
                _groups[group].Sort((a, b) => string.CompareOrdinal(a.Label, b.Label));
            }

            _lastResult = $"已收集 {_entries.Count} 个方法，{_groupOrder.Count} 个组件";
            Debug.Log($"[LabHub] {_lastResult}");
        }

        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(10f, 10f, _width, Screen.height - 20f), GUI.skin.box);
            GUILayout.Label($"<b>Lab Hub</b>  {_entries.Count} 个方法 / {_groupOrder.Count} 个组件", new GUIStyle(GUI.skin.label) { richText = true });

            if (GUILayout.Button("刷新"))
            {
                Reload();
            }

            _scroll = GUILayout.BeginScrollView(_scroll);

            foreach (string group in _groupOrder)
            {
                GUILayout.Space(4f);
                GUILayout.Label($"<b>{group}</b>", new GUIStyle(GUI.skin.label) { richText = true });

                foreach (Entry entry in _groups[group])
                {
                    if (GUILayout.Button(entry.Label))
                    {
                        Invoke(entry);
                    }
                }
            }

            GUILayout.EndScrollView();

            if (!string.IsNullOrEmpty(_lastResult))
            {
                GUILayout.Label(_lastResult, new GUIStyle(GUI.skin.label) { wordWrap = true });
            }

            GUILayout.EndArea();
        }

        private void Invoke(Entry entry)
        {
            try
            {
                entry.Method.Invoke(entry.Target, null);
                _lastResult = $"▶ {entry.Group}.{entry.Label}";
            }
            catch (TargetInvocationException ex)
            {
                Exception inner = ex.InnerException ?? ex;
                _lastResult = $"✖ {entry.Group}.{entry.Label} 抛异常：{inner.GetType().Name}";
                Debug.LogException(inner, entry.Target);
            }
            catch (Exception ex)
            {
                _lastResult = $"✖ {entry.Group}.{entry.Label} 调用失败：{ex.GetType().Name}";
                Debug.LogException(ex, entry.Target);
            }
        }
    }
}
