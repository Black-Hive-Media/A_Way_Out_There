using UnityEngine;

/// <summary>
/// Puts a fixed thing (a port, a Jump Ring) on the minimaps of crews in its system. Registers with the
/// scene's MinimapService while enabled. On a port or ring, its id and name come from the component beside it.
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
    private JumpRing ring;

    public BlipKind Kind => kind;
    public Sprite Icon => icon;
    public Color Tint => tint;
    public string Id => port != null ? port.PortId : ring != null ? ring.Ring.Id : name;
    /// <summary>The Jump Ring this marks, or null.</summary>
    public JumpRing Ring => ring;

    public string Label
    {
        get
        {
            if (!string.IsNullOrEmpty(label))
                return label;
            if (ring != null)
                return ring.Label;
            if (port == null || port.Port == null)
                return label;
            return string.IsNullOrWhiteSpace(port.Port.displayName) ? port.Port.name : port.Port.displayName;
        }
    }

    private void Awake()
    {
        Wiring.Check(this);
        port = GetComponent<SpacePortManager>();
        ring = GetComponent<JumpRing>();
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
