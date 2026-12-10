using Unity.Netcode;
using UnityEngine;

public class CameraFollow : NetworkBehaviour
{
    [SerializeField] private Vector3 cameraOffset = new Vector3(-5f, 1f, 0f);
    Vector3 horizontalDirection;
    
    private Camera cameraToFollow;
    private Vector3 startingCameraPosition;
    private Quaternion startingCameraRotation;
    private bool isFollowing;
    bool horizDirInitialized =  false;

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
        
        // keep the camera's z position
        // close to the plane within 1 
        // stay behind the tail
        // after the plane turns
        // Vector3 fixedCameraPosition = ;
        
        cameraToFollow.transform.position = cameraPosition;
        Vector3 lookDirection = planePosition - cameraPosition; 
        lookDirection.Normalize();
        // Debug.Log("Look Direction: " + lookDirection);
        
        Debug.Log("Camera position: " + cameraPosition);
        Debug.Log("Plane position: " + planePosition);

        if (!horizDirInitialized)
        {
            // Debug.Log("Look Direction not initialized");
            horizontalDirection = lookDirection;
            horizDirInitialized = true;
        }
        else
        {
            // Debug.Log("Look Direction initialized");
            // camera needs to focus on the plane
            // it should look where the nose points
            // when the plane turns right from the planes nose perspective
            // then the camera rotates in the positive y direction
            // when the plane turns left 
            // then the camera rotates in the negative y direction
            // we need the camera y rotational direction to be saved
            // and not overrided so it needs to be copied
            // the camera in the y position is currently fine 
        
            // this camera faces the same horizontal direction 
            // as the plane's nose
            Vector3 planeNoseDirection = transform.right;
        
            Vector3 planesHorizontalNoseDirection = new Vector3(planeNoseDirection.x, 0, planeNoseDirection.z);
            // Debug.Log("Plane's horizontal nose direction: " + planesHorizontalNoseDirection);
        
            // The final look direction of the camera 
            Vector3 finalLookDirection = new Vector3(planesHorizontalNoseDirection.x, lookDirection.y, planesHorizontalNoseDirection.z);
            // Debug.Log("Final look direction: " + finalLookDirection);
        
            horizontalDirection = Vector3.Slerp(horizontalDirection, finalLookDirection, Time.deltaTime);
            // Debug.Log(horizontalDirection);
        
            if (lookDirection.sqrMagnitude > 0f)
            { 
                cameraToFollow.transform.rotation = 
                    Quaternion.LookRotation(horizontalDirection, Vector3.up);
            
                // cameraToFollow.transform.rotation = 
                //     Quaternion.LookRotation(cameraRotation, Vector3.up);
            }
        }
    }
}