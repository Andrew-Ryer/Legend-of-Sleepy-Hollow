using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.EventSystems.EventTrigger;
public class KitchenTimer : NetworkBehaviour
{
    [SerializeField] private float timer = 5f;
    [SerializeField] private float timerSwitch = 5f;
    private NetworkVariable<float> timerSwitcher = new NetworkVariable<float>();
    private NetworkVariable<float> timer1 = new NetworkVariable<float>();
    private NetworkVariable<float> countDownTimer = new NetworkVariable<float>();
    private NetworkVariable<bool> timerCheck = new NetworkVariable<bool>();
    public NetworkVariable<int> fireCount = new NetworkVariable<int>();
    public NetworkVariable<int> allScores = new NetworkVariable<int>();
    [SerializeField] public TextMeshProUGUI textMeshProUGUI;
    private int RNG;
    private bool pointsAwarded = false;
    private NetworkVariable<bool> winnerDecided = new NetworkVariable<bool>();
    [SerializeField] public TextMeshProUGUI timeText;
    public NetworkVariable<bool> countDownStarter = new NetworkVariable<bool>();
    [SerializeField] public TextMeshProUGUI countDown;
    [SerializeField] private ReturnToOverworld returnToOverworld;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    public override void OnNetworkSpawn()
    {
        /*
        if (IsServer)
        {
            //fireCount.Value = 4;
        }
        */
        textMeshProUGUI.text = "";
        textMeshProUGUI.gameObject.SetActive(false);
        winnerDecided.Value = false;
        timer1.OnValueChanged += displayTime;
        countDownTimer.Value = 6f;
        countDownTimer.OnValueChanged += displayCountdown;
        countDownStarter.Value = false;
        countDownStarter.OnValueChanged += countDownFinish;
    }

    // Update is called once per frame
    private void Update()
    {
        if (!IsServer) return;

        if (NetworkManager.Singleton.ConnectedClients.Count >= 2)
        {
            countDownTimer.Value -= Time.deltaTime;
            if (countDownTimer.Value <= 0)
            {
                countDownTimer.Value = 0;
                countDownStarter.Value = true;
            }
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
                returnToOverworld.ReturnToOverworldScene();
            }
        }

        if (countDownStarter.Value)
        {
            timer1.Value -= Time.deltaTime;
            if (timer1.Value <= 0) {
                timer1.Value = 0;
                timeText.gameObject.SetActive(false);
                CheckWinner();
            }
        }
    }
    void countDownFinish(bool oldCheck, bool newCheck)
    {
        if (newCheck)
        {
            countDown.gameObject.SetActive(false);
        }
    }
    void displayCountdown(float oldTimer, float timeToDisplay)
    {
        float time = Mathf.FloorToInt(timeToDisplay);
        countDown.text = string.Format(time.ToString());
    }
    void displayTime(float oldTimer, float timeToDisplay)
    {
        float minutes = Mathf.FloorToInt(timeToDisplay / 60);
        float seconds = Mathf.FloorToInt(timeToDisplay % 60);

        timeText.text = string.Format("{0:00}:{1:00}", minutes, seconds);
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
        PlayerRoster.AddPoints((int)winnerClientId, 100);
        Debug.Log($"Awarded 100 points to {entry.Value.Username}");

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
        PlayerRoster.AddPoints((int)winnerClientId, 100);
        Debug.Log($"Awarded 100 points to {entry.Value.Username}");
    }
}
