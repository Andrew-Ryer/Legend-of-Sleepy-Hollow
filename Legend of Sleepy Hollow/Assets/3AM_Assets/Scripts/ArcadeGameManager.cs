using UnityEngine;
using UnityEngine.UI;
using Unity.Netcode;
using TMPro;

public class ArcadeGameManager : NetworkBehaviour
{
    [Header("Network Buttons UI")]
    [SerializeField] private GameObject networkButtonsUI;

    [SerializeField] private Button hostButton;
    [SerializeField] private Button clientButton;

    [Header("Default UI")]
    [SerializeField] private GameObject defaultUI;

    [SerializeField] private TextMeshProUGUI gameTimerTMP;
    [SerializeField] private TextMeshProUGUI repairedMachinesTMP;

    [Header("Spectator Camera")]
    [SerializeField] private GameObject spectateCamera;

    [Header("Notifications")]
    [SerializeField] private TextMeshProUGUI gameWonTMP;
    [SerializeField] private TextMeshProUGUI gameLoseTMP;
    public TextMeshProUGUI playerDiedTMP;

    [Header("Game Properties")]
    public int requiredPlayers = 1;
    
    [Header("Game Audio")]
    [SerializeField] private AudioSource arcadeMusic;
    [SerializeField] private AudioSource winTheme;
    [SerializeField] private AudioSource loseTheme;

private bool endThemePlayed = false;

    [Header("Other Variables")]
    private NetworkVariable<int> totalMachines = new NetworkVariable<int>(0);
    private NetworkVariable<int> fixedMachines = new NetworkVariable<int>(0);

    public const float GameDuration = 300f;

    private NetworkVariable<float> gameTimer = new NetworkVariable<float>(GameDuration);

    private NetworkVariable<bool> gameStarted = new NetworkVariable<bool>(false);
    private NetworkVariable<bool> gameEnded = new NetworkVariable<bool>(false);
    private NetworkVariable<bool> gameWon = new NetworkVariable<bool>(false);

    public bool GameStarted => gameStarted.Value;
    public bool GameEnded => gameEnded.Value;
    public bool GameWon => gameWon.Value;

    private void Awake()
    {
        networkButtonsUI.SetActive(true);

        defaultUI.SetActive(false);

        gameWonTMP.gameObject.SetActive(false);
        gameLoseTMP.gameObject.SetActive(false);

        playerDiedTMP.gameObject.SetActive(false);

        hostButton.onClick.AddListener(HostStart);
        clientButton.onClick.AddListener(ClientStart);
    }

    private void Update()
    {
        CheckSpectatorCamera();
        GameEndAudio();
        
        if (!IsSpawned)
        {
            return;
        }

        if (IsServer && !gameEnded.Value)
        {
            if (!gameStarted.Value)
            {
                if (NetworkManager.Singleton.ConnectedClientsIds.Count >= requiredPlayers)
                {
                    gameStarted.Value = true;
                }
            }
            
            if (gameStarted.Value)
            {
                gameTimer.Value -= Time.deltaTime;

                if (gameTimer.Value <= 0f)
                {
                    gameTimer.Value = 0f;

                    gameWon.Value = false;
                    gameEnded.Value = true;
                }

                CheckMachines();

                CheckAllPlayerStatus();
            }
        }

        defaultUI.SetActive(gameStarted.Value || gameEnded.Value);

        int minutes = Mathf.FloorToInt(gameTimer.Value / 60f);
        int seconds = Mathf.FloorToInt(gameTimer.Value % 60f);

        gameTimerTMP.text = $"{minutes:00}:{seconds:00}";

        repairedMachinesTMP.text = $"Machines Fixed: {fixedMachines.Value}/{totalMachines.Value}";

        if (gameEnded.Value)
        {
            gameWonTMP.gameObject.SetActive(gameWon.Value);
            gameLoseTMP.gameObject.SetActive(!gameWon.Value);
        }    
    }
    
    private void CheckSpectatorCamera()
    {
        if (!IsSpawned || !IsClient)
        {
            return;
        }
        NetworkObject localPlayer = NetworkManager.Singleton.LocalClient.PlayerObject;
        
        if (localPlayer == null || !localPlayer.IsSpawned)
        {
            spectateCamera.SetActive(true);
        }
        else
        {
            spectateCamera.SetActive(false);
        }
    }
    
    private void GameEndAudio()
    {
        if (!gameEnded.Value || endThemePlayed)
        {
            return;
        }
        
        endThemePlayed = true;
        
        arcadeMusic.Stop();
        
        if (gameWon.Value)
        {
            winTheme.Play();
        }
        else
        {
            loseTheme.Play();
        }
    }
    public void CheckMachines()
    {
        if (!IsServer || !gameStarted.Value || gameEnded.Value)
        {
            return;
        }

        ArcadeMachine [] machines = FindObjectsByType<ArcadeMachine>(FindObjectsSortMode.None);

        totalMachines.Value = machines.Length;

        int repairedMachines = 0;

        foreach (ArcadeMachine machine in machines)
        {
            if (machine.AlreadyFixed)
            {
                repairedMachines++;
            }
        }

        fixedMachines.Value = repairedMachines;

        if (totalMachines.Value > 0 && fixedMachines.Value >= totalMachines.Value)
        {
            gameWon.Value = true;
            gameEnded.Value = true;
        }
    }

    public void CheckAllPlayerStatus()
    {
        if (!IsServer || !gameStarted.Value || gameEnded.Value)
        {
            return;
        }

        ArcadePlayer [] players = FindObjectsByType<ArcadePlayer>(FindObjectsSortMode.None);

        int alivePlayers = 0;

        foreach (ArcadePlayer player in players)
        {
            if (player.IsSpawned)
            {
                alivePlayers++;
            }
        }

        if (alivePlayers == 0)
        {
            gameWon.Value = false;
            gameEnded.Value = true;
        }
    }

    private void HostStart()
    {
        if (NetworkManager.Singleton.StartHost())
        {
            networkButtonsUI.SetActive(false);
        }
    }

    private void ClientStart()
    {
        if (NetworkManager.Singleton.StartClient())
        {
            networkButtonsUI.SetActive(false);
        }
    }
}