using UnityEngine;

namespace LiteGame.Battle.World.View.Presentation
{
    /// <summary>纯表现外围环绕装饰驱动：让场景外围无人机沿椭圆/圆形轨道匀速巡航并轻微上下浮动（不进 Sim、无碰撞）。</summary>
    public sealed class RooftopOrbitDecorator : MonoBehaviour
    {
        [SerializeField] private Vector3 _orbitCenter = Vector3.zero;
        [SerializeField] private float _radiusX = 46f;
        [SerializeField] private float _radiusZ = 46f;
        [SerializeField] private float _baseHeight = 12f;
        [SerializeField] private float _angularSpeedDeg = 7f;
        [SerializeField] private float _initialAngleDeg;
        [SerializeField] private float _bobAmplitude = 0.65f;
        [SerializeField] private float _bobFrequency = 0.85f;
        [SerializeField] private float _yawOffsetDeg;

        private float _angleDeg;
        private float _elapsed;

        public void Configure(Vector3 center, float radiusX, float radiusZ, float baseHeight,
            float angularSpeedDeg, float initialAngleDeg, float bobAmplitude = 0.65f,
            float bobFrequency = 0.85f, float yawOffsetDeg = 0f)
        {
            _orbitCenter = center;
            _radiusX = radiusX;
            _radiusZ = radiusZ;
            _baseHeight = baseHeight;
            _angularSpeedDeg = angularSpeedDeg;
            _initialAngleDeg = initialAngleDeg;
            _bobAmplitude = bobAmplitude;
            _bobFrequency = bobFrequency;
            _yawOffsetDeg = yawOffsetDeg;
            _angleDeg = initialAngleDeg;
            _elapsed = 0f;
            ApplyPose();
        }

        private void OnEnable()
        {
            _angleDeg = _initialAngleDeg;
            _elapsed = 0f;
            ApplyPose();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _elapsed += dt;
            _angleDeg = (_angleDeg + _angularSpeedDeg * dt) % 360f;
            ApplyPose();
        }

        private void ApplyPose()
        {
            float rad = _angleDeg * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);
            float bob = Mathf.Sin(_elapsed * _bobFrequency * Mathf.PI * 2f) * _bobAmplitude;

            Vector3 pos = new Vector3(
                _orbitCenter.x + cos * _radiusX,
                _orbitCenter.y + _baseHeight + bob,
                _orbitCenter.z + sin * _radiusZ);
            transform.position = pos;

            // 切线朝向：沿运动方向前倾略微压弯
            float dirSign = _angularSpeedDeg >= 0f ? 1f : -1f;
            Vector3 tangent = new Vector3(-sin * _radiusX * dirSign, 0f, cos * _radiusZ * dirSign);
            if (tangent.sqrMagnitude > 0.0001f)
            {
                Quaternion look = Quaternion.LookRotation(tangent.normalized, Vector3.up);
                Quaternion tilt = Quaternion.Euler(6f, _yawOffsetDeg, -8f * dirSign);
                transform.rotation = look * tilt;
            }
        }
    }
}
