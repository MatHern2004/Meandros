using System.Collections.Generic;
using UnityEngine;

// After the player picks up an upgrade, a line starts following behind them on the floor
// so they can find their way back to where they got it. Every new pickup resets the trail.
// Better rarity = longer, brighter, thicker trail in that rarity's color.
// Curses make it short, red and flickery until the player finds a normal upgrade.
[RequireComponent(typeof(PlayerUpgrades))]
public class BreadcrumbTrailEffect : MonoBehaviour
{
    // How far the player has to walk before a new point is dropped
    [SerializeField] private float dropDistance = 1f;
    // If the player suddenly moves farther than this (teleport / new floor), the trail restarts
    [SerializeField] private float teleportDistance = 10f;
    // Height above the ground so it doesn't clip into the floor
    [SerializeField] private float heightAboveGround = 0.04f;
    // How far below the player's center their feet are (CharacterController height / 2)
    [SerializeField] private float feetOffset = 1f;
    // Curse look
    [SerializeField] private Color curseColor = new Color(0.9f, 0.1f, 0.1f);
    [SerializeField] private float curseFlickerSpeed = 8f;
    [SerializeField] private Material trailMaterial;

    private LineRenderer line;
    private List<Vector3> points = new List<Vector3>();

    // Current trail style, set by the last upgrade picked up
    private bool trailOn = false;
    private bool cursed = false;
    private Color trailColor;
    private float trailAlpha;
    private int maxPoints;

    private void Awake()
    {
        // The line lives on its own child object so it doesn't move with the player
        GameObject lineObject = new GameObject("Breadcrumb Trail");
        lineObject.transform.SetParent(transform, false);
        line = lineObject.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.positionCount = 0;
        line.material = trailMaterial != null ? trailMaterial : new Material(Shader.Find("Sprites/Default"));
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.enabled = false;
    }

    // Called by PlayerUpgrades every time the player gets an upgrade (or curse)
    public void OnUpgradePicked(UpgradeData upgrade)
    {
        trailOn = true;
        cursed = upgrade.isCurse;

        if (cursed)
        {
            // Short, dim, red and flickering
            trailColor = curseColor;
            trailAlpha = 0.5f;
            maxPoints = 25;
            line.startWidth = 0.05f;
            line.endWidth = 0.05f;
        }
        else
        {
            SetStyleForRarity(upgrade.rarity);
        }

        // Start a fresh trail from where the upgrade was picked up
        points.Clear();
    }

    // Better rarity = longer, brighter and thicker trail (1 point = dropDistance meters)
    private void SetStyleForRarity(UpgradeRarity rarity)
    {
        trailColor = RarityInfo.GetColor(rarity);
        float width = 0.04f;

        switch (rarity)
        {
            case UpgradeRarity.Common:
                maxPoints = 40; trailAlpha = 0.25f; width = 0.04f;
                break;
            case UpgradeRarity.Rare:
                maxPoints = 100; trailAlpha = 0.45f; width = 0.06f;
                break;
            case UpgradeRarity.Epic:
                maxPoints = 180; trailAlpha = 0.65f; width = 0.08f;
                break;
            case UpgradeRarity.Legendary:
                maxPoints = 300; trailAlpha = 0.85f; width = 0.1f;
                break;
        }

        line.startWidth = width;
        line.endWidth = width;
    }

    private void Update()
    {
        // Nothing happens until the player has picked up an upgrade
        if (!trailOn)
            return;

        line.enabled = true;
        Vector3 feet = transform.position + Vector3.down * (feetOffset - heightAboveGround);

        // First point, or the player teleported, so start a fresh trail
        if (points.Count == 0 || Vector3.Distance(feet, points[points.Count - 1]) > teleportDistance)
        {
            points.Clear();
            points.Add(feet);
            points.Add(feet);
        }

        // The last point always sits at the player's feet so the trail connects to them
        points[points.Count - 1] = feet;

        // Once the player has walked far enough from the last dropped point,
        // leave this point behind and start a new one at the feet
        Vector3 lastDropped = points[points.Count - 2];
        if (Vector3.Distance(feet, lastDropped) >= dropDistance)
        {
            points.Add(feet);
        }

        // Too many points, remove the oldest ones
        while (points.Count > maxPoints)
            points.RemoveAt(0);

        line.positionCount = points.Count;
        line.SetPositions(points.ToArray());

        // Cursed trails flicker in and out
        float alpha = trailAlpha;
        if (cursed)
            alpha = trailAlpha * Mathf.PerlinNoise(Time.time * curseFlickerSpeed, 0f);

        // Oldest part of the trail is see-through, newest part is the full color
        line.startColor = new Color(trailColor.r, trailColor.g, trailColor.b, 0f);
        line.endColor = new Color(trailColor.r, trailColor.g, trailColor.b, alpha);
    }
}
