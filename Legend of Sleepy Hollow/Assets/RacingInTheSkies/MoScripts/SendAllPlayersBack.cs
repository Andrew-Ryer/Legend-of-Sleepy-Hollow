using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

// Script to replace all players with their respective overworld type and send them to overworld after the timer ends
[RequireComponent(typeof(Collider))]
public class SendAllPlayersBack : MonoBehaviour
{
    [Header("Overworld")]
    [SerializeField] string _overworldSceneName = "OverworldJ";
    [SerializeField] GameObject _overworldPlayerPrefab;
    [SerializeField] GameObject _mortalOverworldPlayerPrefab;
    [SerializeField] GameObject _ghostOverworldPlayerPrefab;
    [SerializeField] GameObject _gameSessionPrefab;

    [Header("Game End")]
    [SerializeField] MoSpawnApproval _spawnApproval;
    [SerializeField] Timer _raceTimer;
    [SerializeField] bool _returnWhenTimerExpires = true;
    [SerializeField, Min(0f)] float _returnDelaySeconds = 10f;

    bool _returnScheduled;
    bool _returnStarted;
    readonly HashSet<ulong> _finishedPlayers = new();

    void Awake()
    {
        Collider finishCollider = GetComponent<Collider>();
        if (!finishCollider.isTrigger)
        {
            Debug.LogError("RacingEndGameReturn must be on the finish line object with Is Trigger enabled.", this);
            enabled = false;
            return;
        }

        if (_spawnApproval == null)
            _spawnApproval = FindFirstObjectByType<MoSpawnApproval>();

        if (_raceTimer == null)
            _raceTimer = FindFirstObjectByType<Timer>();
    }

    void OnEnable()
    {
        if (_returnWhenTimerExpires && _raceTimer != null)
            _raceTimer.TimerExpired += HandleTimerExpired;
    }

    void OnDisable()
    {
        if (_raceTimer != null)
            _raceTimer.TimerExpired -= HandleTimerExpired;
    }

    void HandleTimerExpired()
    {
        ReturnToOverworld();
    }

    IEnumerator ReturnAfterDelay()
    {
        yield return new WaitForSecondsRealtime(_returnDelaySeconds);
        ReturnToOverworldNow();
    }

    void OnTriggerEnter(Collider other)
    {
        NetworkManager networkManager = NetworkManager.Singleton;
        if (networkManager == null || !networkManager.IsServer || _returnStarted)
            return;

        NetworkObject playerObject = other.GetComponentInParent<NetworkObject>();
        if (playerObject == null || !playerObject.IsPlayerObject)
            return;

        ulong clientId = playerObject.OwnerClientId;
        if (!networkManager.ConnectedClients.ContainsKey(clientId))
            return;

        _finishedPlayers.Add(clientId);

        int connectedPlayers = networkManager.ConnectedClientsIds.Count;
        if (connectedPlayers > 0 && _finishedPlayers.Count >= connectedPlayers)
            ReturnToOverworld();
    }

    // Return to the overworld after a set delay (default should be 10 seconds)
    public void ReturnToOverworld()
    {
        if (_returnScheduled || _returnStarted)
            return;

        _returnScheduled = true;
        StartCoroutine(ReturnAfterDelay());
    }

    void ReturnToOverworldNow()
    {
        if (_returnStarted)
            return;

        _returnStarted = true;
        Time.timeScale = 1f;

        NetworkManager networkManager = NetworkManager.Singleton;

        if (networkManager == null || !networkManager.IsListening)
        {
            SceneManager.LoadScene(_overworldSceneName, LoadSceneMode.Single);
            return;
        }

        if (!networkManager.IsServer)
        {
            if (PlayerRoster.Local != null && PlayerRoster.Local.IsSpawned)
                PlayerRoster.ReturnToOverworld();

            return;
        }

        GameObject defaultPlayerPrefab = GetDefaultOverworldPlayerPrefab();
        if (defaultPlayerPrefab == null)
        {
            Debug.LogError("Assign an Overworld player prefab, or assign the Mortal and Ghost Overworld prefabs.", this);
            return;
        }

        networkManager.NetworkConfig.PlayerPrefab = defaultPlayerPrefab;

        if (PlayerRoster.Local == null || !PlayerRoster.Local.IsSpawned)
        {
            if (!TryCreateGameSession())
            {
                Debug.LogError("Could not return to Overworld: no live PlayerRoster and no valid Game Session prefab.", this);
                return;
            }
        }

        foreach (ulong clientId in networkManager.ConnectedClientsIds)
            PlayerRoster.Local.ServerEnsureEntry(clientId);

        if (!ReplacePlayerObjects(networkManager))
            return;

        PlayerRoster.ReturnToOverworld();
    }

