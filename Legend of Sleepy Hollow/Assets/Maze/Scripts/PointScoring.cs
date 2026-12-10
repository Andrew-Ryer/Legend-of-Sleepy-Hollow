using UnityEngine;

public static class PointScoring
{
    const int pointsMult = 25;
    const int WinnerPoints = 4;

    public static void AwardMatchPoints(ulong winnerClientId)
    {
        PlayerRoster roster = PlayerRoster.Local;

        MazePlayerController[] players = Object.FindObjectsByType<MazePlayerController>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None
        );
        foreach (MazePlayerController player in players)
        {
            if (!player.IsSpawned)
                continue;

            ulong clientId = player.OwnerClientId;
            bool isWinner = clientId == winnerClientId;

            int points = isWinner ? WinnerPoints : player.CornersTouched;
            if (points <= 0)
                continue;

            PlayerRosterEntry? entry = roster.FindByClientId(clientId);

            PlayerRoster.AddPoints(entry.Value.PlayerId, points * pointsMult);
        }
    }
}
