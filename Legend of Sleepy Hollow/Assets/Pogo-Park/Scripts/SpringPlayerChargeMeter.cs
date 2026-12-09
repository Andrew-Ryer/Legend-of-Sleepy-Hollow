using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(SpringPlayerMovementInput))]
public class SpringPlayerChargeMeter : NetworkBehaviour
{
    [Header("UI References")]
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private Transform canvasTransform;
    [SerializeField] private RectTransform barFrame;
    [SerializeField] private Image fillImage;

    [Header("Position")]
    [SerializeField, Min(0f)] private float leftOffset = 0.8f;
    [SerializeField] private float verticalOffset = 0f;
    [SerializeField] private bool faceMainCamera = true;

    [Header("Display")]
    [SerializeField, Min(0f)] private float fadeDuration = 0.15f;
    [SerializeField, Min(1f)] private float boostedHeightMultiplier = 1.25f;

    private SpringPlayerMovementInput movement;
    private Camera mainCamera;
    private float normalFrameHeight;

    private readonly NetworkVariable<float> syncedCharge = new NetworkVariable<float>( 0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private readonly NetworkVariable<bool> syncedIsCharging = new NetworkVariable<bool>( false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    // Keep the boosted size while the bar fades after the player releases jump.
    private readonly NetworkVariable<bool> syncedBoostedMeter =
        new NetworkVariable<bool>( false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private void Awake()
    {
        movement = GetComponent<SpringPlayerMovementInput>();

        if (fillImage != null)
        {
            fillImage.type = Image.Type.Filled;
            fillImage.fillMethod = Image.FillMethod.Vertical;
            fillImage.fillOrigin = (int)Image.OriginVertical.Bottom;
            fillImage.fillAmount = 0f;
        }

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }
    }

    private void Start()
    {
        CaptureNormalFrameHeight();
    }

    public override void OnNetworkSpawn()
    {
        mainCamera = Camera.main;

        if (canvasGroup != null)
            canvasGroup.alpha = 0f;
    }

    private void Update()
    {
        if (!IsSpawned)
            return;

        // Charge and input state are authoritative on the server
        if (IsServer && movement != null)
        {
            bool chargingNow = movement.IsCharging;

            if (syncedIsCharging.Value != chargingNow)
                syncedIsCharging.Value = chargingNow;

            if (chargingNow)
            {
                syncedCharge.Value = movement.Charge01;
                syncedBoostedMeter.Value = movement.HasNextBounceBoost;
            }
        }

        UpdateBarVisuals();
    }

    private void LateUpdate()
    {
        if (!IsSpawned || canvasTransform == null)
            return;

        if (mainCamera == null)
            mainCamera = Camera.main;

        if (mainCamera != null)
        {
            // Position the bar to the player's screen-left
            canvasTransform.position = transform.position - mainCamera.transform.right * leftOffset + transform.up * verticalOffset;

            if (faceMainCamera)
                canvasTransform.rotation = mainCamera.transform.rotation;
        }
        else
        {
            canvasTransform.position = transform.position + Vector3.left * leftOffset + transform.up * verticalOffset;
        }
    }

    private void UpdateBarVisuals()
    {
        if (canvasGroup != null)
        {
            float targetAlpha = syncedIsCharging.Value ? 1f : 0f;

            if (fadeDuration <= 0f)
            {
                canvasGroup.alpha = targetAlpha;
            }
            else
            {
                canvasGroup.alpha = Mathf.MoveTowards(canvasGroup.alpha, targetAlpha, Time.deltaTime / fadeDuration);
            }
        }

        if (fillImage != null)
            fillImage.fillAmount = Mathf.Clamp01(syncedCharge.Value);

        UpdateBarHeight();
    }

    private void CaptureNormalFrameHeight()
    {
        if (barFrame != null && normalFrameHeight <= 0f)
            normalFrameHeight = barFrame.rect.height;
    }

    private void UpdateBarHeight()
    {
        CaptureNormalFrameHeight();

        if (barFrame == null || normalFrameHeight <= 0f)
            return;

        float multiplier = syncedBoostedMeter.Value ? boostedHeightMultiplier : 1f;

        barFrame.SetSizeWithCurrentAnchors( RectTransform.Axis.Vertical, normalFrameHeight * multiplier);
    }
}
