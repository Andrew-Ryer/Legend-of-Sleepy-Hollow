using UnityEngine;

// Installed only on the Overworld handoff's Pogo player variant. The native
// despawn callback resets a server-owned NetworkVariable, so clients just stop FX.
public sealed class OverworldPogoBoostTrail : BoostJumpTrailParticles
{
    public override void OnNetworkDespawn()
    {
        if (IsServer)
            base.OnNetworkDespawn();
        else if (GetComponentInChildren<ParticleSystem>() is { } trail)
            trail.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }
}
