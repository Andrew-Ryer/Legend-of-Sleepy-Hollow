using UnityEngine;
using Unity.Netcode;

public class ArcadeMachine : NetworkBehaviour
{
    [Header("ArcadeMachine Properties")]
    [SerializeField] private Transform monsterSpawnPoint;
    [SerializeField] private GameObject monster;

    private NetworkVariable<bool> machineFixed = new NetworkVariable<bool>(false);

    public bool AlreadyFixed => machineFixed.Value;

    [Header("Arcade Models")]
    [SerializeField] private GameObject inactiveArcade;
    [SerializeField] private GameObject activeArcade;

    [Header("Repair Properties")]
    private float requiredRepair = 5f;
    private float repairAmount = 0.2f;
    private float repairReduction = 0.1f;
    private float lastRepairPress;
    private float repairStartTime;

    private NetworkVariable<float> repairProgress = new NetworkVariable<float>(0f);

    public float RepairProgress => repairProgress.Value;

    [Header("Monster Spawn Properties")]
    public float spawnTimer = 30f;

    [Header("Arcade Machine Audio")]
    [SerializeField] private AudioSource fixedSound;

    [Header("Other Variables")]
    private ArcadeGameManager gameManager;

    public override void OnNetworkSpawn()
    {
        machineFixed.OnValueChanged += UpdateArcadeModels;
        machineFixed.OnValueChanged += PlayFixedSound;

        UpdateArcadeModels(false, machineFixed.Value);

        if (!IsServer)
        {
            return;
        }

        gameManager = FindAnyObjectByType<ArcadeGameManager>();
    }

    public override void OnNetworkDespawn()
    {
        machineFixed.OnValueChanged -= UpdateArcadeModels;
        machineFixed.OnValueChanged -= PlayFixedSound;
    }

    private void Update()
    {
        if (!IsServer || !IsSpawned || gameManager == null)
        {
            return;
        }

        if (!gameManager.GameStarted || gameManager.GameEnded || AlreadyFixed)
        {
            return;
        }

        if (Time.time - lastRepairPress > 0.5f)
        {
            repairProgress.Value -= repairReduction * Time.deltaTime;
            repairProgress.Value = Mathf.Max(0f, repairProgress.Value);
        }

        spawnTimer -= Time.deltaTime;

        if (spawnTimer <= 0f)
        {
            SpawnMonster();

            spawnTimer = 30f;
        }
    }

    public bool SpawnMonster()
    {
        if (!IsServer || !IsSpawned || AlreadyFixed || gameManager == null || !gameManager.GameStarted || gameManager.GameEnded || monster == null || monsterSpawnPoint == null)
        {
            return false;
        }

        GameObject enemy = Instantiate(monster, monsterSpawnPoint.position, monsterSpawnPoint.rotation);

        enemy.GetComponent<NetworkObject>().Spawn();

        return true;
    }

    public void RepairMachine(ulong clientId)
    {
        if (!IsServer || AlreadyFixed)
        {
            return;
        }

        if (gameManager == null || !gameManager.GameStarted || gameManager.GameEnded)
        {
            return;
        }

        if (PlayerRoster.Local == null || !PlayerRoster.Local.FindByClientId(clientId).HasValue)
        {
            return;
        }

        if (repairProgress.Value <= 0f || Time.time - lastRepairPress > 0.5f)
        {
            repairStartTime = Time.time;
        }

        lastRepairPress = Time.time;

        repairProgress.Value += repairAmount;

        float repairTime = Time.time - repairStartTime;

        if (repairTime < 5f)
        {
            repairProgress.Value = Mathf.Min(repairProgress.Value, requiredRepair - 0.01f);
        }
        else
        {
            repairProgress.Value = Mathf.Min(repairProgress.Value, requiredRepair);
        }

        if (repairProgress.Value >= requiredRepair && repairTime >= 5f)
        {
            machineFixed.Value = true;
            gameManager.AwardMachinePoints(clientId);
            gameManager.CheckMachines();
        }
    }

    private void UpdateArcadeModels(bool oldValue, bool newValue)
    {
        if (inactiveArcade != null)
        {
            inactiveArcade.SetActive(!newValue);
        }

        if (activeArcade != null)
        {
            activeArcade.SetActive(newValue);
        }
    }

    private void PlayFixedSound(bool previousValue, bool newValue)
    {
        if (!previousValue && newValue && fixedSound != null)
        {
            fixedSound.Play();
        }
    }
}