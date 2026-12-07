using UnityEngine;

public class KitchenFightersManager : MonoBehaviour
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        if (PlayerRoster.Local == null)
        {
            Debug.Log("No active multiplayer session!");
            return;
        }
        /*
        foreach (var player in PlayerRoster.Local.Snapshot())
        {
            Debug.Log($"{player.PlayerId}: {player.Username} - Team {player.Team}");
        }
        */
    }

    // Update is called once per frame
    void Update()
    {
        
    }
}
