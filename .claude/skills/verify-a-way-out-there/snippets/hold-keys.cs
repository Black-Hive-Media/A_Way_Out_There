// Hold keys: press real keyboard keys through the Input System for a time, then release.
// This is the user path: PlayerInput -> action -> the game's own handler.
// Tokens (replace all before running):
//   __RUN_DIR__  absolute run folder, forward slashes, e.g. C:/Users/.../Logs/verify/fly-20261130-172815
//   __LABEL__    file-safe step name, e.g. fly-up
//   __KEYS__     comma list of UnityEngine.InputSystem.Key names, e.g. W   or   W,D   or   Space
//   __SECONDS__  hold time, e.g. 1.5
// Writes __RUN_DIR__/__LABEL__.json with the ship state before and after, a few frames after release.
// The call returns at once; wait __SECONDS__ + 1 s, then read the JSON.
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

internal class CommandScript : IRunCommand
{
    static string Snapshot(GameObject go)
    {
        var ship = go.GetComponent<Ship>();
        var body = go.GetComponent<Rigidbody2D>();
        var pi = go.GetComponent<PlayerInput>();
        string pos = go.transform.position.ToString("0.00");
        string vel = body != null ? body.linearVelocity.ToString("0.00") : "n/a";
        string economy = "\"shipEnabled\":false";
        if (ship != null && ship.enabled)
            economy = string.Format("\"shipEnabled\":true,\"credits\":{0},\"cargoUsed\":{1},\"cargoMax\":{2},\"cargo\":[{3}]",
                ship.Credits, ship.CargoUnitsUsed, ship.CargoUnitsMax,
                string.Join(",", ship.State.cargo.Select(c => "\"" + c.itemId + "\"")));
        return string.Format("{{\"time\":{0:0.00},\"pos\":\"{1}\",\"vel\":\"{2}\",\"map\":\"{3}\",{4}}}",
            Time.timeSinceLevelLoad, pos, vel, pi.currentActionMap != null ? pi.currentActionMap.name : "none", economy);
    }

    public void Execute(ExecutionResult result)
    {
        if (!EditorApplication.isPlaying) { result.LogError("HOLD not in Play mode"); return; }
        var go = GameObject.Find("PlayerShip");
        var keys = "__KEYS__".Split(',').Select(k => (Key)System.Enum.Parse(typeof(Key), k.Trim())).ToArray();
        float seconds = float.Parse("__SECONDS__", System.Globalization.CultureInfo.InvariantCulture);
        string outFile = "__RUN_DIR__/__LABEL__.json";
        string before = Snapshot(go);
        var kb = Keyboard.current;

        InputSystem.QueueStateEvent(kb, new KeyboardState(keys));
        double releaseAt = EditorApplication.timeSinceStartup + seconds;
        double settleAt = releaseAt + 0.25;
        bool released = false;
        EditorApplication.CallbackFunction tick = null;
        tick = () =>
        {
            if (!EditorApplication.isPlaying) { EditorApplication.update -= tick; return; }
            double now = EditorApplication.timeSinceStartup;
            if (!released && now >= releaseAt) { InputSystem.QueueStateEvent(kb, new KeyboardState()); released = true; }
            if (released && now >= settleAt)
            {
                EditorApplication.update -= tick;
                System.IO.File.WriteAllText(outFile, string.Format("{{\"keys\":\"__KEYS__\",\"seconds\":{0},\"before\":{1},\"after\":{2}}}\n",
                    seconds.ToString(System.Globalization.CultureInfo.InvariantCulture), before, Snapshot(go)));
            }
        };
        EditorApplication.update += tick;
        result.Log("HOLD {0} for {1}s from {2} -> {3}", "__KEYS__", seconds, before, outFile);
    }
}
