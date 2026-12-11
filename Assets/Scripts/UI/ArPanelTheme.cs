using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>AR-IMMS dark theme from the frontend's globals.css, with brighter secondary text for passthrough.</summary>
public static class ArPanelTheme
{
    public static readonly Color Background = new Color32(0x0B, 0x10, 0x20, 0xFF);
    public static readonly Color Card = new Color32(0x14, 0x1B, 0x2D, 0xFF);
    public static readonly Color Surface = new Color32(0x11, 0x18, 0x27, 0xFF);
    public static readonly Color Raised = new Color32(0x1B, 0x23, 0x38, 0xFF);
    public static readonly Color Border = new Color32(0x25, 0x30, 0x4A, 0xFF);
    public static readonly Color Foreground = new Color32(0xF8, 0xFA, 0xFC, 0xFF);
    public static readonly Color Muted = new Color32(0xA3, 0xB2, 0xC8, 0xFF);
    public static readonly Color Cyan = new Color32(0x00, 0xD1, 0xFF, 0xFF);
    public static readonly Color Green = new Color32(0x00, 0xFF, 0x9C, 0xFF);
    public static readonly Color Amber = new Color32(0xFF, 0xC8, 0x57, 0xFF);
    public static readonly Color Critical = new Color32(0xFF, 0x4D, 0x6D, 0xFF);
    public static readonly Color Offline = new Color32(0x6B, 0x72, 0x80, 0xFF);
    public static readonly Color Purple = new Color32(0x8B, 0x5C, 0xF6, 0xFF);
    public static readonly Color Ice = new Color32(0x38, 0xBD, 0xF8, 0xFF);

    private static Sprite rounded;
    private static Sprite circle;

    public static void SurfaceStyle(Image image, Color color, bool outline = false)
    {
        if (!image) return;
        if (!rounded) rounded = CreateSurfaceSprite(10f, Vector4.one * 11f);
        image.sprite = rounded;
        image.type = Image.Type.Sliced;
        image.color = color;
        if (!outline) return;
        var stroke = image.GetComponent<Outline>();
        if (!stroke) stroke = image.gameObject.AddComponent<Outline>();
        stroke.effectColor = Border;
        stroke.effectDistance = new Vector2(1.5f, -1.5f);
    }

    public static void CircleStyle(Image image, Color color)
    {
        if (!circle) circle = CreateSurfaceSprite(16f, Vector4.zero);
        image.sprite = circle;
        image.type = Image.Type.Simple;
        image.color = color;
    }

    public static void ButtonStyle(Button button, Color? highlight = null)
    {
        if (!button) return;
        SurfaceStyle(button.targetGraphic as Image, highlight ?? Raised, !highlight.HasValue);
        ApplyInteractionColors(button);
        var label = button.GetComponentInChildren<TMP_Text>(true);
        if (!label) return;
        label.color = highlight.HasValue ? Background : Foreground;
        label.fontStyle |= FontStyles.Bold;
    }

    public static void InputStyle(TMP_InputField field)
    {
        if (!field) return;
        SurfaceStyle(field.targetGraphic as Image, Background, true);
        ApplyInteractionColors(field);
        field.customCaretColor = true;
        field.caretColor = Cyan;
        field.selectionColor = new Color(Cyan.r, Cyan.g, Cyan.b, .35f);
        if (field.textComponent) field.textComponent.color = Foreground;
        if (field.placeholder is TMP_Text placeholder) placeholder.color = Muted;
    }

    public static void TextStyle(Transform parent, string child, Color color, bool bold = false)
    {
        var label = parent.Find(child)?.GetComponent<TMP_Text>();
        if (!label) return;
        label.color = color;
        if (bold) label.fontStyle |= FontStyles.Bold;
    }

    private static void ApplyInteractionColors(Selectable selectable)
    {
        var colors = selectable.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(.87f, .96f, 1f);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = new Color(.72f, .82f, .9f);
        colors.disabledColor = new Color(.72f, .76f, .81f, .65f);
        selectable.colors = colors;
    }

    private static Sprite CreateSurfaceSprite(float radius, Vector4 slice)
    {
        const int size = 32;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "AR-IMMS rounded surface",
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = Mathf.Max(Mathf.Abs(x + .5f - size / 2f) - (size / 2f - radius), 0f);
            float dy = Mathf.Max(Mathf.Abs(y + .5f - size / 2f) - (size / 2f - radius), 0f);
            float coverage = Mathf.Clamp01(radius + .5f - Mathf.Sqrt(dx * dx + dy * dy));
            pixels[y * size + x] = new Color32(255, 255, 255, (byte)(coverage * 255f));
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f),
            100f, 0, SpriteMeshType.FullRect, slice);
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return sprite;
    }
}
