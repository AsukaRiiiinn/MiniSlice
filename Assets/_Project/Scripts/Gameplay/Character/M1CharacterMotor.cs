using MiniSlice.Data;
using MiniSlice.TestScripts.W2;
using UnityEngine;

namespace MiniSlice.TestScripts.W4
{
    /// <summary>
    /// M1 · 角色移动（走 / 跑 / 跳 + 加减速 + SphereCast 地面检测 + 斜面贴合）。
    ///
    /// 相对 W2 的 SimpleCharacterMotor 多了四样（也是 M1 的验收点）：
    ///   1. 加减速：SmoothDamp 过渡到目标速度（不再是瞬间到 6m/s）
    ///   2. 跳跃：Jumped 事件 → 竖直初速度 = sqrt(2 * |g| * 高度)
    ///   3. SphereCast 地面检测：比 controller.isGrounded 稳，能拿到地面法线
    ///   4. 斜面贴合：地面上的水平速度投影到斜面，避免上坡时浮空/下坡时打滑
    ///
    /// 锁定时会自动面向锁定目标（可选）。
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class M1CharacterMotor : MonoBehaviour
    {
        [Header("依赖")]
        [SerializeField] private InputReader _input;
        [SerializeField] private Transform _cameraTransform;
        [Tooltip("可选：锁定目标时角色面向它")]
        [SerializeField] private LockOnTargetFinder _lockOn;
        [Tooltip("可选：填了就用 ScriptableObject 覆盖下面的数值")]
        [SerializeField] private CharacterConfigSO _config;

        [Header("移动")]
        [SerializeField] private float _walkSpeed = 3f;
        [SerializeField] private float _sprintSpeed = 6f;
        [Tooltip("加减速的平滑时间（SmoothDamp）")]
        [SerializeField] private float _accelSmoothTime = 0.08f;
        [Tooltip("空中控制系数 0~1，越小越难在空中改方向")]
        [SerializeField] private float _airControl = 0.3f;
        [SerializeField] private float _turnSpeed = 720f;

        [Header("重力")]
        [SerializeField] private float _gravity = -20f;
        [Tooltip("贴地时保留的一点下压，避免斜坡浮空")]
        [SerializeField] private float _groundedStick = -2f;
        [SerializeField] private float _terminalVelocity = -30f;
        [SerializeField] private float _jumpHeight = 1.2f;

        [Header("地面检测")]
        [Tooltip("建议只勾地面层，别把角色自己算进去")]
        [SerializeField] private LayerMask _groundMask = ~0;
        [SerializeField] private float _groundProbeDistance = 0.15f;

        public bool IsGrounded { get; private set; }
        public Vector3 HorizontalVelocity => _horizontalVelocity;
        public float VerticalVelocity => _verticalVelocity;

        private CharacterController _controller;
        private Vector3 _horizontalVelocity;
        private Vector3 _horizontalDamp;
        private float _verticalVelocity;
        private Vector3 _groundNormal = Vector3.up;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();

            if (_input == null) _input = FindAnyObjectByType<InputReader>();
            if (_cameraTransform == null && Camera.main != null) _cameraTransform = Camera.main.transform;
            if (_config != null) ApplyConfig(_config);
        }

        private void OnEnable()
        {
            if (_input != null) _input.Jumped += OnJump;
        }

        private void OnDisable()
        {
            if (_input != null) _input.Jumped -= OnJump;
        }

        private void Update()
        {
            if (_input == null) return;

            UpdateGrounded();
            UpdateHorizontal();
            UpdateVertical();
            MoveAndRotate();
        }

        // ───────────────────── 地面检测 ─────────────────────

        private void UpdateGrounded()
        {
            float radius = _controller.radius * 0.9f;
            // 从胶囊下半球的球心往下扫
            Vector3 origin = transform.position + _controller.center +
                             Vector3.down * (_controller.height * 0.5f - _controller.radius);
            float maxDistance = _groundProbeDistance + _controller.skinWidth;

            bool hitGround = Physics.SphereCast(origin, radius, Vector3.down, out RaycastHit hit,
                maxDistance, _groundMask, QueryTriggerInteraction.Ignore);

            IsGrounded = hitGround || _controller.isGrounded;
            _groundNormal = hitGround ? hit.normal : Vector3.up;
        }

