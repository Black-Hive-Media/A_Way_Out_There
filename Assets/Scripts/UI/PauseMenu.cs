using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The pause menu. Any player presses Pause (Start, or Esc while flying) and the whole game freezes
/// for every view, showing the controls and how to open each menu. Only the player who paused can
/// resume (Start, B, Esc or Enter); everyone else's buttons are off until then. Goal deadlines run
/// on real time and keep going.
/// </summary>
public class PauseMenu : MonoBehaviour
{
    [Tooltip("Every ship slot (the same list as CrewJoin): their Pilots and Co-pilots can pause.")]
    [SerializeField, Required] private List<ShipRig> rigs = new List<ShipRig>();
    [Tooltip("The input asset, to name each control in the list.")]
    [SerializeField, Required] private InputActionAsset actions;
    [Tooltip("Player action that pauses while flying (Start / Esc).")]
    [SerializeField, Required] private InputActionReference pauseAction;
    [Tooltip("UI action that pauses from a menu (Start).")]
    [SerializeField, Required] private InputActionReference menuPauseAction;
    [Tooltip("Paused action that resumes (Start, B, Esc or Enter).")]
    [SerializeField, Required] private InputActionReference resumeAction;
    [SerializeField, Required] private GameObject panel;
    [SerializeField, Required] private TMP_Text titleText;
    [SerializeField, Required] private TMP_Text controlsText;
    [SerializeField, Required] private TMP_Text footerText;

    private const string PausedMap = "Paused";

    private PlayerInput pauser;
    private string pauserMap;
    private float timeScaleBefore = 1f;
    private int quietUntilFrame;

    public bool IsPaused => pauser != null;

    private void Awake()
    {
        Wiring.Check(this);
        panel.SetActive(false);
    }

    private void OnDisable()
    {
        if (IsPaused)
            Resume();
    }

    private void Update()
    {
        // The press that paused or resumed must not also count for the map switched to.
        if (Time.frameCount <= quietUntilFrame)
            return;
        if (pauser == null)
        {
            foreach ((PlayerInput input, string who) in Players())
                if (Pressed(input, pauseAction) || Pressed(input, menuPauseAction))
                {
                    Pause(input, who);
                    return;
                }
        }
        else if (Pressed(pauser, resumeAction))
            Resume();
    }

    private void Pause(PlayerInput input, string who)
    {
        pauser = input;
        pauserMap = input.currentActionMap != null ? input.currentActionMap.name : "Player";
        timeScaleBefore = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        foreach ((PlayerInput other, string _) in Players())
            if (other != input)
                other.DeactivateInput();
        input.SwitchCurrentActionMap(PausedMap);
        quietUntilFrame = Time.frameCount + 1;

        Gamepad pad = PadOf(input);
        titleText.text = $"Paused by {who}";
        controlsText.text = ControlsGuide.Text(actions, pad);
        footerText.text = pad != null
            ? $"{who}: press {ControlsGuide.PadLabel(new ControlsGuide.Row("", "Player/Pause"), actions, pad)} or {ControlsGuide.PadLabel(new ControlsGuide.Row("", "", padControl: "buttonEast"), actions, pad)} to resume"
            : $"{who}: press Esc or Enter to resume";
        panel.SetActive(true);
    }

    private void Resume()
    {
        PlayerInput input = pauser;
        pauser = null;
        panel.SetActive(false);
        if (input != null)
            input.SwitchCurrentActionMap(pauserMap);
        foreach ((PlayerInput other, string _) in Players())
            if (other != input)
                other.ActivateInput();
        Time.timeScale = timeScaleBefore;
        AudioListener.pause = false;
        quietUntilFrame = Time.frameCount + 1;
    }

    /// <summary>Every seated player's input and how the menu names them.</summary>
    private IEnumerable<(PlayerInput input, string who)> Players()
    {
        foreach (ShipRig rig in rigs)
        {
            if (rig == null || !rig.Joined || rig.Ship == null)
                continue;
            if (rig.Ship.Input != null)
                yield return (rig.Ship.Input, rig.Ship.DisplayName);
            if (rig.CoPilot != null && rig.CoPilot.Seated && rig.CoPilot.Input != null)
                yield return (rig.CoPilot.Input, $"{rig.Ship.DisplayName}'s Co-pilot");
        }
    }

    private static bool Pressed(PlayerInput input, InputActionReference reference)
    {
        InputAction action = PlayerActions.For(input, reference);
        return action != null && action.enabled && action.WasPressedThisFrame();
    }

    private static Gamepad PadOf(PlayerInput input)
    {
        foreach (InputDevice device in input.devices)
            if (device is Gamepad pad)
                return pad;
        return null;
    }
}
