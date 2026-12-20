using MiniSlice.Data;
using UnityEngine;

namespace MiniSlice.TestScripts.W2
{
    /// <summary>
    /// M0 · 最小角色移动：只为验证相机跟随，不是最终的移动系统。
    ///
    /// 特点：
    ///   · 用 CharacterController（不用 Rigidbody），移动写在 Update + Time.deltaTime
    ///   · 方向相对相机（W 永远是"朝屏幕里走"）
    ///   · 带重力，能贴地
    ///
    /// W4 会重写成完整版（加速/减速、斜坡、台阶、地面检测），这里只求能跑。
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class SimpleCharacterMotor : MonoBehaviour
    {
        [Header("依赖")]
        [SerializeField] private InputReader _input;
        [Tooltip("留空则用 Camera.main")]
        [SerializeField] private Transform _cameraTransform;

        [Header("配置（ScriptableObject）")]
        [Tooltip("可选：填了就用它覆盖下面的数值")]
        [SerializeField] private CharacterConfigSO _config;

        [Header("移动")]
        [SerializeField] private float _walkSpeed = 3f;
        [SerializeField] private float _sprintSpeed = 6f;
        [Tooltip("转身速度（度/秒）")]
        [SerializeField] private float _turnSpeed = 720f;

        [Header("重力")]
        [SerializeField] private float _gravity = -20f;
        [Tooltip("贴地时保留的一点下压，避免在斜坡上浮空")]
        [SerializeField] private float _groundedStick = -2f;

        private CharacterController _controller;
        private float _verticalVelocity;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();

            if (_config != null) ApplyConfig(_config);

            if (_input == null) _input = FindAnyObjectByType<InputReader>();
            if (_cameraTransform == null && Camera.main != null) _cameraTransform = Camera.main.transform;
        }

        private void Update()
        {
            if (_input == null) return;

            Move();
            ApplyGravity();
        }

        private void Move()
        {
            Vector2 input = _input.Move;
            if (input.sqrMagnitude < 0.0001f) return;

            // 把输入转成相机空间的方向：W 永远朝屏幕里
            Vector3 forward = _cameraTransform != null ? _cameraTransform.forward : Vector3.forward;
            Vector3 right = _cameraTransform != null ? _cameraTransform.right : Vector3.right;
            forward.y = 0f;
            right.y = 0f;
            forward.Normalize();
            right.Normalize();

            Vector3 direction = forward * input.y + right * input.x;
            if (direction.sqrMagnitude > 1f) direction.Normalize();

            float speed = _input.Sprint ? _sprintSpeed : _walkSpeed;
            _controller.Move(direction * (speed * Time.deltaTime));

            // 朝移动方向转身（相机不转，角色转）
            Quaternion wantedRotation = Quaternion.LookRotation(direction, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, wantedRotation, _turnSpeed * Time.deltaTime);
        }

        private void ApplyGravity()
        {
            if (_controller.isGrounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = _groundedStick;
            }

            _verticalVelocity += _gravity * Time.deltaTime;
            _controller.Move(Vector3.up * (_verticalVelocity * Time.deltaTime));
        }

        /// <summary>用 ScriptableObject 覆盖移动参数（W3-D6 的 SO 参数表）。</summary>
        public void ApplyConfig(CharacterConfigSO config)
        {
            if (config == null) return;

            _walkSpeed = config.walkSpeed;
            _sprintSpeed = config.sprintSpeed;
            _turnSpeed = config.turnSpeed;
            _gravity = config.gravity;
            _groundedStick = config.groundedStick;

            Debug.Log($"[Motor] 应用配置 {config.name}：走 {_walkSpeed} / 跑 {_sprintSpeed} / 转 {_turnSpeed}", this);
        }
    }
}
