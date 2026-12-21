using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;

/// <summary>A controller-friendly list of ListRow buttons, rebuilt page by page (Hail and trade menus).</summary>
public class RowList
{
    private readonly Transform parent;
    private readonly GameObject template;
    private readonly EventSystem events;

    public RowList(Transform parent, GameObject template, EventSystem events)
    {
        this.parent = parent;
        this.template = template;
        this.events = events;
    }

    public int Count => parent.childCount;

    public ListRow Add(string name, string value, Sprite icon, UnityAction onClick)
    {
        GameObject row = Object.Instantiate(template, parent);
        if (!row.TryGetComponent(out ListRow listRow))
        {
            Debug.LogError($"[Menu] Row template '{template.name}' has no ListRow.", template);
            return null;
        }
        listRow.SetText(name, value);
        listRow.SetIcon(icon);
        if (onClick != null)
            listRow.Button.onClick.AddListener(onClick);
        return listRow;
    }

    public void Clear()
    {
        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            Transform child = parent.GetChild(i);
            child.SetParent(null, false);
            Object.Destroy(child.gameObject);
        }
    }

    /// <summary>Selects the row at this index (clamped), so a gamepad can move from it.</summary>
    public void Select(int index)
    {
        if (parent.childCount > 0)
            events.SetSelectedGameObject(parent.GetChild(Mathf.Clamp(index, 0, parent.childCount - 1)).gameObject);
    }

    /// <summary>The index of the selected row, or -1.</summary>
    public int SelectedIndex
    {
        get
        {
            GameObject selected = events.currentSelectedGameObject;
            if (selected != null && selected.transform.parent == parent)
                return selected.transform.GetSiblingIndex();
            return -1;
        }
    }
}
