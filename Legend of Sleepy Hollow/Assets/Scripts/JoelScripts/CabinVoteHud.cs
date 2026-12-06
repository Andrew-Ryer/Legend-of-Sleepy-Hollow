using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

internal sealed class CabinVoteHud : MonoBehaviour
{
    static CabinVoteHud _current;

    Button _button;
    Image _panel;
    TMP_Text _label;
    CabinMinigame _cabin;
    string _result;

    internal static void EnsureFor(Scene scene)
    {
        if (_current != null && _current.gameObject.scene == scene) return;
        var root = new GameObject("Cabin Vote HUD", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CabinVoteHud));
        SceneManager.MoveGameObjectToScene(root, scene);
        _current = root.GetComponent<CabinVoteHud>();
    }

    void Awake()
    {
        Canvas canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;

        CanvasScaler scaler = GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        var panel = new GameObject("Prompt", typeof(RectTransform), typeof(Image), typeof(Button));
        var rect = (RectTransform)panel.transform;
        rect.SetParent(transform, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 64f);
        rect.sizeDelta = new Vector2(480f, 88f);
        _panel = panel.GetComponent<Image>();
        _panel.color = new Color(0.07f, 0.09f, 0.14f, 0.97f);
        _button = panel.GetComponent<Button>();
        _button.targetGraphic = _panel;
        _button.onClick.AddListener(() => PlayerRoster.Local?.VoteForCabin(_cabin));

        _label = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
        RectTransform labelRect = _label.rectTransform;
        labelRect.SetParent(rect, false);
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = new Vector2(16f, 4f);
        labelRect.offsetMax = new Vector2(-16f, -4f);
        _label.alignment = TextAlignmentOptions.Center;
        _label.fontSize = 27f;
        _label.fontStyle = FontStyles.Bold;
        _label.color = Color.white;
        _label.raycastTarget = false;
        panel.SetActive(false);
    }

    void OnEnable()
    {
        PlayerRoster.CabinProgressChanged += RefreshResult;
        PlayerRoster.PlayerRosterUpdated += HandleRosterUpdated;
    }

    void OnDisable()
    {
        PlayerRoster.CabinProgressChanged -= RefreshResult;
        PlayerRoster.PlayerRosterUpdated -= HandleRosterUpdated;
    }

    void Start() => RefreshResult();

    void HandleRosterUpdated(object sender, PlayerRoster.PlayerRosterUpdatedArgs args) => RefreshResult();

    void RefreshResult()
    {
        PlayerRoster roster = PlayerRoster.Local;
        _result = null;
        if (roster == null || !CabinMinigame.AllEligibleCabinsRuined(roster, gameObject.scene)) return;

        roster.GetTeamTotals(out long mortal, out long ghost);
        string outcome = mortal == ghost ? "It's a tie!" : mortal > ghost ? "Mortals win!" : "Ghosts win!";
        _result = $"{outcome}\n<size=75%>Mortals: {mortal}  |  Ghosts: {ghost}</size>";
    }

    void LateUpdate()
    {
        if (_result != null)
        {
            _cabin = null;
            // The result is a banner, not a disabled button that captures input.
            _button.enabled = false;
            _panel.raycastTarget = false;
            if (_label.text != _result) _label.text = _result;
            _panel.gameObject.SetActive(true);
            return;
        }

        CabinMinigame cabin = PlayerRoster.Local != null ? PlayerRoster.Local.LocalVotingCabin() : null;
        if (cabin != _cabin || !_button.enabled)
        {
            _cabin = cabin;
            _button.enabled = true;
            _panel.raycastTarget = true;
            if (cabin != null) _label.text = $"Vote for {cabin.DisplayName}";
        }
        _panel.gameObject.SetActive(cabin != null);
    }
}
