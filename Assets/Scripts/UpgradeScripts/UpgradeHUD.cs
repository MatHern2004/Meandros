using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// On-screen feedback for upgrades:
//  - when an upgrade is picked up, its icon pops up in the middle of the screen with a
//    border in its rarity color and the name underneath. After a second it shrinks
//    and flies down to a row of icons in the bottom right corner (like GobbleGums)
//  - a quick screen flash in the upgrade's rarity color
//  - a dev panel listing every upgrade the player has
//  - small text messages (like "maxed out")
//  - Sixth Sense markers: icons on the screen over nearby upgrades, seen through walls
public class UpgradeHUD : MonoBehaviour
{
    public static UpgradeHUD Instance;

    [SerializeField] private PlayerUpgrades player;
    [SerializeField] private Text upgradeListText;
    [SerializeField] private Text popupTitle;
    [SerializeField] private Text popupDescription;
    [SerializeField] private CanvasGroup popupGroup;
    [SerializeField] private Image screenFlash;
    // How long text messages stay up
    [SerializeField] private float popupTime = 2.5f;
    // How strong the screen flash starts
    [SerializeField] private float flashStrength = 0.35f;
    // How fast the flash fades
    [SerializeField] private float flashFadeSpeed = 1.5f;

    [Header("Pickup icon")]
    // Size of the icon in the middle of the screen
    [SerializeField] private float cardSize = 160f;
    // How long the icon stays in the middle before flying to the corner
    [SerializeField] private float cardHoldTime = 1f;
    // How long the fly to the corner takes
    [SerializeField] private float cardFlyTime = 0.4f;

    [Header("Corner icons")]
    // Size of each icon in the bottom right corner
    [SerializeField] private float slotSize = 64f;
    // Space between corner icons
    [SerializeField] private float slotSpacing = 8f;
    // Distance from the edge of the screen
    [SerializeField] private float cornerMargin = 30f;

    [Header("Sixth Sense markers")]
    // Size of the icon shown over a revealed upgrade
    [SerializeField] private float markerSize = 48f;
    // Show how far away the upgrade is under the icon
    [SerializeField] private bool showMarkerDistance = true;

    private float popupTimer;
    private Font font;
    private Canvas canvas;
    private RectTransform canvasRect;

    // The big icon in the middle of the screen
    private RectTransform card;
    private Image cardBorder;
    private Image cardIcon;
    private Text cardName;
    private Text cardDescription;

    // Upgrades waiting to be shown (a Mystery Box gives two in a row)
    private Queue<UpgradeData> cardQueue = new Queue<UpgradeData>();
    // The upgrade being shown right now (null if nothing)
    private UpgradeData cardUpgrade;
    private float cardTimer;

    // Icons in the bottom right corner, one per upgrade
    private List<UpgradeData> slotUpgrades = new List<UpgradeData>();
    private List<Text> slotCounts = new List<Text>();

    // Sixth Sense markers, one per revealed upgrade (these lists all line up by index)
    private List<UpgradePickup> markerPickups = new List<UpgradePickup>();
    private List<Image> markerBorders = new List<Image>();
    private List<Image> markerIcons = new List<Image>();
    private List<Text> markerDistances = new List<Text>();
    private List<float> markerTimers = new List<float>();

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        if (player == null)
            player = FindAnyObjectByType<PlayerUpgrades>();

        popupGroup.alpha = 0f;
        screenFlash.color = Color.clear;

        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        canvas = GetComponentInParent<Canvas>();
        canvasRect = canvas.GetComponent<RectTransform>();
        MakeCard();

