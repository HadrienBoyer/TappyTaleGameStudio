using System;
using System.Globalization;
using UnityEngine;

namespace TappyTale.GameEditor.Data
{
    [Icon("Packages/com.tappytale.gamestudio/Editor/Studio/Icons/FeedbackEventChannel.png")]
    [CreateAssetMenu(menuName = "Tappy Tale/Game Editor/Feedback/Feedback Event Channel")]
    public sealed class FeedbackEventChannel : ScriptableObject
    {
        public event Action<FeedbackCueSO, Vector3, Transform> Requested;
        public event Action<float> CameraShakeRequested;
        public event Action<string, Vector3, Transform, Color> FloatingTextRequested;

        public void SpawnNumber(int amount, Transform target, bool showPositiveSign = false, Color? color = null)
        {
            string format = showPositiveSign ? "+0;-0;0" : "0";
            SpawnWords(amount.ToString(format, CultureInfo.InvariantCulture), target, color);
        }

        public void SpawnWords(string text, Transform target, Color? color = null)
        {
            if (target != null) FloatingTextRequested?.Invoke(text, target.position, target, color ?? Color.white);
        }

        public void SpawnWords(string text, Vector3 position, Color? color = null)
        {
            FloatingTextRequested?.Invoke(text, position, null, color ?? Color.white);
        }

        public void Play(FeedbackCueSO cue, Vector3 position, Transform target = null)
        {
            if (cue == null) return;
            Requested?.Invoke(cue, position, target);
            if (cue.cameraShakeIntensity > 0f)
            {
                CameraShakeRequested?.Invoke(cue.cameraShakeIntensity);
            }
        }

        public void RequestCameraShake(float intensity)
        {
            if (intensity <= 0f) return;
            CameraShakeRequested?.Invoke(intensity);
        }
    }
}
