using UnityEngine;
using Unity.Netcode;

public class ArcadeMusic : NetworkBehaviour
{
    [Header("Arcade Music")]
    [SerializeField] private AudioSource arcadeMusic;

    private NetworkVariable<double> musicStartTime = new NetworkVariable<double>(-1);

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            musicStartTime.Value = NetworkManager.Singleton.ServerTime.Time;
        }

        musicStartTime.OnValueChanged += SynchronizeMusic;

        PlayMusic();
    }

    private void SynchronizeMusic(double previousTime, double newTime)
    {
        PlayMusic();
    }

    private void PlayMusic()
    {
        if (musicStartTime.Value < 0 || arcadeMusic == null || arcadeMusic.clip == null)
        {
            return;
        }

        double elapsedTime = NetworkManager.Singleton.ServerTime.Time - musicStartTime.Value;

        float musicPosition = (float)(System.Math.Max(0, elapsedTime) % arcadeMusic.clip.length);

        arcadeMusic.time = musicPosition;
        arcadeMusic.Play();
    }

    public override void OnNetworkDespawn()
    {
        musicStartTime.OnValueChanged -= SynchronizeMusic;

        if (arcadeMusic != null)
        {
            arcadeMusic.Stop();
        }
    }
}