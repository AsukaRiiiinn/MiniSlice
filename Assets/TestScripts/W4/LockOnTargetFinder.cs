using MiniSlice.TestScripts.W2;
using UnityEngine;

namespace MiniSlice.TestScripts.W4
{
    /// <summary>
    /// M1 · 锁定目标查找：在相机前方的扇形内按距离 + 角度选目标，Tab 切换锁定。
    ///
    /// 流程：按 Tab → 在候选里选「最接近视线中心」的那个 → CurrentTarget
    /// 解除：再按 Tab / 目标丢失 / 超出解锁距离（比锁定距离宽 1.2 倍，防抖）
    ///
    /// 注意：这里用了 Physics.OverlapSphere（会分配数组）。它在**按 Tab 时**才调用，
    /// 不在每帧热路径上，因此可以接受；若要每帧刷新，应该改成 NonAlloc。
    /// </summary>
    public sealed class LockOnTargetFinder : MonoBehaviour
    {
        [Header("依赖")]
        [SerializeField] private InputReader _input;
        [SerializeField] private Transform _cameraTransform;
        [Tooltip("目标所在层（建议单独一个 Target 层）")]
        [SerializeField] private LayerMask _targetMask = ~0;

        [Header("筛选条件")]
        [SerializeField] private float _maxDistance = 15f;
        [Tooltip("视野全角（度）：只在这个扇形内找目标")]
        [SerializeField] private float _maxAngle = 90f;
        [Tooltip("目标身上的注视高度（相机瞄准这个点）")]
        [SerializeField] private float _lookHeight = 1.2f;
        [Tooltip("解锁距离倍数：超过 _maxDistance × 这个值才解锁，避免边缘抖动")]
        [SerializeField] private float _unlockDistanceScale = 1.2f;

        /// <summary>当前锁定目标，null = 未锁定。</summary>
        public Transform CurrentTarget { get; private set; }

        /// <summary>相机瞄准的高度偏移。</summary>
        public float LookHeight => _lookHeight;

        public bool IsLocked => CurrentTarget != null;

        private void Awake()
        {
            if (_input == null) _input = FindAnyObjectByType<InputReader>();
            if (_cameraTransform == null && Camera.main != null) _cameraTransform = Camera.main.transform;
        }

        private void OnEnable()
        {
            if (_input != null) _input.LockOnPressed += ToggleLock;
        }

        private void OnDisable()
        {
            if (_input != null) _input.LockOnPressed -= ToggleLock;
        }

        private void Update()
        {
            if (CurrentTarget == null) return;

            float distance = Vector3.Distance(transform.position, CurrentTarget.position);
            if (distance > _maxDistance * _unlockDistanceScale)
            {
                Debug.Log("[LockOn] 目标超出范围，自动解除", this);
                CurrentTarget = null;
            }
        }

        /// <summary>Tab：未锁定则找一个，已锁定则解除。</summary>
        public void ToggleLock()
        {
            if (IsLocked)
            {
                Unlock();
                return;
            }

            Transform best = FindBestTarget();
            if (best == null)
            {
                Debug.Log($"[LockOn] 视野 {_maxAngle}° / {_maxDistance}m 内没有目标", this);
                return;
            }

            CurrentTarget = best;
            Debug.Log($"[LockOn] 锁定 {best.name}", this);
        }

        public void Unlock()
        {
            if (CurrentTarget == null) return;

            Debug.Log($"[LockOn] 解除锁定 {CurrentTarget.name}", this);
            CurrentTarget = null;
        }

        private Transform FindBestTarget()
        {
            Vector3 origin = transform.position;
            Vector3 viewDirection = _cameraTransform != null ? _cameraTransform.forward : transform.forward;

            float cosHalf = Mathf.Cos(_maxAngle * 0.5f * Mathf.Deg2Rad);
            Collider[] candidates = Physics.OverlapSphere(
                origin, _maxDistance, _targetMask, QueryTriggerInteraction.Ignore);

            Transform best = null;
            float bestDot = cosHalf;

            for (int i = 0; i < candidates.Length; i++)
            {
                Collider candidate = candidates[i];
                if (candidate == null) continue;

                Transform t = candidate.transform;
                if (t == transform || t.IsChildOf(transform)) continue;

                Vector3 to = t.position - origin;
                float distance = to.magnitude;
                if (distance < 0.0001f || distance > _maxDistance) continue;

                // 扇形判定：和 MathLab 的视野判定是同一个思路
                float dot = Vector3.Dot(viewDirection, to / distance);
                if (dot < bestDot) continue;

                bestDot = dot;
                best = t;
            }

            return best;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.6f, 0f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, _maxDistance);

            if (CurrentTarget != null)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawLine(transform.position, CurrentTarget.position + Vector3.up * _lookHeight);
            }
        }
    }
}