        // ───────────────────── 水平速度（含加减速） ─────────────────────

        private void UpdateHorizontal()
        {
            Vector3 direction = ReadCameraRelativeDirection();
            float targetSpeed = _input.Sprint ? _sprintSpeed : _walkSpeed;
            Vector3 desiredVelocity = direction * targetSpeed;

            // 空中把 smoothTime 拉长（相当于减少控制），实现"空中只能微调"
            float smoothTime = _accelSmoothTime / Mathf.Max(0.01f, IsGrounded ? 1f : _airControl);
            smoothTime = Mathf.Max(0.0001f, smoothTime);

            _horizontalVelocity = Vector3.SmoothDamp(
                _horizontalVelocity, desiredVelocity, ref _horizontalDamp, smoothTime,
                Mathf.Infinity, Time.deltaTime);
        }

        private Vector3 ReadCameraRelativeDirection()
        {
            Vector2 move = _input.Move;
            if (move.sqrMagnitude < 0.0001f) return Vector3.zero;

            Vector3 forward = _cameraTransform != null ? _cameraTransform.forward : Vector3.forward;
            Vector3 right = _cameraTransform != null ? _cameraTransform.right : Vector3.right;
            forward.y = 0f;
            right.y = 0f;
            forward.Normalize();
            right.Normalize();

            Vector3 direction = forward * move.y + right * move.x;
            if (direction.sqrMagnitude > 1f) direction.Normalize();
            return direction;
        }

        // ───────────────────── 重力与跳跃 ─────────────────────

        private void UpdateVertical()
        {
            if (IsGrounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = _groundedStick;
                return;
            }

            _verticalVelocity += _gravity * Time.deltaTime;
            if (_verticalVelocity < _terminalVelocity) _verticalVelocity = _terminalVelocity;
        }

        private void OnJump()
        {
            if (!IsGrounded) return;

            // v = sqrt(2 * g * h)：由重力求跳跃初速度
            _verticalVelocity = Mathf.Sqrt(-2f * _gravity * _jumpHeight);
            IsGrounded = false;
        }

        // ───────────────────── 位移与朝向 ─────────────────────

        private void MoveAndRotate()
        {
            Vector3 moveVelocity = _horizontalVelocity;

            // 斜面贴合：水平速度投影到地面平面（去掉法线方向的分量）
            if (IsGrounded)
                moveVelocity = Vector3.ProjectOnPlane(_horizontalVelocity, _groundNormal);

            moveVelocity.y += _verticalVelocity;
            _controller.Move(moveVelocity * Time.deltaTime);

            LookAtSomething();
        }

        private void LookAtSomething()
        {
            Vector3 lookDirection;

            if (_lockOn != null && _lockOn.CurrentTarget != null)
            {
                lookDirection = _lockOn.CurrentTarget.position - transform.position;
            }
            else
            {
                lookDirection = _horizontalVelocity;
            }

            lookDirection.y = 0f;
            if (lookDirection.sqrMagnitude < 0.0001f) return;

            Quaternion wanted = Quaternion.LookRotation(lookDirection, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(
                transform.rotation, wanted, _turnSpeed * Time.deltaTime);
        }

        /// <summary>用 ScriptableObject 覆盖数值（W3 的 SO 参数表）。</summary>
        public void ApplyConfig(CharacterConfigSO config)
        {
            if (config == null) return;

            _walkSpeed = config.walkSpeed;
            _sprintSpeed = config.sprintSpeed;
            _turnSpeed = config.turnSpeed;
            _gravity = config.gravity;
            _groundedStick = config.groundedStick;

            Debug.Log($"[M1Motor] 应用配置 {config.name}：走 {_walkSpeed} / 跑 {_sprintSpeed} / 转 {_turnSpeed}", this);
        }

        private void OnDrawGizmosSelected()
        {
            CharacterController controller = GetComponent<CharacterController>();
            if (controller == null) return;

            float radius = controller.radius * 0.9f;
            Vector3 origin = transform.position + controller.center +
                             Vector3.down * (controller.height * 0.5f - controller.radius);

            Gizmos.color = IsGrounded ? Color.green : Color.red;
            Gizmos.DrawWireSphere(origin, radius);
            Gizmos.DrawLine(origin, origin + Vector3.down * (_groundProbeDistance + controller.skinWidth));
        }
    }
}