    bool TryCreateGameSession()
    {
        if (_gameSessionPrefab == null)
            return false;

        GameObject session = Instantiate(_gameSessionPrefab);

        if (!session.TryGetComponent(out NetworkObject networkObject) ||
            session.GetComponent<PlayerRoster>() == null)
        {
            Destroy(session);
            return false;
        }

        networkObject.Spawn(false);
        return PlayerRoster.Local != null && PlayerRoster.Local.IsSpawned;
    }

    bool ReplacePlayerObjects(NetworkManager networkManager)
    {
        foreach (NetworkClient client in networkManager.ConnectedClientsList)
        {
            NetworkObject oldPlayer = client.PlayerObject;
            if (oldPlayer == null)
                continue;

            ulong clientId = client.ClientId;
            Vector3 position = oldPlayer.transform.position;
            Quaternion rotation = oldPlayer.transform.rotation;
            GameObject playerPrefab = GetOverworldPrefabFor(oldPlayer);

            if (playerPrefab == null ||
                !playerPrefab.TryGetComponent<NetworkObject>(out _))
            {
                Debug.LogError($"Could not choose a valid Overworld player prefab for client {clientId}. " + "Assign the default prefab or the matching Mortal/Ghost prefab.", this);
                return false;
            }

            oldPlayer.Despawn(true);

            GameObject newPlayer = Instantiate(playerPrefab, position, rotation);

            if (!newPlayer.TryGetComponent(out NetworkObject newNetworkObject))
            {
                Destroy(newPlayer);
                Debug.LogError("The Overworld Player prefab needs a NetworkObject.", this);
                return false;
            }

            newNetworkObject.SpawnAsPlayerObject(clientId, false);
        }

        return true;
    }

    GameObject GetOverworldPrefabFor(NetworkObject racingPlayer)
    {
        if (_spawnApproval != null)
        {
            if (MatchesPrefab(racingPlayer, _spawnApproval.ghostPlanePrefab))
                return _ghostOverworldPlayerPrefab != null ? _ghostOverworldPlayerPrefab : _overworldPlayerPrefab;

            if (MatchesPrefab(racingPlayer, _spawnApproval.mortalPlanePrefab))
                return _mortalOverworldPlayerPrefab != null ? _mortalOverworldPlayerPrefab : _overworldPlayerPrefab;
        }

        return _overworldPlayerPrefab;
    }

    GameObject GetDefaultOverworldPlayerPrefab()
    {
        if (_overworldPlayerPrefab != null)
            return _overworldPlayerPrefab;

        if (_mortalOverworldPlayerPrefab != null)
            return _mortalOverworldPlayerPrefab;

        return _ghostOverworldPlayerPrefab;
    }

    static bool MatchesPrefab(NetworkObject instance, GameObject prefab)
    {
        if (instance == null || prefab == null || !prefab.TryGetComponent(out NetworkObject prefabNetworkObject))
        {
            return false;
        }

        uint instanceHash = instance.PrefabIdHash;
        uint prefabHash = prefabNetworkObject.PrefabIdHash;

        if (instanceHash != 0 && prefabHash != 0)
            return instanceHash == prefabHash;

        string instanceName = instance.gameObject.name.Replace("(Clone)", "").Trim();

        return instanceName == prefab.name;
    }
}
