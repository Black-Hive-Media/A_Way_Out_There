using System;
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

    [Header("Colours")]
    [SerializeField] private Color goodColour = new Color(0.35f, 0.85f, 0.75f);
    [SerializeField] private Color wornColour = new Color(1f, 0.72f, 0.2f);
    [SerializeField] private Color badColour = new Color(0.95f, 0.3f, 0.3f);
    [SerializeField] private Color heatColour = new Color(1f, 0.55f, 0.15f);
    [Tooltip("How long a bar flashes after the part takes wear (seconds).")]
    [SerializeField, Min(0)] private float flashSeconds = 0.6f;

    private Ship boundTo;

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
        boundTo = null;
    }

    private void OnCreditsChanged(int balance, int change) => Refresh();
    private void OnCargoChanged(ItemInstance item) => Refresh();
    private void OnCapacityChanged(int max) => Refresh();
    private void OnUpgradeInstalled(UpgradeSlot slot) => Refresh();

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
        if (heatFill != null && ship.Tractor != null)
        {
            heatFill.fillAmount = ship.Tractor.Heat01;
            heatFill.color = ship.Tractor.IsOverheated ? badColour : heatColour;
        }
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
