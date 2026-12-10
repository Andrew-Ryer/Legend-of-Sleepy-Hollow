using System;
using System.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

public class SkyboundPlayerController : NetworkBehaviour
{
    [SerializeField] CharacterController _characterController;
    [SerializeField] InputActionReference _moveAction;
    [SerializeField] float _movementSpeed = 4f;
    [SerializeField] float _rotationSpeed = 10f;
    [SerializeField] float _bounceDamping = 2f;
    [SerializeField] float _jumpSpeed = 7f;
    [SerializeField] float _jumpBufferTime = 0.15f;
    [SerializeField] float _lungeHorizontalSpeed = 13.5f;
    [SerializeField] float _lungeVerticalBoost = 4.2f;
    [SerializeField] float _lungeDamping = 3.2f;
    float _verticalSpeed;
    float _jumpBufferTimer;
    bool _hasAirLunged;
    bool _isRespawning;
    Vector3 _bounceVelocity;
    Vector3 _lungeVelocity;
    Transform _cameraTransform;

    [Header("Player Sounds")]
    [SerializeField] AudioClip jump;

    [Header("Player Characters")]
    [SerializeField] private GameObject mortalPrefab;
    [SerializeField] private GameObject ghostPrefab;
 

    private bool isWalking;
    private bool isJumping;
   

    private void Awake()
    {
        mortalPrefab.SetActive(true);
        ghostPrefab.SetActive(false);

    }

    public override void OnNetworkSpawn()
    {
        _characterController.enabled = IsOwner;
        if (IsOwner)
        {
            _moveAction.action.Enable();
            Respawn();
        }

        if (Camera.main != null)
        {
            _cameraTransform = Camera.main.transform;
        }
        StartCoroutine(CheckRosterAfterSpawn());
    }

    public override void OnNetworkDespawn()
    {
        StopAllCoroutines();
        _isRespawning = false;

        if (IsOwner && _moveAction != null)
        {
            _moveAction.action.Disable();
        }
    }

    void ApplyPlayerPrefab()
    {
        if (PlayerRoster.Local == null)
        {
            return;
        }
        var entry = PlayerRoster.Local.FindByClientId(OwnerClientId);
        if(!entry.HasValue)
        {
            return;
        }
        var player = entry.Value;
        bool isGhost = player.Team == GameTeam.Ghost;
        if(mortalPrefab != null)
        {
            mortalPrefab.SetActive(!isGhost);
        }
        if(ghostPrefab != null)
        {
            ghostPrefab.SetActive(isGhost);
        }

    }

    private System.Collections.IEnumerator CheckRosterAfterSpawn(){
        while (PlayerRoster.Local == null){
            yield return null;
        }
        var entry = PlayerRoster.Local.FindByClientId(OwnerClientId);
        while(!entry.HasValue){
            yield return new WaitForSeconds(0.5f);
            if(PlayerRoster.Local == null){
                continue;
            }
            entry = PlayerRoster.Local.FindByClientId(OwnerClientId);
           
        }
         var player = entry.Value;
            ApplyPlayerPrefab();

            Debug.Log($"Team: {player.Team}");
    }

    public void Respawn()
    {
        if (!IsSpawned) return;

        if (!IsOwner)
        {
            RespawnOwnerRpc();
            return;
        }

        if (_isRespawning) return;

        _isRespawning = true;
        StartCoroutine(RespawnWhenMapReady());
    }

    private IEnumerator RespawnWhenMapReady()
    {
        // The player stays frozen (no gravity or input) until the map is ready
        yield return new WaitUntil(() =>
            SkyboundGamemanager.Instance != null &&
            SkyboundGamemanager.Instance.IsMapReady);

        _verticalSpeed = 0f;
        _bounceVelocity = Vector3.zero;
        _lungeVelocity = Vector3.zero;
        _jumpBufferTimer = 0f;
        _hasAirLunged = false;

        Vector3 randomSpawn = SkyboundGamemanager.Instance.GetRandomSpawnPosition();

        _characterController.enabled = false;
        transform.position = randomSpawn;
        _characterController.enabled = true;

        _isRespawning = false;
    }

    [Rpc(SendTo.Owner)]
    private void RespawnOwnerRpc()
    {
        Respawn();
    }

