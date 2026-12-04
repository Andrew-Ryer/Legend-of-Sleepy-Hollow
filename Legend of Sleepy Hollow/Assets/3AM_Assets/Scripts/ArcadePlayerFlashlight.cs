using UnityEngine;
using Unity.Netcode;

public class ArcadePlayerFlashlight : NetworkBehaviour
{
    [Header("ArcadePlayer Head")]
    [SerializeField] private Transform arcadePlayerHead;

    private NetworkVariable<Quaternion> flashlightRotation =
        new NetworkVariable<Quaternion>(
            Quaternion.identity,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Owner
        );

    private void Update()
    {
        if (!IsSpawned)
        {
            return;
        }

        if (IsOwner)
        {
            transform.rotation = arcadePlayerHead.rotation;

            flashlightRotation.Value = transform.rotation;
        }
        else
        {
            transform.rotation = flashlightRotation.Value;
        }
    }
}

// using UnityEngine;
// using Unity.Netcode;

// public class ArcadePlayerFlashlight : MonoBehaviour
// {
//     [Header("ArcadePlayer Head")]
//     [SerializeField] private Transform arcadePlayerHead;

//     private void Update()
//     {
//         transform.rotation = arcadePlayerHead.rotation;
//     }
// }