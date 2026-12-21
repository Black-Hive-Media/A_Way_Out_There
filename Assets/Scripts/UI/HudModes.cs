using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Collapsible flight HUD (step 9c): cycles the crew's HUD mode (Full, Compact, Hidden) on D-pad down
/// or Tab, keeps the middle of the screen clear, and slides pieces in briefly when something needs
/// attention. The rules themselves are in HudRules; this component tracks the events and moves pieces.
/// </summary>
public class HudModes : MonoBehaviour
{
    [Header("Wiring")]
    [SerializeField, Required] private Ship ship;
    [SerializeField, Required] private GameSession session;
    [Tooltip("The comms panel's voice.")]
    [SerializeField, Required] private AI_Manager comms;
    [SerializeField, Required] private HailMenu hail;
    [Tooltip("The ship-to-ship trade menu (step 12); comms shows while it's open, like the Hail menu.")]
    [SerializeField, Required] private TradeMenu trade;
    [Tooltip("Player action that cycles the HUD mode (D-pad down / Tab).")]
    [SerializeField, Required] private InputActionReference cycleAction;

    [Header("Pieces")]
    [SerializeField, Required] private HudSlide statusBars;
    [SerializeField, Required] private HudSlide statusCompact;
    [SerializeField, Required] private HudSlide wallet;
    [SerializeField, Required] private HudSlide strip;
    [SerializeField, Required] private HudSlide cargoSlots;
    [SerializeField, Required] private HudSlide holdFullBanner;
    [SerializeField, Required] private HudSlide heat;
    [SerializeField, Required] private HudSlide commsPiece;
    [SerializeField, Required] private HudSlide deliveryPiece;
    [SerializeField, Required] private HudSlide modeLabelPiece;
    [SerializeField, Required] private TextMeshProUGUI modeLabel;

    [Header("Comms layout")]
    [Tooltip("Shown only when comms is full (title, icon, history, Hail button).")]
    [SerializeField] private GameObject[] commsFullOnly = new GameObject[0];
    [SerializeField, Min(0)] private float commsFullHeight = 204f;
    [SerializeField, Min(0)] private float commsCompactHeight = 140f;

    [Header("Feel")]
    [SerializeField, Min(0)] private float slideSeconds = 0.25f;
    [Tooltip("Fade pieces in and out instead of sliding them.")]
    [SerializeField] private bool fade;
    [Tooltip("How long worn bars or cargo icons slide out for.")]
    [SerializeField, Min(0)] private float peekSeconds = 4f;
    [Tooltip("How long comms stays after a line finishes typing.")]
    [SerializeField, Min(0)] private float commsLingerSeconds = 5f;
    [SerializeField, Min(0)] private float labelSeconds = 1f;

    [Header("Split-screen")]
    [Tooltip("Set for a quarter screen (step 11): the button then cycles only Compact and Hidden.")]
    [SerializeField] private bool quarterScreen;

    private HudMode mode = HudRules.FirstMode;
    private float wearUntil = -1f, warningUntil = -1f, holdFullUntil = -1f, commsUntil = -1f, labelUntil = -1f;
    private bool commsTyping, wasHoldFull, started;
    private Ship boundTo;
    private InputAction cycle;

    public HudMode Mode => mode;

    /// <summary>Split-screen sets this when the view is a quarter of the screen (no room for Full).</summary>
    public bool QuarterScreen
    {
        get => quarterScreen;
        set
        {
            quarterScreen = value;
            mode = HudRules.Allowed(mode, quarterScreen);
        }
    }

    private void Awake() => Wiring.Check(this);

    private void OnEnable()
    {
        if (started)
            SubscribeCycle();
        if (comms != null)
        {
            comms.LineStarted += OnLineStarted;
            comms.LineFinished += OnLineFinished;
        }
        if (ship != null)
        {
            boundTo = ship;
            ship.Worn += OnWorn;
            ship.CargoAdded += OnCargoChanged;
            ship.CargoRemoved += OnCargoChanged;
            ship.CargoRejected += OnCargoRejected;
            wasHoldFull = ship.IsCargoFull;
        }
        if (started)
            SnapAll();
    }

    private void OnDisable()
    {
        if (cycle != null) cycle.performed -= OnCycle;
        if (comms != null)
        {
            comms.LineStarted -= OnLineStarted;
            comms.LineFinished -= OnLineFinished;
        }
        if (boundTo != null)
        {
            boundTo.Worn -= OnWorn;
            boundTo.CargoAdded -= OnCargoChanged;
            boundTo.CargoRemoved -= OnCargoChanged;
            boundTo.CargoRejected -= OnCargoRejected;
            boundTo = null;
        }
    }

    private void Start()
    {
        mode = HudRules.Allowed(LoadSettings().HudMode, quarterScreen);
        started = true;
        SubscribeCycle(); // after every OnEnable, so a joining player's PlayerInput has its own actions
        SnapAll();
        modeLabelPiece.Snap(false, true);
    }

    private void SubscribeCycle()
    {
        if (cycle != null) cycle.performed -= OnCycle;
        cycle = PlayerActions.For(ship != null ? ship.Input : null, cycleAction);
        if (cycle != null) cycle.performed += OnCycle;
    }

