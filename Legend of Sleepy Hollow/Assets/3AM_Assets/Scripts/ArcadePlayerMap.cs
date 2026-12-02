using UnityEngine;
using Unity.Netcode;
using System.Collections.Generic;

public class ArcadePlayerMap : MonoBehaviour
{
    [Header("Arcade Map")]
    [SerializeField] private Transform arcadeMap;
    private float arcadeMapWidth = 150f;
    private float arcadeMapHeight = 150f;

    [Header("Player Tracker")]
    [SerializeField] private RectTransform playerTracker;

    [Header("Monster Tracker")]
    [SerializeField] private RectTransform monsterTracker;

    [Header("Other Variables")]
    private Dictionary<ulong, RectTransform> playerTrackers = new Dictionary<ulong, RectTransform>();
    private Dictionary<ulong, RectTransform> monsterTrackers = new Dictionary<ulong, RectTransform>();

    private RectTransform arcadeMapRect;

    private void Awake()
    {
        arcadeMapRect = GetComponent<RectTransform>();
    }

    private void Update()
    {
        if (NetworkManager.Singleton == null ||
            !NetworkManager.Singleton.IsListening)
        {
            return;
        }

        TrackPlayers();
        TrackMonsters();
    }

    private void TrackPlayers()
    {
        ArcadePlayer[] players = FindObjectsByType<ArcadePlayer>(
            FindObjectsSortMode.None
        );

        List<ulong> activePlayers = new List<ulong>();

        foreach (ArcadePlayer player in players)
        {
            if (!player.IsSpawned)
            {
                continue;
            }

            ulong playerId = player.NetworkObjectId;

            activePlayers.Add(playerId);

            if (!playerTrackers.ContainsKey(playerId))
            {
                RectTransform newPlayerTracker = Instantiate(
                    playerTracker, arcadeMapRect
                );

                newPlayerTracker.gameObject.SetActive(true);

                playerTrackers.Add(playerId, newPlayerTracker);
            }

            UpdateTrackerPosition(
                player.transform,
                playerTrackers[playerId]
            );
        }

        // Remove trackers for players that no longer exist.
        RemoveTrackers(playerTrackers, activePlayers);
    }

    private void TrackMonsters()
    {
        ArcadeMonster[] monsters = FindObjectsByType<ArcadeMonster>(
            FindObjectsSortMode.None
        );

        List<ulong> activeMonsters = new List<ulong>();

        foreach (ArcadeMonster monster in monsters)
        {
            if (!monster.IsSpawned)
            {
                continue;
            }

            ulong monsterId = monster.NetworkObjectId;

            activeMonsters.Add(monsterId);

            // Create a tracker for each monster.
            if (!monsterTrackers.ContainsKey(monsterId))
            {
                RectTransform newMonsterTracker = Instantiate(
                    monsterTracker, arcadeMapRect
                );

                newMonsterTracker.gameObject.SetActive(true);

                monsterTrackers.Add(monsterId, newMonsterTracker);
            }

            // Update the monster's position on the map.
            UpdateTrackerPosition(
                monster.transform,
                monsterTrackers[monsterId]
            );
        }

        // Remove trackers for monsters that no longer exist.
        RemoveTrackers(monsterTrackers, activeMonsters);
    }

    private void UpdateTrackerPosition(
        Transform target, RectTransform tracker)
    {
        Vector3 position = arcadeMap.InverseTransformPoint(
            target.position
        );

        float x = Mathf.Clamp(
            position.x / arcadeMapWidth, -0.5f, 0.5f
        );

        float y = Mathf.Clamp(
            position.z / arcadeMapHeight, -0.5f, 0.5f
        );

        float arcadeMapX = x * arcadeMapRect.rect.width;
        float arcadeMapY = y * arcadeMapRect.rect.height;

        tracker.anchoredPosition = new Vector2(
            arcadeMapX, arcadeMapY
        );

        tracker.localRotation = Quaternion.identity;
    }

    private void RemoveTrackers(
        Dictionary<ulong, RectTransform> trackers,
        List<ulong> activeObjects)
    {
        List<ulong> removedObjects = new List<ulong>();

        foreach (ulong objectId in trackers.Keys)
        {
            if (!activeObjects.Contains(objectId))
            {
                removedObjects.Add(objectId);
            }
        }

        foreach (ulong objectId in removedObjects)
        {
            Destroy(trackers[objectId].gameObject);

            trackers.Remove(objectId);
        }
    }
}


// using UnityEngine;
// using Unity.Netcode;
// using System.Collections.Generic;

// public class ArcadePlayerMap : MonoBehaviour
// {
//     [Header("Arcade Map")]
//     [SerializeField] private Transform arcadeMap;
//     private float arcadeMapWidth = 150f;
//     private float arcadeMapHeight = 150f;

//     [Header("Player Tracker")]
//     [SerializeField] private RectTransform playerTracker;

//     [Header("Monster Tracker")]
//     [SerializeField] private RectTransform monsterTracker;

//     [Header("Other Variables")]
//     private Dictionary<ulong, RectTransform> playerTrackers = new Dictionary<ulong, RectTransform>();
//     private Dictionary<ulong, RectTransform> monsterTrackers = new Dictionary<ulong, RectTransform>();

//     private RectTransform arcadeMapRect;

//     private void Awake()
//     {
//         arcadeMapRect = GetComponent<RectTransform>();
//     }

//     private void Update()
//     {
//         if (NetworkManager.Singleton == null)
//         {
//             return;
//         }

//         foreach (NetworkClient client in NetworkManager.Singleton.ConnectedClientsList)
//         {
//             if (client.PlayerObject == null)
//             {
//                 continue;
//             }

//             ulong playerId = client.ClientId;

//             Transform player = client.PlayerObject.transform;

//             if (!playerTrackers.ContainsKey(playerId))
//             {
//                 RectTransform newPlayerTracker = Instantiate(playerTracker, arcadeMapRect);

//                 newPlayerTracker.gameObject.SetActive(true);

//                 playerTrackers.Add(playerId, newPlayerTracker);
//             }

//             Vector3 position = arcadeMap.InverseTransformPoint(player.position);

//             float x = Mathf.Clamp(position.x / arcadeMapWidth, -0.5f, 0.5f);
//             float y = Mathf.Clamp(position.z / arcadeMapHeight, -0.5f, 0.5f);

//             float arcadeMapX = x * arcadeMapRect.rect.width;
//             float arcadeMapY = y * arcadeMapRect.rect.height;

//             playerTrackers[playerId].anchoredPosition = new Vector2(arcadeMapX, arcadeMapY);
//             playerTrackers[playerId].localRotation = Quaternion.identity;
//         }

//         List<ulong> disconnectedArcadePlayers = new List<ulong>();

//         foreach (ulong playerId in playerTrackers.Keys)
//         {
//             bool arcadePlayerExists = false;

//             foreach (NetworkClient client in NetworkManager.Singleton.ConnectedClientsList)
//             {
//                 if (client.ClientId == playerId && client.PlayerObject != null)
//                 {
//                     arcadePlayerExists = true;
                    
//                     break;
//                 }
//             }

//             if (!arcadePlayerExists)
//             {
//                 disconnectedArcadePlayers.Add(playerId);
//             }
//         }

//         foreach (ulong playerId in disconnectedArcadePlayers)
//         {
//             Destroy(playerTrackers[playerId].gameObject);

//             playerTrackers.Remove(playerId);
//         }
//     }
// }