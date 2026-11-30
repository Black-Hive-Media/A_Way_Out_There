using TMPro;
using UnityEngine;

/// <summary>
/// One visible NPC trader ship: a hull sprite that turns to face where it's flying, and a name tag
/// that stays upright. Made and moved by NpcShipManager; it has no physics of its own.
/// </summary>
public class NpcShipView : MonoBehaviour
{
    public string NpcId { get; private set; }

    private SpriteRenderer hull;
    private TextMeshPro nameTag;
    private float appear;      // 0..1, fades a ship in when it first shows up
    private float angle;       // hull rotation in degrees
    private bool hasAngle;

    public static NpcShipView Create(Transform parent, string npcId, NpcShipManager.Look look)
    {
        var root = new GameObject($"NpcShip {npcId}");
        root.transform.SetParent(parent, false);
        var view = root.AddComponent<NpcShipView>();
        view.NpcId = npcId;

        var hullObject = new GameObject("Hull");
        hullObject.transform.SetParent(root.transform, false);
        view.hull = hullObject.AddComponent<SpriteRenderer>();
        view.hull.sortingLayerName = look.sortingLayerName;
        view.hull.sortingOrder = look.sortingOrder;

        if (look.showNames)
        {
            var tagObject = new GameObject("Name");
            tagObject.transform.SetParent(root.transform, false);
            tagObject.transform.localPosition = new Vector3(0f, look.nameOffset, 0f);
            view.nameTag = tagObject.AddComponent<TextMeshPro>();
            view.nameTag.fontSize = look.nameFontSize;
            view.nameTag.alignment = TextAlignmentOptions.Center;
            view.nameTag.textWrappingMode = TextWrappingModes.NoWrap;
            view.nameTag.color = look.nameColor;
            view.nameTag.rectTransform.sizeDelta = new Vector2(20f, 2f);
            MeshRenderer tagRenderer = view.nameTag.GetComponent<MeshRenderer>();
            tagRenderer.sortingLayerName = look.sortingLayerName;
            tagRenderer.sortingOrder = look.sortingOrder;
        }
        return view;
    }

    public void Show(NpcTraderArchetype archetype, string displayName, NpcShipPath.Pose pose, NpcShipManager.Look look, float deltaTime)
    {
        if (hull.sprite != archetype.shipSprite)
            hull.sprite = archetype.shipSprite;
        hull.transform.localScale = Vector3.one * archetype.shipScale;

        transform.position = new Vector3(pose.position.x, pose.position.y, transform.position.z);

        if (!pose.Parked)
        {
            float target = Mathf.Atan2(pose.heading.y, pose.heading.x) * Mathf.Rad2Deg - 90f; // sprites face up
            angle = hasAngle ? Mathf.MoveTowardsAngle(angle, target, look.turnDegreesPerSecond * deltaTime) : target;
            hasAngle = true;
        }
        hull.transform.localRotation = Quaternion.Euler(0f, 0f, angle);

        appear = look.appearSeconds > 0f ? Mathf.Min(1f, appear + deltaTime / look.appearSeconds) : 1f;
        float alpha = Mathf.Min(appear, pose.jumpFade);
        hull.color = new Color(1f, 1f, 1f, alpha);

        if (nameTag != null)
        {
            if (nameTag.text != displayName)
                nameTag.text = displayName;
            Color c = look.nameColor;
            c.a *= alpha;
            nameTag.color = c;
        }
    }
}