    private void OnCycle(InputAction.CallbackContext _) => SetMode(HudRules.Next(mode, quarterScreen));

    /// <summary>Switches mode, shows the "HUD: ..." label and remembers the choice for this player.</summary>
    public void SetMode(HudMode next)
    {
        mode = HudRules.Allowed(next, quarterScreen);
        modeLabel.text = $"HUD: {mode}";
        labelUntil = Time.unscaledTime + labelSeconds;
        SaveSettings();
    }

    private void OnWorn(float crossedWarning)
    {
        wearUntil = Time.unscaledTime + peekSeconds;
        if (crossedWarning == 0.25f)
            warningUntil = Time.unscaledTime + peekSeconds;
    }

    private void OnCargoChanged(ItemInstance _)
    {
        bool full = ship.IsCargoFull;
        if (full && !wasHoldFull)
            holdFullUntil = Time.unscaledTime + peekSeconds;
        wasHoldFull = full;
    }

    private void OnCargoRejected(ItemInstance _) => holdFullUntil = Time.unscaledTime + peekSeconds;

    private void OnLineStarted() => commsTyping = true;

    private void OnLineFinished()
    {
        commsTyping = false;
        commsUntil = Time.unscaledTime + commsLingerSeconds;
    }

    private HudView CurrentView()
    {
        float now = Time.unscaledTime;
        TractorBeam beam = ship.Tractor;
        return HudRules.For(mode, new HudSignals
        {
            recentWear = now < wearUntil,
            recentWarning25 = now < warningUntil,
            recentHoldFull = now < holdFullUntil,
            beamInUse = beam != null && (beam.IsDeployed || beam.Heat01 > 0.001f),
            commsTalking = commsTyping || now < commsUntil,
            hailOpen = hail.IsOpen || trade.IsOpen,
            deliveryAboard = session.Deliveries != null && session.Deliveries.IsCarrying(ship.Id),
        });
    }

    private void Update()
    {
        Apply(CurrentView(), Time.unscaledDeltaTime);
        modeLabelPiece.Show(Time.unscaledTime < labelUntil, slideSeconds, true);
        modeLabelPiece.Step(Time.unscaledDeltaTime, slideSeconds, true);
    }

    private void SnapAll()
    {
        HudView view = CurrentView();
        statusBars.Snap(view.statusBars, fade);
        statusCompact.Snap(view.statusCompact, fade);
        wallet.Snap(view.wallet, fade);
        strip.Snap(view.strip, fade);
        cargoSlots.Snap(view.cargoSlots, fade);
        holdFullBanner.Snap(view.holdFullBanner, fade);
        heat.Snap(view.heat, fade);
        commsPiece.Snap(view.comms, fade);
        deliveryPiece.Snap(view.delivery, fade);
        LayOutComms(view.commsFull);
    }

    private void Apply(HudView view, float dt)
    {
        Move(statusBars, view.statusBars, dt);
        Move(statusCompact, view.statusCompact, dt);
        Move(wallet, view.wallet, dt);
        Move(strip, view.strip, dt);
        Move(cargoSlots, view.cargoSlots, dt);
        Move(holdFullBanner, view.holdFullBanner, dt);
        Move(heat, view.heat, dt);
        Move(commsPiece, view.comms, dt);
        Move(deliveryPiece, view.delivery, dt);
        LayOutComms(view.commsFull);
    }

    private void Move(HudSlide piece, bool on, float dt)
    {
        if (piece.IsShown != on)
            piece.Show(on, slideSeconds, fade);
        piece.Step(dt, slideSeconds, fade);
    }

    private void LayOutComms(bool full)
    {
        foreach (GameObject part in commsFullOnly)
            if (part != null && part.activeSelf != full)
                part.SetActive(full);
        var rect = (RectTransform)commsPiece.transform;
        float height = full ? commsFullHeight : commsCompactHeight;
        if (!Mathf.Approximately(rect.sizeDelta.y, height))
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, height);
    }

    // ---------------------------------------------------------------- Settings

    private string SettingsName => PlayerSettings.FileNameFor(ship.Input != null ? ship.Input.playerIndex : 0);

    private PlayerSettings LoadSettings()
    {
        string text = session.Saves?.Storage.ReadSettings(SettingsName);
        if (string.IsNullOrEmpty(text))
            return new PlayerSettings();
        try
        {
            return JsonUtility.FromJson<PlayerSettings>(text) ?? new PlayerSettings();
        }
        catch (System.ArgumentException e)
        {
            Debug.LogWarning($"[HUD] Settings '{SettingsName}' couldn't be read, using defaults: {e.Message}", this);
            return new PlayerSettings();
        }
    }

    private void SaveSettings()
    {
        if (session.Saves == null)
            return;
        PlayerSettings settings = LoadSettings();
        settings.hudMode = mode.ToString();
        try
        {
            session.Saves.Storage.WriteSettings(SettingsName, JsonUtility.ToJson(settings, true));
        }
        catch (System.IO.IOException e)
        {
            Debug.LogWarning($"[HUD] Couldn't save settings '{SettingsName}': {e.Message}", this);
        }
    }
}
