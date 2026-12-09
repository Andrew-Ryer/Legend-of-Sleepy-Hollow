using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;
using TMPro;

public class ArcadeGameManager : NetworkBehaviour
{
    [Header("Network Buttons UI")]
    [SerializeField] private GameObject networkButtonsUI;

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
    public const float GameDuration = 300f;

    [Header("Arcade Player Prefabs")]
    [SerializeField] private GameObject mortalPrefab;
    [SerializeField] private GameObject ghostPrefab;

    [Header("Arcade Spawn Points")]
    [SerializeField] private Transform mortalSpawnPoint;
    [SerializeField] private Transform ghostSpawnPoint;

    [Header("Game Audio")]
    [SerializeField] private AudioSource arcadeMusic;
    [SerializeField] private AudioSource winTheme;
    [SerializeField] private AudioSource loseTheme;

    [Header("Overworld Return Properties")]
    [SerializeField] private float returnDelay = 5f;

    [Header("Other Variables")]
    private bool endThemePlayed = false;
    private bool localPlayerSpawned = false;
    private bool returningToOverworld = false;

    private HashSet<ulong> spawnedPlayers = new HashSet<ulong>();

    private NetworkVariable<int> totalMachines = new NetworkVariable<int>(0);
    private NetworkVariable<int> fixedMachines = new NetworkVariable<int>(0);

    private NetworkVariable<float> gameTimer = new NetworkVariable<float>(GameDuration);

    private NetworkVariable<bool> gameStarted = new NetworkVariable<bool>(false);
    private NetworkVariable<bool> gameEnded = new NetworkVariable<bool>(false);
    private NetworkVariable<bool> gameWon = new NetworkVariable<bool>(false);

    public bool GameStarted => gameStarted.Value;
    public bool GameEnded => gameEnded.Value;
    public bool GameWon => gameWon.Value;

    private void Awake()
    {
        networkButtonsUI.SetActive(false);
        defaultUI.SetActive(false);
        spectateCamera.SetActive(false);

        gameWonTMP.gameObject.SetActive(false);
        gameLoseTMP.gameObject.SetActive(false);
        playerDiedTMP.gameObject.SetActive(false);
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (IsServer)
        {
            gameTimer.Value = GameDuration;

            totalMachines.Value = FindObjectsByType<ArcadeMachine>(FindObjectsSortMode.None).Length;
        }
    }

    public override void OnNetworkDespawn()
    {
        StopAllCoroutines();

        spawnedPlayers.Clear();

        localPlayerSpawned = false;
        returningToOverworld = false;
        endThemePlayed = false;

        base.OnNetworkDespawn();
    }

    private void Update()
    {
        if (!IsSpawned)
        {
            return;
        }

        if (IsServer && !gameEnded.Value)
        {
            SpawnArcadePlayers();

            if (!gameStarted.Value)
            {
                if (AllPlayersSpawned())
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

                    gameLoseTMP.text = "LOSERS\nTime Ran Out And You're All DEAD!";
                    gameLoseTMP.fontSize = 100;
                    gameWon.Value = false;
                    gameEnded.Value = true;
                }

                CheckMachines();

                CheckAllPlayerStatus();
            }
        }

        CheckSpectatorCamera();

        GameEndAudio();

        UpdateGameUI();

