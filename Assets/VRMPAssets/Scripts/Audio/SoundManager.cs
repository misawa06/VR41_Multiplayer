using UnityEngine;

namespace XRMultiplayer
{
    /// <summary>シーンをまたいでBGM、効果音、音量をまとめて管理します。</summary>
    public class SoundManager : MonoBehaviour
    {
        const string MasterVolumeKey = "SoundManager.MasterVolume";
        const string BgmVolumeKey = "SoundManager.BgmVolume";
        const string SfxVolumeKey = "SoundManager.SfxVolume";

        static SoundManager instance;

        [SerializeField] SoundLibrary soundLibrary;
        [SerializeField, Range(0f, 1f)] float masterVolume = 1f;
        [SerializeField, Range(0f, 1f)] float bgmVolume = 1f;
        [SerializeField, Range(0f, 1f)] float sfxVolume = 1f;

        AudioSource bgmSource;
        AudioSource sfxSource;

        public static SoundManager Instance => instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetInstance()
        {
            instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void CreateAtStartup()
        {
            if (instance != null)
                return;

            SoundManager existingManager = FindAnyObjectByType<SoundManager>();
            if (existingManager != null)
            {
                instance = existingManager;
                return;
            }

            GameObject managerObject = new GameObject("Sound Manager");
            managerObject.AddComponent<SoundManager>();
        }

        void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }

            instance = this;
            DontDestroyOnLoad(gameObject);

            if (soundLibrary == null)
                soundLibrary = Resources.Load<SoundLibrary>("SoundLibrary");

            masterVolume = PlayerPrefs.GetFloat(MasterVolumeKey, masterVolume);
            bgmVolume = PlayerPrefs.GetFloat(BgmVolumeKey, bgmVolume);
            sfxVolume = PlayerPrefs.GetFloat(SfxVolumeKey, sfxVolume);

            bgmSource = gameObject.AddComponent<AudioSource>();
            bgmSource.playOnAwake = false;
            bgmSource.loop = true;
            bgmSource.spatialBlend = 0f;

            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            sfxSource.loop = false;
            sfxSource.spatialBlend = 0f;

            ApplyVolumes();
        }

        /// <summary>登録済みの効果音を再生します。</summary>
        public static void PlaySfx(SoundEffect effect, float volumeScale = 1f)
        {
            if (instance == null || instance.soundLibrary == null || instance.sfxSource == null)
                return;

            AudioClip clip = instance.soundLibrary.GetClip(effect);
            if (clip != null)
                instance.sfxSource.PlayOneShot(clip, Mathf.Max(0f, volumeScale));
        }

        /// <summary>指定したクリップをBGMとして再生します。</summary>
        public static void PlayBgm(AudioClip clip, bool loop = true)
        {
            if (instance == null || instance.bgmSource == null || clip == null)
                return;

            if (instance.bgmSource.clip == clip && instance.bgmSource.isPlaying)
                return;

            instance.bgmSource.Stop();
            instance.bgmSource.clip = clip;
            instance.bgmSource.loop = loop;
            instance.bgmSource.Play();
        }

        /// <summary>登録済みのメインBGMをループ再生します。</summary>
        public static void PlayMainBgm()
        {
            if (instance != null && instance.soundLibrary != null)
                PlayBgm(instance.soundLibrary.MainBgm);
        }

        /// <summary>再生中のBGMを停止します。</summary>
        public static void StopBgm()
        {
            if (instance != null && instance.bgmSource != null)
                instance.bgmSource.Stop();
        }

        public static void SetMasterVolume(float volume)
        {
            if (instance != null)
                SetVolume(ref instance.masterVolume, MasterVolumeKey, volume);
        }

        public static void SetBgmVolume(float volume)
        {
            if (instance != null)
                SetVolume(ref instance.bgmVolume, BgmVolumeKey, volume);
        }

        public static void SetSfxVolume(float volume)
        {
            if (instance != null)
                SetVolume(ref instance.sfxVolume, SfxVolumeKey, volume);
        }

        static void SetVolume(ref float target, string preferenceKey, float volume)
        {
            if (instance == null)
                return;

            target = Mathf.Clamp01(volume);
            PlayerPrefs.SetFloat(preferenceKey, target);
            instance.ApplyVolumes();
        }

        void ApplyVolumes()
        {
            if (bgmSource != null)
                bgmSource.volume = masterVolume * bgmVolume;
            if (sfxSource != null)
                sfxSource.volume = masterVolume * sfxVolume;
        }

        void OnDestroy()
        {
            if (instance == this)
                instance = null;
        }
    }
}
