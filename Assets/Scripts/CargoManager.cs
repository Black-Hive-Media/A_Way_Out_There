using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Cargo HUD for one ship: fill bar, capacity text, "cargo full" banner, item icons and the
/// ship AI's cargo lines. Holds no cargo itself; it shows the bound Ship's cargo and reacts to
/// its events. To change cargo, call the Ship (AddCargo / RemoveCargo).
/// </summary>
public class CargoManager : MonoBehaviour
{
    [Tooltip("Ship this HUD shows.")]
    [SerializeField, Required] private Ship ship;

    [Tooltip("The Cargo_UI animator that plays the drop-down banner.")]
    [SerializeField, Required] private Animator dropdownAnimator;

    public TextMeshProUGUI cargoText;
    public GameObject cargoFullImg;
    public Image cargoFill;

    public Transform[] placeHolderIconPos;

    private class HudIcon
    {
        public GameObject icon;
        public int slot = -1;
    }

    /// <summary>HUD icon and slot for each cargo instance, by instanceId.</summary>
    private readonly Dictionary<string, HudIcon> iconsById = new Dictionary<string, HudIcon>();

    private const float PickupLineDelay = 1f;
    private readonly List<ItemInstance> pendingPickups = new List<ItemInstance>();
    private float pickupLineAt;

    public Ship Ship => ship;

    private void Awake() => Wiring.Check(this);

    private void Start() => Bind(ship);

    private void OnDestroy() => Unbind();

    /// <summary>Show a different ship (used by split-screen later).</summary>
    public void Bind(Ship newShip)
    {
        Unbind();
        ship = newShip;
        if (ship == null)
            return;

        ship.CargoAdded += OnCargoAdded;
        ship.CargoRemoved += OnCargoRemoved;
        ship.CargoRejected += OnCargoRejected;
        ship.CargoCapacityChanged += OnCargoCapacityChanged;
        ship.CargoPerished += OnCargoPerished;
        ship.StateReplaced += OnStateReplaced;

        OnStateReplaced(); // draw whatever the ship holds now (it may already be loaded)
    }

    private void Unbind()
    {
        if (ship == null)
            return;
        ship.CargoAdded -= OnCargoAdded;
        ship.CargoRemoved -= OnCargoRemoved;
        ship.CargoRejected -= OnCargoRejected;
        ship.CargoCapacityChanged -= OnCargoCapacityChanged;
        ship.CargoPerished -= OnCargoPerished;
        ship.StateReplaced -= OnStateReplaced;
    }

    // ---------------------------------------------------------------- Ship events

    private void OnCargoAdded(ItemInstance item)
    {
        // Reeled in or mined (passengers have their own lines): named a moment later, so a rock's drops come as one line.
        if ((item.source == AcquisitionSource.Debris || item.source == AcquisitionSource.Mined) && !(item.Definition is LivingCargo))
        {
            pendingPickups.Add(item);
            pickupLineAt = Time.time + PickupLineDelay;
        }
        UpdateFill();

        if (ship.IsCargoFull && !cargoFullImg.activeInHierarchy)
        {
            SayPickups();
            cargoFullImg.SetActive(true);
            ship.Say(DialogTriggers.CargoBayFull);
        }

        PlayDropdown(cargoFullImg.activeInHierarchy ? "UI_dropdown_Stay" : "UI_dropdown");
        SpawnHudIcon(item);
    }

    private void OnCargoRemoved(ItemInstance item)
    {
        UpdateFill();
        HideFullBannerIfRoom();

        if (iconsById.TryGetValue(item.instanceId, out HudIcon hud))
        {
            if (hud.icon != null)
                Destroy(hud.icon);
            iconsById.Remove(item.instanceId);
        }
    }

    private void Update()
    {
        if (pendingPickups.Count > 0 && Time.time >= pickupLineAt)
            SayPickups();
    }

    /// <summary>"Picked up 3 Gold." Refinery-bound finds get the ore line instead.</summary>
    private void SayPickups()
    {
        if (pendingPickups.Count == 0)
            return;
        var names = new List<string>();
        bool allOre = true;
        foreach (ItemInstance item in pendingPickups)
        {
            names.Add(ship.Session != null && ship.Session.Items != null ? ship.Session.Items.NameOf(item) : item.itemId);
            SpacePortDefinition goesTo = item.Definition != null ? item.Definition.targetSpacePort : null;
            allOre &= goesTo != null && goesTo.portType == SpacePortDefinition.PortType.Refinery;
        }
        pendingPickups.Clear();
        ship.Say(allOre ? DialogTriggers.PickedUpDirt : DialogTriggers.GenericPickup, ("item", PickupNames.Describe(names)));
    }

