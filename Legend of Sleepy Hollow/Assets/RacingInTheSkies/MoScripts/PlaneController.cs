using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlaneControllers : NetworkBehaviour
{
    [SerializeField] Rigidbody rb;

    [Header("Forward speed")]
    [SerializeField] Vector3 speed = new Vector3(10f, 0f, 0f);
    [SerializeField] Vector3 topSpeed = new Vector3(20f, 0f, 0f);
    [SerializeField, Min(0f)] float throttleAcceleration = 10f;
    [SerializeField, Min(0f)] float brakeAcceleration = 15f;
    [SerializeField, Min(0f)] float horizontalAcceleration = 100f;

    [Header("Steering")]
    [SerializeField, Min(0f)] float turnSpeedDegreesPerSecond = 120f;
    [SerializeField, Min(0f)] float pitchSpeedDegreesPerSecond = 60f;
    [SerializeField, Range(0f, 85f)] float maximumPitchDegrees = 45f;
    [SerializeField, Range(0f, 80f)] float maximumBankDegrees = 35f;
    [SerializeField, Min(0f)] float bankResponseDegreesPerSecond = 120f;

    [Header("Altitude")]
    [SerializeField, Min(0f)] float verticalAcceleration = 12f;
    [SerializeField, Min(0f)] float maximumVerticalSpeed = 12f;

    RacingGameManager racingGameManager;

    Quaternion startingRotation;
    float yawDegrees;
    float pitchDegrees;
    float bankDegrees;
    float savedYVelocity;
    float currentForwardSpeed;
    bool hasStartedMoving;
    bool rotationInitialized;

    void Awake()
    {
        InitializeReferences();
        InitializeRotation();
    }

    public override void OnNetworkSpawn()
    {
        InitializeReferences();
        InitializeRotation();
    }

    void InitializeReferences()
    {
        if (rb == null)
            rb = GetComponent<Rigidbody>();

        if (racingGameManager == null)
            racingGameManager = FindFirstObjectByType<RacingGameManager>();

        if (rb == null)
        {
            Debug.LogError(
                "PlaneControllers needs a Rigidbody on the same GameObject.",
                this);

            enabled = false;
        }
    }

    void InitializeRotation()
    {
        if (rb == null)
            return;

        startingRotation = rb.rotation;

        if (!IsValidQuaternion(startingRotation))
            startingRotation = Quaternion.identity;
        else
            startingRotation = startingRotation.normalized;

        yawDegrees = 0f;
        pitchDegrees = 0f;
        bankDegrees = 0f;
        rotationInitialized = true;
    }

    void FixedUpdate()
    {
        if (!IsOwner || rb == null)
            return;

        if (!rotationInitialized)
            InitializeRotation();

        if (!rotationInitialized)
            return;

        if (racingGameManager == null)
            racingGameManager = FindFirstObjectByType<RacingGameManager>();

        if (racingGameManager == null || !racingGameManager.IsRaceStarted)
            return;

        float deltaTime = Time.fixedDeltaTime;

        if (!hasStartedMoving)
        {
            currentForwardSpeed = Mathf.Max(0f, speed.x);
            hasStartedMoving = true;
        }

        Keyboard keyboard = Keyboard.current;

        float pitchInput = 0f;
        float turnInput = 0f;
        bool boostHeld = false;
        bool brakeHeld = false;

        if (keyboard != null)
        {
            pitchInput =
                (keyboard.wKey.isPressed ? 1f : 0f) -
                (keyboard.sKey.isPressed ? 1f : 0f);

            turnInput =
                (keyboard.dKey.isPressed ? 1f : 0f) -
                (keyboard.aKey.isPressed ? 1f : 0f);
            
            if (Keyboard.current.spaceKey.isPressed)
            {
                if (rb.linearVelocity.x < topSpeed.x)
                {
                    rb.linearVelocity += speed;
                }
            }
         
            // I am thinking of adding a button
            // if you press b then the plane slows down
            // it will gradually slow down until 
            // you hit your original speed
            if (Keyboard.current.bKey.isPressed)
            {
                if (rb.linearVelocity.x > speed.x)
                {
                    rb.linearVelocity -= speed;
                }
            }
            // boostHeld = (keyboard.spaceKey.isPressed ? true : false);
            // brakeHeld = (keyboard.bKey.isPressed ? true : false);
        }

        // D turns right, A turns left
        yawDegrees += turnInput * turnSpeedDegreesPerSecond * deltaTime;

        // W pitches up, S pitches down
        pitchDegrees = Mathf.Clamp(
            pitchDegrees + pitchInput * pitchSpeedDegreesPerSecond * deltaTime,
            -maximumPitchDegrees,
            maximumPitchDegrees);

        // Bank into the turn, then return toward level when steering stops
        float targetBank = -turnInput * maximumBankDegrees;
        bankDegrees = Mathf.MoveTowards(
            bankDegrees,
            targetBank,
            bankResponseDegreesPerSecond * deltaTime);

        // The plane model's nose points along local +X.
        Quaternion targetRotation =
            startingRotation *
            Quaternion.AngleAxis(yawDegrees, Vector3.up) *
            Quaternion.AngleAxis(pitchDegrees, Vector3.forward) *
            Quaternion.AngleAxis(bankDegrees, Vector3.right);

        if (!IsValidQuaternion(targetRotation))
        {
            Debug.LogError(
                "PlaneControllers calculated an invalid rotation. Resetting its rotation controls.",
                this);

            yawDegrees = 0f;
            pitchDegrees = 0f;
            bankDegrees = 0f;
            targetRotation = startingRotation;
        }

        targetRotation = targetRotation.normalized;

        // Prevent collisions from adding uncontrolled spinning
        rb.angularVelocity = Vector3.zero;
        rb.MoveRotation(targetRotation);

        // Keep altitude control independent from forward steering
        if (pitchInput != 0f)
        {
            savedYVelocity += pitchInput * verticalAcceleration * deltaTime;
            savedYVelocity = Mathf.Clamp(
                savedYVelocity,
                -maximumVerticalSpeed,
                maximumVerticalSpeed);
        }

        float cruiseSpeed = Mathf.Max(0f, speed.x);
        float maximumForwardSpeed = Mathf.Max(cruiseSpeed, topSpeed.x);

        float targetForwardSpeed = cruiseSpeed;
        if (boostHeld && !brakeHeld)
            targetForwardSpeed = maximumForwardSpeed;

        float speedChangeRate =
            targetForwardSpeed > currentForwardSpeed
                ? throttleAcceleration
                : brakeAcceleration;

        currentForwardSpeed = Mathf.MoveTowards(
            currentForwardSpeed,
            targetForwardSpeed,
            speedChangeRate * deltaTime);

        // Follow the controlled heading instead of letting collisions
        // permanently redirect the plane's forward velocity
        Vector3 horizontalForward = targetRotation * Vector3.right;
        horizontalForward.y = 0f;

        if (horizontalForward.sqrMagnitude > 0.001f)
            horizontalForward.Normalize();
        else
            horizontalForward = Vector3.right;

        Vector3 targetHorizontalVelocity =
            horizontalForward * currentForwardSpeed;

        Vector3 currentHorizontalVelocity =
            new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);

        Vector3 newHorizontalVelocity = Vector3.MoveTowards(
            currentHorizontalVelocity,
            targetHorizontalVelocity,
            horizontalAcceleration * deltaTime);

        rb.linearVelocity = new Vector3(
            newHorizontalVelocity.x,
            savedYVelocity,
            newHorizontalVelocity.z);
    }
}
