using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;

/// <summary>
/// Local multiplayer joining (step 11a). A new player presses Start on a gamepad (or Enter on a
/// keyboard no one is using) and gets the next hidden ship slot, paired with that device. Views are
/// then laid out with SplitScreenLayout. Slot 1 is player 1 and always showing. The Co-pilot choice
/// arrives in step 11b.
/// </summary>
public class CrewJoin : MonoBehaviour
{
    [Tooltip("Every ship slot, in join order. Slot 1 starts showing; the rest start hidden.")]
    [SerializeField, Required] private List<ShipRig> rigs = new List<ShipRig>();

    private IDisposable listener;

    /// <summary>A player joined and took this ship.</summary>
    public event Action<ShipRig> Joined;

    private void Awake() => Wiring.Check(this);

    private void OnEnable() => listener = InputSystem.onAnyButtonPress.Call(OnButton);

    private void OnDisable()
    {
        listener?.Dispose();
        listener = null;
    }

    private void Start() => ApplyLayout();

    private static bool IsJoinButton(InputControl control) =>
        (control.device is Gamepad pad && control == pad.startButton) ||
        (control.device is Keyboard keys && control == keys.enterKey);

    private void OnButton(InputControl control)
    {
        if (!IsJoinButton(control) || IsInUse(control.device))
            return;
        foreach (ShipRig rig in rigs)
            if (rig != null && !rig.Joined)
            {
                Join(rig, control.device);
                return;
            }
    }

    /// <summary>True if a showing ship already uses this device.</summary>
    private bool IsInUse(InputDevice device)
    {
        foreach (ShipRig rig in rigs)
            if (rig != null && rig.Joined && rig.Ship.Input != null)
                foreach (InputDevice d in rig.Ship.Input.devices)
                    if (d == device)
                        return true;
        return false;
    }

    private void Join(ShipRig rig, InputDevice device)
    {
        rig.gameObject.SetActive(true);
        var input = rig.Ship.Input;
        if (device is Keyboard)
            input.SwitchCurrentControlScheme("Keyboard&Mouse", device, Mouse.current);
        else
            input.SwitchCurrentControlScheme("Gamepad", device);
        Debug.Log($"[Crew] {device.displayName} joined as {rig.Ship.Id}.");
        ApplyLayout();
        Joined?.Invoke(rig);
    }

    /// <summary>Gives each showing ship its part of the screen.</summary>
    public void ApplyLayout()
    {
        var showing = new List<ShipRig>();
        foreach (ShipRig rig in rigs)
            if (rig != null && rig.Joined)
                showing.Add(rig);
        for (int i = 0; i < showing.Count; i++)
            showing[i].SetView(SplitScreenLayout.ViewRect(i, showing.Count), SplitScreenLayout.IsQuarter(showing.Count));
    }
}
