    using System.Collections.Generic;
    using TMPro;
    using UnityEngine;

    /// <summary>
    /// A 版本（对照组）：不用对象池。每次命中 Instantiate 一个，到期 Destroy。
    ///
    /// 表现与 DamageNumberSystem 完全一致（上升 + 淡出），
    /// 唯一的差别是对象的创建与销毁方式 —— 这样 A/B 的 GC 数据才有可比性。
    ///
    /// 注意：Entry 用 struct 而不是 class，
    /// 是为了避免给 A 组额外加一个"每次 Spawn 都 new 一个包装对象"的分配，
    /// 否则量出来的差距会混入与对象池无关的成本。
    /// </summary>
    public sealed class DamageNumberNullPool : MonoBehaviour
    {
        [Header("资源")]
        [SerializeField] private TMP_Text _prefab;
        [Tooltip("生成数字的父节点，留空则用自身")]
        [SerializeField] private Transform _root;

        [Header("表现（与池化版保持一致）")]
        [SerializeField] private float _lifetime = 0.8f;
        [SerializeField] private float _riseDistance = 0.8f;
        [SerializeField] private float _spreadRadius = 0.15f;
        [SerializeField] private bool _faceCamera = true;
        [SerializeField] private Camera _camera;

        private struct Entry
        {
            public TMP_Text Text;
            public Vector3 Origin;
            public float Birth;
        }

        private readonly List<Entry> _live = new List<Entry>(64);

        public int ActiveCount => _live.Count;

        private void Awake()
        {
            if (_camera == null) _camera = Camera.main;
            if (_root == null) _root = transform;
        }

        private void OnDestroy()
        {
            // 退出播放时清掉残留，避免编辑器里留下满场景的数字
            for (int i = 0; i < _live.Count; i++)
            {
                if (_live[i].Text != null) Destroy(_live[i].Text.gameObject);
            }
            _live.Clear();
        }

        /// <summary>在世界坐标处弹出伤害数字（不走池，每次新建）。</summary>
        public void Spawn(int damage, Vector3 worldPosition)
        {
            if (_prefab == null)
            {
                Debug.LogError("[DamageNumberNullPool] 未设置 _prefab", this);
                return;
            }

            // ① 每次都是真正的实例化：这是 A 组最主要的开销来源
            TMP_Text text = Instantiate(_prefab, _root);

            text.SetText("{0}", (float)damage);
            text.alpha = 1f;

            Vector3 origin = worldPosition;
            if (_spreadRadius > 0f)
            {
                origin.x += Random.Range(-_spreadRadius, _spreadRadius);
                origin.z += Random.Range(-_spreadRadius, _spreadRadius);
            }

            text.transform.position = origin;

            _live.Add(new Entry
            {
                Text = text,
                Origin = origin,
                Birth = Time.time
            });
        }

        private void Update()
        {
            if (_live.Count == 0) return;

            float now = Time.time;
            Quaternion cameraRotation = _faceCamera && _camera != null
                ? _camera.transform.rotation
                : Quaternion.identity;

            // 倒序遍历：RemoveAt 不会打乱未访问的元素
            for (int i = _live.Count - 1; i >= 0; i--)
            {
                Entry entry = _live[i];
                float life = (now - entry.Birth) / _lifetime;

                if (life >= 1f)
                {
                    // ② 到期就销毁：A 组的第二大开销来源
                    if (entry.Text != null) Destroy(entry.Text.gameObject);
                    _live.RemoveAt(i);
                    continue;
                }

                TMP_Text text = entry.Text;
                if (text == null)
                {
                    // 对象被场景卸载之类的操作销毁了，直接扔掉记录
                    _live.RemoveAt(i);
                    continue;
                }

                Transform tf = text.transform;

                float ease = 1f - (1f - life) * (1f - life);
                Vector3 position = entry.Origin;
                position.y += _riseDistance * ease;
                tf.position = position;

                if (_faceCamera) tf.rotation = cameraRotation;

                text.alpha = life < 0.7f ? 1f : 1f - (life - 0.7f) / 0.3f;
            }
        }
    }
