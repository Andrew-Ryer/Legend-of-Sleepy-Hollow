using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Netcode.Components;

// Owner input with server-authoritative tilt and spring launches
public class SpringPlayerMovementInput : NetworkBehaviour
{
    [SerializeField] Rigidbody _body;
    [SerializeField] Collider _springOriginCollider;
    SpringTimer _springTimer;

    [Header("Tilt")]
    [SerializeField] float _turnSpeedDegreesPerSecond = 270f;
    float _maximumTiltDegrees = 60f;
    float _uprightRecoverySpeedDegreesPerSecond = 180f;
    float _uprightRecoveryDistance = 2f;

    [Header("Air Gravity")]
    [SerializeField, Min(1f)] float _risingGravityMultiplier = 3f;
    [SerializeField, Min(1f)] float _fallingGravityMultiplier = 5f;

    [Header("Spring")]
    float _postLaunchGroundPause = 0.5f;
    [SerializeField] FloatSpring _springSettings = new FloatSpring();
    [SerializeField, Min(0.05f)] float _secondsToFullCharge = 0.6f;
    [SerializeField, Min(0f)] float _maximumCompressionMeters = 5f;
    [SerializeField] float _minimumChargeSeconds = 0.05f;
    float _minimumGroundNormalDot = 0.5f;

    float _turnInput;
    bool _spaceHeld;
    bool _spaceWasHeld;
    float _tilt;
    float _chargeTime;
    float _lastSupportTime = float.NegativeInfinity;
    float _groundResponsePausedUntil;
    float _lastLaunchSpeed;
    float _lastLaunchTime;
    Vector3 _lastLaunchDirection;
    int _launchSequence;
    bool _chargeLoopAudioActive;
    bool _groundedStateInitialized;
    bool _wasGrounded;
    bool _suppressLandingAudioUntilGrounded;

