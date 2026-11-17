using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectJ.Gameplay
{
    /// <summary>Fixed-angle quarter-view follow camera with zoom (mouse wheel / two-finger pinch).</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class QuarterViewCamera : MonoBehaviour
    {
        public Transform Target;
        [Range(20f, 80f)] public float Pitch = 50f;
        public float Yaw = 45f;
        public float Distance = 16f;
        public float MinDistance = 10f;
        public float MaxDistance = 24f;
        public float FieldOfView = 30f;
        public float FollowSmoothTime = 0.12f;
        public float ZoomSpeed = 0.01f;
        public float PinchZoomSpeed = 0.03f;

        private Camera _camera;
        private Vector3 _focus, _velocity;
        private float _lastPinch = -1f;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            _camera.fieldOfView = FieldOfView;
            if (Target != null) _focus = Target.position;
        }

        public void SnapToTarget()
        {
            if (Target == null) return;
            _focus = Target.position;
            _velocity = Vector3.zero;
            Place();
        }

        private void LateUpdate()
        {
            HandleZoom();
            if (Target != null) _focus = Vector3.SmoothDamp(_focus, Target.position, ref _velocity, FollowSmoothTime);
            Place();
        }

        private void Place()
        {
            var rotation = Quaternion.Euler(Pitch, Yaw, 0f);
            transform.SetPositionAndRotation(_focus + Vector3.up * 0.8f - rotation * Vector3.forward * Distance, rotation);
        }

        private void HandleZoom()
        {
            var mouse = Mouse.current;
            if (mouse != null)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f) Distance -= scroll * ZoomSpeed * Distance;
            }

            var touch = Touchscreen.current;
            // Only pinch with touches in the central band: the joystick (left) and skill buttons (right)
            // are routinely held together and must not be read as a pinch.
            if (touch != null && touch.touches.Count >= 2 &&
                IsPinchTouch(touch.touches[0]) && IsPinchTouch(touch.touches[1]))
            {
                float d = Vector2.Distance(touch.touches[0].position.ReadValue(), touch.touches[1].position.ReadValue());
                if (_lastPinch > 0f) Distance -= (d - _lastPinch) * PinchZoomSpeed;
                _lastPinch = d;
            }
            else _lastPinch = -1f;

            Distance = Mathf.Clamp(Distance, MinDistance, MaxDistance);
        }

        private static bool IsPinchTouch(UnityEngine.InputSystem.Controls.TouchControl t)
        {
            if (!t.press.isPressed) return false;
            float x = t.startPosition.ReadValue().x / Mathf.Max(1, Screen.width);
            return x > 0.3f && x < 0.7f;
        }
    }
}
