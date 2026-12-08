using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(SpringPlayerMovementInput))]
public class BoostJumpTrailParticles : NetworkBehaviour
{
    [SerializeField] private ParticleSystem trailParticles;

    private SpringPlayerMovementInput movement;
    private Rigidbody body;

    private readonly NetworkVariable<bool> boostedAscentActive = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private bool particlesPlaying;

    private void Awake()
    {
        movement = GetComponent<SpringPlayerMovementInput>();

        if (movement != null)
            body = movement.Body;

        if (trailParticles == null)
            trailParticles = GetComponentInChildren<ParticleSystem>();

        if (trailParticles != null)
        {
            trailParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    public override void OnNetworkSpawn()
    {
        particlesPlaying = false;

        if (trailParticles != null)
        {
            trailParticles.Stop(
                true,
                ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    // Called by SpringPlayerMovementInput when a boosted jump launches
    public void BeginBoostedJump()
    {
        if (!IsSpawned || !IsServer)
            return;

        boostedAscentActive.Value = true;
    }

    private void FixedUpdate()
    {
        if (!IsSpawned || !IsServer || !boostedAscentActive.Value)
            return;

        if (body == null && movement != null)
            body = movement.Body;

        // Check ascent along the launch direction so inverted-gravity jumps work too
        Vector3 launchDirection = movement != null
            ? movement.LastLaunchDirection
            : Vector3.zero;

        if (body == null || movement == null ||
            movement.HasFinished ||
            launchDirection.sqrMagnitude < 0.0001f ||
            Vector3.Dot(body.linearVelocity, launchDirection) <= 0.05f)
        {
            boostedAscentActive.Value = false;
        }
    }

    private void Update()
    {
        if (!IsSpawned || trailParticles == null)
            return;

        bool shouldPlay = boostedAscentActive.Value;

        if (shouldPlay && !particlesPlaying)
        {
            trailParticles.Play(true);
            particlesPlaying = true;
        }
        else if (!shouldPlay && particlesPlaying)
        {
            // Stops new particles while letting already emitted particles fade out
            trailParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);

            particlesPlaying = false;
        }
    }

    public override void OnNetworkDespawn()
    {
        boostedAscentActive.Value = false;
        particlesPlaying = false;

        if (trailParticles != null)
        {
            trailParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }
}
