// UI press: press an on-screen uGUI Button the way a mouse click does (EventSystem pointer click).
// Tokens: __BUTTON__  the button's visible label text (TMP or legacy Text), or its GameObject name.
// Refuses buttons that are hidden or not interactable, and reports them, because a player can't press those.
// Use '' to list every visible button instead of pressing one.
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEngine.EventSystems;
using UnityEngine.UI;

internal class CommandScript : IRunCommand
{
    static string Label(Button b)
    {
        var tmp = b.GetComponentInChildren<TMPro.TMP_Text>(true);
        if (tmp != null) return tmp.text.Trim();
        var txt = b.GetComponentInChildren<Text>(true);
        return txt != null ? txt.text.Trim() : "";
    }

    public void Execute(ExecutionResult result)
    {
        if (!EditorApplication.isPlaying) { result.LogError("UI not in Play mode"); return; }
        string want = "__BUTTON__";
        var visible = Object.FindObjectsByType<Button>(FindObjectsInactive.Exclude).Where(b => b.gameObject.activeInHierarchy).ToList();
        if (want == "")
        {
            foreach (var b in visible) result.Log("UI button '{0}' label='{1}' interactable={2}", b.gameObject.name, Label(b), b.IsInteractable());
            return;
        }
        var match = visible.FirstOrDefault(b => Label(b) == want) ?? visible.FirstOrDefault(b => b.gameObject.name == want);
        if (match == null) { result.LogError("UI no visible button labelled or named '" + want + "'. Visible: " + string.Join(" | ", visible.Select(b => b.gameObject.name + "='" + Label(b) + "'"))); return; }
        if (!match.IsInteractable()) { result.LogError("UI button '" + want + "' is visible but not interactable"); return; }
        var data = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
        ExecuteEvents.Execute(match.gameObject, data, ExecuteEvents.pointerClickHandler);
        result.Log("UI pressed '{0}' ({1})", Label(match), match.gameObject.name);
    }
}
