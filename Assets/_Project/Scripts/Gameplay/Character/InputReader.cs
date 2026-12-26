using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MiniSlice.TestScripts.W2
{
    /// <summary>
    /// M0 · 输入读取层：用新的 Input System 构建 Move / Look / Jump / Sprint 四个 Action。
    ///
    /// 为什么在代码里建 Action 而不是用 .inputactions 资产：
    ///   · 资产要手点编辑器、要处理 GUID，实验阶段用代码构建最省事、最不会出错
    ///   · 生产项目通常用资产（方便改键、支持多套 scheme），W3 之后可以迁移
    ///
    /// 前置条件：Project Settings → Player → Active Input Handling = Input System Package (New)
    /// </summary>
    public sealed class InputReader : MonoBehaviour
    {
        [Header("行为")]
        [Tooltip("锁定鼠标并隐藏光标（第三人称视角需要）")]
        [SerializeField] private bool _lockCursor = true;

        /// <summary>移动输入，范围 -1~1，已做死区处理</summary>
        public Vector2 Move { get; private set; }

        /// <summary>视角输入（鼠标 delta 或右摇杆）</summary>
        public Vector2 Look { get; private set; }

        /// <summary>是否按住冲刺</summary>
        public bool Sprint { get; private set; }

        /// <summary>跳跃按下（一次性事件，不是状态）</summary>
        public event Action Jumped;

        /// <summary>锁定切换（Tab / 手柄右摇杆按下），一次性事件</summary>
        public event Action LockOnPressed;

        private InputAction _moveAction;
        private InputAction _lookAction;
        private InputAction _jumpAction;
        private InputAction _sprintAction;
        private InputAction _lockOnAction;

        private void Awake()
        {
            // ── Move：WASD 组合成 2D 向量 + 手柄左摇杆 ──
            _moveAction = new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2");
            _moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            _moveAction.AddBinding("<Gamepad>/leftStick");

            // ── Look：鼠标位移 + 手柄右摇杆 ──
            _lookAction = new InputAction("Look", InputActionType.Value, expectedControlType: "Vector2");
            _lookAction.AddBinding("<Mouse>/delta");
            _lookAction.AddBinding("<Gamepad>/rightStick");

            // ── Jump：空格 / 手柄 A ──
            _jumpAction = new InputAction("Jump", InputActionType.Button);
            _jumpAction.AddBinding("<Keyboard>/space");
            _jumpAction.AddBinding("<Gamepad>/buttonSouth");
            _jumpAction.performed += OnJumpPerformed;

            // ── Sprint：左 Shift / 手柄左摇杆按下 ──
            _sprintAction = new InputAction("Sprint", InputActionType.Button);
            _sprintAction.AddBinding("<Keyboard>/leftShift");
            _sprintAction.AddBinding("<Gamepad>/leftStickPress");

            // ── LockOn：Tab / 手柄右摇杆按下 ──
            _lockOnAction = new InputAction("LockOn", InputActionType.Button);
            _lockOnAction.AddBinding("<Keyboard>/tab");
            _lockOnAction.AddBinding("<Gamepad>/rightStickPress");
            _lockOnAction.performed += OnLockOnPerformed;
        }

        private void OnEnable()
        {
            // 生命周期：InputAction 的启停跟随组件启停。
            // 首次启用时 Awake 已经跑过；禁用后再启用时必须重新 Enable，否则输入不会恢复。
            _moveAction?.Enable();
            _lookAction?.Enable();
            _jumpAction?.Enable();
            _sprintAction?.Enable();
            _lockOnAction?.Enable();

            if (_lockCursor)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private void Update()
        {
            // 每帧读取一次，业务代码只读属性，不直接碰 InputAction
            Move = _moveAction.ReadValue<Vector2>();
            Look = _lookAction.ReadValue<Vector2>();
            Sprint = _sprintAction.IsPressed();
        }

        private void OnJumpPerformed(InputAction.CallbackContext context)
        {
            Jumped?.Invoke();
        }

        private void OnLockOnPerformed(InputAction.CallbackContext context)
        {
            LockOnPressed?.Invoke();
        }

        private void OnDisable()
        {
            _moveAction?.Disable();
            _lookAction?.Disable();
            _jumpAction?.Disable();
            _sprintAction?.Disable();
            _lockOnAction?.Disable();

            // 清掉最后一次读取的输入，避免重新启用时第一帧误用旧值
            Move = Vector2.zero;
            Look = Vector2.zero;
            Sprint = false;

            if (_lockCursor) Cursor.lockState = CursorLockMode.None;
        }

        private void OnDestroy()
        {
            // 事件订阅必须解绑，否则泄漏（W1 学的）
            if (_jumpAction != null) _jumpAction.performed -= OnJumpPerformed;
            if (_lockOnAction != null) _lockOnAction.performed -= OnLockOnPerformed;

            _moveAction?.Dispose();
            _lookAction?.Dispose();
            _jumpAction?.Dispose();
            _sprintAction?.Dispose();
            _lockOnAction?.Dispose();
        }
    }
}
