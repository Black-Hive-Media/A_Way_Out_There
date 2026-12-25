using UnityEngine;

/// <summary>
/// Colours the ship's engine flame and thruster puffs with its fitted engine trail (step 15d).
/// Every view sees it, since all crews share the world. With no trail fitted the effects keep the
/// colours they were authored with.
/// </summary>
[RequireComponent(typeof(Ship))]
public class EngineTrail : MonoBehaviour
{
    [Tooltip("The main engine's flame and ember effects: coloured with the trail's flame and fade colours.")]
    [SerializeField, Required] private ParticleSystem[] flames = new ParticleSystem[0];
    [Tooltip("The side thrusters' puffs: lightly tinted with the trail's flame colour.")]
    [SerializeField] private ParticleSystem[] puffs = new ParticleSystem[0];
    [Tooltip("How much of the trail colour the puffs take (0 = white, 1 = the full colour).")]
    [SerializeField, Range(0, 1)] private float puffTint = 0.45f;

    private Ship ship; // on this same object
    private ParticleSystem.MinMaxGradient[] flameStart, flameOverLife, puffStart;

    private void Awake()
    {
        if (!Wiring.Check(this))
            return;
        ship = GetComponent<Ship>();
        flameStart = new ParticleSystem.MinMaxGradient[flames.Length];
        flameOverLife = new ParticleSystem.MinMaxGradient[flames.Length];
        for (int i = 0; i < flames.Length; i++)
            if (flames[i] != null)
            {
                flameStart[i] = flames[i].main.startColor;
                flameOverLife[i] = flames[i].colorOverLifetime.color;
            }
        puffStart = new ParticleSystem.MinMaxGradient[puffs.Length];
        for (int i = 0; i < puffs.Length; i++)
            if (puffs[i] != null)
                puffStart[i] = puffs[i].main.startColor;
    }

    private void OnEnable()
    {
        if (ship == null)
            return;
        ship.StateReplaced += Refresh;
        ship.TrailChanged += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        if (ship == null)
            return;
        ship.StateReplaced -= Refresh;
        ship.TrailChanged -= Refresh;
    }

    private void Refresh()
    {
        CosmeticDefinition trail = null;
        string id = ship.State.trailId;
        if (!string.IsNullOrEmpty(id) && ship.Session != null && ship.Session.Content != null)
            ship.Session.Content.TryGet(id, out trail);
        Show(trail);
    }

    /// <summary>Colours the effects with this trail, or puts the authored colours back for null.</summary>
    public void Show(CosmeticDefinition trail)
    {
        if (flameStart == null)
            return;
        for (int i = 0; i < flames.Length; i++)
        {
            if (flames[i] == null)
                continue;
            ParticleSystem.MainModule main = flames[i].main;
            ParticleSystem.ColorOverLifetimeModule overLife = flames[i].colorOverLifetime;
            if (trail == null)
            {
                main.startColor = flameStart[i];
                overLife.color = flameOverLife[i];
            }
            else
            {
                main.startColor = trail.flame;
                overLife.color = FadeTo(flameOverLife[i].gradient, trail.fade);
            }
        }
        for (int i = 0; i < puffs.Length; i++)
        {
            if (puffs[i] == null)
                continue;
            ParticleSystem.MainModule main = puffs[i].main;
            main.startColor = trail == null ? puffStart[i] : new ParticleSystem.MinMaxGradient(Color.Lerp(Color.white, trail.flame, puffTint));
        }
    }

    /// <summary>
    /// The effect's own fade (same timing and transparency) recoloured: white where it starts,
    /// then the trail's fade colour by its last colour key. No gradient = a plain white-to-fade one.
    /// </summary>
    public static Gradient FadeTo(Gradient original, Color fade)
    {
        GradientColorKey[] colours = original != null ? original.colorKeys : null;
        GradientAlphaKey[] alphas = original != null ? original.alphaKeys : new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) };
        float start = colours != null && colours.Length > 0 ? colours[0].time : 0f;
        float end = colours != null && colours.Length > 1 ? colours[colours.Length - 1].time : 1f;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, start), new GradientColorKey(fade, end) }, alphas);
        return gradient;
    }
}
