using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// A short list of replies under the comms panel's current line (step 13b), picked with the crew's
/// UI controls. Whoever starts an exchange shows it; picking a reply (or Cancel) closes it. The HUD
/// keeps comms on screen while it's open.
/// </summary>
public class CommsReplies : MonoBehaviour
{
    [SerializeField, Required] private Ship ship;
    [SerializeField, Required] private EventSystem eventSystem;
    [Tooltip("Shown while replies are offered.")]
    [SerializeField, Required] private GameObject panel;
    [SerializeField, Required] private Transform listParent;
    [Tooltip("Row template with a ListRow (the Hail menu's row).")]
    [SerializeField, Required] private GameObject rowPrefab;
    [Tooltip("UI action that closes the replies without picking (B / Esc).")]
    [SerializeField, Required] private InputActionReference cancelAction;

    private RowList rows;
    private Action onCancel;
    private InputAction cancel;
    private bool started;

    public bool IsOpen { get; private set; }

    private void Awake()
    {
        if (Wiring.Check(this))
            rows = new RowList(listParent, rowPrefab, eventSystem);
        panel.SetActive(false);
    }

    private void Start()
    {
        started = true;
        Subscribe(); // after every OnEnable, so a joining player's PlayerInput has its own actions
    }

    private void OnEnable()
    {
        if (started)
            Subscribe();
    }

    private void OnDisable()
    {
        if (cancel != null) cancel.performed -= OnCancel;
        Close();
    }

    private void Subscribe()
    {
        if (cancel != null) cancel.performed -= OnCancel;
        cancel = PlayerActions.For(ship.Input, cancelAction);
        if (cancel != null) cancel.performed += OnCancel;
    }

    private void OnCancel(InputAction.CallbackContext _)
    {
        if (!IsOpen)
            return;
        Action cancelled = onCancel;
        Close();
        cancelled?.Invoke();
    }

    /// <summary>
    /// Offers these replies; picking one closes the list, then runs its action. Cancel (B / Esc)
    /// closes it and runs `cancelled`.
    /// </summary>
    public void Show(IReadOnlyList<(string label, Action pick)> replies, Action cancelled = null)
    {
        if (!isActiveAndEnabled || replies == null || replies.Count == 0)
            return;
        rows.Clear();
        foreach ((string label, Action pick) in replies)
            rows.Add(label, "", null, () =>
            {
                Close();
                pick?.Invoke();
            });
        onCancel = cancelled;
        panel.SetActive(true);
        IsOpen = true;
        rows.Select(0);
    }

    public void Close()
    {
        if (!IsOpen)
            return;
        IsOpen = false;
        onCancel = null;
        if (rows != null)
            rows.Clear();
        panel.SetActive(false);
        if (eventSystem != null)
            eventSystem.SetSelectedGameObject(null);
    }
}
