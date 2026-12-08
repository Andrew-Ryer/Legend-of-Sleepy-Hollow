using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class RaceFinishTrigger : MonoBehaviour
{
    [SerializeField] RaceProgressTracker _raceProgressTracker;
    Collider _triggerCollider;

    void Awake()
    {
        _triggerCollider = GetComponent<Collider>();

        if (_triggerCollider == null || !_triggerCollider.isTrigger)
        {
            Debug.LogError("RaceFinishTrigger needs a collider with Is Trigger enabled.", this);
            enabled = false;
            return;
        }

        if (_raceProgressTracker == null)
            _raceProgressTracker = FindFirstObjectByType<RaceProgressTracker>();
    }

    void OnTriggerEnter(Collider other) => CheckForFinishedPlayer(other);
    void OnTriggerStay(Collider other) => CheckForFinishedPlayer(other);

    void CheckForFinishedPlayer(Collider other)
    {
        NetworkManager networkManager = NetworkManager.Singleton;
        if (networkManager == null || !networkManager.IsServer || _raceProgressTracker == null)
            return;

        SpringPlayerMovementInput player = other.GetComponentInParent<SpringPlayerMovementInput>();
        if (player != null)
            _raceProgressTracker.RegisterPlayerFinished(player);
    }
}
