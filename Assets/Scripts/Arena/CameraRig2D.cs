using UnityEngine;
using Ashbound.Core;

namespace Ashbound.Arena
{
    /// <summary>
    /// Камера 2D с плавным следованием за героем, ограничением по границам арены и эффектом тряски.
    /// </summary>
    public class CameraRig2D : MonoBehaviour
    {
        public static CameraRig2D Instance { get; private set; }

        public Transform target;
        public float smoothSpeed = 10f;
        public Vector2 bounds = new Vector2(6.5f, 8.2f);
        public bool infiniteWorld = true;

        private float shakeTime = 0f;
        private float shakeMag = 0f;

        void Awake()
        {
            Instance = this;
        }

        public static void Shake(float duration, float magnitude)
        {
            if (!GameSettings.ScreenShake) return;
            if (Instance != null)
            {
                Instance.shakeTime = Mathf.Max(Instance.shakeTime, duration);
                Instance.shakeMag = Mathf.Max(Instance.shakeMag, magnitude);
            }
        }

        public void SnapShift(Vector3 delta)
        {
            transform.position += delta;
        }

        void LateUpdate()
        {
            if (target == null) return;
            float x = infiniteWorld ? target.position.x : Mathf.Clamp(target.position.x, -bounds.x, bounds.x);
            float y = infiniteWorld ? target.position.y : Mathf.Clamp(target.position.y, -bounds.y, bounds.y);
            Vector3 desired = new Vector3(x, y, -10f);
            Vector3 pos = Vector3.Lerp(transform.position, desired, Mathf.Clamp01(smoothSpeed * Time.unscaledDeltaTime));

            if (shakeTime > 0f)
            {
                shakeTime -= Time.unscaledDeltaTime;
                pos += (Vector3)(Random.insideUnitCircle * shakeMag);
            }
            transform.position = pos;
        }
    }
}
