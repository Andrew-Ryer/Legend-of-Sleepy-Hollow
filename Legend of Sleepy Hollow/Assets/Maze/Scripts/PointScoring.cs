using UnityEngine;

public static class PointScoring
{
    const int WinnerPoints = 4;

    public static void AwardMatchPoints(ulong winnerClientId)
    {
        PlayerRoster roster = PlayerRoster.Local;
        if (roster == null)
        {
            Debug.LogWarning(
                "Maze scoring: no shared PlayerRoster is available; match points cannot be saved to the Overworld."
            );
            return;
        }

        bool winnerFound = false;
        MazePlayerController[] players = Object.FindObjectsByType<MazePlayerController>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None
        );
        foreach (MazePlayerController player in players)
        {
            if (!player.IsSpawned) continue;

            ulong clientId = player.OwnerClientId;
            bool isWinner = clientId == winnerClientId;
            if (isWinner) winnerFound = true;

            int points = isWinner ? WinnerPoints : player.CornersTouched;
            if (points <= 0) continue;

            PlayerRosterEntry? entry = roster.FindByClientId(clientId);
            if (!entry.HasValue)
            {
                Debug.LogWarning(
                    $"Maze scoring: client {clientId} is not on the shared PlayerRoster; their points cannot be saved."
                );
                continue;
            }

            PlayerRoster.AddPoints(entry.Value.PlayerId, points);
        }

        if (!winnerFound)
            Debug.LogWarning(
                $"Maze scoring: winner client {winnerClientId} has no spawned MazePlayerController; their {WinnerPoints} points cannot be saved."
            );
    }
}
