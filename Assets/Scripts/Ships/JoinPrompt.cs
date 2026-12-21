using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The "New ship or Co-pilot?" choice a joining player sees (step 11b). The joining device isn't
/// paired to anyone yet, so this reads it directly: up/down to pick, A or Enter to join, B or Esc
/// to back out.
/// </summary>
public class JoinPrompt : MonoBehaviour
{
    [SerializeField, Required] private GameObject panel;
    [SerializeField, Required] private TextMeshProUGUI title;
    [SerializeField, Required] private Transform listParent;
    [Tooltip("Row template with a ListRow (the dock menu's PortRow).")]
    [SerializeField, Required] private GameObject rowPrefab;
    [SerializeField] private string selectedMark = "> ";
    [Tooltip("How far a stick must be pushed to move the choice.")]
    [SerializeField, Range(0.1f, 0.95f)] private float stickThreshold = 0.5f;

    private readonly List<ListRow> rows = new List<ListRow>();
    private List<SeatChoice> choices;
    private InputDevice device;
    private Action<InputDevice, SeatChoice> picked;
    private int selected;
    private int openedFrame;
    private int stickWas;

    public bool IsOpen => device != null;

    private void Awake()
    {
        Wiring.Check(this);
        panel.SetActive(false);
    }

    public void Open(InputDevice joining, List<SeatChoice> options, Action<InputDevice, SeatChoice> onPicked)
    {
        device = joining;
        choices = options;
        picked = onPicked;
        selected = 0;
        stickWas = 0;
        openedFrame = Time.frameCount; // the press that opened the prompt mustn't also pick
        title.text = device is Keyboard
            ? "Join the crew\n<size=60%>Up/Down to choose, Enter to join, Esc to cancel</size>"
            : "Join the crew\n<size=60%>Up/Down to choose, A to join, B to cancel</size>";

        ClearRows();
        foreach (SeatChoice choice in choices)
        {
            GameObject row = Instantiate(rowPrefab, listParent);
            if (row.TryGetComponent(out ListRow listRow))
            {
                listRow.SetIcon(null);
                rows.Add(listRow);
            }
        }
        Redraw();
        panel.SetActive(true);
    }

    public void Close()
    {
        device = null;
        picked = null;
        ClearRows();
        panel.SetActive(false);
    }

    private void Update()
    {
        if (device == null || Time.frameCount == openedFrame)
            return;
        if (!device.added)
        {
            Close();
            return;
        }

        int step = 0;
        bool confirm = false, cancel = false;
        if (device is Gamepad pad)
        {
            step = pad.dpad.up.wasPressedThisFrame ? -1 : pad.dpad.down.wasPressedThisFrame ? 1 : StickStep(pad.leftStick.ReadValue().y);
            confirm = pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame;
            cancel = pad.buttonEast.wasPressedThisFrame;
        }
        else if (device is Keyboard keys)
        {
            step = keys.upArrowKey.wasPressedThisFrame || keys.wKey.wasPressedThisFrame ? -1
                : keys.downArrowKey.wasPressedThisFrame || keys.sKey.wasPressedThisFrame ? 1 : 0;
            confirm = keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame;
            cancel = keys.escapeKey.wasPressedThisFrame;
        }

        if (cancel)
            Close();
        else if (confirm)
        {
            InputDevice who = device;
            SeatChoice choice = choices[selected];
            Action<InputDevice, SeatChoice> then = picked;
            Close();
            then?.Invoke(who, choice);
        }
        else if (step != 0)
        {
            selected = (selected + step + choices.Count) % choices.Count;
            Redraw();
        }
    }

    /// <summary>One step per push of the stick (up is -1), not one per frame.</summary>
    private int StickStep(float y)
    {
        int now = y > stickThreshold ? -1 : y < -stickThreshold ? 1 : 0;
        int step = now != stickWas ? now : 0;
        stickWas = now;
        return step;
    }

    private void Redraw()
    {
        for (int i = 0; i < rows.Count; i++)
            rows[i].SetText((i == selected ? selectedMark : "") + choices[i].Label, "");
    }

    private void ClearRows()
    {
        rows.Clear();
        for (int i = listParent.childCount - 1; i >= 0; i--)
        {
            Transform child = listParent.GetChild(i);
            child.SetParent(null, false);
            Destroy(child.gameObject);
        }
    }
}
