using UnityEngine;

/// <summary>On an item's visual prefab: its glow while held in a tractor beam, and the beam effect child.</summary>
public class AlphaBeam : MonoBehaviour
{
    public SpriteRenderer sprite;
    public GameObject tractorBeamFX;
    [Tooltip("The Tractor Beam Effect child, shown while the item is held. Empty = none.")]
    [SerializeField] private GameObject tractorEffect;

    [Tooltip("The item's own sprites, tinted for variants (Glittering, Dented...). Not the glow or beam effect.")]
    [SerializeField] private SpriteRenderer[] bodySprites = new SpriteRenderer[0];

    /// <summary>Draws a different picture on the item's main body sprite (an item's or variant's own art).</summary>
    public void SetBodySprite(Sprite sprite)
    {
        if (sprite != null && bodySprites.Length > 0 && bodySprites[0] != null)
            bodySprites[0].sprite = sprite;
    }

    /// <summary>Tints the item's body sprites (white = as drawn).</summary>
    public void SetTint(Color tint)
    {
        foreach (SpriteRenderer body in bodySprites)
            if (body != null)
                body.color = tint;
    }

    /// <summary>Shows or hides the held-in-beam effect.</summary>
    public void SetTractored(bool held)
    {
        if (tractorEffect != null)
            tractorEffect.SetActive(held);
    }
        // Start is called once before the first execution of Update after the MonoBehaviour is created
        
    void Start()
    {
        Color tmpColor = sprite.color;
        tmpColor.a = 0.0f;
        sprite.color = tmpColor;
        
    }

    // Update is called once per frame
    public void UpdateColor(float newAlpha, float alphaSpeed)
    {
        newAlpha = ( newAlpha / 100 );
        tractorBeamFX.SetActive(true);
        //Debug.Log(newAlpha);
        Color currentAlpha = sprite.color;
        currentAlpha.a = Mathf.Lerp(currentAlpha.a, newAlpha, alphaSpeed);
        sprite.color = currentAlpha;

        if (newAlpha == 0) 
        {
            tractorBeamFX.SetActive(false);
        }
    }
}
