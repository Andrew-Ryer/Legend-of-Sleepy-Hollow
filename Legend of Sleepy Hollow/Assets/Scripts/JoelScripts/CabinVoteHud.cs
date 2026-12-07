using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore;
using UnityEngine.UI;

internal sealed class CabinVoteHud : MonoBehaviour
{
    static CabinVoteHud _current;

    Button _button;
    Image _panel;
    TMP_Text _label;
    bool _promptUsesKerning;
    GameObject _check;
    GameObject _countdownOverlay;
    Image _countdownPanel;
    TMP_Text _countdownLabel;
    int _seconds;
    CabinMinigame _cabin;
    string _result;
    string _displayedResult;

    internal static void EnsureFor(Scene scene)
    {
        if (_current != null && _current.gameObject.scene == scene) return;
        var root = new GameObject("Cabin Vote HUD", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        SceneManager.MoveGameObjectToScene(root, scene);
        _current = root.AddComponent<CabinVoteHud>();
    }

    void Awake()
    {
        ConfigureCanvas(gameObject, 20);

        var panel = new GameObject("Prompt", typeof(RectTransform), typeof(Image), typeof(Button));
        var rect = (RectTransform)panel.transform;
        rect.SetParent(transform, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 64f);
        rect.sizeDelta = new Vector2(480f, 88f);
        _panel = panel.GetComponent<Image>();
        _panel.type = Image.Type.Sliced;
        _button = panel.GetComponent<Button>();
        _button.targetGraphic = _panel;
        _button.onClick.AddListener(() => PlayerRoster.Local?.VoteForCabin(_cabin));

        _label = CreateLabel(rect, 27f);
        _promptUsesKerning = _label.fontFeatures.Contains(OTL_FeatureTag.kern);
        _check = new GameObject("Vote ready check", typeof(RectTransform));
        var checkRect = (RectTransform)_check.transform;
        checkRect.SetParent(rect, false);
        checkRect.anchoredPosition = new Vector2(-80f, -5f);
        AddCheckStroke(checkRect, 12f, 135f);
        AddCheckStroke(checkRect, 22f, 45f);
        _check.SetActive(false);
        panel.SetActive(false);

        // Separate topmost canvas with no GraphicRaycaster (even the panel passes input through).
        _countdownOverlay = new GameObject("Cabin Vote Countdown", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler));
        SceneManager.MoveGameObjectToScene(_countdownOverlay, gameObject.scene);
        ConfigureCanvas(_countdownOverlay, short.MaxValue);
        _countdownPanel = new GameObject("Countdown Panel", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        RectTransform countdownRect = _countdownPanel.rectTransform;
        countdownRect.SetParent(_countdownOverlay.transform, false);
        countdownRect.anchorMin = countdownRect.anchorMax = new Vector2(0.5f, 0.5f);
        countdownRect.sizeDelta = new Vector2(390f, 168f);
        _countdownPanel.type = Image.Type.Sliced;
        _countdownPanel.raycastTarget = false;
        _countdownLabel = CreateLabel(countdownRect, 82f);
        _countdownOverlay.SetActive(false);
    }

    static void ConfigureCanvas(GameObject root, int sortingOrder)
    {
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;

        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
    }

    static TMP_Text CreateLabel(RectTransform parent, float fontSize)
    {
        var label = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
        RectTransform rect = label.rectTransform;
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(16f, 4f);
        rect.offsetMax = new Vector2(-16f, -4f);
        label.alignment = TextAlignmentOptions.Center;
        label.fontSize = fontSize;
        label.fontStyle = FontStyles.Bold;
        label.raycastTarget = false;
        return label;
    }

    static void AddCheckStroke(RectTransform parent, float width, float angle)
    {
        var stroke = new GameObject("Stroke", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        stroke.color = new Color32(111, 240, 124, 255);
        stroke.raycastTarget = false;
        RectTransform rect = stroke.rectTransform;
        rect.SetParent(parent, false);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.sizeDelta = new Vector2(width, 4f);
        rect.localEulerAngles = new Vector3(0f, 0f, angle);
    }

    void OnEnable()
    {
        PlayerRoster.CabinProgressChanged += RefreshResult;
        PlayerRoster.PlayerRosterUpdated += HandleRosterUpdated;
        OverworldRealm.Changed += RefreshTheme;
    }

    void OnDisable()
    {
        PlayerRoster.CabinProgressChanged -= RefreshResult;
        PlayerRoster.PlayerRosterUpdated -= HandleRosterUpdated;
        OverworldRealm.Changed -= RefreshTheme;
    }

    void OnDestroy() => Destroy(_countdownOverlay);

    void Start()
    {
        RefreshResult();
        RefreshTheme(OverworldRealm.LocalTeam);
    }

    void RefreshTheme(GameTeam team)
    {
        OverworldRealm realm = OverworldRealm.Local;
        if (realm == null) return;
        OverworldRealm.Theme theme = realm.ThemeFor(team);
        _panel.sprite = theme.button;
        _panel.color = theme.buttonColor;
        _countdownPanel.sprite = theme.panel;
        _countdownPanel.color = theme.panelColor;
        _label.font = _countdownLabel.font = realm.UiFont;
        _label.color = _countdownLabel.color = theme.text;
    }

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
        PlayerRoster roster = PlayerRoster.Local;
        int seconds = roster != null ? roster.CabinCountdownSeconds : 0;
        if (seconds != _seconds)
        {
            _seconds = seconds;
            _countdownOverlay.SetActive(seconds > 0);
            if (seconds > 0) _countdownLabel.SetText("<size=30>Minigame starts in</size>\n{0}", seconds);
        }

        bool ready = false;
        CabinMinigame cabin = _result == null && roster != null ? roster.LocalVotingCabin(out ready) : null;
        if (cabin == _cabin && ready == _check.activeSelf && _result == _displayedResult) return;

        _cabin = cabin;
        _displayedResult = _result;
        if (ready != _check.activeSelf)
        {
            // Keep the original prompt kerning outside the ready state.
            if (_promptUsesKerning)
            {
                if (ready) _label.fontFeatures.Remove(OTL_FeatureTag.kern);
                else _label.fontFeatures.Add(OTL_FeatureTag.kern);
            }
            _label.characterSpacing = ready ? 4f : 0f;
            _check.SetActive(ready);
        }
        _button.enabled = _panel.raycastTarget = cabin != null;
        _label.margin = ready ? new Vector4(54f, 0f, 0f, 0f) : Vector4.zero;
        _label.text = _result ?? (ready ? "Vote ready!" : cabin != null ? $"Vote for {cabin.DisplayName}" : "");
        _panel.gameObject.SetActive(cabin != null || ready || _result != null);
    }
}
