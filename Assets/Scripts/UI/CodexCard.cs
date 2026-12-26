using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One page tile on the Codex screen: a background, the item's icon and its name.</summary>
public class CodexCard : MonoBehaviour
{
    [SerializeField, Required] private Image background;
    [SerializeField, Required] private Image icon;
    [SerializeField, Required] private TextMeshProUGUI label;

    private void Awake() => Wiring.Check(this);

    /// <summary>Found pages show the icon and name; the rest a dark silhouette and "???".</summary>
    public void Show(CodexSlot slot, Color cardColour)
    {
        background.color = cardColour;
        Sprite sprite = slot.variant != null && slot.variant.icon != null ? slot.variant.icon : slot.item.icon;
        icon.sprite = sprite;
        icon.enabled = sprite != null;
        icon.preserveAspect = true;
        Color tint = slot.variant != null ? slot.variant.tint : Color.white;
        icon.color = slot.IsFound ? tint : new Color(0.05f, 0.06f, 0.1f, 0.85f);
        label.text = slot.IsFound ? slot.Name : "???";
    }

    public void SetColour(Color cardColour) => background.color = cardColour;
}
