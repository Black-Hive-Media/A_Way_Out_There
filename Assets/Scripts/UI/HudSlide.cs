using UnityEngine;

/// <summary>
/// A HUD piece that slides off to its nearest screen edge (or fades) when hidden. It never turns its
/// GameObject off, so scripts on it (the comms voice, the cargo icons) keep running.
/// </summary>
[RequireComponent(typeof(RectTransform), typeof(CanvasGroup))]
public class HudSlide : MonoBehaviour
{
    public enum Edge { Auto, Left, Right, Top, Bottom }

    [Tooltip("Where it slides to. Auto picks from the anchors (corner pieces slide sideways).")]
    [SerializeField] private Edge edge = Edge.Auto;
    [Tooltip("Always fade, never slide (for pieces another script also moves).")]
    [SerializeField] private bool fadeOnly;

    private RectTransform rect;
    private CanvasGroup group;
    private Vector2 home;
    private bool target = true;
    private float shown = 1f;

    public bool IsShown => target;

    private void Awake() => Init();

    // HudModes may drive a piece whose GameObject starts off (the hold-full banner), before its Awake runs.
    private void Init()
    {
        if (rect != null)
            return;
        rect = (RectTransform)transform;
        group = GetComponent<CanvasGroup>();
        home = rect.anchoredPosition;
    }

    /// <summary>Starts sliding in or out; seconds is the full trip.</summary>
    public void Show(bool on, float seconds, bool fade)
    {
        target = on;
        Step(0f, seconds, fade);
    }

    /// <summary>Jumps straight to shown or hidden (on load, no motion).</summary>
    public void Snap(bool on, bool fade)
    {
        target = on;
        shown = on ? 1f : 0f;
        Apply(fade);
    }

    /// <summary>Advances the motion; HudModes calls this each frame with unscaled time.</summary>
    public void Step(float deltaTime, float seconds, bool fade)
    {
        float goal = target ? 1f : 0f;
        shown = seconds <= 0f ? goal : Mathf.MoveTowards(shown, goal, deltaTime / seconds);
        Apply(fade);
    }

    private void Apply(bool fade)
    {
        Init();
        float eased = Mathf.SmoothStep(0f, 1f, shown);
        if (fade || fadeOnly)
        {
            if (!fadeOnly)
                rect.anchoredPosition = home;
            group.alpha = eased;
        }
        else
        {
            rect.anchoredPosition = home + OffScreenOffset() * (1f - eased);
            group.alpha = shown > 0f ? 1f : 0f;
        }
        bool usable = target && shown >= 0.99f;
        group.interactable = usable;
        group.blocksRaycasts = usable;
    }

    private Vector2 OffScreenOffset()
    {
        Vector2 size = rect.rect.size;
        const float margin = 40f;
        switch (EdgeToUse())
        {
            case Edge.Left: return new Vector2(-(size.x * rect.pivot.x + Mathf.Abs(home.x) + margin), 0f);
            case Edge.Right: return new Vector2(size.x * (1f - rect.pivot.x) + Mathf.Abs(home.x) + margin, 0f);
            case Edge.Top: return new Vector2(0f, size.y * (1f - rect.pivot.y) + Mathf.Abs(home.y) + margin);
            default: return new Vector2(0f, -(size.y * rect.pivot.y + Mathf.Abs(home.y) + margin));
        }
    }

    private Edge EdgeToUse()
    {
        if (edge != Edge.Auto)
            return edge;
        Vector2 a = rect.anchorMin, b = rect.anchorMax;
        if (a.x == 0f && b.x == 0f) return Edge.Left;
        if (a.x == 1f && b.x == 1f) return Edge.Right;
        return a.y >= 0.5f ? Edge.Top : Edge.Bottom;
    }
}
