using System;
using UnityEngine;
using Unity.Netcode;

public class CartOwnership_SS : NetworkBehaviour
{
    [SerializeField] ObjectType_SS type;
    [SerializeField] GameObject model;
    [SerializeField] NetworkObject prefab;
    [SerializeField] Vector3 _offset;


    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (IsOwner)
        {
            RequestCartOwnershipRpc(OwnerClientId);
            Debug.Log($"Owner ID: {OwnerClientId}");
        }
        
    }

    public override void OnNetworkDespawn()
    {
        base.OnNetworkPreDespawn();
    }
    

    [Rpc(SendTo.Server)]
    void RequestCartOwnershipRpc(ulong cartNetworkId)
    {

        NetworkObject cartObj = Instantiate(prefab, position: transform.position + _offset, rotation: Quaternion.Euler(0, 180, 0));
        
        cartObj.SpawnWithOwnership(cartNetworkId, true);
            
    }


}
