using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

// Script for a disappearing platform obstacle that disappears when stood on and returns after a brief moment
// Reworked to have a bit of a shake, and it will still have colliders so someone can stand on it while falling
[RequireComponent(typeof(NetworkObject), typeof(Rigidbody))]
public class SpringDisappearingPlatformScript : NetworkBehaviour
{
    [Header("Platform")]
    [SerializeField] private GameObject _disappearObject;
    [SerializeField] private BoxCollider _standSensor;

    [Header("Warning Shake")]
    [SerializeField, Min(0f)] private float _timeBeforeShake = 1f;
    [SerializeField, Min(0f)] private float _shakeDuration = 2f;
    [SerializeField, Min(0f)] private float _shakeDistance = 0.06f;
    [SerializeField, Min(0.1f)] private float _shakesPerSecond = 8f;
    [SerializeField, Min(0f)] private float _verticalShakeDistance = 0.04f;
    [SerializeField, Min(0.1f)] private float _verticalShakesPerSecond = 10f;

    [Header("Fall and Respawn")]
    [SerializeField, Min(0f)] private float _fallDuration = 3f;
    [SerializeField, Min(0f)] private float _fallDistance = 8f;
    [SerializeField, Min(0f)] private float _timeUntilRespawn = 3f;

    private readonly NetworkVariable<bool> _isHidden = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private Renderer[] _platformRenderers;
    private Collider[] _platformColliders;
    private bool[] _platformColliderOriginalStates;
    private Rigidbody _body;
    private Coroutine _sequence;
    private readonly Dictionary<SpringPlayerMovementInput, float> _playerContactTimes = new Dictionary<SpringPlayerMovementInput, float>();
    private Vector3 _homePosition;
    private Quaternion _homeRotation;
    private Vector3 _shakeAxis;

    private void Awake()
    {
        _body = GetComponent<Rigidbody>();

        if (_disappearObject == null)
            _disappearObject = gameObject;

        _platformRenderers = _disappearObject.GetComponentsInChildren<Renderer>(true);
        _platformColliders = _disappearObject.GetComponentsInChildren<Collider>(true);
        _platformColliderOriginalStates = new bool[_platformColliders.Length];
        for (int i = 0; i < _platformColliders.Length; i++)
            _platformColliderOriginalStates[i] = _platformColliders[i].enabled;

        if (_standSensor == null)
        {
            Debug.LogError("SpringDisappearingPlatformScript needs a stand sensor BoxCollider.", this);
            enabled = false;
            return;
        }

        // MovePosition keeps this as a kinematic platform throughout the fall
        // Its solid colliders remain enabled, so players can ride it down
        _body.useGravity = false;
        _body.isKinematic = true;
    }

    public override void OnNetworkSpawn()
    {
        _isHidden.OnValueChanged += OnHiddenChanged;

        if (IsServer)
        {
            _homePosition = transform.position;
            _homeRotation = transform.rotation;
            _shakeAxis = _homeRotation * Vector3.right;
        }

        ApplyHiddenState(_isHidden.Value);
    }

    public override void OnNetworkDespawn()
    {
        _isHidden.OnValueChanged -= OnHiddenChanged;

        if (_sequence != null)
        {
            StopCoroutine(_sequence);
            _sequence = null;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!IsSpawned || !IsServer || _isHidden.Value || _sequence != null)
            return;

        SpringPlayerMovementInput player =
            other.GetComponentInParent<SpringPlayerMovementInput>();

        if (player == null || !player.IsSpawned)
            return;

        _sequence = StartCoroutine(DisappearAndRespawn());
    }

    private IEnumerator DisappearAndRespawn()
    {
        // Stay still for one second and then shake for the two seconds left
        if (_timeBeforeShake > 0f)
            yield return new WaitForSeconds(_timeBeforeShake);

        if (!IsSpawned || !IsServer)
        {
            _sequence = null;
            yield break;
        }

        yield return ShakePlatform();

        if (!IsSpawned || !IsServer)
        {
            _sequence = null;
            yield break;
        }

        // Fall for the configured duration; the body stays kinematic and all solid colliders stay enabled while MovePosition carries the platform
        if (_fallDuration > 0f)
            yield return FallPlatform();

        if (!IsSpawned || !IsServer)
        {
            _sequence = null;
            yield break;
        }

        _isHidden.Value = true;
        ApplyHiddenState(true);

        if (_timeUntilRespawn > 0f)
            yield return new WaitForSeconds(_timeUntilRespawn);

        if (!IsSpawned || !IsServer)
        {
            _sequence = null;
            yield break;
        }

        ResetToHome();
        _isHidden.Value = false;
        ApplyHiddenState(false);
        _sequence = null;
    }

