using MiniSlice.TestScripts.W4;
using UnityEngine;

namespace MiniSlice.TestScripts.W2
{
    /// <summary>
    /// M0 · 最简第三人称跟随相机。
    ///
    /// 做到五件事（就是 M0 的验收项）：
    ///   1. 轨道跟随：Yaw / Pitch 由视角输入驱动
    ///   2. Pitch 夹紧：不翻过头顶、不钻地
    ///   3. 平滑：位置用 SmoothDamp
    ///   4. 碰撞回退：SphereCast 挡墙 → 立刻拉近；离开 → 平滑恢复
    ///   5. 写在 LateUpdate：避免用角色上一帧的位置算相机
    ///
    /// M1 增加：锁定目标（_lockOn 有目标时，Yaw/Pitch 自动朝向目标，鼠标不再改视角）。
    /// </summary>
    public sealed class SimpleThirdPersonCamera : MonoBehaviour
    {
        [Header("目标")]
        [Tooltip("要跟随的角色（通常是角色的根节点）")]
        [SerializeField] private Transform _target;
        [Tooltip("留空会自动找场景里的 InputReader")]
        [SerializeField] private InputReader _input;
        [Tooltip("观察点相对角色的偏移（一般放到胸口高度）")]
        [SerializeField] private Vector3 _pivotOffset = new Vector3(0f, 1.6f, 0f);

        [Header("轨道参数")]
        [SerializeField] private float _distance = 4f;
        [Tooltip("Pitch 下限（负值=俯视天花板方向）")]
        [SerializeField] private float _minPitch = -30f;
        [Tooltip("Pitch 上限（正值=俯视地面方向）")]
        [SerializeField] private float _maxPitch = 70f;
        [SerializeField] private float _sensitivity = 0.15f;
        [Tooltip("平滑时间，越大越沉")]
        [SerializeField] private float _smoothTime = 0.08f;

        [Header("碰撞")]
        [SerializeField] private LayerMask _collisionMask = ~0;
        [SerializeField] private float _collisionRadius = 0.25f;
        [SerializeField] private float _minDistance = 0.6f;

        [Header("锁定（M1）")]
        [Tooltip("留空则永远不锁定")]
        [SerializeField] private LockOnTargetFinder _lockOn;
        [Tooltip("锁定转向的平滑时间")]
        [SerializeField] private float _lockSmoothTime = 0.1f;

        private float _yaw;
        private float _pitch = 15f;
        private float _currentDistance;
        private float _distanceVelocity;
        private Vector3 _positionVelocity;
        private float _yawVelocity;
        private float _pitchVelocity;

        private void Awake()
        {
            if (_input == null) _input = FindAnyObjectByType<InputReader>();
            if (_target == null && _input != null) _target = _input.transform;

            _currentDistance = _distance;
        }

        private void LateUpdate()
        {
            if (_target == null) return;

            if (_lockOn != null && _lockOn.CurrentTarget != null)
                AimAtLockTarget();
            else
                ReadLookInput();

            UpdateDistance();
            ApplyTransform();
        }

        private void ReadLookInput()
        {
            if (_input == null) return;

            Vector2 look = _input.Look;
            _yaw += look.x * _sensitivity;
            _pitch -= look.y * _sensitivity;
            _pitch = Mathf.Clamp(_pitch, _minPitch, _maxPitch);
        }

        private Vector3 Pivot => _target.position + _pivotOffset;

        private Quaternion OrbitRotation => Quaternion.Euler(_pitch, _yaw, 0f);

        /// <summary>锁定：把 Yaw/Pitch 朝「看向目标」的方向平滑过去。</summary>
        private void AimAtLockTarget()
        {
            Vector3 pivot = Pivot;
            Vector3 targetPoint = _lockOn.CurrentTarget.position + Vector3.up * _lockOn.LookHeight;
            Vector3 toTarget = targetPoint - pivot;

            float horizontal = new Vector2(toTarget.x, toTarget.z).magnitude;
            if (horizontal < 0.0001f)
            {
                _pitch = Mathf.Clamp(_pitch, _minPitch, _maxPitch);
                return;
            }

            // 相机 forward = (sin(yaw)cos(pitch), -sin(pitch), cos(yaw)cos(pitch))
            float desiredYaw = Mathf.Atan2(toTarget.x, toTarget.z) * Mathf.Rad2Deg;
            float desiredPitch = Mathf.Atan2(-toTarget.y, horizontal) * Mathf.Rad2Deg;
            desiredPitch = Mathf.Clamp(desiredPitch, _minPitch, _maxPitch);

            _yaw = Mathf.SmoothDampAngle(_yaw, desiredYaw, ref _yawVelocity, _lockSmoothTime);
            _pitch = Mathf.SmoothDampAngle(_pitch, desiredPitch, ref _pitchVelocity, _lockSmoothTime);
        }

        private void UpdateDistance()
        {
            Vector3 pivot = Pivot;
            Vector3 back = OrbitRotation * Vector3.back;   // 相机在角色的后上方

            float wanted = _distance;

            // 从观察点朝相机方向打一个球形射线，挡住就把相机拉近
            if (Physics.SphereCast(pivot, _collisionRadius, back, out RaycastHit hit,
                    _distance, _collisionMask, QueryTriggerInteraction.Ignore))
            {
                wanted = Mathf.Max(_minDistance, hit.distance - 0.05f);
            }

            // 拉近：立刻（否则会穿墙）；恢复：平滑（否则会弹）
            if (wanted < _currentDistance)
            {
                _currentDistance = wanted;
            }
            else
            {
                _currentDistance = Mathf.SmoothDamp(_currentDistance, wanted, ref _distanceVelocity, _smoothTime);
            }
        }

        private void ApplyTransform()
        {
            Vector3 pivot = Pivot;
            Quaternion rotation = OrbitRotation;
            Vector3 wantedPosition = pivot + rotation * Vector3.back * _currentDistance;

            // 位置也用 SmoothDamp，避免角色急停时相机抖动
            transform.position = Vector3.SmoothDamp(transform.position, wantedPosition, ref _positionVelocity, _smoothTime);
            transform.rotation = rotation;
        }

        /// <summary>给角色移动用：相机在水平面上的朝向。</summary>
        public Vector3 GetFlatForward()
        {
            Vector3 forward = transform.forward;
            forward.y = 0f;
            return forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
        }
    }
}
