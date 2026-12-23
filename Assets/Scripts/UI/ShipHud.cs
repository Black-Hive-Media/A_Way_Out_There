using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One ship's flight HUD: hull and part condition bars (amber below 50%, red below 25%, a quick
/// flash when worn), credits, cargo used/max and tractor beam heat. One per ship, bound in the
/// Inspector, anchored to the corners so it also fits a half or quarter screen (split-screen, step 11).
/// Cargo icons and the comms panel are driven by CargoManager and AI_Manager.
/// </summary>
public class ShipHud : MonoBehaviour
{
    /// <summary>One condition bar: a filled image and its percent label.</summary>
    [Serializable]
    public class ConditionBar
    {
        public Image fill;
        public TextMeshProUGUI label;
        [NonSerialized] public float last = -1f;
        [NonSerialized] public float flashUntil;
    }

    [Tooltip("The ship this HUD shows.")]
    [SerializeField, Required] private Ship ship;

    [Header("Condition")]
    [SerializeField] private ConditionBar hull = new ConditionBar();
    [SerializeField] private ConditionBar laser = new ConditionBar();
    [SerializeField] private ConditionBar tractor = new ConditionBar();
    [SerializeField] private ConditionBar thrusters = new ConditionBar();

    [Header("Credits, cargo, heat")]
    [SerializeField, Required] private TextMeshProUGUI creditsText;
    [SerializeField, Required] private TextMeshProUGUI cargoText;
    [SerializeField] private Image cargoFill;
    [SerializeField] private Image heatFill;
    [Tooltip("Fuel left (step 16b): a fill and a label like \"Fuel 62/100\".")]
    [SerializeField] private Image fuelFill;
    [SerializeField] private TextMeshProUGUI fuelText;

    [Header("Compact (step 9c)")]
    [Tooltip("Radial fill around the hull icon.")]
    [SerializeField] private Image hullRing;
    [SerializeField] private Image laserDot;
    [SerializeField] private Image tractorDot;
    [SerializeField] private Image thrustersDot;
    [Tooltip("The slim credits and cargo strip (\"1,240 CR · 4/5\").")]
    [SerializeField] private TextMeshProUGUI stripText;
    [SerializeField] private Image stripBackground;
    [SerializeField] private Color stripColour = new Color(0.1f, 0.14f, 0.22f, 0.85f);
    [Tooltip("How long and how much the strip grows when credits change.")]
    [SerializeField, Min(0)] private float pulseSeconds = 0.4f;
    [SerializeField, Min(0)] private float pulseScale = 0.15f;

    [Header("Delivery (step 10)")]
    [Tooltip("Who is aboard, where to, and the bonus countdown.")]
    [SerializeField] private TextMeshProUGUI deliveryText;

    [Header("Community goal (step 15)")]
    [Tooltip("The goal ticker: the goal in this system (else the soonest one), its progress and time left.")]
    [SerializeField] private TextMeshProUGUI goalText;
    [Tooltip("Optional: while the big map is held, the ticker also says what the goal needs.")]
    [SerializeField] private Minimap minimap;

    [Header("Colours")]
    [SerializeField] private Color goodColour = new Color(0.35f, 0.85f, 0.75f);
    [SerializeField] private Color wornColour = new Color(1f, 0.72f, 0.2f);
    [SerializeField] private Color badColour = new Color(0.95f, 0.3f, 0.3f);
    [SerializeField] private Color heatColour = new Color(1f, 0.55f, 0.15f);
    [Tooltip("How long a bar flashes after the part takes wear (seconds).")]
    [SerializeField, Min(0)] private float flashSeconds = 0.6f;

    private Ship boundTo;
    private float pulseUntil = -1f;
    private float nextDeliveryRefresh;
    private float nextGoalRefresh;

    /// <summary>Which colour a condition (0..1) shows: good above 50%, worn at 50% and below, bad at 25% and below.</summary>
    public enum Band { Good, Worn, Bad }

    public static Band BandFor(float condition) =>
        condition <= 0.25f ? Band.Bad : condition <= 0.5f ? Band.Worn : Band.Good;

    private void Awake() => Wiring.Check(this);

