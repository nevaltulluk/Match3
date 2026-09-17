using System;
using UnityEngine;

namespace Code.Audio
{
    // What a caller names when it wants a sound. Adding one is an entry here plus a row in the bank
    // asset, so nothing that fires a cue ever holds an AudioClip reference of its own.
    public enum SoundId
    {
        None = 0,
        ButtonClick = 1,
        Swap = 2,
        Match = 3
    }

    [Serializable]
    public struct SoundEntry
    {
        public SoundId Id;

        [Tooltip("One is picked at random per play, so a sound heard dozens of times a round can vary.")]
        public AudioClip[] Clips;

        [Range(0f, 1f)]
        public float Volume;

        [Tooltip("Pitch is randomised within plus or minus this each play. A little keeps repeats from " +
                 "sounding mechanical; past ~0.15 the clip starts sounding like a different sound.")]
        [Range(0f, 0.5f)]
        public float PitchJitter;
    }

    // Keys to clips, authored. The lookup is a linear scan because the list is a handful of entries
    // long and is read once per sound, not once per frame.
    [CreateAssetMenu(menuName = "Match3/Sound Bank", fileName = "SoundBank")]
    public sealed class SoundBank : ScriptableObject
    {
        [SerializeField] private SoundEntry[] _sounds;

        // Silence is the answer for a key nobody has authored yet, and it is returned quietly: a
        // missing sound must never be louder than the ones that are there.
        public bool TryGet(SoundId id, out AudioClip clip, out float volume, out float pitch)
        {
            clip = null;
            volume = 1f;
            pitch = 1f;

            if (_sounds == null)
            {
                return false;
            }

            for (int i = 0; i < _sounds.Length; i++)
            {
                if (_sounds[i].Id != id)
                {
                    continue;
                }

                clip = PickClip(_sounds[i].Clips);

                if (clip == null)
                {
                    return false;
                }

                // A fresh inspector row starts at zero volume, which means unfinished rather than
                // deliberately silent. Reading it as full keeps a newly added sound audible.
                volume = _sounds[i].Volume > 0f ? _sounds[i].Volume : 1f;
                pitch = 1f + UnityEngine.Random.Range(-_sounds[i].PitchJitter, _sounds[i].PitchJitter);
                return true;
            }

            return false;
        }

        private static AudioClip PickClip(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0)
            {
                return null;
            }

            return clips.Length == 1 ? clips[0] : clips[UnityEngine.Random.Range(0, clips.Length)];
        }
    }
}
