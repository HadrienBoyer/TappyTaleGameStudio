using UnityEngine;

namespace TappyTale.Runtime
{
    /// <summary>
    /// Zero-allocation squash-and-stretch punch feedback and optional idle bob/spin for pickables.
    /// </summary>
    public sealed class TransformPunch : MonoBehaviour
    {
        [SerializeField] private bool enableIdleBob;
        [SerializeField] private float bobAmplitude = 0.14f;
        [SerializeField] private float bobFrequency = 2.4f;
        [SerializeField] private float spinDegreesPerSecond = 55f;

        private Vector3 baseScale;
        private Vector3 baseLocalPosition;
        private bool capturedBase;

        private float punchTimer;
        private float punchDuration;
        private float punchStrength;
        private bool isPunching;
        private float phaseOffset;

        private void Awake()
        {
            CaptureBase();
            phaseOffset = Random.Range(0f, Mathf.PI * 2f);
        }

        public void CaptureBase()
        {
            baseScale = transform.localScale;
            baseLocalPosition = transform.localPosition;
            capturedBase = true;
        }

        public void ConfigureIdleBob(bool enabled, float amplitude = 0.14f, float frequency = 2.4f, float spinSpeed = 55f)
        {
            if (!capturedBase) CaptureBase();
            enableIdleBob = enabled;
            bobAmplitude = amplitude;
            bobFrequency = frequency;
            spinDegreesPerSecond = spinSpeed;
        }

        public void TriggerPunch(float strength = 0.25f, float duration = 0.18f)
        {
            if (!capturedBase) CaptureBase();
            punchStrength = Mathf.Max(0f, strength);
            punchDuration = Mathf.Max(0.02f, duration);
            punchTimer = 0f;
            isPunching = true;
        }

        private void Update()
        {
            if (isPunching)
            {
                punchTimer += Time.deltaTime;
                float t = Mathf.Clamp01(punchTimer / punchDuration);
                float damp = Mathf.Sin(t * Mathf.PI) * (1f - t * 0.35f);
                float xz = 1f + punchStrength * damp;
                float y = 1f - punchStrength * 0.55f * damp;
                transform.localScale = new Vector3(baseScale.x * xz, baseScale.y * y, baseScale.z * xz);

                if (t >= 1f)
                {
                    transform.localScale = baseScale;
                    isPunching = false;
                }
            }

            if (enableIdleBob)
            {
                float yOffset = Mathf.Sin(Time.time * bobFrequency + phaseOffset) * bobAmplitude;
                transform.localPosition = new Vector3(baseLocalPosition.x, baseLocalPosition.y + yOffset, baseLocalPosition.z);
                if (spinDegreesPerSecond > 0.01f)
                {
                    transform.Rotate(0f, spinDegreesPerSecond * Time.deltaTime, 0f, Space.Self);
                }
            }
        }
    }
}
