using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal static class ArPanelControls
{
    public static RectTransform Rectangle(Transform parent, string name, float x, float y, float width, float height)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        SetRect(rect, x, y, width, height);
        return rect;
    }

    public static void SetRect(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
    }

    public static TMP_Text Label(Transform parent, string value, float x, float y, float width, float height,
        float size, Color? color = null)
    {
        var rect = Rectangle(parent, "Text", x, y, width, height);
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.text = value;
        label.fontSize = size;
        label.color = color ?? ArPanelTheme.Foreground;
        label.richText = false;
        label.raycastTarget = false;
        label.overflowMode = TextOverflowModes.Ellipsis;
        return label;
    }

    public static Button Button(Transform parent, string label, float x, float y, float width,
        Action action, Color? emphasis = null, float height = 44f)
    {
        var rect = Rectangle(parent, label, x, y, width, height);
        var image = rect.gameObject.AddComponent<Image>();
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        Label(rect, label, 6, 0, width - 12, height, 18).alignment = TextAlignmentOptions.Center;
        ArPanelTheme.ButtonStyle(button, emphasis);
        button.onClick.AddListener(() => action());
        return button;
    }
}