    NetworkVariable<bool> _hasFinished = new NetworkVariable<bool>(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    NetworkVariable<float> _finishTime = new NetworkVariable<float>(
        -1f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    NetworkVariable<int> _finalPoints = new NetworkVariable<int>(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    NetworkVariable<float> _nextLaunchMultiplier = new NetworkVariable<float>(
        1f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    public Rigidbody Body => _body;
    public Collider SpringOriginCollider => _springOriginCollider;
    public bool HasFinished => _hasFinished.Value;
    public float FinishTime => _finishTime.Value;
    public int FinalPoints => _finalPoints.Value;
    public bool HasNextBounceBoost => _nextLaunchMultiplier.Value > 1f;
    public int LaunchSequence => _launchSequence;

    public bool IsSpringOriginGrounded => _springOriginCollider != null && !_springOriginCollider.isTrigger && SpringOriginGrounded;

    public bool IsSpringOriginInContact => _springOriginCollider != null && !_springOriginCollider.isTrigger &&
        Time.fixedTime - _lastSupportTime <= Time.fixedDeltaTime * 2.5f;

    public bool IsCharging => _spaceHeld && IsSpringOriginGrounded && _chargeTime > 0f;

    public float Charge01 => Mathf.Clamp01(_chargeTime / Mathf.Max(0.05f, _secondsToFullCharge));

    public float CompressionMeters => _maximumCompressionMeters * Charge01;

    public float LastLaunchSpeed => _lastLaunchSpeed;
    public float LastLaunchTime => _lastLaunchTime;
    public Vector3 LastLaunchDirection => _lastLaunchDirection;

    public override void OnNetworkSpawn()
    {
        _wasGrounded = IsSpringOriginGrounded;
        _groundedStateInitialized = true;
    }

    public override void OnNetworkDespawn()
    {
        SpringAudioManager.Instance?.StopChargeLoop(NetworkObjectId);
    }

    public bool MarkFinished()
    {
        if (!IsServer || !IsSpawned || _hasFinished.Value)
            return false;

        _hasFinished.Value = true;
        _springTimer?.PlayPlayerFinishedSound(transform.position);
        _turnInput = 0f;
        _spaceHeld = false;
        _spaceWasHeld = false;
        _chargeTime = 0f;
        _body.linearVelocity = Vector3.zero;
        _body.angularVelocity = Vector3.zero;

        return true;
    }

    public void SetFinishTime(float finishTime)
    {
        if (IsServer && IsSpawned && HasFinished)
            _finishTime.Value = Mathf.Max(0f, finishTime);
    }

    public void SetFinalPoints(int points)
    {
        if (IsServer && IsSpawned)
            _finalPoints.Value = Mathf.Clamp(points, 0, 100);
    }

    // Grants a boost for the player's next jump
    public void GrantNextBounceBoost(float multiplier)
    {
        if (!IsServer || !IsSpawned || HasFinished || HasNextBounceBoost)
            return;

        _nextLaunchMultiplier.Value = Mathf.Max(1f, multiplier);
    }

    bool SpringOriginGrounded => Time.fixedTime >= _groundResponsePausedUntil &&
        Time.fixedTime - _lastSupportTime <= Time.fixedDeltaTime * 2.5f;

    void Awake()
    {
        if (_body == null)
            _body = GetComponent<Rigidbody>();

        if (_body == null)
        {
            Debug.LogError("SpringPlayerMovementInput requires a Rigidbody on the prefab root.", this);

            enabled = false;
            return;
        }

        if (_springOriginCollider == null)
        {
            Transform origin = transform.Find("SpringOrigin");

            if (origin != null)
                _springOriginCollider = origin.GetComponent<Collider>();
        }

        _springTimer = FindFirstObjectByType<SpringTimer>();

        // Preserve side-view movement on the X/Y plane and allow rotation around Z
        _body.constraints &= ~RigidbodyConstraints.FreezeRotationZ;
        _body.constraints |= RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationY;
    }

    void Update()
    {
        if (!IsSpawned || !IsOwner || HasFinished || IsWaitingForStart)
            return;

        Keyboard keys = Keyboard.current;
        float turn = 0f;
        bool spaceHeld = false;

        if (keys != null)
        {
            if (keys.aKey.isPressed)
                turn += 1f;

            if (keys.dKey.isPressed)
                turn -= 1f;

            spaceHeld = keys.spaceKey.isPressed;
        }

        // The host is also the server so it should apply its own input directly
        if (IsServer)
            SetInput(turn, spaceHeld);
        else
            SendInputRpc(turn, spaceHeld);
    }

    [Rpc(SendTo.Server, Delivery = RpcDelivery.Unreliable)]
    void SendInputRpc(float turn, bool spaceHeld)
    {
        SetInput(turn, spaceHeld);
    }

    [Rpc(SendTo.ClientsAndHost)]
    void ChargeLoopAudioRpc(bool play)
    {
        SpringAudioManager.Instance?.SetChargeLoop( NetworkObjectId, transform, play);
    }

    [Rpc(SendTo.ClientsAndHost)]
    void JumpAudioRpc(bool powered, int clipIndex)
    {
        SpringAudioManager.Instance?.PlayJump(transform.position, powered, clipIndex);
    }

    [Rpc(SendTo.ClientsAndHost)]
    void LandAudioRpc(int clipIndex)
    {
        SpringAudioManager.Instance?.PlayLand(
            transform.position,
            clipIndex);
    }

    [Rpc(SendTo.ClientsAndHost)]
    void CollisionAudioRpc()
    {
        SpringAudioManager.Instance?.PlayCollision(transform.position);
    }

    void SetChargeLoopAudio(bool play)
    {
        if (!IsServer || !IsSpawned || _chargeLoopAudioActive == play)
            return;

        _chargeLoopAudioActive = play;
        ChargeLoopAudioRpc(play);
    }

    void UpdateLandingAudio(bool grounded)
    {
        if (_suppressLandingAudioUntilGrounded)
        {
            _wasGrounded = grounded;
            _groundedStateInitialized = true;

            if (grounded)
                _suppressLandingAudioUntilGrounded = false;

            return;
        }

        if (!_groundedStateInitialized)
        {
            _wasGrounded = grounded;
            _groundedStateInitialized = true;
        }
        else if (grounded && !_wasGrounded && _launchSequence > 0)
        {
            int clipIndex = SpringAudioManager.Instance != null ? SpringAudioManager.Instance.GetRandomLandingSoundIndex() : -1;

            LandAudioRpc(clipIndex);
        }

        _wasGrounded = grounded;
    }

    void SetInput(float turn, bool spaceHeld)
    {
        _turnInput = Mathf.Clamp(turn, -1f, 1f);
        _spaceHeld = spaceHeld;
    }

    void FixedUpdate()
    {
        if (!IsSpawned || !IsServer)
            return;

        if (HasFinished)
        {
            SetChargeLoopAudio(false);
            _turnInput = 0f;
            _spaceHeld = false;
            _spaceWasHeld = false;
            _chargeTime = 0f;
            _tilt = Mathf.MoveTowardsAngle(
                _tilt,
                0f,
                _uprightRecoverySpeedDegreesPerSecond * Time.fixedDeltaTime);
            _body.MoveRotation(Quaternion.Euler(0f, 0f, _tilt));
            _body.linearVelocity = Vector3.zero;
            _body.angularVelocity = Vector3.zero;
            return;
        }

        if (IsWaitingForStart)
        {
            SetChargeLoopAudio(false);
            _turnInput = 0f;
            _spaceHeld = false;
            _spaceWasHeld = false;
            _chargeTime = 0f;
            _body.linearVelocity = Vector3.zero;
            _body.angularVelocity = Vector3.zero;
            return;
        }

        bool grounded = _springOriginCollider != null && !_springOriginCollider.isTrigger && SpringOriginGrounded;

        UpdateLandingAudio(grounded);

        float normalizedTilt = Mathf.DeltaAngle(0f, _tilt);
        bool outsideSpringTilt = Mathf.Abs(normalizedTilt) > _maximumTiltDegrees;

        bool groundResponsePaused = Time.fixedTime < _groundResponsePausedUntil;
        bool recovering = !groundResponsePaused && outsideSpringTilt && (grounded || IsNearGround());

        if (!grounded)
        {
            float gravityMultiplier = _body.linearVelocity.y > 0f
                ? _risingGravityMultiplier
                : _fallingGravityMultiplier;

            float extraGravityMultiplier = _body.useGravity ? gravityMultiplier - 1f : gravityMultiplier;

            _body.AddForce(Physics.gravity * extraGravityMultiplier, ForceMode.Acceleration);
        }

        if (recovering)
        {
            float targetTilt = Mathf.Clamp(normalizedTilt, -_maximumTiltDegrees, _maximumTiltDegrees);

            _tilt = Mathf.MoveTowardsAngle( _tilt, targetTilt, _uprightRecoverySpeedDegreesPerSecond * Time.fixedDeltaTime);
        }
        else
        {
            _tilt += _turnInput * _turnSpeedDegreesPerSecond * Time.fixedDeltaTime;

            if (grounded)
            {
                _tilt = Mathf.Clamp(Mathf.DeltaAngle(0f, _tilt), -_maximumTiltDegrees, _maximumTiltDegrees);
            }
            else
            {
                _tilt = Mathf.Repeat(_tilt + 180f, 360f) - 180f;
            }
        }

        _body.MoveRotation(Quaternion.Euler(0f, 0f, _tilt));

        if (grounded)
        {
            _body.linearVelocity = new Vector3(0f, _body.linearVelocity.y, _body.linearVelocity.z);
            _body.angularVelocity = Vector3.zero;
        }

        bool canSpring = grounded && Mathf.Abs(Mathf.DeltaAngle(0f, _tilt)) <= _maximumTiltDegrees + 0.1f;

        if (canSpring && _spaceHeld)
        {
            _chargeTime = Mathf.Min(_chargeTime + Time.fixedDeltaTime, Mathf.Max(0.05f, _secondsToFullCharge));
        }
        else if (!canSpring)
        {
            _chargeTime = 0f;
        }

        SetChargeLoopAudio(canSpring && _spaceHeld && _chargeTime > 0f);

        if (_spaceWasHeld && !_spaceHeld)
        {
            _lastLaunchSpeed = 0f;
            _lastLaunchDirection = Vector3.zero;

            if (canSpring && _chargeTime >= _minimumChargeSeconds)
                Launch();

            _chargeTime = 0f;
        }

        _spaceWasHeld = _spaceHeld;
    }

    bool IsWaitingForStart =>
        _springTimer != null && !_springTimer.GameplayStarted;

    bool IsNearGround()
    {
        RaycastHit[] hits = Physics.RaycastAll(
            _body.worldCenterOfMass,
            Vector3.down,
            _uprightRecoveryDistance,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore);

        foreach (RaycastHit hit in hits)
        {
            if (hit.rigidbody == _body ||
                Vector3.Dot(hit.normal, Vector3.up) < _minimumGroundNormalDot)
            {
                continue;
            }

            return true;
        }

        return false;
    }

    void Launch()
    {
        if (_springSettings.frequencyHz <= 0f ||
            _maximumCompressionMeters <= 0f)
        {
            return;
        }

        float charge01 = Mathf.Clamp01(
            _chargeTime / Mathf.Max(0.05f, _secondsToFullCharge));

        float compression = _maximumCompressionMeters * charge01;

        FloatSpring spring = new FloatSpring
        {
            equilibrium = _springSettings.equilibrium,
            frequencyHz = _springSettings.frequencyHz,
            dampingRatio = _springSettings.dampingRatio
        };

        spring.SetValue(spring.equilibrium - compression);

        const float step = 1f / 120f;
        float launchSpeed = 0f;

        for (int i = 0; i < 720; i++)
        {
            spring.Advance(step);

            if (spring.Value >= spring.equilibrium)
            {
                launchSpeed = Mathf.Max(0f, spring.Velocity);
                break;
            }
        }

        float launchMultiplier = _nextLaunchMultiplier.Value;
        launchSpeed *= launchMultiplier;
        _lastLaunchSpeed = launchSpeed;

        if (launchSpeed > 0f)
        {
            _lastLaunchDirection = _body.transform.up;
            _lastLaunchTime = Time.time;
            _launchSequence++;

            _body.linearVelocity = _lastLaunchDirection * launchSpeed;

            if (launchMultiplier > 1f)
            {
                GetComponent<BoostJumpTrailParticles>()?.BeginBoostedJump();
            }

            _groundResponsePausedUntil = Time.fixedTime + _postLaunchGroundPause;

            int jumpClipIndex = SpringAudioManager.Instance != null ? SpringAudioManager.Instance.GetRandomJumpSoundIndex() : -1;

            JumpAudioRpc(launchMultiplier > 1f, jumpClipIndex);

            if (launchMultiplier > 1f)
                _nextLaunchMultiplier.Value = 1f;
        }

        _lastSupportTime = float.NegativeInfinity;
    }

    void OnCollisionEnter(Collision collision)
    {
        CheckSpringOriginContact(collision);

        if (!IsServer ||
            !IsSpawned ||
            SpringAudioManager.Instance == null)
        {
            return;
        }

        SpringPlayerMovementInput otherPlayer = collision.collider.GetComponentInParent<SpringPlayerMovementInput>();

        if (otherPlayer == null || otherPlayer == this)
            return;

        NetworkObject otherNetworkObject = otherPlayer.GetComponent<NetworkObject>();

        if (otherNetworkObject == null)
            return;

        // Only the player with the lower ID reports the collision
        // preventing the same impact from playing twice
        if (NetworkObjectId > otherNetworkObject.NetworkObjectId)
            return;

        if (SpringAudioManager.Instance.IsCollisionLoudEnough(collision.relativeVelocity.magnitude))
        {
            CollisionAudioRpc();
        }
    }

    void OnCollisionStay(Collision collision)
    {
        CheckSpringOriginContact(collision);
    }

    void CheckSpringOriginContact(Collision collision)
    {
        if (!IsServer || !IsSpawned || _springOriginCollider == null)
            return;

        for (int i = 0; i < collision.contactCount; i++)
        {
            ContactPoint contact = collision.GetContact(i);

            // Only upward-facing support surfaces count as ground
            if (contact.thisCollider == _springOriginCollider && Vector3.Dot(contact.normal, Vector3.up) >= _minimumGroundNormalDot)
            {
                _lastSupportTime = Time.fixedTime;
                return;
            }
        }
    }

    // Used by other hazard objects (such as the spinning saw blade obstacle) to respawn the player at a certain point
   public bool RespawnAt(Transform checkpoint)
    {
        if (!IsServer || !IsSpawned || HasFinished || checkpoint == null)
            return false;

        SetChargeLoopAudio(false);

        _turnInput = 0f;
        _spaceHeld = false;
        _spaceWasHeld = false;
        _chargeTime = 0f;
        _tilt = 0f;
        _lastSupportTime = float.NegativeInfinity;
        _groundResponsePausedUntil = Time.fixedTime;
        _groundedStateInitialized = false;
        _wasGrounded = false;
        _suppressLandingAudioUntilGrounded = true;
        _lastLaunchSpeed = 0f;
        _lastLaunchDirection = Vector3.zero;
        _nextLaunchMultiplier.Value = 1f;

        if (!_body.isKinematic)
        {
            _body.linearVelocity = Vector3.zero;
            _body.angularVelocity = Vector3.zero;
        }

        NetworkTransform networkTransform = GetComponent<NetworkTransform>();

        if (networkTransform != null)
        {
            networkTransform.Teleport(
                checkpoint.position,
                Quaternion.identity,
                transform.localScale);
        }
        else
        {
            _body.position = checkpoint.position;
            _body.rotation = Quaternion.identity;
        }

        return true;
    }

    public bool RespawnFromFall(Vector3 position, Vector3 soundPosition)
    {
        if (!IsServer || !IsSpawned || HasFinished || _body == null)
            return false;

        SetChargeLoopAudio(false);

        _turnInput = 0f;
        _spaceHeld = false;
        _spaceWasHeld = false;
        _chargeTime = 0f;
        _tilt = 0f;
        _lastSupportTime = float.NegativeInfinity;
        _groundResponsePausedUntil = Time.fixedTime;

        NetworkTransform networkTransform = GetComponent<NetworkTransform>();

        if (networkTransform != null)
        {
            networkTransform.Teleport(
                position,
                Quaternion.identity,
                transform.localScale);
        }
        else
        {
            _body.position = position;
            _body.rotation = Quaternion.identity;
        }

        _body.linearVelocity = Vector3.zero;
        _body.angularVelocity = Vector3.zero;

        // Prevent respawning onto the start area from triggering a landing sound
        _wasGrounded = false;
        _groundedStateInitialized = true;
        _suppressLandingAudioUntilGrounded = true;

        RespawnErrorAudioRpc(soundPosition);
        return true;
    }

    [Rpc(SendTo.ClientsAndHost)]
    void RespawnErrorAudioRpc(Vector3 position)
    {
        SpringAudioManager manager = SpringAudioManager.Instance;

        if (manager != null)
            manager.PlayError(position);
    }
}