    private void OnCollisionStay(Collision collision)
    {
        if (!IsServer || !IsSpawned)
            return;

        SpringPlayerMovementInput player = collision.collider.GetComponentInParent<SpringPlayerMovementInput>();
        if (player != null && player.IsSpawned)
            _playerContactTimes[player] = Time.fixedTime;
    }

    private IEnumerator ShakePlatform()
    {
        float elapsed = 0f;

        while (elapsed < _shakeDuration)
        {
            float offset = Mathf.Sin(elapsed * _shakesPerSecond * Mathf.PI * 2f) * _shakeDistance;
            float verticalOffset = Mathf.Sin(elapsed * _verticalShakesPerSecond * Mathf.PI * 2f) * _verticalShakeDistance;

            MovePlatformAndRiders(_homePosition + _shakeAxis * offset + Vector3.up * verticalOffset);
            _body.MoveRotation(_homeRotation);

            yield return new WaitForFixedUpdate();
            elapsed += Time.fixedDeltaTime;
        }

        MovePlatformAndRiders(_homePosition);
        _body.MoveRotation(_homeRotation);
        yield return new WaitForFixedUpdate();
    }

    private IEnumerator FallPlatform()
    {
        float elapsed = 0f;

        while (elapsed < _fallDuration)
        {
            float progress = Mathf.Clamp01(elapsed / _fallDuration);
            Vector3 fallPosition = _homePosition + Vector3.down * (_fallDistance * progress);

            MovePlatformAndRiders(fallPosition);
            _body.MoveRotation(_homeRotation);

            yield return new WaitForFixedUpdate();
            elapsed += Time.fixedDeltaTime;
        }

        MovePlatformAndRiders(_homePosition + Vector3.down * _fallDistance);
        _body.MoveRotation(_homeRotation);
        yield return new WaitForFixedUpdate();
    }

    private void MovePlatformAndRiders(Vector3 targetPosition)
    {
        Vector3 movement = targetPosition - _body.position;
        _body.MovePosition(targetPosition);

        if (movement.sqrMagnitude <= 0f)
            return;

        float contactGracePeriod = Time.fixedDeltaTime * 3f;
        List<SpringPlayerMovementInput> expiredPlayers = null;

        foreach (KeyValuePair<SpringPlayerMovementInput, float> contact in _playerContactTimes)
        {
            SpringPlayerMovementInput player = contact.Key;
            if (player == null || !player.IsSpawned || Time.fixedTime - contact.Value > contactGracePeriod)
            {
                if (expiredPlayers == null)
                    expiredPlayers = new List<SpringPlayerMovementInput>();
                expiredPlayers.Add(player);
                continue;
            }

            if (!player.IsSpringOriginGroundedOn(_body))
                continue;

            if (player.Body != null)
                player.Body.position += movement;
        }

        if (expiredPlayers != null)
        {
            foreach (SpringPlayerMovementInput player in expiredPlayers)
                _playerContactTimes.Remove(player);
        }
    }

    private void ResetToHome()
    {
        _body.position = _homePosition;
        _body.rotation = _homeRotation;
        _body.linearVelocity = Vector3.zero;
        _body.angularVelocity = Vector3.zero;
        _body.useGravity = false;
        _body.isKinematic = true;
        _body.Sleep();
    }

    private void OnHiddenChanged(bool previousValue, bool newValue)
    {
        ApplyHiddenState(newValue);
    }

    private void ApplyHiddenState(bool hidden)
    {
        if (_platformRenderers != null)
        {
            foreach (Renderer platformRenderer in _platformRenderers)
            {
                if (platformRenderer != null)
                    platformRenderer.enabled = !hidden;
            }
        }

        if (_platformColliders != null)
        {
            for (int i = 0; i < _platformColliders.Length; i++)
            {
                Collider platformCollider = _platformColliders[i];
                if (platformCollider == null || platformCollider.isTrigger)
                    continue;

                platformCollider.enabled = !hidden && _platformColliderOriginalStates[i];
            }
        }
    }
}
