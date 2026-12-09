using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using static UnityEngine.EventSystems.EventTrigger;
public class KitchenTimer : NetworkBehaviour
{
    [SerializeField] private float timer = 5f;
    [SerializeField] private float timerSwitch = 5f;
    private NetworkVariable<float> timerSwitcher = new NetworkVariable<float>();
    private NetworkVariable<float> timer1 = new NetworkVariable<float>();
    private NetworkVariable<bool> timerCheck = new NetworkVariable<bool>();
    public NetworkVariable<int> fireCount = new NetworkVariable<int>();
    public NetworkVariable<int> allScores = new NetworkVariable<int>();
    [SerializeField] public TextMeshProUGUI textMeshProUGUI;
    private int RNG;
    private bool pointsAwarded = false;
    private NetworkVariable<bool> winnerDecided = new NetworkVariable<bool>();
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            fireCount.Value = 4;
        }
        textMeshProUGUI.text = "";
        textMeshProUGUI.gameObject.SetActive(false);
        winnerDecided.Value = false;
    }

    // Update is called once per frame
    private void Update()
    {
        if (!IsServer) return;

        if (NetworkManager.Singleton.ConnectedClients.Count >= 2)
        {
            //Debug.Log("Timer Ready!.");
            if (!timerCheck.Value)
            {
                timer1.Value = timer;
                timerCheck.Value = true;
                timerSwitcher.Value = timerSwitch;
            }
        }
        else
        {
            {
                timerCheck.Value = false;
                timer1.Value = timer;
            }
        }

        if (winnerDecided.Value)
        {
            timerSwitcher.Value -= Time.deltaTime;

            if (timerSwitcher.Value <= 0)
            {
                timerSwitcher.Value = 0;
                //NetworkManager.Singleton.SceneManager.LoadScene("OverworldJ",UnityEngine.SceneManagement.LoadSceneMode.Single);

            }
        }

        if (timerCheck.Value)
        {
            timer1.Value -= Time.deltaTime;

            if (timer1.Value <= 0) {
                timer1.Value = 0;

                CheckWinner();
                
            }
        }
    }

    public void CheckWinner()
    {

        if (!IsServer) return;

        WaterGun_KF[] playerTotal = FindObjectsByType<WaterGun_KF>(FindObjectsSortMode.None);
        List<WaterGun_KF> tieBreakerChecker = new  List<WaterGun_KF>();
        int highestScore = -1; // set a base score
        ulong winnerId = ulong.MaxValue;
        bool tie = false;

        foreach (WaterGun_KF player in playerTotal) //All players will go into a list. This will determine it all...
        {
            int score = player.playerScore.Value;
            if (score > highestScore)
            {
                tieBreakerChecker.Clear();
                tieBreakerChecker.Add(player);
                highestScore = score;
                winnerId = player.OwnerClientId; //the winner id.
                tie = false;
            } else if (score == highestScore)
            {
                tie = true;
                tieBreakerChecker.Add(player);
            }
        }

        if (tie)
        {
            Debug.Log("We need a tiebreaker");
            RNG = Random.Range(0, tieBreakerChecker.Count);
            Debug.Log(RNG);
            winnerId = tieBreakerChecker[RNG].OwnerClientId;
            winnerClientTieBreakerRpc(winnerId, highestScore);
            winnerDecided.Value = true;

        } else
        {
            winnerClientRpc(winnerId,highestScore);
            winnerDecided.Value = true;
        }
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void winnerClientRpc(ulong winnerId, int highestScore)
    {
        textMeshProUGUI.gameObject.SetActive(true);
        var entry = PlayerRoster.Local?.FindByClientId(winnerId);
        textMeshProUGUI.text = "Our Winner... " + entry.Value.Username + ". Their score was: " + highestScore;
        AwardWinnerPoints(winnerId);
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void winnerClientTieBreakerRpc(ulong winnerId, int highestScore)
    {
        textMeshProUGUI.gameObject.SetActive(true);
        var entry = PlayerRoster.Local?.FindByClientId(winnerId);
        //textMeshProUGUI.text = "Our Winner... Player " + winnerId + ". Their score was: " + highestScore;
        textMeshProUGUI.text = "TIE BREAKER! \n Through decision...The winner is: " + entry.Value.Username + ". \n Tiebreaker score was: " + highestScore;
        AwardWinnerPoints(winnerId);
    }

    private void AwardWinnerPoints(ulong winnerClientId)
    {
        if (pointsAwarded)
            return;
        var entry = PlayerRoster.Local?.FindByClientId(winnerClientId);
        if (!entry.HasValue)
        {
            StartCoroutine(RetryAwardPoints(winnerClientId));
            return;
        }
        pointsAwarded = true;
        PlayerRoster.AddPoints(entry.Value.PlayerId, 10);
        Debug.Log($"Awarded 10 points to {entry.Value.Username}");

    }

    private System.Collections.IEnumerator RetryAwardPoints(ulong winnerClientId)
    {
        yield return new WaitForSeconds(1f);
        var entry = PlayerRoster.Local?.FindByClientId(winnerClientId);
        if (!entry.HasValue)
        {
            yield break;
        }
        pointsAwarded = true;
        PlayerRoster.AddPoints(entry.Value.PlayerId, 10);
        Debug.Log($"Awarded 10 points to {entry.Value.Username}");
    }
}
