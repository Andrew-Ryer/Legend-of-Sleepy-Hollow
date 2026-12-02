using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

// Script for a tilting platform obstacle that tilts when stood on
[RequireComponent(typeof(NetworkObject), typeof(Rigidbody))]
public class SpringPlatformTiltScript : NetworkBehaviour
{
    [Header("Platform")]
    [SerializeField] Rigidbody _body;
    [SerializeField] BoxCollider _riderSensor;

    [Header("Tilt")]
    [SerializeField, Min(0f)] float _degreesPerPlayer = 10f;
    [SerializeField, Min(0f)] float _maximumTiltDegrees = 28f;
    [SerializeField, Min(0f)] float _tiltSpeed = 18f;
    [SerializeField, Min(0f)] float _returnSpeed = 14f;

    [Header("Rider Detection")]
    [SerializeField] LayerMask _playerLayers = ~0;
    [SerializeField, Min(0f)] float _sideDeadZone = 0.15f;
    [SerializeField, Min(0f)] float _detectionGraceSeconds = 0.35f;

    sealed class RiderWeight
    {
        public int side;
        public float lastSeenTime;
    }

    readonly Collider[] _overlapResults = new Collider[64];
    readonly Dictionary<ulong, RiderWeight> _riders =
        new Dictionary<ulong, RiderWeight>();
    readonly List<ulong> _ridersToRemove = new List<ulong>();

    Quaternion _restRotation;

    void Awake()
    {
        if (_body == null)
            _body = GetComponent<Rigidbody>();

        if (_riderSensor == null)
        {
            Debug.LogError("BalancePlatformTilt needs a rider sensor BoxCollider.", this);
            enabled = false;
            return;
        }

        // The server controls the tilt; gravity does not move the platform.
        _body.useGravity = false;
        _body.isKinematic = true;
        _body.interpolation = RigidbodyInterpolation.Interpolate;
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer && _body != null)
            _restRotation = _body.rotation;
    }

    void FixedUpdate()
    {
        if (!IsSpawned || !IsServer || _body == null || _riderSensor == null)
            return;

        int balance = UpdateRiderWeights();

        // Positive balance means more weight is on the right end.
        // Negative Z rotation lowers the platform's positive X end.
        float targetTilt = -balance * _degreesPerPlayer;
        targetTilt = Mathf.Clamp(
            targetTilt,
            -_maximumTiltDegrees,
            _maximumTiltDegrees);

        Quaternion targetRotation =
            _restRotation * Quaternion.Euler(0f, 0f, targetTilt);

        float speed = balance == 0 ? _returnSpeed : _tiltSpeed;

        Quaternion nextRotation = Quaternion.RotateTowards(
            _body.rotation,
            targetRotation,
            speed * Time.fixedDeltaTime);

        _body.MoveRotation(nextRotation);
    }

    int UpdateRiderWeights()
    {
        Vector3 sensorScale = _riderSensor.transform.lossyScale;
        Vector3 halfExtents = Vector3.Scale(
            _riderSensor.size * 0.5f,
            new Vector3(
                Mathf.Abs(sensorScale.x),
                Mathf.Abs(sensorScale.y),
                Mathf.Abs(sensorScale.z)));

        Vector3 sensorCenter =
            _riderSensor.transform.TransformPoint(_riderSensor.center);

        int hitCount = Physics.OverlapBoxNonAlloc(
            sensorCenter,
            halfExtents,
            _overlapResults,
            _riderSensor.transform.rotation,
            _playerLayers,
            QueryTriggerInteraction.Ignore);

        float now = Time.fixedTime;
        float halfLength = Mathf.Max(0.01f, _riderSensor.size.x * 0.5f);

        for (int i = 0; i < hitCount; i++)
        {
            Collider hit = _overlapResults[i];
            if (hit == null)
                continue;

            SpringPlayerMovementInput player =
                hit.GetComponentInParent<SpringPlayerMovementInput>();

            if (player == null || !player.IsSpawned)
                continue;

            ulong playerId = player.NetworkObjectId;
            bool isGrounded = player.IsSpringOriginGrounded;

            if (!_riders.TryGetValue(playerId, out RiderWeight rider))
            {
                // Only start counting a new player once they are grounded.
                if (!isGrounded)
                    continue;

                rider = new RiderWeight();
                _riders.Add(playerId, rider);
            }

            // Refresh while the player remains in the sensor. This gives
            // detection a short grace period if contact flickers for a frame.
            rider.lastSeenTime = now;

            if (isGrounded)
            {
                Vector3 playerInSensorSpace =
                    _riderSensor.transform.InverseTransformPoint(player.transform.position);

                float normalizedX =
                    (playerInSensorSpace.x - _riderSensor.center.x) / halfLength;

                // Keep the previous side through the center area. This avoids
                // rapidly swapping the player's weight when they stand near the pivot.
                if (normalizedX > _sideDeadZone)
                    rider.side = 1;
                else if (normalizedX < -_sideDeadZone)
                    rider.side = -1;
            }
        }

        _ridersToRemove.Clear();

        foreach (KeyValuePair<ulong, RiderWeight> entry in _riders)
        {
            if (now - entry.Value.lastSeenTime > _detectionGraceSeconds)
                _ridersToRemove.Add(entry.Key);
        }

        for (int i = 0; i < _ridersToRemove.Count; i++)
            _riders.Remove(_ridersToRemove[i]);

        int balance = 0;

        foreach (RiderWeight rider in _riders.Values)
            balance += rider.side;

        return balance;
    }
}