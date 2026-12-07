using Unity.Netcode;

/* One row of the shared roster: stable player id, username, team, points. */

[System.Serializable]
public struct PlayerRosterEntry : INetworkSerializable
{
    public ulong ClientId;
    public int PlayerId;
    public GameTeam Team;
    public byte ColorIndex;
    public int Points;
    public int MortalPoints;
    public int GhostPoints;
    public string Username;

    internal void AddPoints(int points)
    {
        Points += points;
        if (Team == GameTeam.Mortal) MortalPoints += points;
        else GhostPoints += points;
    }

    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        serializer.SerializeValue(ref ClientId);
        serializer.SerializeValue(ref PlayerId);
        serializer.SerializeValue(ref Team);
        serializer.SerializeValue(ref ColorIndex);
        serializer.SerializeValue(ref Points);
        serializer.SerializeValue(ref MortalPoints);
        serializer.SerializeValue(ref GhostPoints);
        serializer.SerializeValue(ref Username);
    }
}
