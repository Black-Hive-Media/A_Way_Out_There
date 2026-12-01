// Doctor: is this Editor worth driving? Read-only. Works in Edit mode and Play mode.
// Run: pass this whole file as Code to Unity_RunCommand (no tokens to replace).
// Prints: editor/scene state, the save folder, every empty [Required] field in the
// scene (the same check Wiring.Check runs in Awake), and which key each ship action uses.
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEngine.InputSystem;

internal class CommandScript : IRunCommand
{
    public void Execute(ExecutionResult result)
    {
        var scene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
        result.Log("DOCTOR playing={0} paused={1} compiling={2} scene={3} dirty={4}",
            EditorApplication.isPlaying, EditorApplication.isPaused, EditorApplication.isCompiling, scene.path, scene.isDirty);
        result.Log("DOCTOR saves={0}/saves", Application.persistentDataPath);

        int empty = 0;
        foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
        {
            if (mb == null || EditorUtility.IsPersistent(mb)) continue;
            var missing = Wiring.Missing(mb);
            foreach (var f in missing)
            {
                empty++;
                // Log, not LogWarning: any warning makes Unity_RunCommand report the whole call as failed.
                result.Log("DOCTOR wiring: {0} on '{1}' (active={2}) has empty required field '{3}'", mb.GetType().Name, mb.gameObject.name, mb.gameObject.activeInHierarchy, f);
            }
        }
        result.Log("DOCTOR wiring empty-required-fields={0}", empty);

        var shipGo = GameObject.Find("PlayerShip");
        if (shipGo == null) { result.LogError("DOCTOR no PlayerShip in the open scene"); return; }
        var pi = shipGo.GetComponent<PlayerInput>();
        result.Log("DOCTOR input asset={0} map={1} behavior={2}", AssetDatabase.GetAssetPath(pi.actions), pi.defaultActionMap, pi.notificationBehavior);
        foreach (var ev in pi.actionEvents)
        {
            var action = pi.actions.FindAction(ev.actionId);
            for (int i = 0; i < ev.GetPersistentEventCount(); i++)
                result.Log("DOCTOR event {0} [{1}] -> {2}.{3}",
                    action != null ? action.actionMap.name + "/" + action.name : "UNRESOLVED(" + ev.actionId + ")",
                    action != null ? string.Join(" ", action.bindings.Where(b => !b.isComposite).Select(b => b.path)) : "",
                    ev.GetPersistentTarget(i) != null ? ev.GetPersistentTarget(i).GetType().Name : "null",
                    ev.GetPersistentMethodName(i));
        }
        result.Log("DOCTOR ship pos={0} input focus setting={1}", shipGo.transform.position, InputSystem.settings.editorInputBehaviorInPlayMode);
    }
}
