using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

/// <summary>
/// Checks a component's [Required] fields. Components call Wiring.Check(this) first thing in Awake;
/// a missing reference is an error, never a guess (no scene searches, no singletons).
/// </summary>
public static class Wiring
{
    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    /// <summary>
    /// True if every [Required] field is filled. Otherwise logs one error per empty field and
    /// disables the component, so it can't run half-wired.
    /// </summary>
    public static bool Check(Behaviour component)
    {
        List<string> missing = Missing(component);
        if (missing.Count == 0)
            return true;
        foreach (string field in missing)
            Debug.LogError($"[Wiring] {component.GetType().Name} on '{component.name}': required field '{field}' is empty. Assign it in the Inspector. The component is turned off.", component);
        component.enabled = false;
        return false;
    }

    /// <summary>Names of the [Required] fields that are empty (also used by the scene wiring test).</summary>
    public static List<string> Missing(object component)
    {
        var missing = new List<string>();
        if (component == null || (component is Object unityObject && unityObject == null))
            return missing;
        for (System.Type type = component.GetType(); type != null && type != typeof(MonoBehaviour) && type != typeof(object); type = type.BaseType)
        {
            foreach (FieldInfo field in type.GetFields(Fields))
            {
                if (field.GetCustomAttribute<RequiredAttribute>() == null)
                    continue;
                if (IsEmpty(field.GetValue(component)))
                    missing.Add(field.Name);
            }
        }
        return missing;
    }

    private static bool IsEmpty(object value)
    {
        switch (value)
        {
            case null:
                return true;
            case Object unityObject:
                return unityObject == null; // Unity's "destroyed or unassigned" check
            case string text:
                return text.Length == 0;
            case IList list:
                if (list.Count == 0)
                    return true;
                foreach (object item in list)
                    if (IsEmpty(item))
                        return true;
                return false;
            default:
                return false;
        }
    }
}
