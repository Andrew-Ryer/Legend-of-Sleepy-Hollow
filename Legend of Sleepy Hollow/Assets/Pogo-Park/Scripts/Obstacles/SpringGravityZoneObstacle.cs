using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class SpringGravityZoneObstacle : MonoBehaviour
{
    [SerializeField] bool _invertGravity;

    Collider _zoneCollider;

    void Awake()
    {
        _zoneCollider = GetComponent<Collider>();
        _zoneCollider.isTrigger = true;
    }

    void OnTriggerEnter(Collider other)
    {
        ApplyGravity(other);
    }

    void OnTriggerStay(Collider other)
    {
        // Also handles a player that spawns or respawns inside this zone
        ApplyGravity(other);
    }

    void ApplyGravity(Collider other)
    {
        NetworkManager networkManager = NetworkManager.Singleton;

        if (networkManager == null || !networkManager.IsServer)
            return;

        SpringPlayerMovementInput player = other.GetComponentInParent<SpringPlayerMovementInput>();

        if (player == null || !player.IsSpawned || player.HasFinished)
            return;

        player.SetGravityInverted(_invertGravity);
    }
}
