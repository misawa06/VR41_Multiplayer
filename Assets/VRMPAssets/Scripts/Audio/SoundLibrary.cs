using UnityEngine;

namespace XRMultiplayer
{
    /// <summary>サウンドマネージャーで使用する効果音をまとめます。</summary>
    [CreateAssetMenu(fileName = "SoundLibrary", menuName = "Audio/Sound Library")]
    public class SoundLibrary : ScriptableObject
    {
        [SerializeField] AudioClip mainBgm;
        [SerializeField] AudioClip[] effectClips = new AudioClip[7];

        public AudioClip MainBgm => mainBgm;

        public AudioClip GetClip(SoundEffect effect)
        {
            int index = (int)effect;
            return effectClips != null && index >= 0 && index < effectClips.Length
                ? effectClips[index]
                : null;
        }
    }
}