    private void OnCargoRejected(ItemInstance item)
    {
        ship.Say(DialogTriggers.CargoBayUpgradeNeeded);
    }

    private void OnCargoCapacityChanged(int newMax)
    {
        UpdateCapacityText();
        UpdateFill();
        HideFullBannerIfRoom();
        ship.Say(DialogTriggers.CargoUpgraded);
    }

    /// <summary>An item went off: swap its icon for the perished item's, in the same slot.</summary>
    private void OnCargoPerished(ItemInstance item)
    {
        if (iconsById.TryGetValue(item.instanceId, out HudIcon hud))
        {
            if (hud.icon != null)
                Destroy(hud.icon);
            iconsById.Remove(item.instanceId);
        }
        SpawnHudIcon(item);
        UpdateFill();
        ship.Say(DialogTriggers.ItemPerished);
    }

    /// <summary>Loaded save or new game: redraw everything without AI lines or animations.</summary>
    private void OnStateReplaced()
    {
        RebuildIcons();
        UpdateCapacityText();
        UpdateFill();
        if (cargoFullImg != null)
            cargoFullImg.SetActive(ship.IsCargoFull && ship.State.cargo.Count > 0);
    }

    // ---------------------------------------------------------------- HUD

    private void UpdateCapacityText()
    {
        if (cargoText != null)
            cargoText.text = "Cargo Capacity: " + ship.CargoUnitsMax;
    }

    private void UpdateFill()
    {
        if (cargoFill != null)
            cargoFill.fillAmount = ship.CargoUnitsMax > 0 ? Mathf.Clamp01((float)ship.CargoUnitsUsed / ship.CargoUnitsMax) : 0f;
    }

    private void HideFullBannerIfRoom()
    {
        if (cargoFullImg.activeInHierarchy && !ship.IsCargoFull)
        {
            cargoFullImg.SetActive(false);
            PlayDropdown("UI_dropdown_Rev");
        }
    }

    private void PlayDropdown(string state)
    {
        if (dropdownAnimator != null)
            dropdownAnimator.Play(state, 0);
    }

    /// <summary>Icon in the first free slot, keyed by the instance id.</summary>
    private void SpawnHudIcon(ItemInstance item)
    {
        var hud = new HudIcon { slot = FirstFreeSlot() };
        CollectibleItem definition = item.Definition;
        if (definition != null && definition.prefabForHud != null && hud.slot >= 0)
        {
            Transform slot = placeHolderIconPos[hud.slot];
            // Parented in local space: the HUD canvas is scaled far below world size, so keeping the
            // prefab's world scale would blow the icon up across the whole view.
            hud.icon = Instantiate(definition.prefabForHud, slot, false);
            if (hud.icon.transform is RectTransform rect)
            {
                // Fill the slot: the prefabs carry stray offsets and sizes from their old scene placement
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.sizeDelta = Vector2.zero;
                rect.anchoredPosition = Vector2.zero;
            }
            hud.icon.name = $"{definition.prefabForHud.name} [{item.ShortId}]";
            Sprite picture = ship.Session != null && ship.Session.Items != null ? ship.Session.Items.IconOf(item) : null;
            if (picture != null && hud.icon.TryGetComponent(out Image image))
            {
                image.sprite = picture;
                image.preserveAspect = true;
            }
        }
        iconsById[item.instanceId] = hud;
    }

    private int FirstFreeSlot()
    {
        for (int slot = 0; slot < placeHolderIconPos.Length; slot++)
        {
            bool used = false;
            foreach (HudIcon hud in iconsById.Values)
                if (hud.slot == slot) { used = true; break; }
            if (!used)
                return slot;
        }
        return -1; // more cargo than slots: no icon
    }

    private void RebuildIcons()
    {
        foreach (HudIcon hud in iconsById.Values)
            if (hud.icon != null)
                Destroy(hud.icon);
        iconsById.Clear();

        foreach (ItemInstance item in ship.State.cargo)
            if (item != null)
                SpawnHudIcon(item);
    }
}
