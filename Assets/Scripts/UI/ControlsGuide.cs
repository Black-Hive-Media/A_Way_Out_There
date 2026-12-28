using System.Text;
using UnityEngine.InputSystem;

/// <summary>
/// The controls list on the pause menu. Each row names what a button does and which action it is,
/// so the labels follow the input asset: a gamepad label is read from the pausing player's own pad
/// (Switch, Xbox and PlayStation pads name their buttons differently). Sticks and keys that read
/// badly from the bindings are written out instead.
/// </summary>
public static class ControlsGuide
{
    public struct Row
    {
        public string what;
        /// <summary>"Map/Action", or several joined with |. Empty when pad and keys are written out.</summary>
        public string actions;
        /// <summary>A gamepad control path ("buttonSouth") read from the pad, for buttons that aren't one action.</summary>
        public string padControl;
        public string pad;
        public string keys;

        public Row(string what, string actions, string pad = null, string keys = null, string padControl = null)
        {
            this.what = what;
            this.actions = actions;
            this.pad = pad;
            this.keys = keys;
            this.padControl = padControl;
        }
    }

    public static readonly Row[] Flying =
    {
        new Row("Fly", "", "Left stick", "W A S D or arrows"),
        new Row("Mining laser (hold)", "Player/Attack"),
        new Row("Tractor beam", "Player/DeployTractorBeam", keys: "Shift"),
        new Row("Reel it in", "Player/PullBeam"),
        new Row("Hail a ship: dock, trade, chat", "Player/Hail"),
        new Row("Map: tap to zoom, hold for the galaxy", "Player/Map", "D-pad up"),
        new Row("Change the HUD", "Player/HudMode", "D-pad down"),
        new Row("Codex", "Player/Codex"),
        new Row("Pause and controls", "Player/Pause"),
        new Row("Dock at a port: fly up, answer Port Control", "", keys: "Enter", padControl: "buttonSouth"),
        new Row("Co-pilot: aim the laser and tractor", "", "Either stick", "Mouse"),
    };

    public static readonly Row[] Menus =
    {
        new Row("Move the pick", "", "Left stick or D-pad", "Arrows or W A S D"),
        new Row("Choose", "", keys: "Enter", padControl: "buttonSouth"),
        new Row("Back or close", "", keys: "Esc", padControl: "buttonEast"),
        new Row("Port menu tabs", "UI/PreviousTab|UI/NextTab"),
        new Row("Codex and galaxy map: pick", "", "Right stick", "Mouse"),
        new Row("Codex and galaxy map: step", "Player/Previous|Player/Next", "D-pad left / right"),
        new Row("Join the crew (new player)", "", "Start (new pad)", "Enter (new keyboard)"),
    };

    /// <summary>The menu text: both sections, with a controller column and a keyboard column.</summary>
    public static string Text(InputActionAsset asset, Gamepad pad)
    {
        var text = new StringBuilder();
        Section(text, "Flying", Flying, asset, pad);
        text.Append('\n');
        Section(text, "Menus", Menus, asset, pad);
        return text.ToString();
    }

    private static void Section(StringBuilder text, string title, Row[] rows, InputActionAsset asset, Gamepad pad)
    {
        text.Append("<b>").Append(title).Append("</b><pos=55%><b>Controller</b><pos=78%><b>Keyboard</b>\n");
        foreach (Row row in rows)
            text.Append(row.what).Append("<pos=55%>").Append(PadLabel(row, asset, pad))
                .Append("<pos=78%>").Append(KeysLabel(row, asset)).Append('\n');
    }

    public static string PadLabel(Row row, InputActionAsset asset, Gamepad pad)
    {
        if (!string.IsNullOrEmpty(row.pad))
            return row.pad;
        if (!string.IsNullOrEmpty(row.padControl))
            return pad != null && pad.TryGetChildControl(row.padControl) is InputControl c ? Name(c) : GenericPad(row.padControl);
        return Join(row.actions, asset, a => PadName(a, pad));
    }

    public static string KeysLabel(Row row, InputActionAsset asset)
    {
        if (!string.IsNullOrEmpty(row.keys))
            return row.keys;
        return Join(row.actions, asset, a => a.GetBindingDisplayString(InputBinding.MaskByGroup("Keyboard&Mouse")));
    }

    private static string Join(string actions, InputActionAsset asset, System.Func<InputAction, string> label)
    {
        if (string.IsNullOrEmpty(actions) || asset == null)
            return "";
        var parts = new StringBuilder();
        foreach (string path in actions.Split('|'))
        {
            InputAction action = asset.FindAction(path);
            if (action == null)
                continue;
            if (parts.Length > 0)
                parts.Append(" / ");
            parts.Append(label(action));
        }
        return parts.ToString();
    }

    /// <summary>The action's first gamepad button, named the way this pad names it.</summary>
    private static string PadName(InputAction action, Gamepad pad)
    {
        foreach (InputBinding binding in action.bindings)
        {
            if (binding.isComposite || binding.groups == null || !binding.groups.Contains("Gamepad"))
                continue;
            InputControl control = pad != null ? InputControlPath.TryFindControl(pad, binding.effectivePath) : null;
            if (control != null)
                return Name(control);
            break;
        }
        return action.GetBindingDisplayString(InputBinding.MaskByGroup("Gamepad"));
    }

    private static string Name(InputControl control) =>
        !string.IsNullOrEmpty(control.shortDisplayName) ? control.shortDisplayName : control.displayName;

    private static string GenericPad(string control) => control switch
    {
        "buttonSouth" => "A",
        "buttonEast" => "B",
        _ => control,
    };
}
