using UnityEngine;
using UnityEngine.Audio;

namespace TappyTale.GameEditor.Data
{
    [Icon("Packages/com.tappytale.gamestudio/Editor/Studio/Icons/AudioCueSO.png")]
    [CreateAssetMenu(menuName = "Tappy Tale/Game Editor/Audio/Audio Cue")]
    public sealed class AudioCueSO : ScriptableObject
    {
        public AudioClip[] clips;
        public Vector2 volumeRange = new Vector2(0.85f, 1f);
        public Vector2 pitchRange = new Vector2(0.95f, 1.05f);
        [Range(0f, 1f)] public float spatialBlend = 0.25f;
        public AudioMixerGroup mixerGroup;

        public AudioClip PickClip()
        {
            if (clips == null || clips.Length == 0) return null;
            if (clips.Length == 1) return clips[0];
            int index = Random.Range(0, clips.Length);
            return clips[index];
        }

        public float SampleVolume()
        {
            return Random.Range(Mathf.Min(volumeRange.x, volumeRange.y), Mathf.Max(volumeRange.x, volumeRange.y));
        }

        public float SamplePitch()
        {
            return Random.Range(Mathf.Min(pitchRange.x, pitchRange.y), Mathf.Max(pitchRange.x, pitchRange.y));
        }
    }
}