    private void OnEnable()
    {
        if (ship == null)
            return;
        boundTo = ship;
        ship.CreditsChanged += OnCreditsChanged;
        ship.CargoAdded += OnCargoChanged;
        ship.CargoRemoved += OnCargoChanged;
        ship.CargoCapacityChanged += OnCapacityChanged;
        ship.ConditionChanged += Refresh;
        ship.StateReplaced += Refresh;
        ship.UpgradeInstalled += OnUpgradeInstalled;
        ship.FuelChanged += OnFuelChanged;
        Refresh();
    }

    private void OnDisable()
    {
        if (boundTo == null)
            return;
        boundTo.CreditsChanged -= OnCreditsChanged;
        boundTo.CargoAdded -= OnCargoChanged;
        boundTo.CargoRemoved -= OnCargoChanged;
        boundTo.CargoCapacityChanged -= OnCapacityChanged;
        boundTo.ConditionChanged -= Refresh;
        boundTo.StateReplaced -= Refresh;
        boundTo.UpgradeInstalled -= OnUpgradeInstalled;
        boundTo.FuelChanged -= OnFuelChanged;
        boundTo = null;
    }

    private void OnCreditsChanged(int balance, int change)
    {
        if (change != 0)
            pulseUntil = Time.unscaledTime + pulseSeconds;
        Refresh();
    }
    private void OnCargoChanged(ItemInstance item) => Refresh();
    private void OnCapacityChanged(int max) => Refresh();
    private void OnUpgradeInstalled(UpgradeSlot slot) => Refresh();
    private void OnFuelChanged(float fuel) => Refresh();

    /// <summary>Redraws every number and bar from the ship.</summary>
    public void Refresh()
    {
        if (ship == null)
            return;
        SetBar(hull, ship.HullCondition, true);
        SetPartBar(laser, UpgradeSlot.MiningLaser);
        SetPartBar(tractor, UpgradeSlot.Tractor);
        SetPartBar(thrusters, UpgradeSlot.Thrusters);

        creditsText.text = $"{ship.Credits:N0} CR";
        cargoText.text = $"{ship.CargoUnitsUsed}/{ship.CargoUnitsMax}";
        if (cargoFill != null)
            cargoFill.fillAmount = ship.CargoUnitsMax > 0 ? Mathf.Clamp01((float)ship.CargoUnitsUsed / ship.CargoUnitsMax) : 0f;
        int fuel = Mathf.FloorToInt(ship.Fuel), fuelMax = Mathf.FloorToInt(ship.FuelMax);
        if (fuelText != null)
            fuelText.text = $"Fuel {fuel}/{fuelMax}";
        if (fuelFill != null)
            fuelFill.fillAmount = fuelMax > 0 ? Mathf.Clamp01(ship.Fuel / ship.FuelMax) : 0f;
        RefreshCompact();
    }

    private void RefreshCompact()
    {
        if (hullRing != null)
        {
            hullRing.fillAmount = ship.HullCondition;
            hullRing.color = ColourOf(ship.HullCondition);
        }
        SetDot(laserDot, UpgradeSlot.MiningLaser);
        SetDot(tractorDot, UpgradeSlot.Tractor);
        SetDot(thrustersDot, UpgradeSlot.Thrusters);

        bool full = ship.IsCargoFull;
        if (stripText != null)
            stripText.text = $"{ship.Credits:N0} CR · {ship.CargoUnitsUsed}/{ship.CargoUnitsMax}" + (full ? " Full" : "")
                + $" · Fuel {Mathf.FloorToInt(ship.Fuel)}";
        if (stripBackground != null)
            stripBackground.color = full ? wornColour : stripColour;
    }

    private void SetDot(Image dot, UpgradeSlot slot)
    {
        if (dot == null)
            return;
        InstalledUpgrade record = ship.GetInstalledRecord(slot);
        dot.color = record != null ? ColourOf(record.condition) : new Color(1f, 1f, 1f, 0.25f);
    }

    private void SetPartBar(ConditionBar bar, UpgradeSlot slot)
    {
        InstalledUpgrade record = ship.GetInstalledRecord(slot);
        SetBar(bar, record != null ? record.condition : 0f, record != null);
    }

