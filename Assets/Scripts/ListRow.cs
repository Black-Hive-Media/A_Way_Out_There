using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One row of a port list (sell, market, upgrades): its name text, value text and the graphic its
/// button highlights. Goes on the root of the row template (SoldItemTemplate), wired in the Inspector.
/// </summary>
public class ListRow : MonoBehaviour
{
    [SerializeField, Required] private TextMeshProUGUI nameText;
    [SerializeField, Required] private TextMeshProUGUI valueText;
    [Tooltip("What the row's button tints when selected or pressed.")]
    [SerializeField, Required] private Graphic highlight;
    [Tooltip("Optional: the item, part or hull picture at the start of the row.")]
    [SerializeField] private Image icon;

    private Button button;

    /// <summary>The row's button (added the first time it's asked for).</summary>
    public Button Button
    {
        get
        {
            if (button == null && !TryGetComponent(out button))
            {
                button = gameObject.AddComponent<Button>();
                button.targetGraphic = highlight;
            }
            return button;
        }
    }

    /// <summary>Shows a picture at the start of the row (hidden when null).</summary>
    public void SetIcon(Sprite sprite)
    {
        if (icon == null)
            return;
        icon.sprite = sprite;
        icon.enabled = sprite != null;
    }

    /// <summary>Tints the row's picture (an engine trail's colour on the Crew page).</summary>
    public void SetIconColor(Color colour)
    {
        if (icon != null)
            icon.color = colour;
    }

    public void SetText(string name, string value)
    {
        if (nameText != null)
            nameText.text = name;
        if (valueText != null)
            valueText.text = value;
    }
}
