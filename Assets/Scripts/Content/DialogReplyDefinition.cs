using UnityEngine;

/// <summary>What picking a reply does.</summary>
public enum DialogAction
{
    /// <summary>Nothing beyond the answer.</summary>
    None,
    OpenSell,
    OpenBuy,
    OpenUpgrades,
    OpenRepairs,
    OpenDeliveries,
    /// <summary>Don't dock after all: the ship turns round and flies back out.</summary>
    Leave,
}

/// <summary>
/// One reply a crew can pick in a two-way exchange (a row of dialog_replies.csv, step 13b). The
/// exchange's opening line is the dialog_lines.csv trigger of the same key; picking a reply does its
/// action, and the speaker answers with the reply's answer trigger.
/// </summary>
[CreateAssetMenu(fileName = "dlr_new", menuName = "Content/Dialog Reply")]
public class DialogReplyDefinition : ContentDefinition
{
    [Tooltip("The exchange this reply belongs to, e.g. PortArrival.")]
    public string exchangeKey = "";
    [Tooltip("Position in the reply list (lower first).")]
    public int order;
    [Tooltip("What the crew picks, e.g. 'Repairs, please'.")]
    public string label = "";
    public DialogAction action;
    [Tooltip("The dialog_lines.csv trigger the speaker answers with (blank: no answer).")]
    public string answerTrigger = "";
}
