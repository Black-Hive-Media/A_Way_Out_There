using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine.InputSystem;

/// <summary>Edit Mode tests for the Ship AI's pickup names and the pause menu's controls list.</summary>
public class PauseAndPickupTests
{
    private const string AssetPath = "Assets/InputSystem_Actions.inputactions";

    [Test]
    public void PickupNames_CountsRepeatsAndJoinsTheRest()
    {
        Assert.AreEqual("Gold", PickupNames.Describe(new[] { "Gold" }));
        Assert.AreEqual("3 Gold", PickupNames.Describe(new[] { "Gold", "Gold", "Gold" }));
        Assert.AreEqual("2 Glittering Gold and Tritanium", PickupNames.Describe(new[] { "Glittering Gold", "Tritanium", "Glittering Gold" }));
        Assert.AreEqual("Gold, Tritanium and Bandages", PickupNames.Describe(new[] { "Gold", "Tritanium", "Bandages" }));
        Assert.AreEqual("", PickupNames.Describe(new string[0]));
    }

    [Test]
    public void Input_PauseIsStartOrEscAndResumeHasItsOwnMap()
    {
        var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(AssetPath);
        InputAction pause = asset.FindAction("Player/Pause");
        Assert.IsNotNull(pause);
        CollectionAssert.IsSubsetOf(new[] { "<Gamepad>/start", "<Keyboard>/escape" }, pause.bindings.Select(b => b.path).ToArray());

        InputAction menuPause = asset.FindAction("UI/Pause");
        Assert.IsNotNull(menuPause);
        CollectionAssert.DoesNotContain(menuPause.bindings.Select(b => b.path).ToArray(), "<Keyboard>/escape", "Esc in a menu means Back, not Pause");

        Assert.IsNotNull(asset.FindActionMap("Paused"), "the pauser switches to the Paused map");
        Assert.IsNotNull(asset.FindAction("Paused/Resume"));
    }

    [Test]
    public void ControlsGuide_EveryRowNamesARealActionOrSaysItsKeys()
    {
        var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(AssetPath);
        foreach (ControlsGuide.Row row in ControlsGuide.Flying.Concat(ControlsGuide.Menus))
        {
            if (!string.IsNullOrEmpty(row.actions))
                foreach (string path in row.actions.Split('|'))
                    Assert.IsNotNull(asset.FindAction(path), $"\"{row.what}\" names {path}, which isn't in the input asset");
            Assert.IsNotEmpty(ControlsGuide.PadLabel(row, asset, null), $"\"{row.what}\" has no controller label");
            Assert.IsNotEmpty(ControlsGuide.KeysLabel(row, asset), $"\"{row.what}\" has no keyboard label");
        }
    }

    [Test]
    public void ControlsGuide_ReadsButtonsFromTheBindings()
    {
        var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(AssetPath);
        var laser = new ControlsGuide.Row("Mining laser", "Player/Attack");
        Assert.AreEqual("Space", ControlsGuide.KeysLabel(laser, asset));
        StringAssert.Contains("Codex", ControlsGuide.Text(asset, null));
    }
}
