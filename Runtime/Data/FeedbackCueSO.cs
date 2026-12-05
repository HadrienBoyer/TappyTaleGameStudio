using UnityEngine;

namespace TappyTale.GameEditor.Data
{
    [Icon("Packages/com.tappytale.gamestudio/Editor/Studio/Icons/FeedbackCueSO.png")]
    [CreateAssetMenu(menuName = "Tappy Tale/Game Editor/Feedback/Feedback Cue")]
    public sealed class FeedbackCueSO : ScriptableObject
    {
        public AudioCueSO audioCue;
        public ParticleSystem particlePrefab;
        public bool overrideParticleColor;
        public Color particleColor = Color.white;
        public bool punchTargetScale = true;
        [Min(0f)] public float punchStrength = 0.22f;
        [Min(0.02f)] public float punchDuration = 0.18f;
        [Min(0f)] public float cameraShakeIntensity;
    }
}
