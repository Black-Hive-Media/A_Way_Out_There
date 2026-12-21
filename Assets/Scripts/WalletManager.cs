using TMPro;
using UnityEngine;

/// <summary>
/// Credits display for one ship. Holds no money itself; it shows the bound Ship's wallet and
/// reacts to its CreditsChanged event. To change credits, call Ship.AddCredits / TrySpendCredits.
/// </summary>
public class WalletManager : MonoBehaviour
{
    [Tooltip("Ship this display shows.")]
    [SerializeField, Required] private Ship ship;

    [Tooltip("Optional text to update (the port menu shows credits through PlayerCredits).")]
    [SerializeField] private TextMeshProUGUI creditsText;

    [Tooltip("A single sale above this triggers the ship AI's BigProfit line.")]
    [SerializeField] private int bigProfitThreshold = 1000;

    public Ship Ship => ship;

    private void Awake() => Wiring.Check(this);

    private void Start() => Bind(ship);

    private void OnDestroy() => Unbind();

    public void Bind(Ship newShip)
    {
        Unbind();
        ship = newShip;
        if (ship != null)
        {
            ship.CreditsChanged += OnCreditsChanged;
            ship.StateReplaced += OnStateReplaced;
        }
    }

    private void Unbind()
    {
        if (ship != null)
        {
            ship.CreditsChanged -= OnCreditsChanged;
            ship.StateReplaced -= OnStateReplaced;
        }
    }

    private void OnStateReplaced()
    {
        if (creditsText != null)
            creditsText.text = "Credits: " + ship.Credits;
    }

    private void OnCreditsChanged(int balance, int change)
    {
        if (creditsText != null)
            creditsText.text = "Credits: " + balance;

        if (change > bigProfitThreshold)
            ship.Say(DialogTriggers.BigProfit);
    }
}
