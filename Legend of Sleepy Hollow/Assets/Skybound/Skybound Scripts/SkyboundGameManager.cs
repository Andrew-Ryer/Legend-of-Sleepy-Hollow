using Unity.Netcode;
using UnityEngine;
using System;

public class SkyboundGamemanager : NetworkBehaviour
{
    public static SkyboundGamemanager Instance { get; private set; }

    [SerializeField] SpawnPoints _spawnPointsHandler;
    public NetworkVariable<bool> IsGameStarted = new NetworkVariable<bool>(false);

    // expected player count passed in from overworld, once connected clients reaches count it will start based on delay
    [SerializeField] private float startDelaySeconds = 1.5f;
    private int expectedPlayerCount = 3;
    public static event Action OnGameStarted;


    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            SkyboundTimer.OnTimerEnded += EndGame;

            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnClientConnectedCallback += HandleClientConnected;
                NetworkManager.Singleton.OnClientDisconnectCallback += HandleClientDisconnected;
            }

            CheckAllPlayersConnected();
        }
    }

    public override void OnNetworkDespawn()
    {
        if (IsServer)
        {
            SkyboundTimer.OnTimerEnded -= EndGame;
            CancelInvoke(nameof(StartGame));

            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnClientConnectedCallback -= HandleClientConnected;
                NetworkManager.Singleton.OnClientDisconnectCallback -= HandleClientDisconnected;
            }
        }
    }

    public Vector3 GetRandomSpawnPosition()
    {
        if (_spawnPointsHandler != null)
        {
            return _spawnPointsHandler.GetRandomSpawnPosition();
        }

        return Vector3.up;
    }

    // Function for properly setting the value of expectedPlayerCount
        // For now set at 2 so game will trigger start when 2 connect, need to somehow get num of palyer count from overworld before load of scene.

    // Function for calling CheckAllPlayersConnected when a client joins
    private void HandleClientConnected(ulong clientId)
    {
        if (!IsServer) return;
        CheckAllPlayersConnected();
    }

    // Incase of leave?
    private void HandleClientDisconnected(ulong clientId)
    {
        if (!IsServer || IsGameStarted.Value) return;

        if (NetworkManager.Singleton != null &&
            NetworkManager.Singleton.ConnectedClientsIds.Count < expectedPlayerCount)
        {
            CancelInvoke(nameof(StartGame));
        }
    }


    private void CheckAllPlayersConnected()
    {
        if (!IsServer || IsGameStarted.Value || expectedPlayerCount <= 0) return;
        if (NetworkManager.Singleton == null) return;

        int connectedCount = NetworkManager.Singleton.ConnectedClientsIds.Count;
        if (connectedCount >= expectedPlayerCount)
        {
            CancelInvoke(nameof(StartGame));
            Invoke(nameof(StartGame), startDelaySeconds);
        }
    }

    public void StartGame()
    {
        if (IsServer)
        {
            IsGameStarted.Value = true;
            OnGameStarted?.Invoke();
            Debug.Log("Game Started! Players can now move.");

            if (SkyboundTimer.Instance != null)
            {
                SkyboundTimer.Instance.StartRaceServer();
            }
            else
            {
                Debug.LogWarning("SkyboundTimer instance not found!");
            }
        }
    }

    public void EndGame(int condition)
    {
        if (!IsServer) return;

        IsGameStarted.Value = false;

        if (condition == 0)
        {
            Debug.Log("All Players Finished");
        }
        else
        {
            Debug.Log("Time Ran Out");
        }

    }
}