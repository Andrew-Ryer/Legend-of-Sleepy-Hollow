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


// using System;
// using Unity.Netcode;
// using UnityEngine;
//
// /*
//  * FollowCamera holds the camera at a fixed offset from a target. The offset is
//  * set in the inspector; the owning player assigns itself as the target when it
//  * spawns. Purely local and presentational, so this is a plain MonoBehaviour.
//  */
//
//
//
// public class CameraFollow : NetworkBehaviour
// {
//     private Camera camera;
//     Vector3 planePosition;
//     Vector3 cameraPosition;
//
//     /*private void Update()
//     {
//         Debug.Log("Camera: " + camera.transform.position);
//         Debug.Log("Plane: " + transform.position);
//     }*/
//
//     public override void OnNetworkSpawn()
//     {
//         base.OnNetworkSpawn();
//         if (IsOwner == false)
//             return;
//         
//         camera = Camera.main;
//     }
//
//     public override void OnNetworkDespawn()
//     {
//         if (IsOwner && camera != null)
//         {
//             // camera.transform.position = originPosition;
//         }
//         
//         base.OnNetworkDespawn();
//     }
//
//     private void LateUpdate()
//     {
//         if (IsOwner && camera != null)
//         {
//             planePosition = transform.position;
//             cameraPosition = planePosition - transform.right * 5f + transform.up * 1f; 
//             camera.transform.position = cameraPosition;
//             Vector3 lookDirection = planePosition - cameraPosition;
//             camera.transform.rotation =  Quaternion.LookRotation(lookDirection);
//         }
//     }
// }