using System;
using UnityEngine;

/// <summary>
/// Marks a serialized field that must be filled in the Inspector. Wiring.Check turns the component
/// off (with an error naming the field) when one is empty, and the scene wiring test fails on it.
/// Lists and arrays must have at least one entry and no empty entries.
/// See Docs/adr/0001-inspector-wiring-no-scene-lookups.md.
/// </summary>
[AttributeUsage(AttributeTargets.Field)]
public sealed class RequiredAttribute : PropertyAttribute
{
}
