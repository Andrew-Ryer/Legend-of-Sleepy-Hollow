using UnityEngine;
using Unity.Netcode;
using TMPro;

public class ShellScoring_SS : NetworkBehaviour
{
    // [SerializeField] TextMeshProUGUI scoreText;
    int totalPoints = 0;

    [Header("Detection")]
    [SerializeField] Vector3 _offset = new Vector3();
    [SerializeField] Vector3 _halfExtends;
    private Quaternion _orientation = Quaternion.identity;
    [SerializeField] LayerMask _pickupLayer;
    bool spawned;



    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        spawned = true;
        Debug.Log($"Owner ID: {OwnerClientId}");
    }

    public override void OnNetworkDespawn()
    {        
        base.OnNetworkDespawn();
    }

    void Update()
    {
        if (spawned)
            TrackShellScore();
    }

    void TrackShellScore()
    {
        if (!IsServer) return;
        Collider[] candidates = Physics.OverlapBox(transform.position + _offset, _halfExtends, _orientation, _pickupLayer);

        totalPoints = 0;

        foreach(Collider c in candidates)
        {
            // Debug.Log(c);
            
            NetworkObject netObj = c.GetComponentInParent<NetworkObject>();
            if (netObj == null) continue;
            
            // Debug.Log(netObj);

            if (!netObj.TryGetComponent(out ItemPickup_SS item)) continue;
                        
            if (item.ReturnObjectType() == ObjectType_SS.SandDollar)
                totalPoints += 50;

            if (item.ReturnObjectType() == ObjectType_SS.Scallop)
                totalPoints += 35;

            if (item.ReturnObjectType() == ObjectType_SS.Sundial)
                totalPoints += 20;

            if (item.ReturnObjectType() == ObjectType_SS.Clam)
                totalPoints += 10;

            // Debug.Log(totalPoints);
        }
        Debug.Log(totalPoints);
    }

    public int SendPoints()
    {
        return totalPoints;
    }

    // private void OnDrawGizmosSelected()
    // {
    //     Gizmos.color = Color.green;
    //     Gizmos.matrix = Matrix4x4.TRS(transform.position + _offset, transform.rotation, Vector3.one);

    //     Gizmos.DrawWireCube(Vector3.zero, _halfExtends * 2f);
    // }

    
    
}
