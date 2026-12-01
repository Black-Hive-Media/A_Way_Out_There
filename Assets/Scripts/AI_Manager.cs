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

    private Dictionary<string, AI_Message> messageDict = new Dictionary<string, AI_Message>();
    private Coroutine typeRoutine;

    private void Awake() => Wiring.Check(this);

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
                if (Random.value < snarkProbability && data.snarkyVariations.Length > 0)
                {
                    chosenText = data.snarkyVariations[Random.Range(0, data.snarkyVariations.Length)];
                }
                else
                {
                    chosenText = data.helpfulVariations[Random.Range(0, data.helpfulVariations.Length)];
                }

                // Start Typewriter
                if (typeRoutine != null) StopCoroutine(typeRoutine);
                typeRoutine = StartCoroutine(TypeText(chosenText));
            //}
        }
    }
   

    private IEnumerator TypeText(string text)
    {
        messagePanel.SetActive(true);
        dialogueText.text = "";

        foreach (char letter in text.ToCharArray())
        {
            dialogueText.text += letter;
            yield return new WaitForSeconds(typingSpeed);
        }

        yield return new WaitForSeconds(displayDuration);
        messagePanel.SetActive(false);
    }

}
