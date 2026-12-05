using System;
using System.Collections.Generic;

namespace MiniSlice.Core.Framework
{
    /// <summary>
    /// 池化对象可选实现：取用时重置、归还时收尾。
    /// 比回调更适合 MonoBehaviour，因为它能直接访问自身组件。
    /// </summary>
    public interface IPoolable
    {
        void OnSpawn();
        void OnDespawn();
    }

    /// <summary>
    /// 最小可用泛型对象池（单线程）。
    ///
    /// 设计取舍：
    /// · 用 Stack 而不是 Queue —— 最近归还的最可能还在 CPU 缓存里
    /// · 超过 maxSize 不销毁，只回调 onDestroy（销毁策略交给使用方决定）
    /// · collectionCheck 只控制"是否抛异常"，活动集合始终维护，便于 CountActive 统计
    /// · 不做线程安全 —— 单线程足够，加锁会把收益吃掉
    /// </summary>
    public sealed class ObjectPool<T> where T : class
    {
        private readonly Stack<T> _inactive;
        private readonly HashSet<T> _active;
        private readonly Func<T> _createFunc;
        private readonly Action<T> _onGet;
        private readonly Action<T> _onRelease;
        private readonly Action<T> _onDestroy;
        private readonly List<T> _purgeBuffer;
        private readonly int _maxSize;
        private readonly bool _collectionCheck;

        public int CountInactive => _inactive.Count;
        public int CountActive => _active.Count;
        public int CountAll => _inactive.Count + _active.Count;

        /// <param name="createFunc">池空时的创建方式（必须返回非 null）</param>
        /// <param name="onGet">取出时的回调，用于激活 / 重置</param>
        /// <param name="onRelease">归还时的回调，用于隐藏 / 清理</param>
        /// <param name="onDestroy">真正丢弃对象时的回调（超上限、Clear）</param>
        /// <param name="defaultCapacity">Stack 初始容量</param>
        /// <param name="maxSize">池内闲置对象上限</param>
        /// <param name="collectionCheck">重复归还时是否抛异常（开发期建议开）</param>
        public ObjectPool(
            Func<T> createFunc,
            Action<T> onGet = null,
            Action<T> onRelease = null,
            Action<T> onDestroy = null,
            int defaultCapacity = 8,
            int maxSize = 256,
            bool collectionCheck = true)
        {
            if (maxSize <= 0) throw new ArgumentOutOfRangeException(nameof(maxSize), "maxSize 必须大于 0");

            _createFunc = createFunc ?? throw new ArgumentNullException(nameof(createFunc));
            _onGet = onGet;
            _onRelease = onRelease;
            _onDestroy = onDestroy;
            _maxSize = maxSize;
            _collectionCheck = collectionCheck;
            _inactive = new Stack<T>(Math.Max(1, defaultCapacity));
            _active = new HashSet<T>();
            _purgeBuffer = new List<T>();
        }

        public T Get()
        {
            T element = null;

            while (_inactive.Count > 0)
            {
                var candidate = _inactive.Pop();
                if (IsDestroyed(candidate)) continue;   // 池里的失效项直接丢掉
                element = candidate;
                break;
            }

            // 注意：必须用 ReferenceEquals，不能用 element ??= _createFunc()
            // 因为 ?? 用的是引用判空，而伪 null 会让 ?? 误判成"不为空"
            if (ReferenceEquals(element, null))
                element = _createFunc();

            if (ReferenceEquals(element, null))
                throw new InvalidOperationException($"[ObjectPool<{typeof(T).Name}>] createFunc 返回了 null");

            _active.Add(element);
            _onGet?.Invoke(element);
            (element as IPoolable)?.OnSpawn();
            return element;
        }

        private static bool IsDestroyed(T element)
        {
            // ReferenceEquals 为 false 但 == null 为 true，就是 Unity 的"已销毁但引用还在"
            return !ReferenceEquals(element, null)
                   && element is UnityEngine.Object unityObject
                   && unityObject == null;
        }

        //池中对象禁止外部销毁
        public void Release(T element)
        {
            if (ReferenceEquals(element, null)) return;   // 真 null，什么都没得做

            var wasActive = _active.Remove(element);      // ① 先清记录，无论死活

            if (IsDestroyed(element))
            {
                // 外部已经把对象 Destroy 了：记录已清，池里也不该再有它
                return;
            }

            if (!wasActive && _collectionCheck)
            {
                throw new InvalidOperationException(
                    $"[ObjectPool<{typeof(T).Name}>] 重复归还，或归还了不属于本池的对象");
            }

            (element as IPoolable)?.OnDespawn();
            _onRelease?.Invoke(element);

            if (_inactive.Count >= _maxSize)
            {
                _onDestroy?.Invoke(element);
                return;
            }

            _inactive.Push(element);
        }

        /// <summary>预热：一次性造好 count 个闲置对象，避免运行时首次创建卡顿。</summary>
        public void Prewarm(int count)
        {
            count = Math.Min(count, _maxSize);
            for (var i = _inactive.Count; i < count; i++)
            {
                var element = _createFunc();
                if (element != null) _inactive.Push(element);
            }
        }

        /// <summary>清空闲置对象并触发 onDestroy（活动对象不受影响）。</summary>
        public void Clear()
        {
            while (_inactive.Count > 0)
            {
                var element = _inactive.Pop();
                if (element != null) _onDestroy?.Invoke(element);
            }
        }
        
        /// <summary>清掉活动集合与闲置集合里已被销毁的对象，返回清理数量。</summary>
        public int Purge()
        {
            var removed = 0;

            _purgeBuffer.Clear();
            foreach (var element in _active)
                if (IsDestroyed(element)) _purgeBuffer.Add(element);

            foreach (var element in _purgeBuffer) removed += _active.Remove(element) ? 1 : 0;

            // 闲置栈不能边遍历边出栈，先弹到缓冲区
            // 关键：必须先清空，否则上面收集的「已销毁活动对象」会被一起压回池里
            _purgeBuffer.Clear();
            while (_inactive.Count > 0)
            {
                var element = _inactive.Pop();
                if (IsDestroyed(element)) removed++;
                else _purgeBuffer.Add(element);
            }
            for (var i = _purgeBuffer.Count - 1; i >= 0; i--)
                _inactive.Push(_purgeBuffer[i]);

            return removed;
        }
    }
}
