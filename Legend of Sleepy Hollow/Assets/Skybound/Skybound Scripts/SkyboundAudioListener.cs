using Unity.Netcode;
using UnityEngine;

public class SkyboundAudioListener : NetworkBehaviour
{
    [SerializeField] private AudioListener _audioListener;

    public override void OnNetworkSpawn()
    {
        if (_audioListener != null)
        {
            _audioListener.enabled = IsOwner;
        }
    }

    public override void OnNetworkDespawn()
    {
        if (_audioListener != null)
        {
            _audioListener.enabled = false;
        }
    }
}