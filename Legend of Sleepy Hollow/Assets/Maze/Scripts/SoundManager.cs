using UnityEngine;

public sealed class SoundManager : MonoBehaviour
{
    public static SoundManager Instance { get; private set; }

    [Header("Audio Clips")]
    [SerializeField]
    AudioClip _backgroundMusic;

    [SerializeField]
    AudioClip _wallRevealSound;

    [SerializeField]
    AudioClip _cornerReachedSound;

    [SerializeField]
    AudioClip _winnerSound;

    [Header("Volume")]
    [SerializeField, Range(0f, 1f)]
    float _musicVolume = 0.4f;

    [SerializeField, Range(0f, 1f)]
    float _soundEffectVolume = 0.7f;

    AudioSource _musicSource;
    AudioSource _soundEffectSource;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        _musicSource = gameObject.AddComponent<AudioSource>();
        _musicSource.playOnAwake = false;
        _musicSource.loop = true;
        _musicSource.spatialBlend = 0f;
        _musicSource.volume = _musicVolume;

        _soundEffectSource = gameObject.AddComponent<AudioSource>();
        _soundEffectSource.playOnAwake = false;
        _soundEffectSource.spatialBlend = 0f;
        _soundEffectSource.volume = _soundEffectVolume;
    }

    void Start() => StartBackgroundMusic();

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public void StartBackgroundMusic()
    {
        if (_backgroundMusic == null)
        {
            Debug.LogWarning("Maze background music is not assigned.", this);
            return;
        }

        if (_musicSource.isPlaying && _musicSource.clip == _backgroundMusic)
            return;

        _musicSource.clip = _backgroundMusic;
        _musicSource.Play();
    }

    public void StopBackgroundMusic() => _musicSource.Stop();

    public static void PlayWallReveal() => Instance?.PlayOneShot(Instance._wallRevealSound, 0.75f);

    public static void PlayCornerReached() =>
        Instance?.PlayOneShot(Instance._cornerReachedSound, 1.5f);

    public static void PlayWinner() => Instance?.PlayOneShot(Instance._winnerSound);

    void PlayOneShot(AudioClip clip, float volumeScale = 1f)
    {
        if (clip == null)
        {
            Debug.LogWarning("A Maze sound effect is not assigned.", this);
            return;
        }

        _soundEffectSource.PlayOneShot(clip, volumeScale);
    }
}
