using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>Shared camera helpers for billboards and camera-relative input.</summary>
    public static class CameraFacing
    {
        private static Camera _cached;

        public static Camera Main
        {
            get
            {
                if (_cached == null || !_cached.isActiveAndEnabled) _cached = Camera.main;
                return _cached;
            }
        }

        /// <summary>Rotates <paramref name="t"/> so it is parallel to the camera's image plane.</summary>
        public static void Billboard(Transform t)
        {
            var cam = Main;
            if (cam != null) t.rotation = cam.transform.rotation;
        }

        /// <summary>Camera right / forward projected onto the ground plane.</summary>
        public static void GroundAxes(out Vector3 right, out Vector3 forward)
        {
            var cam = Main;
            if (cam == null)
            {
                right = Vector3.right;
                forward = Vector3.forward;
                return;
            }
            forward = cam.transform.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 1e-6f ? forward.normalized : Vector3.forward;
            right = new Vector3(forward.z, 0f, -forward.x);
        }
    }
}
