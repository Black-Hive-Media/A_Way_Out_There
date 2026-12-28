using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;

/// <summary>
/// Local multiplayer joining (steps 11a, 11b). A new player presses Start on a gamepad (or Enter on
/// a keyboard no one is using) and picks a seat on the join prompt: a new ship (the next hidden
/// slot, laid out with SplitScreenLayout) or Co-pilot on a flying ship. With only one seat free
/// they take it straight away. Slot 1 is player 1 and always showing.
/// </summary>
public class CrewJoin : MonoBehaviour
{
    [Tooltip("Every ship slot, in join order. Slot 1 starts showing; the rest start hidden.")]
    [SerializeField, Required] private List<ShipRig> rigs = new List<ShipRig>();
    [SerializeField, Required] private JoinPrompt prompt;

    private IDisposable listener;

    /// <summary>A player joined and took a new ship.</summary>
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
        // Time stands still while the pause menu is open; joining waits until it closes.
        if (!IsJoinButton(control) || prompt.IsOpen || IsInUse(control.device) || Time.timeScale == 0f)
            return;
        List<SeatChoice> options = Options();
        if (options.Count == 1)
            Take(control.device, options[0]);
        else if (options.Count > 1)
            prompt.Open(control.device, options, Take);
    }

    private List<SeatChoice> Options()
    {
        var joined = new bool[rigs.Count];
        var coPilot = new bool[rigs.Count];
        for (int i = 0; i < rigs.Count; i++)
        {
            // A missing slot counts as taken, so it's never offered
            joined[i] = rigs[i] == null || rigs[i].Joined;
            coPilot[i] = rigs[i] == null || rigs[i].CoPilot.Seated;
        }
        return CrewSeats.Options(joined, coPilot);
    }

    /// <summary>True if a Pilot or Co-pilot already uses this device.</summary>
    private bool IsInUse(InputDevice device)
    {
        foreach (ShipRig rig in rigs)
        {
            if (rig == null || !rig.Joined)
                continue;
            if (Uses(rig.Ship.Input, device) || (rig.CoPilot.Seated && Uses(rig.CoPilot.Input, device)))
                return true;
        }
        return false;
    }

    private static bool Uses(PlayerInput input, InputDevice device)
    {
        if (input != null)
            foreach (InputDevice d in input.devices)
                if (d == device)
                    return true;
        return false;
    }

    private void Take(InputDevice device, SeatChoice choice)
    {
        if (IsInUse(device))
            return;
        ShipRig rig = rigs[choice.ship];
        if (choice.role == SeatRole.CoPilot)
        {
            if (rig.Joined && !rig.CoPilot.Seated)
                rig.CoPilot.Seat(device);
        }
        else if (!rig.Joined)
            Join(rig, device);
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
