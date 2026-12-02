using UnityEngine;

public static class PointScoring
{
    public static void AwardWinnerPoint(ulong winnerClientId)
    {
        PlayerRoster roster = PlayerRoster.Local;
        if (roster == null)
        {
            Debug.LogWarning(
                "Maze scoring: no shared PlayerRoster is available; the winner's point cannot be saved to the Overworld."
            );
            return;
        }

        PlayerRosterEntry? winner = roster.FindByClientId(winnerClientId);
        if (!winner.HasValue)
        {
            Debug.LogWarning(
                $"Maze scoring: client {winnerClientId} is not on the shared PlayerRoster; the winner's point cannot be saved."
            );
            return;
        }

        PlayerRoster.AddPoints(winner.Value.PlayerId, 1);
    }
}
