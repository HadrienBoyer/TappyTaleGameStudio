using System;
using UnityEngine;

namespace TappyTale.GameEditor.Data
{
    [Icon("Packages/com.tappytale.gamestudio/Editor/Studio/Icons/AudioEventChannel.png")]
    [CreateAssetMenu(menuName = "Tappy Tale/Game Editor/Audio/Audio Event Channel")]
    public sealed class AudioEventChannel : ScriptableObject
    {
        public event Action<AudioCueSO, Vector3> CueRequested;
        public event Action<AudioClip, Vector3, float> ClipRequested;

        public void Play(AudioCueSO cue, Vector3 position)
        {
            if (cue == null) return;
            CueRequested?.Invoke(cue, position);
        }

        public void PlayClip(AudioClip clip, Vector3 position, float volume = 1f)
        {
            if (clip == null) return;
            ClipRequested?.Invoke(clip, position, volume);
        }
    }
}
