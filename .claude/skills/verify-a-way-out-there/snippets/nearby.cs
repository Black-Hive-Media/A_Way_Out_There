// Nearby: what can the ship fly to? Lists the closest collectibles, asteroids and the space port,
// with distance and the keys that point toward each (W/S for y, A/D for x). Read-only. No tokens.
using System.Linq;
using UnityEngine;
using UnityEditor;

internal class CommandScript : IRunCommand
{
    public void Execute(ExecutionResult result)
    {
        if (!EditorApplication.isPlaying) { result.LogError("NEAR not in Play mode"); return; }
        var ship = GameObject.Find("PlayerShip").transform.position;
        string Dir(Vector3 p) { var d = p - ship; return (Mathf.Abs(d.y) > 0.5f ? (d.y > 0 ? "W" : "S") : "") + (Mathf.Abs(d.x) > 0.5f ? (d.x > 0 ? "D" : "A") : ""); }

        var items = Object.FindObjectsByType<ItemWorldDisplay>(FindObjectsInactive.Exclude)
            .Select(i => i.transform).OrderBy(t => Vector3.Distance(t.position, ship)).Take(5);
        // result.Log takes plain {0} placeholders only, so distances are formatted first.
        string Dist(Vector3 p) => Vector3.Distance(p, ship).ToString("0.0");
        foreach (var t in items)
            result.Log("NEAR item '{0}' at {1} dist={2} keys={3}", t.name, t.position.ToString("0.0"), Dist(t.position), Dir(t.position));

        var rocks = Object.FindObjectsByType<AsteroidHandler>(FindObjectsInactive.Exclude)
            .Select(a => a.transform).OrderBy(t => Vector3.Distance(t.position, ship)).Take(5);
        foreach (var t in rocks)
            result.Log("NEAR asteroid '{0}' at {1} dist={2} keys={3}", t.name, t.position.ToString("0.0"), Dist(t.position), Dir(t.position));

        var port = GameObject.Find("Space_Port_Collider");
        if (port != null)
            result.Log("NEAR port at {0} dist={1} keys={2}", port.transform.position.ToString("0.0"), Dist(port.transform.position), Dir(port.transform.position));
        result.Log("NEAR ship at {0}", ship.ToString("0.0"));
    }
}
