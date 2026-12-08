using System;
using Unity.Netcode;
using UnityEngine;

// Script to suscribe to connection callbacks and to read the spawn manager transforms to spawn the planes properly
[DefaultExecutionOrder(100)]
public class MoSpawnApproval : MonoBehaviour
{
    [SerializeField] private NetworkManager networkManager;
    [SerializeField] private MoSpawnManager moSpawnManager;

    [SerializeField] public GameObject bluePlanePrefab;
    [SerializeField] public GameObject redPlanePrefab;
    GameObject _chosenPlane;
    
    // index = 0 -> spawnpoint1 -> blue = +z
    // index = 1 -> spawnpoint2 -> red = -z
    // index = 2 -> spawnpoint3 -> blue = +z
    // index = 3 -> spawnpoint4 -> red = -z
    
    /*if (closestIndex % 2 == 0)
        {
            _chosenPlane = Instantiate(bluePlanePrefab, position, Quaternion.identity);
            NetworkObject bluePlane = _chosenPlane.gameObject.GetComponent<NetworkObject>();
        }
        else
        {
            _chosenPlane = Instantiate(redPlanePrefab, position, Quaternion.identity);
            NetworkObject redPlane = _chosenPlane.gameObject.GetComponent<NetworkObject>();
        }*/
    
    private Action<NetworkManager.ConnectionApprovalRequest, NetworkManager.ConnectionApprovalResponse> _previousCallback;

    private Action<NetworkManager.ConnectionApprovalRequest, NetworkManager.ConnectionApprovalResponse> _ourCallback;

    private void Awake()
    {
        if (networkManager == null)
            networkManager = FindFirstObjectByType<NetworkManager>();

        if (moSpawnManager == null)
            moSpawnManager = FindFirstObjectByType<MoSpawnManager>();
    }

    private void OnEnable()
    {
        if (networkManager == null)
        {
            Debug.LogError("MoSpawnApproval needs a NetworkManager.", this);
            return;
        }

        _previousCallback = networkManager.ConnectionApprovalCallback;
        _ourCallback = ApproveConnection;
        networkManager.ConnectionApprovalCallback = _ourCallback;
    }

    private void OnDisable()
    {
        if (networkManager != null &&
            networkManager.ConnectionApprovalCallback == _ourCallback)
        {
            networkManager.ConnectionApprovalCallback = _previousCallback;
        }
    }

    private void ApproveConnection(
        NetworkManager.ConnectionApprovalRequest request,
        NetworkManager.ConnectionApprovalResponse response)
    {
        if (moSpawnManager == null)
        {
            Debug.LogError("MoSpawnApproval needs a SpawnManager.", this);
            _previousCallback?.Invoke(request, response);
            return;
        }
        
        response.Approved = true;
        response.CreatePlayerObject = true;
        response.Position = moSpawnManager.GetSpawnPosition(request.ClientNetworkId);
        response.Rotation = Quaternion.identity;
        response.Pending = false;
        
        if (moSpawnManager.GetSpawnPosition(request.ClientNetworkId).z > 0)
        {
            // _chosenPlane = Instantiate(bluePlanePrefab, moSpawnManager.GetSpawnPosition(request.ClientNetworkId), Quaternion.identity);
            // NetworkObject bluePlane = _chosenPlane.gameObject.GetComponent<NetworkObject>();
            Debug.Log("Spawning Blue Plane with Position" + response.Position);
        }
        else
        {
            // _chosenPlane = Instantiate(redPlanePrefab, moSpawnManager.GetSpawnPosition(request.ClientNetworkId), Quaternion.identity);
            // NetworkObject redPlane = _chosenPlane.gameObject.GetComponent<NetworkObject>();
            Debug.Log("Spawning Red Plane with Position" + response.Position);
        }

        PlayerRoster.Local?.ServerEnsureEntry(request.ClientNetworkId);
    }
}