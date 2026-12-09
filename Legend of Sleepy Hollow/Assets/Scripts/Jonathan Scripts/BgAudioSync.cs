using UnityEngine;
using Unity.Netcode;
using Unity.Mathematics;
using System.Collections;

//Alyssa contribution
public class BgAudioSync : NetworkBehaviour
{
    [SerializeField] AudioSource _audioSource;
    private NetworkVariable<double> _audioTime = new NetworkVariable<double>(-1.0, 
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);
    private bool audioStarted;
    private Coroutine syncCoroutine;

    public override void OnNetworkSpawn()
    {
        _audioTime.OnValueChanged += OnAudioTimeChanged;

        Debug.Log(_audioTime.Value);
        
        if (IsServer && _audioTime.Value < 0.0)
        {
            _audioTime.Value = NetworkManager.ServerTime.Time;
        }
            

        if(_audioTime.Value >= 0.0)
            RequestSync(_audioTime.Value);
    }

    public override void OnNetworkDespawn()
    {
        _audioTime.OnValueChanged -= OnAudioTimeChanged;
        audioStarted = false;
    }

    // public void StartAudio()
    // {
    //     if (!IsServer) return;

    //     _audioTime.Value = NetworkManager.ServerTime.Time;
    // }

    void OnAudioTimeChanged(double prevValue, double newValue)
    {
        if (newValue < 0) return;
        
        Debug.Log("request");
        RequestSync(newValue);
    }

    
    // [Rpc(SendTo.ClientsAndHost)]

    void SyncAudioRpc(double startTime)
    {
        if (audioStarted) return;
        
        Debug.Log("sync");
        double passedTime = NetworkManager.ServerTime.Time - startTime;
        passedTime %= _audioSource.clip.length;

        _audioSource.time = (float)passedTime;
        _audioSource.Play();

        audioStarted = true;
    }

    private IEnumerator SyncWhenLoaded(double startTime)
    {
        Debug.Log("wait");
        if (_audioSource.clip.loadState == AudioDataLoadState.Unloaded)
        {
            Debug.Log("load data");
            _audioSource.clip.LoadAudioData();
        }
        
        while (_audioSource.clip.loadState == AudioDataLoadState.Loading)
        {
            Debug.Log("loading");
            yield return null;
        }

        Debug.Log("play");
        SyncAudioRpc(startTime);
            

        // if (_audioSource.clip.loadState == AudioDataLoadState.Loaded)
        // {
        //     Debug.Log("play");
        //     SyncAudioRpc(startTime);
        // }
            
        
        syncCoroutine = null;
    }

    private void RequestSync(double startTime)
    {
        if (audioStarted || syncCoroutine != null)
            return;

        Debug.Log("coroutine");
        syncCoroutine = StartCoroutine(SyncWhenLoaded(startTime));
    }


}
