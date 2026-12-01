// Screenshot: save the Game view (what the player sees, HUD included) as a PNG.
// Tokens: __RUN_DIR__ (absolute, forward slashes) and __NAME__ (file-safe, no extension).
// Play mode only. The file appears at the end of the frame: wait 1 s before reading it.
using UnityEngine;
using UnityEditor;

internal class CommandScript : IRunCommand
{
    public void Execute(ExecutionResult result)
    {
        if (!EditorApplication.isPlaying) { result.LogError("SHOT not in Play mode"); return; }
        string path = "__RUN_DIR__/__NAME__.png";
        ScreenCapture.CaptureScreenshot(path);
        var ship = GameObject.Find("PlayerShip");
        result.Log("SHOT {0} ship pos={1}", path, ship != null ? ship.transform.position.ToString("0.00") : "none");
    }
}
