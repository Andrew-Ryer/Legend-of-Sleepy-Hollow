using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class FallRespawnTrigger : MonoBehaviour
{
    [SerializeField] SpringPlayerSpawnPositionHandler _spawnPositionHandler;
    [SerializeField, Min(0f)] float _repeatTriggerDelay = 0.75f;

    Collider _triggerCollider;
    readonly Dictionary<ulong, float> _lastRespawnTimeByPlayer = new();

    void Awake()
    {
        _triggerCollider = GetComponent<Collider>();

        if (!_triggerCollider.isTrigger)
        {
            Debug.LogError("FallRespawnTrigger needs a Collider with Is Trigger enabled.", this);

            enabled = false;
            return;
        }

        if (_spawnPositionHandler == null)
            _spawnPositionHandler =
                FindFirstObjectByType<SpringPlayerSpawnPositionHandler>();

        if (_spawnPositionHandler == null)
        {
            Debug.LogError(
                "FallRespawnTrigger needs a SpringPlayerSpawnPositionHandler in the scene.",
                this);

            enabled = false;
        }
    }

    void OnTriggerEnter(Collider other)
    {
        NetworkManager networkManager = NetworkManager.Singleton;

        // The server owns the respawn decision and network teleport
        if (networkManager == null || !networkManager.IsServer)
            return;

        SpringPlayerMovementInput player =
            other.GetComponentInParent<SpringPlayerMovementInput>();

        if (player == null || !player.IsSpawned || player.HasFinished)
            return;

        ulong networkObjectId = player.NetworkObjectId;

        if (_lastRespawnTimeByPlayer.TryGetValue(
                networkObjectId,
                out float lastRespawnTime) &&
            Time.time - lastRespawnTime < _repeatTriggerDelay)
        {
            return;
        }

        if (!_spawnPositionHandler.TryGetRespawnPosition(player.OwnerClientId, out Vector3 respawnPosition))
        {
            Debug.LogWarning($"Could not find a starting position for client {player.OwnerClientId}.", this);

            return;
        }

        Vector3 soundPosition = player.transform.position;

        if (player.RespawnFromFall(respawnPosition, soundPosition))
            _lastRespawnTimeByPlayer[networkObjectId] = Time.time;
    }
}