        RefreshList();
    }

    private void Update()
    {
        // Fade the text message out near the end of its time
        if (popupTimer > 0f)
        {
            popupTimer -= Time.deltaTime;
            popupGroup.alpha = Mathf.Clamp01(popupTimer / 0.5f);
        }

        // Fade the screen flash
        Color flash = screenFlash.color;
        if (flash.a > 0f)
        {
            flash.a = Mathf.Max(0f, flash.a - flashFadeSpeed * Time.deltaTime);
            screenFlash.color = flash;
        }

        UpdateCard();
        UpdateMarkers();
    }

    // Called by PlayerUpgrades when the player gets an upgrade
    public void ShowUpgrade(UpgradeData upgrade)
    {
        cardQueue.Enqueue(upgrade);
        RefreshList();
    }

    // Small message with no flash (like "maxed out")
    public void ShowMessage(string message, Color color)
    {
        popupTitle.text = message;
        popupTitle.color = color;
        popupDescription.text = "";
        popupGroup.alpha = 1f;
        popupTimer = popupTime;
    }

    // Curses are red, everything else uses its rarity color
    private Color GetUpgradeColor(UpgradeData upgrade)
    {
        if (upgrade.isCurse)
            return new Color(0.8f, 0.1f, 0.1f);
        return RarityInfo.GetColor(upgrade.rarity);
    }

    // ---------- Pickup icon ----------

    // Builds the big icon + name that shows up in the middle of the screen
    private void MakeCard()
    {
        cardBorder = MakeImage("Pickup Icon", canvasRect);
        card = cardBorder.rectTransform;

        // The icon sits inside the colored square, leaving a colored border around it
        cardIcon = MakeImage("Icon", card);
        cardIcon.rectTransform.anchorMin = Vector2.zero;
        cardIcon.rectTransform.anchorMax = Vector2.one;
        cardIcon.rectTransform.offsetMin = new Vector2(8f, 8f);
        cardIcon.rectTransform.offsetMax = new Vector2(-8f, -8f);

        // Name and description underneath the icon
        cardName = MakeText("Name", card, 40, FontStyle.Bold);
        cardName.rectTransform.anchoredPosition = new Vector2(0f, -cardSize / 2f - 30f);
        cardDescription = MakeText("Description", card, 24, FontStyle.Normal);
        cardDescription.rectTransform.anchoredPosition = new Vector2(0f, -cardSize / 2f - 70f);

        card.gameObject.SetActive(false);
    }

    private void UpdateCard()
    {
        // Nothing showing, start the next upgrade in line
        if (cardUpgrade == null)
        {
            if (cardQueue.Count > 0)
                StartCard(cardQueue.Dequeue());
            return;
        }

        cardTimer += Time.deltaTime;

        // Still sitting in the middle of the screen
        if (cardTimer < cardHoldTime)
        {
            // Little pop when it first shows up
            float pop = 1f + 0.15f * Mathf.Max(0f, 1f - cardTimer * 5f);
            card.sizeDelta = Vector2.one * cardSize * pop;
            return;
        }

        // Flying down to the corner
        float t = (cardTimer - cardHoldTime) / cardFlyTime;
        if (t < 1f)
        {
            float smooth = t * t * (3f - 2f * t); // ease in and out
            card.anchoredPosition = Vector2.Lerp(GetCenterPosition(), GetSlotPosition(GetSlotIndex(cardUpgrade)), smooth);
            card.sizeDelta = Vector2.one * Mathf.Lerp(cardSize, slotSize, smooth);

            // Text fades out quickly as it leaves
            float textAlpha = Mathf.Clamp01(1f - t * 3f);
            SetTextAlpha(cardName, textAlpha);
            SetTextAlpha(cardDescription, textAlpha);
            return;
        }

        // Landed in the corner
        LandInSlot(cardUpgrade);
        card.gameObject.SetActive(false);
        cardUpgrade = null;
    }

    private void StartCard(UpgradeData upgrade)
    {
        cardUpgrade = upgrade;
        cardTimer = 0f;
        Color color = GetUpgradeColor(upgrade);

        cardBorder.color = color;
        cardIcon.sprite = upgrade.icon;
        cardIcon.enabled = upgrade.icon != null;
        cardName.text = upgrade.displayName;
        cardName.color = color;
        cardDescription.text = upgrade.description;
        cardDescription.color = Color.white;

        card.anchoredPosition = GetCenterPosition();
        card.sizeDelta = Vector2.one * cardSize;
        card.gameObject.SetActive(true);
        card.SetAsLastSibling(); // draw on top of everything else

        screenFlash.color = new Color(color.r, color.g, color.b, flashStrength);
    }

    // ---------- Corner icons ----------

    // Which corner spot an upgrade goes in (a new upgrade goes at the end of the row)
    private int GetSlotIndex(UpgradeData upgrade)
    {
        int index = slotUpgrades.IndexOf(upgrade);
        if (index == -1)
            index = slotUpgrades.Count;
        return index;
    }

    // Adds the icon to the corner row, or updates its "x2" if it's already there
    private void LandInSlot(UpgradeData upgrade)
    {
        int index = slotUpgrades.IndexOf(upgrade);

        if (index == -1)
        {
            index = slotUpgrades.Count;
            slotUpgrades.Add(upgrade);

            Image border = MakeImage("Slot " + upgrade.displayName, canvasRect);
            border.color = GetUpgradeColor(upgrade);
            border.rectTransform.sizeDelta = Vector2.one * slotSize;
            border.rectTransform.anchoredPosition = GetSlotPosition(index);

            Image icon = MakeImage("Icon", border.rectTransform);
            icon.sprite = upgrade.icon;
            icon.enabled = upgrade.icon != null;
            icon.rectTransform.anchorMin = Vector2.zero;
            icon.rectTransform.anchorMax = Vector2.one;
            icon.rectTransform.offsetMin = new Vector2(4f, 4f);
            icon.rectTransform.offsetMax = new Vector2(-4f, -4f);

            // Stack count in the bottom corner of the icon
            Text count = MakeText("Count", border.rectTransform, 20, FontStyle.Bold);
            count.alignment = TextAnchor.LowerRight;
            count.rectTransform.sizeDelta = Vector2.one * slotSize;
            count.rectTransform.anchoredPosition = new Vector2(-4f, -2f);
            count.gameObject.AddComponent<Outline>();
            slotCounts.Add(count);
        }

        int stacks = player.GetStacks(upgrade);
        if (stacks > 1)
            slotCounts[index].text = "x" + stacks;
        else
            slotCounts[index].text = "";
    }

    // ---------- Sixth Sense markers ----------

    // Called by UpgradePickup when Sixth Sense reveals it
    public void ShowMarker(UpgradePickup pickup, float seconds)
    {
        UpgradeData upgrade = pickup.GetUpgrade();
        if (upgrade == null)
            return;

        // Already has a marker, just restart its timer
        int index = markerPickups.IndexOf(pickup);
        if (index != -1)
        {
            markerTimers[index] = seconds;
            return;
        }

        // Same look as the corner icons: rarity colored border with the icon inside
        Image border = MakeImage("Marker " + upgrade.displayName, canvasRect);
        border.color = GetUpgradeColor(upgrade);
        border.rectTransform.anchorMin = Vector2.zero;
        border.rectTransform.anchorMax = Vector2.zero;
        border.rectTransform.sizeDelta = Vector2.one * markerSize;

        Image icon = MakeImage("Icon", border.rectTransform);
        icon.sprite = upgrade.icon;
        icon.enabled = upgrade.icon != null;
        icon.rectTransform.anchorMin = Vector2.zero;
        icon.rectTransform.anchorMax = Vector2.one;
        icon.rectTransform.offsetMin = new Vector2(3f, 3f);
        icon.rectTransform.offsetMax = new Vector2(-3f, -3f);

        Text distance = MakeText("Distance", border.rectTransform, 18, FontStyle.Bold);
        distance.rectTransform.anchoredPosition = new Vector2(0f, -markerSize / 2f - 14f);
        distance.gameObject.AddComponent<Outline>();
        distance.enabled = showMarkerDistance;

        markerPickups.Add(pickup);
        markerBorders.Add(border);
        markerIcons.Add(icon);
        markerDistances.Add(distance);
        markerTimers.Add(seconds);

        // Keep the pickup popup drawn on top of the markers
        if (card.gameObject.activeSelf)
            card.SetAsLastSibling();
    }

    // Move each marker to where its upgrade is on screen, and remove old ones
    private void UpdateMarkers()
    {
        Camera cam = Camera.main;

        // Go backwards so removing from the lists doesn't skip any
        for (int i = markerPickups.Count - 1; i >= 0; i--)
        {
            markerTimers[i] -= Time.deltaTime;
            UpgradePickup pickup = markerPickups[i];

            // Time's up or it got picked up, so remove the marker
            if (markerTimers[i] <= 0f || pickup == null || pickup.IsCollected() || cam == null)
            {
                Destroy(markerBorders[i].gameObject);
                markerPickups.RemoveAt(i);
                markerBorders.RemoveAt(i);
                markerIcons.RemoveAt(i);
                markerDistances.RemoveAt(i);
                markerTimers.RemoveAt(i);
                continue;
            }

            Vector3 target = pickup.GetMarkerPosition();
            Vector3 screenPoint = cam.WorldToScreenPoint(target);

            // Behind the camera, so hide it
            if (screenPoint.z < 0f)
            {
                markerBorders[i].gameObject.SetActive(false);
                continue;
            }

            markerBorders[i].gameObject.SetActive(true);
            // Screen pixels to canvas units
            markerBorders[i].rectTransform.anchoredPosition = new Vector2(screenPoint.x, screenPoint.y) / canvas.scaleFactor;

            int meters = Mathf.RoundToInt(Vector3.Distance(cam.transform.position, target));
            markerDistances[i].text = meters + "m";

            // Fade out during the last half second
            float alpha = Mathf.Clamp01(markerTimers[i] / 0.5f);
            Color borderColor = markerBorders[i].color;
            borderColor.a = alpha;
            markerBorders[i].color = borderColor;
            markerIcons[i].color = new Color(1f, 1f, 1f, alpha);
            SetTextAlpha(markerDistances[i], alpha);
        }
    }

    // ---------- Positions ----------
    // Everything is placed from the bottom right corner of the screen

    private Vector2 GetCenterPosition()
    {
        return new Vector2(-canvasRect.rect.width / 2f, canvasRect.rect.height / 2f + 60f);
    }

    private Vector2 GetSlotPosition(int index)
    {
        float x = -cornerMargin - slotSize / 2f - index * (slotSize + slotSpacing);
        float y = cornerMargin + slotSize / 2f;
        return new Vector2(x, y);
    }

    // ---------- Helpers for making UI ----------

    private Image MakeImage(string name, RectTransform parent)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Image image = go.AddComponent<Image>();
        image.raycastTarget = false;
        image.preserveAspect = true;

        // Anchor to the bottom right corner, centered on its position
        RectTransform rect = image.rectTransform;
        rect.anchorMin = new Vector2(1f, 0f);
        rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        return image;
    }

    private Text MakeText(string name, RectTransform parent, int size, FontStyle style)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Text text = go.AddComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.fontStyle = style;
        text.alignment = TextAnchor.MiddleCenter;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.raycastTarget = false;

        // Centered under its parent
        RectTransform rect = text.rectTransform;
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(900f, 50f);
        return text;
    }

    private void SetTextAlpha(Text text, float alpha)
    {
        Color color = text.color;
        color.a = alpha;
        text.color = color;
    }

    // ---------- Dev panel ----------

    // Rebuild the upgrade list text, like "Swift Boots x2"
    private void RefreshList()
    {
        string text = "<b>UPGRADES</b> <size=14>(dev panel, keys 1-7)</size>\n";

        if (player == null || player.GetUpgrades().Count == 0)
        {
            text += "<color=#888888>none yet</color>";
            upgradeListText.text = text;
            return;
        }

        foreach (UpgradeData upgrade in player.GetUpgrades())
        {
            // Curses show up red, everything else uses its rarity color
            Color color = RarityInfo.GetColor(upgrade.rarity);
            if (upgrade.isCurse)
                color = new Color(1f, 0.3f, 0.3f);

            string colorCode = ColorUtility.ToHtmlStringRGB(color);
            int count = player.GetStacks(upgrade);
            string stackText = "";
            if (count > 1)
                stackText = " x" + count;

            text += "<color=#" + colorCode + ">" + upgrade.displayName + stackText + "</color>\n";
        }

        // Stats that don't have a visible effect yet (no health system yet)
        float maxHealth = player.GetTotal(UpgradeType.MaxHealth);
        float reduction = player.GetTotal(UpgradeType.DamageReduction);
        if (maxHealth != 0f || reduction != 0f)
            text += "\n<size=14>Max Health +" + maxHealth + "   Damage Taken -" + Mathf.RoundToInt(reduction * 100f) + "%</size>";

        upgradeListText.text = text;
    }
}
