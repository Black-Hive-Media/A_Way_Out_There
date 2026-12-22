using UnityEngine;

/// <summary>
/// Puts a fixed thing (a port; Jump Rings in step 16b) on every minimap. Registers with the scene's
/// MinimapService while enabled. On a port, its id and name come from the SpacePortManager beside it.
/// </summary>
public class MinimapMarker : MonoBehaviour
{
    [SerializeField, Required] private MinimapService minimap;
    [SerializeField] private BlipKind kind = BlipKind.Port;
    [SerializeField, Required] private Sprite icon;
    [SerializeField] private Color tint = Color.white;
    [Tooltip("Shown beside the icon. Blank on a port: the port's name.")]
    [SerializeField] private string label = "";

    private SpacePortManager port;

    public BlipKind Kind => kind;
    public Sprite Icon => icon;
    public Color Tint => tint;
    public string Id => port != null ? port.PortId : name;

    public string Label
    {
        get
        {
            if (!string.IsNullOrEmpty(label) || port == null || port.Port == null)
                return label;
            return string.IsNullOrWhiteSpace(port.Port.displayName) ? port.Port.name : port.Port.displayName;
        }
    }

    private void Awake()
    {
        Wiring.Check(this);
        port = GetComponent<SpacePortManager>();
    }

    private void OnEnable()
    {
        if (minimap != null)
            minimap.Register(this);
    }

    private void OnDisable()
    {
        if (minimap != null)
            minimap.Unregister(this);
    }
}
