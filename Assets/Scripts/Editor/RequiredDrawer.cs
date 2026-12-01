using UnityEditor;
using UnityEngine;

/// <summary>Shows an empty [Required] reference in red, labelled "(required)", so missing wiring is easy to spot.</summary>
[CustomPropertyDrawer(typeof(RequiredAttribute))]
public class RequiredDrawer : PropertyDrawer
{
    private static readonly Color Missing = new Color(1f, 0.45f, 0.45f);

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        bool empty = property.propertyType == SerializedPropertyType.ObjectReference && property.objectReferenceValue == null;
        if (!empty)
        {
            EditorGUI.PropertyField(position, property, label, true);
            return;
        }

        Color before = GUI.color;
        GUI.color = Missing;
        EditorGUI.PropertyField(position, property, new GUIContent(label.text + " (required)", label.tooltip), true);
        GUI.color = before;
    }

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label) =>
        EditorGUI.GetPropertyHeight(property, label, true);
}
