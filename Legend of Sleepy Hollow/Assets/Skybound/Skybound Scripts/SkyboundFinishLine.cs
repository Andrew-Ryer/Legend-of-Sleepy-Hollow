using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;
using System.Text;
using TMPro;

public class SkyboundFinishLine : NetworkBehaviour
{
    [SerializeField] private TextMeshProUGUI rankingsText;
    private List<ulong> finishedPlayerIds = new List<ulong>();
    private List<ulong> dnfPlayerIds = new List<ulong>();
    private HashSet<ulong> processedPlayers = new HashSet<ulong>();
    private int currentPointAmount;

    private const int TotalSlots = 8;

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            SkyboundTimer.OnTimerEnded += EndGame;
            SkyboundGamemanager.OnGameStarted += StartRaceServer;
        }
    }

    public override void OnNetworkDespawn()
    {
        if (IsServer)
        {
            SkyboundTimer.OnTimerEnded -= EndGame;
            SkyboundGamemanager.OnGameStarted -= StartRaceServer;
        }
    }

    public void StartRaceServer()
    {
        if (!IsServer || !gameObject.activeInHierarchy) return;
        finishedPlayerIds.Clear();
        dnfPlayerIds.Clear();
        processedPlayers.Clear();
        HideFinishUiClientRpc();
        currentPointAmount = 100;

        Debug.Log("Server: Race has officially started!");
    }

    [Rpc(SendTo.Everyone)]
    private void HideFinishUiClientRpc()
    {
        if (rankingsText != null && rankingsText.transform.parent != null)
        {
            rankingsText.transform.parent.gameObject.SetActive(false);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        Debug.Log("Entered");
        if (!IsServer || !IsSpawned) return;

        SkyboundPlayerController player = other.GetComponentInChildren<SkyboundPlayerController>();

        if (player != null)
        {
            ulong clientId = player.OwnerClientId;

            if (!processedPlayers.Contains(clientId))
            {
                processedPlayers.Add(clientId);
                finishedPlayerIds.Add(clientId);

                Debug.Log($"Server: Player {GetPlayerDisplayName(clientId)} (client {clientId}) crossed the finish line in position {finishedPlayerIds.Count}!");

                if (finishedPlayerIds.Count == 1)
                {
                    SkyboundTimer timer = SkyboundTimer.Instance;
                    timer.firstFinish();
                }

                if (NetworkManager.Singleton != null && finishedPlayerIds.Count >= NetworkManager.Singleton.ConnectedClientsIds.Count)
                {
                    SkyboundTimer timer = SkyboundTimer.Instance;
                    timer.StopTimer();
                }
            }
        }
    }

    private PlayerRosterEntry? GetRosterEntry(ulong clientId)
    {
        return PlayerRoster.Local != null
            ? PlayerRoster.Local.FindByClientId(clientId)
            : null;
    }

    private string GetPlayerDisplayName(ulong clientId, PlayerRosterEntry? entry = null)
    {
        entry ??= GetRosterEntry(clientId);

        if (entry.HasValue && !string.IsNullOrWhiteSpace(entry.Value.Username))
        {
            return entry.Value.Username.Trim();
        }

        return $"Player {clientId}";
    }

    private string GetPlayerTeamLabel(ulong clientId, PlayerRosterEntry? entry = null)
    {
        entry ??= GetRosterEntry(clientId);

        if (entry.HasValue)
        {
            return entry.Value.Team.ToString();
        }

        return "No Team";
    }

    private string FormatRankingRow(int rank, ulong clientId, int points)
    {
        PlayerRosterEntry? entry = GetRosterEntry(clientId);
        string playerName = GetPlayerDisplayName(clientId, entry);
        string teamLabel = GetPlayerTeamLabel(clientId, entry);

        return $"<nobr>{rank}. {playerName} [{teamLabel}] - {points}</nobr>";
    }

    private void EndGame(int reason)
    {
        if (!IsServer) return;
        dnfPlayerIds.Clear();
        if (reason == 1 && NetworkManager.Singleton != null)
        {
            foreach (ulong clientId in NetworkManager.Singleton.ConnectedClientsIds)
            {
                if (!processedPlayers.Contains(clientId))
                {
                    processedPlayers.Add(clientId);
                    dnfPlayerIds.Add(clientId);
                }
            }
        }

        ulong[] finishedArray = finishedPlayerIds.ToArray();
        ulong[] dnfArray = dnfPlayerIds.ToArray();

        // Award points to all finishers first.
        for (int i = 0; i < finishedArray.Length; i++)
        {
            ulong clientId = finishedArray[i];
            PlayerRosterEntry? entry = GetRosterEntry(clientId);
            int pointsEarned = Mathf.Max(currentPointAmount - i * 8, 50);
            int targetPlayerId = entry.HasValue ? entry.Value.PlayerId : (int)clientId;

            PlayerRoster.AddPoints(targetPlayerId, pointsEarned);
            Debug.Log($"Awarding {pointsEarned} pts to {GetPlayerDisplayName(clientId, entry)} (client {clientId})");
        }

        bool hasDnf = reason == 1 && dnfArray.Length > 0;
        int dnfStartIndex = hasDnf ? Mathf.Clamp(TotalSlots - dnfArray.Length, 0, TotalSlots) : TotalSlots;

        StringBuilder sb = new StringBuilder();
        int dnfCursor = 0;

        for (int slotIndex = 0; slotIndex < TotalSlots; slotIndex++)
        {
            if (hasDnf && slotIndex == dnfStartIndex)
            {
                sb.AppendLine("DNF:");
            }

            int rank = slotIndex + 1;

            if (hasDnf && slotIndex >= dnfStartIndex && dnfCursor < dnfArray.Length)
            {
                sb.AppendLine(FormatRankingRow(rank, dnfArray[dnfCursor], 0));
                dnfCursor++;
            }
            else if (slotIndex < finishedArray.Length)
            {
                int pointsEarned = Mathf.Max(currentPointAmount - slotIndex * 8, 50);
                sb.AppendLine(FormatRankingRow(rank, finishedArray[slotIndex], pointsEarned));
            }
            else
            {
                sb.AppendLine($"{rank}.");
            }
        }

        string finalText = sb.ToString().TrimEnd();
        ShowFinishUiClientRpc(finalText);
        Debug.Log(finalText);
    }

    [Rpc(SendTo.Everyone)]
    private void ShowFinishUiClientRpc(string text)
    {
        if (rankingsText != null)
        {
            if (rankingsText.transform.parent != null)
            {
                rankingsText.transform.parent.gameObject.SetActive(true);
            }
            rankingsText.SetText(text);
        }
    }
}