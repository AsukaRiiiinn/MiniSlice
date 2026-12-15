using System;
using System.Collections.Generic;
using UnityEngine;

namespace MiniSlice.TestScripts.W3
{
    /// <summary>
    /// W3-D2 实验：Unity 序列化到底序列化什么。
    ///
    /// 用法：挂到场景任意对象 → Play → 在 Inspector 里逐个字段看哪些能显示、能不能改。
    /// 重点不是背结论，是**亲眼看到哪些字段"消失"了**。
    ///
    /// 三个问题：
    ///   1. 哪些字段会被序列化？（public / [SerializeField] / 属性 / static / readonly / 数组…）
    ///   2. 哪些类型不能序列化？（Dictionary / 多维数组 / 接口 / 委托）
    ///   3. [SerializeReference] 和 ISerializationCallbackReceiver 各自解决什么？
    /// </summary>
    public sealed class SerializationLab : MonoBehaviour
    {
        [Header("① 哪些字段会被序列化")]
        public int publicInt = 1;                       // 会：public 字段
        private int _privateInt = 2;                    // 不会：private 且没有 [SerializeField]
        [SerializeField] private int _serializedPrivate = 3;  // 会：加特性强制序列化
        [HideInInspector] public int hiddenPublic = 4;  // 会序列化，但 Inspector 不显示
        public int Property { get; set; } = 5;          // 不会：属性不参与序列化
        public readonly int readonlyField = 6;          // 不会：readonly 字段不序列化
        public static int staticField = 7;              // 不会：static 不序列化
        [NonSerialized] public int nonSerializedField = 8;    // 不会：显式排除

        [Header("② 这些类型不能直接序列化")]
        public Dictionary<int, string> dict = new Dictionary<int, string>();  // 不会：下面用回调包装
        public int[,] matrix = new int[2, 2];           // 不会：多维数组不支持
        public int[][] jagged = new int[2][];           // 不会：交错数组不支持
        public object anyObject;                        // 不会：object 类型
        public Action callback;                         // 不会：委托
        public List<int> list = new List<int> { 1, 2 }; // 会：List<T> 支持
        public int[] arr = new int[2];                  // 会：一维数组支持
        public SerializableDictionary<int, string> wrappedDict = new SerializableDictionary<int, string>();  // 会：用列表包装

        [Header("③ 多态：普通序列化 vs [SerializeReference]")]
        public BaseEffect plainEffect;                  // 不会保留派生类字段（新建的就是 null）
        [SerializeReference] public BaseEffect polyEffect;        // 会保留派生类
        [SerializeReference] public List<BaseEffect> polyEffects = new List<BaseEffect>();

        private void Awake()
        {
            // 代码里赋值，看 Inspector 能不能显示出来
            dict[1] = "one";
            wrappedDict[1] = "one";
            wrappedDict[2] = "two";
            polyEffect = new DamageEffect { name = "火球", amount = 10 };
            polyEffects.Add(new DamageEffect { name = "火球", amount = 10 });
            polyEffects.Add(new HealEffect { name = "治疗", amount = 5 });
        }

        [ContextMenu("打印运行时内容")]
        private void Dump()
        {
            Debug.Log($"[SerializationLab] dict.Count={dict.Count}（运行时在，但不会进 Inspector）");
            Debug.Log($"[SerializationLab] polyEffect={polyEffect?.GetType().Name ?? "null"}");
            Debug.Log($"[SerializationLab] polyEffects.Count={polyEffects.Count}，" +
                      $"类型={string.Join(",", polyEffects.ConvertAll(e => e?.GetType().Name ?? "null"))}");
        }

        // ─────────────────────────────────────────────────────────
        // 多态示例：抽象基类 + 两个派生类
        // ─────────────────────────────────────────────────────────

        [Serializable]
        public abstract class BaseEffect
        {
            public string name;
            public abstract void Apply(int amount);
        }

        [Serializable]
        public sealed class DamageEffect : BaseEffect
        {
            public int amount;
            public override void Apply(int value) { }
        }

        [Serializable]
        public sealed class HealEffect : BaseEffect
        {
            public int amount;
            public override void Apply(int value) { }
        }

        // ─────────────────────────────────────────────────────────
        // ISerializationCallbackReceiver：把 Dictionary 转成两个 List
        // ─────────────────────────────────────────────────────────

        [Serializable]
        public sealed class SerializableDictionary<TKey, TValue> : ISerializationCallbackReceiver
        {
            [SerializeField] private List<TKey> _keys = new List<TKey>();
            [SerializeField] private List<TValue> _values = new List<TValue>();

            private Dictionary<TKey, TValue> _map = new Dictionary<TKey, TValue>();

            public TValue this[TKey key]
            {
                get => _map[key];
                set => _map[key] = value;
            }

            public int Count => _map.Count;

            /// <summary>序列化之前：把运行时字典拍平成两个 List。</summary>
            public void OnBeforeSerialize()
            {
                _keys.Clear();
                _values.Clear();

                foreach (KeyValuePair<TKey, TValue> pair in _map)
                {
                    _keys.Add(pair.Key);
                    _values.Add(pair.Value);
                }
            }

            /// <summary>反序列化之后：把两个 List 还原成运行时字典。</summary>
            public void OnAfterDeserialize()
            {
                _map.Clear();
                int count = Mathf.Min(_keys.Count, _values.Count);

                for (int i = 0; i < count; i++)
                    _map[_keys[i]] = _values[i];
            }
        }
    }
}
