using UnityEngine;
using UnityEngine.AI;
using Unity.Netcode;

public class ArcadeMonster : NetworkBehaviour
{
    [Header("Monster Properties")]
    [SerializeField] private float speed = 5f;
    private float detectionRange = 10f;

    [Header("Monster Camera")]
    [SerializeField] private Camera monsterCamera;

    [Header("Arcade Map")]
    [SerializeField] private Transform arcadeMap;

    [Header("Other Variables")]
    private ArcadeGameManager gameManager;

    private NavMeshAgent monsterAgent;

    private ArcadePlayer targetPlayer;

    private float changeDirectionTimer = 3f;

    private void Awake()
    {
        monsterAgent = GetComponent<NavMeshAgent>();

        monsterAgent.enabled = false;

        monsterCamera.enabled = false;
    }

    public override void OnNetworkSpawn()
    {
        if (!IsServer)
        {
            return;
        }

        gameManager = FindAnyObjectByType<ArcadeGameManager>();

        monsterAgent.enabled = true;

        monsterAgent.speed = speed;

        ChangeDirection();
    }

    private void Update()
    {
        if (!IsServer || !IsSpawned)
        {
            return;
        }

        if (!monsterAgent.isOnNavMesh)
        {
            return;
        }

        if (!gameManager.GameStarted || gameManager.GameEnded)
        {
            monsterAgent.isStopped = true;

            return;
        }

        monsterAgent.isStopped = false;

        if (targetPlayer != null && !targetPlayer.IsSpawned)
        {
            targetPlayer = null;

            ChangeDirection();
        }

        if (targetPlayer == null)
        {
            FindNearestPlayer();
        }

        if (targetPlayer != null)
        {
            ChasePlayer();
        }
        else
        {
            Roam();
        }
    }

    private void FindNearestPlayer()
    {
        ArcadePlayer[] players = FindObjectsByType<ArcadePlayer>(FindObjectsSortMode.None);

        float closestDistance = detectionRange;

        foreach (ArcadePlayer player in players)
        {
            if (!player.IsSpawned)
            {
                continue;
            }

            float distance = Vector3.Distance(transform.position, player.transform.position);

            if (distance < closestDistance && CanSeePlayer(player))
            {
                closestDistance = distance;

                targetPlayer = player;
            }
        }
    }

    private bool CanSeePlayer(ArcadePlayer player)
    {
        Vector3 playerPosition = player.transform.position + Vector3.up;

        Vector3 cameraView = monsterCamera.WorldToViewportPoint(playerPosition);

        if (cameraView.z <= 0f || cameraView.x < 0f || cameraView.x > 1f || cameraView.y < 0f || cameraView.y > 1f)
        {
            return false;
        }

        Vector3 direction = playerPosition - monsterCamera.transform.position;

        if (Physics.Raycast(monsterCamera.transform.position, direction.normalized, out RaycastHit hit, direction.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            ArcadePlayer detectedPlayer = hit.collider.GetComponentInParent<ArcadePlayer>();

            return detectedPlayer == player;
        }

        return false;
    }

    private void ChasePlayer()
    {
        if (NavMesh.SamplePosition(targetPlayer.transform.position, out NavMeshHit hit, 3f, monsterAgent.areaMask))
        {
            monsterAgent.SetDestination(hit.position);
        }
    }

    private void Roam()
    {
        changeDirectionTimer -= Time.deltaTime;

        if (changeDirectionTimer <= 0f || (!monsterAgent.pathPending && monsterAgent.remainingDistance <= 0.5f))
        {
            ChangeDirection();
        }
    }

    private void ChangeDirection()
    {
        if (!monsterAgent.isOnNavMesh)
        {
            return;
        }

        float randomX = Random.Range(-15f, 15f);
        float randomZ = Random.Range(-15f, 15f);

        Vector3 randomPosition = transform.position + new Vector3(randomX, 0f, randomZ);

        if (NavMesh.SamplePosition(randomPosition, out NavMeshHit hit, 10f, monsterAgent.areaMask))
        {
            monsterAgent.SetDestination(hit.position);
        }

        changeDirectionTimer = 3f;
    }

    // private void OnCollisionEnter(Collision collision)
    // {
    //     if (!IsServer || !gameManager.GameStarted || gameManager.GameEnded)
    //     {
    //         return;
    //     }
    //
    //     ArcadePlayer player =
    //         collision.gameObject.GetComponentInParent<ArcadePlayer>();
    //
    //     if (player != null && player.IsSpawned)
    //     {
    //         gameManager.playerDiedTMP.text =
    //             $"Monster Has Killed {player.name}!";
    //
    //         player.NetworkObject.Despawn(true);
    //
    //         targetPlayer = null;
    //
    //         gameManager.CheckAllPlayerStatus();
    //     }
    // }
}