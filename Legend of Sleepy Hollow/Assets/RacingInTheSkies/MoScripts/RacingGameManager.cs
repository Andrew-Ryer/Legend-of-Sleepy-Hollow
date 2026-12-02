using System;
using TMPro;
using Unity.Netcode;
using UnityEngine;

public class RacingGameManager : NetworkBehaviour
{
    [SerializeField] TextMeshProUGUI statusText;
    [SerializeField] CountdownToRace countdownToRace; 
    [SerializeField] NetworkManager networkManager;
    bool countdownStarted = false;
    
    public bool IsConnected => NetworkManager!.IsClient || NetworkManager!.IsServer;
    public int PlayerCount => playerCount.Value;
    public bool IsRaceStarted => raceStarted.Value;

    readonly NetworkVariable<int> playerCount = new();
    readonly NetworkVariable<bool> raceStarted = new();
    
    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        if (!IsServer) return;
        
        UpdatePlayerCount();
        NetworkManager.OnConnectionEvent += HandleConnectionEvent;
    }

    public override void OnNetworkDespawn()
    {
        base.OnNetworkDespawn();
        if (!NetworkManager!.IsServer) return;
        
        NetworkManager.OnConnectionEvent -= HandleConnectionEvent;
        playerCount.Value = 0;
    }


    private void Update()
    {
        if (!IsServer) return;

        // Debug.Log("Is countdown started? " + countdownStarted);
        // Debug.Log("Player Count: " + playerCount.Value);

        if (playerCount.Value >= 2 && countdownStarted == false)
        {
            countdownToRace.StartTimer();
            countdownStarted = true;
        }
        float currTime = countdownToRace.UpdateTimer();

        if (countdownStarted)
        {
            if (currTime <= 0)
            {
                statusText.text = $"Game Starts!";
                raceStarted.Value = true;
                // Debug.Log("Game Starts!");
                // plane moves forward by default in the x direction
                // rb = GetComponent<NetworkRigidbody>();
                // rb.linearVelocity = speed;
            }
            else
            {
                // Debug.Log("Current Time: " + (int) currTime);
                statusText.text = $"Time Left to Start: {((int)currTime).ToString()}";
            }
        }
    }

    public void OnFinishLineReached()
    {
        if (!IsServer) return;
        
        // Debug.Log("A plane crosses finish line!");
    }
    
    void HandleConnectionEvent(NetworkManager networkManager, ConnectionEventData eventData)
    {
        Debug.Assert(IsServer);
        UpdatePlayerCount();
    }

    void UpdatePlayerCount()
    {
        // Only the server writes NetworkVariables. Clients receive the updated value.
        playerCount.Value = NetworkManager.ConnectedClientsIds.Count;
    }
    
    void HandleConnectionEvent(NetworkManager networkManager, ConnectionEventData eventData)
    {
        Debug.Assert(IsServer);
        UpdatePlayerCount();
    }

    void UpdatePlayerCount()
    {
        // Only the server writes NetworkVariables. Clients receive the updated value.
        playerCount.Value = NetworkManager.ConnectedClientsIds.Count;
    }
}
