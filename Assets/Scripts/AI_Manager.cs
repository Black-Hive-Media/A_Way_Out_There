using System;
using UnityEngine;
using TMPro;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// A crew's comms panel: types each line in, with the speaker's name coloured by channel. Ships hold
/// a reference to it in the Inspector; Ship.Say and Ship.Hear pick lines (DialogService) and post here.
/// </summary>
public class AI_Manager : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField, Required] private TextMeshProUGUI dialogueText;
    [SerializeField, Required] private GameObject messagePanel;

    [Header("Settings")]
    [SerializeField] private float typingSpeed = 0.05f;
    [SerializeField] private float displayDuration = 3f;
    [Tooltip("Unused since step 13a (each player's Ship AI tone setting decides); remove once confirmed.")]
    [Range(0, 1)] public float snarkProbability = 0.3f;

    [Header("Data")]
    [Tooltip("Unused since step 13a (lines come from dialog_lines.csv); remove once confirmed.")]
    [SerializeField] private AIMessageDatabase database;

    [Header("Channel colours")]
    [SerializeField] private Color shipAiColor = new Color(0.5f, 0.85f, 1f);
    [SerializeField] private Color portColor = new Color(0.55f, 0.95f, 0.55f);
    [SerializeField] private Color openColor = new Color(1f, 0.85f, 0.42f);
    [SerializeField] private Color playerColor = Color.white;

    [Header("Comms log")]
    [Tooltip("Optional: shows the last few lines above the current one (the HUD's comms panel).")]
    [SerializeField] private TextMeshProUGUI historyText;
    [SerializeField, Min(0)] private int historyLines = 2;
    [Tooltip("Hide the message panel when a line has been shown. Off for a comms panel that stays on screen.")]
    [SerializeField] private bool hidePanelWhenDone = true;

    private readonly List<string> history = new List<string>();
    private string currentLine = "";

    /// <summary>A line started typing.</summary>
    public event Action LineStarted;
    /// <summary>The line finished typing (the HUD lets comms linger, then slides it away).</summary>
    public event Action LineFinished;

    private Coroutine typeRoutine;

    private void Awake() => Wiring.Check(this);

    /// <summary>Shows a line from anyone on the comms panel ("Big Bertha: ...", "You → Big Bertha: ...").</summary>
    /// <returns>False if the panel is hidden (docked), so the line wasn't shown.</returns>
    public bool Post(string speaker, string text, DialogChannel channel = DialogChannel.ShipAI)
    {
        if (!isActiveAndEnabled || string.IsNullOrEmpty(text))
            return false;
        if (typeRoutine != null) StopCoroutine(typeRoutine);
        string prefix = string.IsNullOrEmpty(speaker) ? ""
            : $"<color=#{ColorUtility.ToHtmlStringRGB(ColorOf(channel))}><b>{speaker}:</b></color> ";
        typeRoutine = StartCoroutine(TypeText(prefix, text));
        return true;
    }

    private Color ColorOf(DialogChannel channel) => channel switch
    {
        DialogChannel.PortComms => portColor,
        DialogChannel.OpenComms => openColor,
        DialogChannel.PlayerComms => playerColor,
        _ => shipAiColor,
    };

    private IEnumerator TypeText(string prefix, string text)
    {
        PushHistory();
        currentLine = prefix + text;
        messagePanel.SetActive(true);
        dialogueText.text = prefix;
        LineStarted?.Invoke();

        foreach (char letter in text.ToCharArray())
        {
            dialogueText.text += letter;
            yield return new WaitForSeconds(typingSpeed);
        }
        LineFinished?.Invoke();

        yield return new WaitForSeconds(displayDuration);
        if (hidePanelWhenDone)
            messagePanel.SetActive(false);
    }

    /// <summary>Moves the line on screen into the history (newest last).</summary>
    private void PushHistory()
    {
        if (historyText == null || string.IsNullOrEmpty(currentLine))
            return;
        history.Add(currentLine);
        while (history.Count > historyLines)
            history.RemoveAt(0);
        historyText.text = string.Join("\n", history);
    }

}