    void Update()
    {
        if (!IsSpawned || !IsOwner || _isRespawning) return;

        if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            if (!_characterController.isGrounded && !_hasAirLunged)
            {
                TriggerAirLunge();
            }
            else
            {
                _jumpBufferTimer = _jumpBufferTime;
            }
        }
        else if (_jumpBufferTimer > 0f)
        {
            _jumpBufferTimer -= Time.deltaTime;
        }
    }

    private void TriggerAirLunge()
    {
        _hasAirLunged = true;

        Vector3 lungeDir = transform.forward;
        if (Keyboard.current != null && _cameraTransform != null)
        {
            Vector3 input = Vector3.zero;
            if (Keyboard.current.wKey.isPressed) input.z += 1f;
            if (Keyboard.current.sKey.isPressed) input.z -= 1f;
            if (Keyboard.current.dKey.isPressed) input.x += 1f;
            if (Keyboard.current.aKey.isPressed) input.x -= 1f;

            Vector3 inputDir = new Vector3(input.x, 0f, input.z).normalized;
            if (inputDir.magnitude >= 0.1f)
            {
                Vector3 cameraForward = _cameraTransform.forward;
                Vector3 cameraRight = _cameraTransform.right;
                cameraForward.y = 0f;
                cameraRight.y = 0f;
                cameraForward.Normalize();
                cameraRight.Normalize();

                lungeDir = (cameraForward * inputDir.z + cameraRight * inputDir.x).normalized;
                transform.rotation = Quaternion.LookRotation(lungeDir);
            }
        }

        _verticalSpeed = Mathf.Max(_verticalSpeed * 0.25f, _lungeVerticalBoost);
        _lungeVelocity = lungeDir * _lungeHorizontalSpeed;
        SkyboundSoundManager.instance.PlaySoundClip(jump, transform, 80f, 0.1f);
    }

    void FixedUpdate()
    {
        if (!IsSpawned || !IsOwner || _isRespawning) return;

        if (SkyboundGamemanager.Instance != null && !SkyboundGamemanager.Instance.IsGameStarted.Value)
        {
            if (_characterController.isGrounded && _verticalSpeed < 0f)
            {
                _verticalSpeed = -2f;
                _hasAirLunged = false;
            }
            _verticalSpeed += Physics.gravity.y * Time.fixedDeltaTime;
            _characterController.Move(Vector3.up * _verticalSpeed * Time.fixedDeltaTime);
            return;
        }

        if (_characterController.isGrounded)
        {
            _hasAirLunged = false;
            if (_verticalSpeed < 0f)
            {
                _verticalSpeed = -2f;
            }
        }

        Vector3 input = Vector3.zero;

        if (Keyboard.current != null)
        {
            if (Keyboard.current.wKey.isPressed) input.z += 1f;
            if (Keyboard.current.sKey.isPressed) input.z -= 1f;
            if (Keyboard.current.dKey.isPressed) input.x += 1f;
            if (Keyboard.current.aKey.isPressed) input.x -= 1f;
        }

        Vector3 inputDir = new Vector3(input.x, 0f, input.z).normalized;
        Vector3 motion = Vector3.zero;

        if (inputDir.magnitude >= 0.1f && _cameraTransform != null)
        {
            Vector3 cameraForward = _cameraTransform.forward;
            Vector3 cameraRight = _cameraTransform.right;

            cameraForward.y = 0f;
            cameraRight.y = 0f;
            cameraForward.Normalize();
            cameraRight.Normalize();

            Vector3 moveDir = (cameraForward * inputDir.z + cameraRight * inputDir.x).normalized;
            motion = moveDir * _movementSpeed;
            Quaternion targetRotation = Quaternion.LookRotation(moveDir);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, _rotationSpeed * Time.fixedDeltaTime);
        }

        if (_characterController.isGrounded && _jumpBufferTimer > 0f)
        {
            _verticalSpeed = _jumpSpeed;
            _jumpBufferTimer = 0f;
            _hasAirLunged = false;
            SkyboundSoundManager.instance.PlaySoundClip(jump, transform, 80f, 0.1f);
        }

        _verticalSpeed += Physics.gravity.y * Time.fixedDeltaTime;
        motion.y = _verticalSpeed;
        _bounceVelocity = Vector3.Lerp(_bounceVelocity, Vector3.zero, _bounceDamping * Time.fixedDeltaTime);
        _lungeVelocity = Vector3.Lerp(_lungeVelocity, Vector3.zero, _lungeDamping * Time.fixedDeltaTime);
        Vector3 finalMotion = motion + _bounceVelocity + _lungeVelocity;
        Vector3 horizontalMotion = new Vector3(motion.x, 0f, motion.z);

        isWalking = horizontalMotion.sqrMagnitude > 0.001f;
        isJumping = !_characterController.isGrounded;
        

        _characterController.Move(finalMotion * Time.fixedDeltaTime);
    }

    public void Bounce(float force, Vector3 direction, float verticalMultiplier = 1.2f, float horizontalMultiplier = 0f)
    {
        Vector3 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.up;
        _verticalSpeed = dir.y * force * verticalMultiplier;
        _bounceVelocity = new Vector3(dir.x, 0f, dir.z) * (force * horizontalMultiplier);
    }
    //animation stuff
    public bool IsWalking()
    {
        
        return isWalking;
    }
    public bool IsJumping() { 
        
        return isJumping;
    
    }
    public bool IsLunging() {
        return _hasAirLunged;
    }

}