    private void SetBar(ConditionBar bar, float condition, bool present)
    {
        if (bar == null || bar.fill == null)
            return;
        bar.fill.fillAmount = present ? condition : 0f;
        if (bar.label != null)
            bar.label.text = present ? $"{Mathf.RoundToInt(condition * 100f)}%" : "-";
        if (present && bar.last >= 0f && condition < bar.last - 0.0001f)
            bar.flashUntil = Time.unscaledTime + flashSeconds;
        bar.last = present ? condition : -1f;
        bar.fill.color = ColourOf(condition);
    }

    private Color ColourOf(float condition) => BandFor(condition) switch
    {
        Band.Bad => badColour,
        Band.Worn => wornColour,
        _ => goodColour,
    };

    private void Update()
    {
        if (ship == null)
            return;
        Flash(hull);
        Flash(laser);
        Flash(tractor);
        Flash(thrusters);
        if (deliveryText != null && Time.unscaledTime >= nextDeliveryRefresh)
        {
            nextDeliveryRefresh = Time.unscaledTime + 0.5f;
            deliveryText.text = DeliveryLine();
        }
        if (goalText != null && Time.unscaledTime >= nextGoalRefresh)
        {
            nextGoalRefresh = Time.unscaledTime + 0.25f;
            goalText.text = GoalLine();
        }
        if (stripText != null)
        {
            float left = pulseUntil - Time.unscaledTime;
            float grow = left > 0f && pulseSeconds > 0f ? Mathf.Sin(left / pulseSeconds * Mathf.PI) * pulseScale : 0f;
            stripText.transform.localScale = Vector3.one * (1f + grow);
        }
        if (heatFill != null && ship.Tractor != null)
        {
            heatFill.fillAmount = ship.Tractor.Heat01;
            heatFill.color = ship.Tractor.IsOverheated ? badColour : heatColour;
        }
    }

    /// <summary>"Goal: Sniffle season 40% · 1h 12m" for the goal in this system, else "… in Green System" for the soonest one.</summary>
    private string GoalLine()
    {
        GoalService goals = ship.Session != null ? ship.Session.Goals : null;
        if (goals == null)
            return "";
        GoalState goal = goals.GoalIn(ship.SystemId);
        bool elsewhere = goal == null;
        if (elsewhere)
        {
            List<GoalState> showing = goals.Showing();
            goal = showing.Find(g => g.status == GoalStatus.Active);
            if (goal == null)
                return "";
        }
        GoalTemplateDefinition t = goals.Template(goal);
        string title = GoalService.Title(t, goal);
        if (goal.status == GoalStatus.Met)
            return $"Goal done: {title}!";
        string where = elsewhere && t != null && t.System != null ? $" in {t.System.displayName}" : "";
        string line = $"Goal: {title}{where} {Mathf.RoundToInt(goal.Progress * 100f)}% · {GoalService.FormatTime(goals.SecondsLeft(goal))}";
        if (minimap != null && minimap.IsExpanded)
            line += $"\n<size=80%>{ship.Session.Brief(goal).oneLine}</size>";
        return line;
    }

    /// <summary>"Fuego → City Port · bonus 2:31" for the passenger whose bonus ends first.</summary>
    private string DeliveryLine()
    {
        DeliveryService deliveries = ship.Session != null ? ship.Session.Deliveries : null;
        if (deliveries == null)
            return "";
        List<DeliveryState> aboard = deliveries.Carrying(ship.Id);
        if (aboard.Count == 0)
            return "";
        DeliveryState first = aboard[0];
        string line = $"{deliveries.NameOf(first)} → {deliveries.PortName(first.destinationPortId)}";
        double left = first.bonusUntil - ship.Session.Clock.Now;
        if (first.bonusReward > 0 && left > 0)
            line += $" · bonus {(int)left / 60}:{(int)left % 60:00}";
        if (aboard.Count > 1)
            line += $" (+{aboard.Count - 1})";
        return line;
    }

    private void Flash(ConditionBar bar)
    {
        if (bar == null || bar.fill == null || bar.last < 0f)
            return;
        Color baseColour = ColourOf(bar.last);
        if (Time.unscaledTime < bar.flashUntil)
            bar.fill.color = Color.Lerp(baseColour, Color.white, Mathf.PingPong(Time.unscaledTime * 8f, 1f));
        else
            bar.fill.color = baseColour;
    }
}
