using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(NetworkObject), typeof(Rigidbody))]
public class BalancePlatformTilt : NetworkBehaviour
{
    [Header("Platform")]
    [SerializeField] Rigidbody _body;
    [SerializeField] BoxCollider _riderSensor;

    [Header("Tilt")]
    [SerializeField, Min(0f)] float _degreesPerPlayerAtEnd = 10f;
    [SerializeField, Min(0f)] float _maximumTiltDegrees = 28f;
    [SerializeField, Min(0f)] float _tiltSpeed = 18f;
    [SerializeField, Min(0f)] float _returnSpeed = 14f;

    [Header("Detection")]
    [SerializeField] LayerMask _playerLayers = ~0;

    readonly Collider[] _overlapResults = new Collider[64];
    readonly HashSet<ulong> _countedPlayers = new HashSet<ulong>();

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

        // The server drives the platform rotation; gravity and other forces do not.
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

        float combinedLoad = GetCombinedPlayerLoad();

        // A player at the positive X end creates a negative Z rotation, lowering that end.
        float targetTilt = -combinedLoad * _degreesPerPlayerAtEnd;
        targetTilt = Mathf.Clamp(targetTilt, -_maximumTiltDegrees, _maximumTiltDegrees);

        Quaternion targetRotation = _restRotation * Quaternion.Euler(0f, 0f, targetTilt);
        float speed = Mathf.Abs(targetTilt) > 0.01f ? _tiltSpeed : _returnSpeed;

        Quaternion nextRotation = Quaternion.RotateTowards(
            _body.rotation,
            targetRotation,
            speed * Time.fixedDeltaTime);

        _body.MoveRotation(nextRotation);
    }

    float GetCombinedPlayerLoad()
    {
        Vector3 sensorScale = _riderSensor.transform.lossyScale;
        Vector3 halfExtents = Vector3.Scale(
            _riderSensor.size * 0.5f,
            new Vector3(
                Mathf.Abs(sensorScale.x),
                Mathf.Abs(sensorScale.y),
                Mathf.Abs(sensorScale.z)));

        Vector3 sensorCenter = _riderSensor.transform.TransformPoint(_riderSensor.center);

        int hitCount = Physics.OverlapBoxNonAlloc(
            sensorCenter,
            halfExtents,
            _overlapResults,
            _riderSensor.transform.rotation,
            _playerLayers,
            QueryTriggerInteraction.Ignore);

        _countedPlayers.Clear();
        float combinedLoad = 0f;
        float halfLength = Mathf.Max(0.01f, _riderSensor.size.x * 0.5f);

        for (int i = 0; i < hitCount; i++)
        {
            Collider hit = _overlapResults[i];
            if (hit == null)
                continue;

            SpringPlayerMovementInput player =
                hit.GetComponentInParent<SpringPlayerMovementInput>();

            if (player == null ||
                !player.IsSpawned ||
                !player.IsSpringOriginGrounded ||
                player.Body == null)
            {
                continue;
            }

            // A player can have multiple colliders, so count each player only once.
            if (!_countedPlayers.Add(player.NetworkObjectId))
                continue;

            Vector3 playerInSensorSpace =
                _riderSensor.transform.InverseTransformPoint(player.transform.position);

            float normalizedX =
                (playerInSensorSpace.x - _riderSensor.center.x) / halfLength;

            combinedLoad += Mathf.Clamp(normalizedX, -1f, 1f);
        }

        return combinedLoad;
    }
}