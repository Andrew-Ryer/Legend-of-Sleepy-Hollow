using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

[RequireComponent(typeof(NetworkObject), typeof(NetworkTransform), typeof(Rigidbody))]
public class SpringMovingSaw : NetworkBehaviour
{
    [Header("Patrol Path")]
    [SerializeField] Transform _pathStart;
    [SerializeField] Transform _pathEnd;
    [SerializeField, Min(0.01f)] float _moveSpeed = 3f;
    [SerializeField] LineRenderer _pathLine;
    [SerializeField] float _pathLineDepthOffset = 0.8f;

    [Header("Saw Spin")]
    [SerializeField] Vector3 _localSpinAxis = Vector3.up;
    [SerializeField] float _spinDegreesPerSecond = 540f;

    [Header("Hazard Respawn")]
    [SerializeField] Transform _respawnPoint;
    [SerializeField] Collider _hazardCollider;
    [SerializeField, Min(0f)] float _repeatHitCooldown = 0.75f;
    [SerializeField] bool _debugLogs;

    Rigidbody _body;
    NetworkTransform _networkTransform;
    Vector3 _startPosition;
    Vector3 _endPosition;
    float _pathLength;
    float _distanceTravelled;

    readonly Dictionary<ulong, float> _nextAllowedHitTime = new();

    void Awake()
    {
        _body = GetComponent<Rigidbody>();
        _networkTransform = GetComponent<NetworkTransform>();

        if (_pathStart == null || _pathEnd == null || _respawnPoint == null)
        {
            Debug.LogError("SpringMovingSaw needs Path Start, Path End, and Respawn Point transforms.", this);
            enabled = false;
            return;
        }

        if (_hazardCollider == null)
            _hazardCollider = GetComponent<Collider>();
        if (_hazardCollider == null)
            _hazardCollider = GetComponentInChildren<Collider>();

        if (_hazardCollider == null)
        {
            Debug.LogError("SpringMovingSaw needs a collider to detect player hits.", this);
            enabled = false;
            return;
        }

        _hazardCollider.isTrigger = true;

        _body.useGravity = false;
        _body.isKinematic = true;
        _body.interpolation = RigidbodyInterpolation.Interpolate;

        _startPosition = _pathStart.position;
        _endPosition = _pathEnd.position;
        _pathLength = Vector3.Distance(_startPosition, _endPosition);

        if (_pathLength <= Mathf.Epsilon)
        {
            Debug.LogError("SpringMovingSaw's Path Start and Path End must be in different positions.", this);
            enabled = false;
            return;
        }

        if (_pathLine == null)
            _pathLine = GetComponent<LineRenderer>();

        UpdatePathLine();
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            _distanceTravelled = 0f;
            _body.position = _startPosition;
            _networkTransform.Teleport(_startPosition, _body.rotation, transform.localScale);
        }

        UpdatePathLine();
    }

    void FixedUpdate()
    {
        if (!IsSpawned || !IsServer || _body == null)
            return;

        _distanceTravelled += _moveSpeed * Time.fixedDeltaTime;
        float distanceOnSegment = Mathf.PingPong(_distanceTravelled, _pathLength);
        float pathPercent = distanceOnSegment / _pathLength;
        Vector3 nextPosition = Vector3.Lerp(_startPosition, _endPosition, pathPercent);
        _body.MovePosition(nextPosition);

        Vector3 spinAxis = _localSpinAxis.sqrMagnitude > 0.0001f ? _localSpinAxis.normalized : Vector3.up;
        Quaternion spin = Quaternion.AngleAxis(_spinDegreesPerSecond * Time.fixedDeltaTime, spinAxis);

        // Positive rotation around the model's local Y axis appears counterclockwise from the front of this saw
        _body.MoveRotation(_body.rotation * spin);
    }

    void OnTriggerEnter(Collider other)
    {
        if (!IsSpawned || !IsServer || _respawnPoint == null)
            return;

        SpringPlayerMovementInput player =
            other.GetComponentInParent<SpringPlayerMovementInput>();

        if (player == null || !player.IsSpawned || player.HasFinished)
            return;

        ulong clientId = player.OwnerClientId;
        if (_nextAllowedHitTime.TryGetValue(clientId, out float nextAllowedTime) &&
            Time.time < nextAllowedTime)
        {
            return;
        }

        _nextAllowedHitTime[clientId] = Time.time + _repeatHitCooldown;

        if (player.RespawnAt(_respawnPoint) && _debugLogs)
            Debug.Log($"Saw hit player {clientId}; respawned them at {_respawnPoint.name}.", this);
    }

    void UpdatePathLine()
    {
        if (_pathLine == null || _pathStart == null || _pathEnd == null)
            return;

        _pathLine.useWorldSpace = true;
        _pathLine.positionCount = 2;

        // This saw is rotated 90 degrees around X
        Vector3 behindSawOffset = transform.up * _pathLineDepthOffset;
        _pathLine.SetPosition(0, _pathStart.position + behindSawOffset);
        _pathLine.SetPosition(1, _pathEnd.position + behindSawOffset);
    }

    void OnDrawGizmosSelected()
    {
        if (_pathStart == null || _pathEnd == null)
            return;

        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(_pathStart.position, _pathEnd.position);
        Gizmos.DrawWireSphere(_pathStart.position, 0.2f);
        Gizmos.DrawWireSphere(_pathEnd.position, 0.2f);
    }
}
