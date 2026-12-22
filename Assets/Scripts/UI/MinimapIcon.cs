using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One icon or edge arrow on a minimap (step 16a): a picture, and an optional label.</summary>
public class MinimapIcon : MonoBehaviour
{
    [SerializeField, Required] private Image image;
    [Tooltip("The picture's own transform, turned to face the way a ship faces or an arrow points.")]
    [SerializeField, Required] private RectTransform turn;
    [Tooltip("The name or distance beside the icon.")]
    [SerializeField, Required] private TextMeshProUGUI label;

    private bool pulsing;

    private void Awake() => Wiring.Check(this);

    public void Show(MapBlip blip, Vector2 position, float rotation, string distance, bool labelled)
    {
        ((RectTransform)transform).anchoredPosition = position;
        turn.localRotation = Quaternion.Euler(0f, 0f, rotation);
        if (blip.icon != null && image.sprite != blip.icon)
            image.sprite = blip.icon;
        image.color = blip.color;
        pulsing = blip.highlight;
        if (!pulsing)
            turn.localScale = Vector3.one;
        string text = distance.Length > 0 ? (labelled ? $"{blip.label}\n{distance}" : distance) : labelled ? blip.label : "";
        if (label.text != text)
            label.text = text;
        label.gameObject.SetActive(text.Length > 0);
    }

    public void Pulse(float scale)
    {
        if (pulsing)
            turn.localScale = new Vector3(scale, scale, 1f);
    }
}
