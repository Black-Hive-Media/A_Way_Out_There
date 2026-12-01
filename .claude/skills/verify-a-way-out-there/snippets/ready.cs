// Ready: run once right after entering Play mode (after the MCP bridge reconnects).
// Run: pass this whole file as Code to Unity_RunCommand (no tokens).
// Focuses the Game view (keyboard input only reaches the game while it has focus),
// un-pauses (Error Pause stops the game on any Awake error) and reports what is live.
using UnityEngine;
using UnityEditor;
using UnityEngine.InputSystem;

internal class CommandScript : IRunCommand
{
    public void Execute(ExecutionResult result)
    {
        if (!EditorApplication.isPlaying) { result.LogError("READY not in Play mode"); return; }
        bool wasPaused = EditorApplication.isPaused;
        var gameView = EditorWindow.GetWindow(System.Type.GetType("UnityEditor.GameView,UnityEditor"), false, null, true);
        gameView.Focus();
        EditorApplication.isPaused = false;

        var ship = GameObject.Find("PlayerShip");
        var session = Object.FindAnyObjectByType<GameSession>(FindObjectsInactive.Include);
        var pi = ship.GetComponent<PlayerInput>();
        // result.Log takes plain {0} placeholders only (no format specifiers), so format first.
        result.Log("READY wasPaused={0} focused={1} levelTime={2}", wasPaused,
            EditorWindow.focusedWindow != null ? EditorWindow.focusedWindow.GetType().Name : "none", Time.timeSinceLevelLoad.ToString("0.0"));
        result.Log("READY GameSession.enabled={0} Ship.enabled={1} PlayerMovement.enabled={2} map={3} scheme={4}",
            session != null && session.enabled, ship.GetComponent<Ship>().enabled, ship.GetComponent<PlayerMovement>().enabled,
            pi.currentActionMap != null ? pi.currentActionMap.name : "none", pi.currentControlScheme);
        if (wasPaused)
            result.Log("READY NOTE: the game was paused on entry (Error Pause). Read the console errors before trusting any result.");
    }
}
