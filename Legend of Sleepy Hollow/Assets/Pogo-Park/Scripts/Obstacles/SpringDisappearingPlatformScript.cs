using System.Collections;
using Unity.Netcode;
using UnityEngine;

// Script for a disappearing platform obstacle that disappears when stood on and returns after a brief moment
[RequireComponent(typeof(NetworkObject), typeof(Rigidbody))]
public class SpringDisappearingPlatformScript : NetworkBehaviour
{
    [Header("Platform")]
    [SerializeField] GameObject _disappearObject;
    [SerializeField] BoxCollider _standSensor;

    [Header("Timing")]
    [SerializeField, Min(0f)] float _timeBeforeDisappearing = 3f;
    [SerializeField, Min(0f)] float _timeUntilRespawn = 3f;

    readonly NetworkVariable<bool> _isHidden = new NetworkVariable<bool>(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    Renderer[] _platformRenderers;
    Collider[] _platformColliders;
    Rigidbody _body;
    Coroutine _disappearSequence;

    void Awake()
    {
        _body = GetComponent<Rigidbody>();

        // The platform stays in place; the script disables its solid collider.
        _body.useGravity = false;
        _body.isKinematic = true;

        if (_standSensor == null)
        {
            Debug.LogError("SpringDisappearingPlatformScript needs a stand sensor BoxCollider.", this);
            enabled = false;
            return;
        }

        if (_disappearObject == null)
            _disappearObject = gameObject;

        _platformRenderers =
            _disappearObject.GetComponentsInChildren<Renderer>(true);

        _platformColliders =
            _disappearObject.GetComponentsInChildren<Collider>(true);
    }

    public override void OnNetworkSpawn()
    {
        _isHidden.OnValueChanged += OnHiddenChanged;
        ApplyHiddenState(_isHidden.Value);
    }

    public override void OnNetworkDespawn()
    {
        _isHidden.OnValueChanged -= OnHiddenChanged;

        if (_disappearSequence != null)
        {
            StopCoroutine(_disappearSequence);
            _disappearSequence = null;
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (!IsSpawned || !IsServer || _isHidden.Value || _disappearSequence != null)
            return;

        SpringPlayerMovementInput player =
            other.GetComponentInParent<SpringPlayerMovementInput>();

        if (player == null || !player.IsSpawned)
            return;

        // The first player contact starts the full disappear/respawn cycle.
        _disappearSequence = StartCoroutine(DisappearAndRespawn());
    }

    IEnumerator DisappearAndRespawn()
    {
        yield return new WaitForSeconds(_timeBeforeDisappearing);

        if (!IsSpawned || !IsServer)
        {
            _disappearSequence = null;
            yield break;
        }

        _isHidden.Value = true;
        ApplyHiddenState(true);

        yield return new WaitForSeconds(_timeUntilRespawn);

        if (!IsSpawned || !IsServer)
        {
            _disappearSequence = null;
            yield break;
        }

        _isHidden.Value = false;
        ApplyHiddenState(false);
        _disappearSequence = null;
    }

    void OnHiddenChanged(bool previousValue, bool newValue)
    {
        ApplyHiddenState(newValue);
    }

    void ApplyHiddenState(bool hidden)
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
            foreach (Collider platformCollider in _platformColliders)
            {
                if (platformCollider == null || platformCollider.isTrigger)
                    continue;

                platformCollider.enabled = !hidden;
            }
        }
    }
}