        CheckReturnToOverworld();
    }

    private void SpawnArcadePlayers()
    {
        if (!IsServer || PlayerRoster.Local == null)
        {
            return;
        }

        foreach (ulong clientId in NetworkManager.Singleton.ConnectedClientsIds)
        {
            if (spawnedPlayers.Contains(clientId))
            {
                continue;
            }

            var playerEntry = PlayerRoster.Local.FindByClientId(clientId);

            if (!playerEntry.HasValue)
            {
                continue;
            }

            bool isMortal = playerEntry.Value.Team == GameTeam.Mortal;

            GameObject playerPrefab = isMortal ? mortalPrefab : ghostPrefab;

            Transform spawnPoint = isMortal ? mortalSpawnPoint : ghostSpawnPoint;


            NetworkObject oldPlayer = NetworkManager.Singleton.ConnectedClients[clientId].PlayerObject;

            if (oldPlayer != null && oldPlayer.IsSpawned)
            {
                oldPlayer.Despawn(true);
            }

            GameObject newPlayer = Instantiate(playerPrefab, spawnPoint.position, spawnPoint.rotation);

            newPlayer.GetComponent<NetworkObject>().SpawnAsPlayerObject(clientId, true);

            spawnedPlayers.Add(clientId);
        }
    }

    private bool AllPlayersSpawned()
    {
        if (NetworkManager.Singleton.ConnectedClientsIds.Count < requiredPlayers)
        {
            return false;
        }

        foreach (ulong clientId in NetworkManager.Singleton.ConnectedClientsIds)
        {
            if (!spawnedPlayers.Contains(clientId))
            {
                return false;
            }

            NetworkObject player = NetworkManager.Singleton.ConnectedClients[clientId].PlayerObject;

            if (player == null || !player.IsSpawned)
            {
                return false;
            }
        }

        return true;
    }

    private void UpdateGameUI()
    {
        defaultUI.SetActive(gameStarted.Value || gameEnded.Value);

        int minutes = Mathf.FloorToInt(gameTimer.Value / 60f);
        int seconds = Mathf.FloorToInt(gameTimer.Value % 60f);

        gameTimerTMP.text = $"{minutes:00}:{seconds:00}";

        repairedMachinesTMP.text = $"Machines Fixed: {fixedMachines.Value}/{totalMachines.Value}";

        gameWonTMP.gameObject.SetActive(gameEnded.Value && gameWon.Value);

        gameLoseTMP.gameObject.SetActive(gameEnded.Value && !gameWon.Value);
    }

    private void CheckSpectatorCamera()
    {
        if (!IsSpawned || !IsClient || !GameStarted)
        {
            spectateCamera.SetActive(false);

            return;
        }

        ArcadePlayer[] players = FindObjectsByType<ArcadePlayer>(FindObjectsSortMode.None);

        foreach (ArcadePlayer player in players)
        {
            if (player.IsSpawned && player.IsOwner)
            {
                localPlayerSpawned = true;

                spectateCamera.SetActive(false);

                return;
            }
        }

        spectateCamera.SetActive(localPlayerSpawned);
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
            gameWonTMP.text = "WINNERS\nAll Arcade Machines FIXED!";
            gameWonTMP.fontSize = 100;
            winTheme.Play();
        }
        else
        {
            loseTheme.Play();
        }

        if (IsClient)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    public void CheckMachines()
    {
        if (!IsServer || !gameStarted.Value || gameEnded.Value)
        {
            return;
        }

        ArcadeMachine[] machines = FindObjectsByType<ArcadeMachine>(FindObjectsSortMode.None);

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

        ArcadePlayer[] players = FindObjectsByType<ArcadePlayer>(FindObjectsSortMode.None);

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
            gameLoseTMP.text = "LOSERS\nAll Players Have Failed And DIED!";
            gameLoseTMP.fontSize = 100;
            gameWon.Value = false;
            gameEnded.Value = true;
        }
    }

    public void AwardMachinePoints(ulong clientId)
    {
        if (!IsServer || PlayerRoster.Local == null)
        {
            return;
        }

        var player = PlayerRoster.Local.FindByClientId(clientId);

        if (!player.HasValue)
        {
            return;
        }

        PlayerRoster.AddPoints(player.Value.PlayerId, 10);
    }

    private void CheckReturnToOverworld()
    {
        if (!IsSpawned || !IsServer || !gameEnded.Value || returningToOverworld)
        {
            return;
        }

        returningToOverworld = true;

        StartCoroutine(ReturnToOverworld());
    }

    private IEnumerator ReturnToOverworld()
    {
        yield return new WaitForSecondsRealtime(returnDelay);

        if (!IsSpawned || !IsServer)
        {
            yield break;
        }

        if (PlayerRoster.Local == null || !PlayerRoster.Local.IsSpawned)
        {

            returningToOverworld = false;

            yield break;
        }

        Time.timeScale = 1f;

        PlayerRoster.ReturnToOverworld();
    }
}