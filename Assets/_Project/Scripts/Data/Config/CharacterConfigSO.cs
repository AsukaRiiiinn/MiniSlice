using UnityEngine;

namespace MiniSlice.Data
{
    /// <summary>
    /// 角色移动参数表（W3-D6 产出）。
    /// 放在 Data 程序集里：配置属于数据层，不该混进 TestScripts。
    /// 创建方式：Project → Create → MiniSlice → Character Config。
    /// </summary>
    [CreateAssetMenu(fileName = "CharacterConfig", menuName = "MiniSlice/Character Config")]
    public sealed class CharacterConfigSO : ScriptableObject
    {
        [Header("移动")]
        public float walkSpeed = 3f;
        public float sprintSpeed = 6f;
        public float turnSpeed = 720f;

        [Header("重力")]
        public float gravity = -20f;
        public float groundedStick = -2f;
    }
}
