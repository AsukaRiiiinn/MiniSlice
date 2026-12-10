using MiniSlice.Core.Framework;
using TMPro;
using UnityEngine;

namespace MiniSlice.Gameplay.Combat
{
    /// <summary>
    /// 伤害数字：对象池 + 手工维护生命周期，运行时零托管分配。
    ///
    /// 设计要点：
    /// · 不用 Instantiate/Destroy，全部走 ObjectPool
    /// · 不用协程或 Invoke 管生命周期 —— 协程启动一次就有分配
    /// · 用 Time.time 时间戳判断存活，避免每帧递减一个 float 数组
    /// · 用 swap-remove 移除过期槽位，O(1) 且不产生迭代器
    /// · TMP 用 SetText("{0}", value)，内部走 char 缓冲，不生成中间字符串
    ///
    /// 挂载：场景常驻对象上；_prefab 指向一个 World Space 的 TMP_Text。
    /// </summary>
    public sealed class DamageNumberSystem : MonoBehaviour
    {
        [Header("资源")]
        [SerializeField] private TMP_Text _prefab;
        [Tooltip("池对象与活动数字的父节点，留空则用自身")]
        [SerializeField] private Transform _root;

        [Header("池")]
        [SerializeField] private int _prewarm = 32;
        [Tooltip("同时存在的数字上限，超过时回收最早的一个")]
        [SerializeField] private int _capacity = 64;

        [Header("表现")]
        [SerializeField] private float _lifetime = 0.8f;
        [SerializeField] private float _riseDistance = 0.8f;
        [Tooltip("水平随机散布半径，避免数字完全重叠")]
        [SerializeField] private float _spreadRadius = 0.15f;
        [SerializeField] private bool _faceCamera = true;
        [SerializeField] private Camera _camera;

        private ObjectPool<TMP_Text> _pool;

        private TMP_Text[] _slots;
        private Vector3[] _origins;
        private float[] _birth;
        private int _count;

        public int ActiveCount => _count;
        public int PoolCount => _pool == null ? 0 : _pool.CountAll;

        private void Awake()
        {
            if (_capacity <= 0) _capacity = 1;
            if (_prewarm > _capacity) _prewarm = _capacity;

            if (_camera == null) _camera = Camera.main;
            if (_root == null) _root = transform;

            _slots = new TMP_Text[_capacity];
            _origins = new Vector3[_capacity];
            _birth = new float[_capacity];

            _pool = new ObjectPool<TMP_Text>(
                createFunc: CreateInstance,
                onGet: OnGet,
                onRelease: OnRelease,
                onDestroy: DestroyInstance,
                defaultCapacity: _prewarm,
                maxSize: _capacity,
                collectionCheck: true);

            _pool.Prewarm(_prewarm);
        }

        private void OnDestroy()
        {
            _pool?.Clear();
        }

        /// <summary>在世界坐标处弹出伤害数字。</summary>
        public void Spawn(int damage, Vector3 worldPosition)
        {
            if (_prefab == null)
            {
                Debug.LogError("[DamageNumberSystem] 未设置 _prefab", this);
                return;
            }

            // 满了就回收最早的，保证永远不扩容（扩容 = 运行时分配）
            if (_count >= _capacity) RecycleAt(0);

            TMP_Text text = _pool.Get();
            text.SetText("{0}", (float)damage);   // 零分配：不要用 text.text = "..." 
            text.alpha = 1f;

            Vector3 origin = worldPosition;
            if (_spreadRadius > 0f)
            {
                origin.x += Random.Range(-_spreadRadius, _spreadRadius);
                origin.z += Random.Range(-_spreadRadius, _spreadRadius);
            }

            text.transform.position = origin;

            _slots[_count] = text;
            _origins[_count] = origin;
            _birth[_count] = Time.time;
            _count++;
        }

        private void Update()
        {
            if (_count == 0) return;

            float now = Time.time;
            Quaternion cameraRotation = _faceCamera && _camera != null
                ? _camera.transform.rotation
                : Quaternion.identity;

            int i = 0;
            while (i < _count)
            {
                float life = (now - _birth[i]) / _lifetime;
                if (life >= 1f)
                {
                    RecycleAt(i);   // 注意：不要 i++，swap 后当前位置已经是新元素
                    continue;
                }

                TMP_Text text = _slots[i];
                Transform tf = text.transform;

                // 缓出上升
                float ease = 1f - (1f - life) * (1f - life);
                Vector3 position = _origins[i];
                position.y += _riseDistance * ease;
                tf.position = position;

                if (_faceCamera) tf.rotation = cameraRotation;

                // 后 30% 淡出
                text.alpha = life < 0.7f ? 1f : 1f - (life - 0.7f) / 0.3f;

                i++;
            }
        }

        /// <summary>回收第 index 个槽位（swap-remove，O(1)）。</summary>
        private void RecycleAt(int index)
        {
            TMP_Text text = _slots[index];
            if (text != null) _pool.Release(text);

            int last = _count - 1;
            _slots[index] = _slots[last];
            _origins[index] = _origins[last];
            _birth[index] = _birth[last];

            _slots[last] = null;
            _count--;
        }

        private TMP_Text CreateInstance()
        {
            TMP_Text instance = Instantiate(_prefab, _root);
            instance.gameObject.SetActive(false);
            return instance;
        }

        private static void OnGet(TMP_Text text)
        {
            text.gameObject.SetActive(true);
        }

        private static void OnRelease(TMP_Text text)
        {
            text.gameObject.SetActive(false);
            text.alpha = 1f;
        }

        private static void DestroyInstance(TMP_Text text)
        {
            if (text != null) Destroy(text.gameObject);
        }
    }
}
