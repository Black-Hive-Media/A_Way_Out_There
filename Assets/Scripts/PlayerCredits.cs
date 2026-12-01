using UnityEngine;
using TMPro;

/// <summary>
/// Shows a ship's credits in the TextMeshPro on this object, and keeps it current while enabled
/// (sales, purchases, anything that changes the wallet).
/// </summary>
public class PlayerCredits : MonoBehaviour
{
    [Tooltip("Ship whose credits to show.")]
    [SerializeField, Required] private Ship ship;

    private Ship listeningTo;
    private TextMeshProUGUI text;

    private void Awake()
    {
        text = GetComponent<TextMeshProUGUI>();
        Wiring.Check(this);
    }

    private void OnEnable()
    {
        if (ship != null)
        {
            ship.CreditsChanged += OnCreditsChanged;
            ship.StateReplaced += UpdateCredits;
            listeningTo = ship;
        }
        UpdateCredits();
    }

    private void OnDisable()
    {
        if (listeningTo != null)
        {
            listeningTo.CreditsChanged -= OnCreditsChanged;
            listeningTo.StateReplaced -= UpdateCredits;
        }
        listeningTo = null;
    }

    private void OnCreditsChanged(int balance, int change) => UpdateCredits();

    public void UpdateCredits()
    {
        if (ship == null || text == null)
            return;
        text.text = "Credits: \n" + ship.Credits.ToString();
    }
}
