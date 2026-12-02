using System;
using Unity.Netcode;
using UnityEngine;

// Script to suscribe to connection callbacks and to read the spawn manager transforms to spawn the planes properly
[DefaultExecutionOrder(100)]
public class MoSpawnApproval : MonoBehaviour
{
    [SerializeField] private NetworkManager _networkManager;
    [SerializeField] private SpawnManager _spawnManager;

    private Action<NetworkManager.ConnectionApprovalRequest, NetworkManager.ConnectionApprovalResponse> _previousCallback;

    private Action<NetworkManager.ConnectionApprovalRequest, NetworkManager.ConnectionApprovalResponse> _ourCallback;

    private void Awake()
    {
        if (_networkManager == null)
            _networkManager = FindFirstObjectByType<NetworkManager>();

        if (_spawnManager == null)
            _spawnManager = FindFirstObjectByType<SpawnManager>();
    }

    private void OnEnable()
    {
        if (_networkManager == null)
        {
            Debug.LogError("MoSpawnApproval needs a NetworkManager.", this);
            return;
        }

        _previousCallback = _networkManager.ConnectionApprovalCallback;
        _ourCallback = ApproveConnection;
        _networkManager.ConnectionApprovalCallback = _ourCallback;
    }

    private void OnDisable()
    {
        if (_networkManager != null &&
            _networkManager.ConnectionApprovalCallback == _ourCallback)
        {
            _networkManager.ConnectionApprovalCallback = _previousCallback;
        }
    }

    private void ApproveConnection(
        NetworkManager.ConnectionApprovalRequest request,
        NetworkManager.ConnectionApprovalResponse response)
    {
        if (_spawnManager == null)
        {
            Debug.LogError("MoSpawnApproval needs a SpawnManager.", this);
            _previousCallback?.Invoke(request, response);
            return;
        }

        response.Approved = true;
        response.CreatePlayerObject = true;
        response.Position = _spawnManager.GetSpawnPosition(request.ClientNetworkId);
        response.Rotation = Quaternion.identity;
        response.Pending = false;

        PlayerRoster.Local?.ServerEnsureEntry(request.ClientNetworkId);
    }
}