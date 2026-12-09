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
        Vector3 cameraRotation = cameraToFollow.transform.rotation.eulerAngles;

        // Debug.Log("Camera Position: " + cameraPosition);
        // Debug.Log("Plane Position: " + planePosition);
        // Debug.Log("Camera Rotation: " + cameraRotation);
        // Debug.Log("Plane Rotation: " + transform.rotation.eulerAngles);
        
        cameraToFollow.transform.position = cameraPosition;
        cameraRotation.y = transform.eulerAngles.y;
        
        // Debug.Log("Plane rotation in the y: " + transform.rotation.eulerAngles.y);
        
        Vector3 lookDirection = planePosition - cameraPosition;
        Debug.Log("Look Direction: " + lookDirection);
        
        // this camera variable looks at the plane without changing the y
        Vector3 newLookDirection = new Vector3(lookDirection.x, 0.0f, lookDirection.z);
        
        // this camera variable rotates the camera in the y direction when the plane turns
        // the x and z rotation need to not change
        Vector3 newCameraRotation = new Vector3(0.0f, cameraRotation.y, 0.0f);
        
        Vector3 newCameraLookDirection = Quaternion.Euler(newCameraRotation) * Vector3.right;
        
        // preserve the lookDirection of the y
        Vector3 lookDirectionYCopy = new Vector3(0.0f, newCameraRotation.y, 0.0f);
        
        Vector3 finalLookDirection = newLookDirection + newCameraLookDirection;
        
        if (lookDirection.sqrMagnitude > 0f)
        { 
            cameraToFollow.transform.rotation = 
                Quaternion.LookRotation(finalLookDirection, Vector3.up);
            
            // cameraToFollow.transform.rotation = 
            //     Quaternion.LookRotation(cameraRotation, Vector3.up);
        }
    }
}