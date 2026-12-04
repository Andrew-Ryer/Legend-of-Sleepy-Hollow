using Unity.Netcode;
using UnityEngine;

// Script for a simple spinning obsstacle
[RequireComponent(typeof(NetworkObject), typeof(Rigidbody))]
public class SpringSpinningObstacleScript : NetworkBehaviour
{
    [SerializeField] Rigidbody _body;

    [Header("Spin")]
    [SerializeField] Vector3 _localSpinAxis = Vector3.forward;
    [SerializeField] float _degreesPerSecond = 90f;

    void Awake()
    {
        if (_body == null)
            _body = GetComponent<Rigidbody>();

        // The script drives the rotation so gravity and other forces don't affect it
        _body.useGravity = false;
        _body.isKinematic = true;
        _body.interpolation = RigidbodyInterpolation.Interpolate;
    }

    void FixedUpdate()
    {
        if (_body == null || Mathf.Approximately(_degreesPerSecond, 0f))
            return;

        // Only the server drives rotation during a networked session
        if (IsSpawned && !IsServer)
            return;

        // Let the obstacle spin when testing offline
        if (!IsSpawned && NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
            return;

        Vector3 axis = _localSpinAxis.sqrMagnitude > 0.0001f ? _localSpinAxis.normalized : Vector3.forward;

        Quaternion step = Quaternion.AngleAxis( _degreesPerSecond * Time.fixedDeltaTime, axis);

        _body.MoveRotation(_body.rotation * step);
    }
}