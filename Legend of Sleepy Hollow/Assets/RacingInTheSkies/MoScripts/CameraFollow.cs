using Unity.Netcode;
using UnityEngine;

public class CameraFollow : NetworkBehaviour
{
    [SerializeField] private Vector3 cameraOffset = new Vector3(-5f, 1f, 0f);

    private Camera cameraToFollow;
    private Vector3 startingCameraPosition;
    private Quaternion startingCameraRotation;
    private bool isFollowing;

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (!IsOwner)
            return;

        cameraToFollow = Camera.main;

        if (cameraToFollow == null)
            return;

        startingCameraPosition = cameraToFollow.transform.position;
        startingCameraRotation = cameraToFollow.transform.rotation;
        isFollowing = true;
    }

    public override void OnNetworkDespawn()
    {
        isFollowing = false;

        if (cameraToFollow != null)
        {
            cameraToFollow.transform.position = startingCameraPosition;
            cameraToFollow.transform.rotation = startingCameraRotation;
            cameraToFollow = null;
        }

        base.OnNetworkDespawn();
    }

    private void LateUpdate()
    {
        if (!isFollowing || !IsSpawned || cameraToFollow == null)
            return;

        Vector3 planePosition = transform.position;
        Vector3 cameraPosition = planePosition + cameraOffset;

        cameraToFollow.transform.position = cameraPosition;

        Vector3 lookDirection = planePosition - cameraPosition;
        if (lookDirection.sqrMagnitude > 0f)
        {
            cameraToFollow.transform.rotation =
                Quaternion.LookRotation(lookDirection, Vector3.up);
        }
    }
}