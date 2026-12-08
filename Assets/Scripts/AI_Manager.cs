using System;
using UnityEngine;
using TMPro;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// The ship AI's voice: types a helpful or cheeky line into the message panel. Ships hold a
/// reference to it in the Inspector and speak through Ship.Say.
/// </summary>
public class AI_Manager : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField, Required] private TextMeshProUGUI dialogueText;
    [SerializeField, Required] private GameObject messagePanel;

    [Header("Settings")]
    [SerializeField] private float typingSpeed = 0.05f;
    [SerializeField] private float displayDuration = 3f;
    [Range(0, 1)] public float snarkProbability = 0.3f;

    [Header("Data")]
    [SerializeField, Required] private AIMessageDatabase database;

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

    private Dictionary<string, AI_Message> messageDict = new Dictionary<string, AI_Message>();
    private Coroutine typeRoutine;

    private void Awake() => Wiring.Check(this);

    /// <summary>Shows a line from anyone on the comms panel ("Big Bertha: ...", "You → Big Bertha: ...").</summary>
    /// <returns>False if the panel is hidden (docked), so the line wasn't shown.</returns>
    public bool Post(string speaker, string text)
    {
        if (!isActiveAndEnabled || string.IsNullOrEmpty(text))
            return false;
        if (typeRoutine != null) StopCoroutine(typeRoutine);
        typeRoutine = StartCoroutine(TypeText(string.IsNullOrEmpty(speaker) ? "" : $"<b>{speaker}:</b> ", text));
        return true;
    }

    /// <summary>Says the line with this message id. Gameplay code calls Ship.Say, which calls this.</summary>
    public void TriggerMessage(string id)
    {
        if (!isActiveAndEnabled)
            return;
        AI_Message data = database.GetMessage(id);
        if (data != null)
        {
           // if (messageDict.TryGetValue(id, out AI_Message data))
            //{
                string chosenText = "";

                // Procedural Logic: Snark vs. Helpful
                if (UnityEngine.Random.value < snarkProbability && data.snarkyVariations.Length > 0)
                {
                    chosenText = data.snarkyVariations[UnityEngine.Random.Range(0, data.snarkyVariations.Length)];
                }
                else
                {
                    chosenText = data.helpfulVariations[UnityEngine.Random.Range(0, data.helpfulVariations.Length)];
                }

                Post("Ship AI", chosenText);
            //}
        }
    }
   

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
