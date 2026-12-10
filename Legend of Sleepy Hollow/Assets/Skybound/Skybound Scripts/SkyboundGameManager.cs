using System;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

public class SkyboundGamemanager : NetworkBehaviour
{
    public static SkyboundGamemanager Instance { get; private set; }
    public NetworkVariable<bool> IsGameStarted = new NetworkVariable<bool>(false);
    public NetworkVariable<int> SelectedMapIndex = new NetworkVariable<int>(-1);

    [SerializeField] private int fallbackExpectedPlayerCount = 3;
    [SerializeField] private ReturnToOverworld returnToOverworld;
    [SerializeField] private float returnToOverworldDelay = 10f;
    [SerializeField] private GameObject[] maps;

    private SpawnPoints _spawnPointsHandler;
    private GameObject currentMap;
    private int expectedPlayerCount = 3;
    private float returnCountdown = -1f;
    public static event Action OnGameStarted;
    public bool IsMapReady => currentMap != null && currentMap.activeInHierarchy;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        SelectedMapIndex.OnValueChanged += HandleMapIndexChanged;

        if (SelectedMapIndex.Value >= 0)
        {
            ApplyMapSelection(SelectedMapIndex.Value);
        }

        if (IsServer)
        {
            if (SelectedMapIndex.Value < 0 && maps != null && maps.Length > 0)
            {
                SelectedMapIndex.Value = UnityEngine.Random.Range(0, maps.Length);
            }

            returnCountdown = -1f;
            RefreshExpectedPlayerCount();
            SkyboundTimer.OnTimerEnded += EndGame;
            PlayerRoster.PlayerRosterUpdated += HandleRosterUpdated;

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
        SelectedMapIndex.OnValueChanged -= HandleMapIndexChanged;

        if (IsServer)
        {
            returnCountdown = -1f;
            SkyboundTimer.OnTimerEnded -= EndGame;
            PlayerRoster.PlayerRosterUpdated -= HandleRosterUpdated;
            CancelInvoke(nameof(StartGame));

            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnClientConnectedCallback -= HandleClientConnected;
                NetworkManager.Singleton.OnClientDisconnectCallback -= HandleClientDisconnected;
            }
        }

        base.OnNetworkDespawn();
    }

    private void HandleMapIndexChanged(int previousValue, int newValue)
    {
        ApplyMapSelection(newValue);
    }

    private void ApplyMapSelection(int mapIndex)
    {
        if (maps == null || mapIndex < 0 || mapIndex >= maps.Length) return;

        _spawnPointsHandler = null;
        currentMap = maps[mapIndex];

        for (int i = 0; i < maps.Length; i++)
        {
            if (maps[i] != null)
            {
                maps[i].SetActive(i == mapIndex);
            }
        }
    }

    private void Update()
    {
        if (!IsServer || returnCountdown < 0f) return;

        returnCountdown -= Time.deltaTime;
        if (returnCountdown <= 0f)
        {
            returnCountdown = -1f;

            if (returnToOverworld != null)
            {
                returnToOverworld.ReturnToOverworldScene();
            }
            else
            {
                Debug.LogWarning("ReturnToOverworld reference is missing on SkyboundGamemanager.");
            }
        }
    }

    public Vector3 GetRandomSpawnPosition()
    {
        if (currentMap == null)
        {
            Debug.LogWarning("GetRandomSpawnPosition called while currentMap is null.");
            return Vector3.up;
        }

        if (_spawnPointsHandler == null)
        {
            _spawnPointsHandler = currentMap.GetComponentInChildren<SpawnPoints>(true);
        }

        if (_spawnPointsHandler != null)
        {
            return _spawnPointsHandler.GetRandomSpawnPosition();
        }

        Debug.LogWarning($"No SpawnPoints component found under {currentMap.name}; returning Vector3.up fallback.");
        return Vector3.up;
    }

    private void RefreshExpectedPlayerCount()
    {
        if (PlayerRoster.Local != null)
        {   
            int claimedCount = PlayerRoster.Local.Snapshot().Count(entry => entry.ClientId != PlayerRoster.UnclaimedClientId);

            if (claimedCount > 0)
            {
                expectedPlayerCount = claimedCount;
                return;
            }
        }

        expectedPlayerCount = Mathf.Max(1, fallbackExpectedPlayerCount);
    }

    private void HandleRosterUpdated(object sender, PlayerRoster.PlayerRosterUpdatedArgs args)
    {
        if (!IsServer || IsGameStarted.Value) return;
        RefreshExpectedPlayerCount();
        CheckAllPlayersConnected();
    }

    private void HandleClientConnected(ulong clientId)
    {
        if (!IsServer) return;
        RefreshExpectedPlayerCount();
        CheckAllPlayersConnected();
    }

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
        if (SkyboundTimer.Instance != null && SkyboundTimer.Instance.RaceEnded.Value) return;
        if (!IsServer || IsGameStarted.Value || expectedPlayerCount <= 0) return;
        if (NetworkManager.Singleton == null) return;

        int connectedCount = NetworkManager.Singleton.ConnectedClientsIds.Count;
        if (connectedCount >= expectedPlayerCount)
        {
            CancelInvoke(nameof(StartGame));
            Invoke(nameof(StartGame), 0f);
        }
    }

    public void NotifyGameStarted()
    {
        IsGameStarted.Value = true;
        OnGameStarted?.Invoke();
    }

    public void StartGame()
    {
        if (IsServer)
        {
            if (SkyboundTimer.Instance != null)
            {
                SkyboundTimer.Instance.StartGame();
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

        returnCountdown = returnToOverworldDelay;
    }
}