using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Every [Required] Inspector field in GameScene is filled, and no component has lost its script.
/// Opens the scene additively if it isn't open already, and closes it again afterwards.
/// </summary>
public class SceneWiringTests
{
    private const string GameScenePath = "Assets/Scenes/GameScene.unity";

    private sealed class RequiredHolder
    {
        [SerializeField, Required] public GameObject target;
        [SerializeField, Required] public List<GameObject> targets = new List<GameObject>();
        [SerializeField] public GameObject optional;
    }

    [Test]
    public void GameScene_RequiredFieldsAreFilled()
    {
        Scene scene = SceneManager.GetSceneByPath(GameScenePath);
        bool openedHere = false;
        if (!scene.isLoaded)
        {
            scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Additive);
            openedHere = true;
        }

        var problems = new List<string>();
        try
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    foreach (Component c in t.GetComponents<Component>())
                    {
                        if (c == null)
                        {
                            problems.Add($"{PathOf(t)}: a component's script is missing");
                            continue;
                        }
                        foreach (string field in Wiring.Missing(c))
                            problems.Add($"{PathOf(t)}: {c.GetType().Name}.{field} is empty");
                    }
                }
            }
        }
        finally
        {
            if (openedHere)
                EditorSceneManager.CloseScene(scene, true);
        }

        Assert.IsEmpty(problems, $"Fix these in {GameScenePath}:\n" + string.Join("\n", problems));
    }

    [Test]
    public void Wiring_ReportsEmptyRequiredFields_AndEmptyListEntries()
    {
        var go = new GameObject("WiringTest");
        try
        {
            var holder = new RequiredHolder();
            CollectionAssert.AreEquivalent(new[] { "target", "targets" }, Wiring.Missing(holder));

            holder.target = go;
            holder.targets.Add(null);
            CollectionAssert.AreEquivalent(new[] { "targets" }, Wiring.Missing(holder), "a list with an empty entry is not filled");

            holder.targets[0] = go;
            Assert.IsEmpty(Wiring.Missing(holder));
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    private static string PathOf(Transform t)
    {
        string path = t.name;
        for (Transform p = t.parent; p != null; p = p.parent)
            path = p.name + "/" + path;
        return path;
    }
}
