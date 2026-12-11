using Oculus.Interaction;
using Oculus.Interaction.Surfaces;
using UnityEngine;
using UnityEngine.UI;

internal sealed class RackScanPresentation
{
    private const float AimHalfWidthAtOneMetre = .17f;
    private readonly RectTransform panel;
    private readonly RectTransform square;
    private readonly Transform rack;
    private readonly Vector3 dockAnchor;
    private readonly RectTransform dock;
    private readonly RectTransform minimize;
    private bool placePanel = true;

    public bool Searching => square.gameObject.activeSelf;

    public RackScanPresentation(RectTransform panel, Transform owner, Transform rack, Bounds rackBounds)
    {
        this.panel = panel;
        this.rack = rack;
        dockAnchor = new Vector3(rackBounds.max.x,
            Mathf.Lerp(rackBounds.center.y, rackBounds.max.y, .45f), rackBounds.min.z);
        var root = new GameObject("RackQrAim", typeof(RectTransform), typeof(Canvas));
        square = root.GetComponent<RectTransform>();
        square.SetParent(owner, false);
        square.sizeDelta = new Vector2(340, 340);
        square.localScale = Vector3.one * AimHalfWidthAtOneMetre / 170f;
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 35;
        var line = Color.Lerp(ArPanelTheme.Ice, ArPanelTheme.Foreground, .55f);
        Rectangle(square, "Top", new Vector2(.5f, 1f), Vector2.zero, new Vector2(340, 4), line);
        Rectangle(square, "Bottom", new Vector2(.5f, 0f), Vector2.zero, new Vector2(340, 4), line);
        Rectangle(square, "Left", new Vector2(0f, .5f), Vector2.zero, new Vector2(4, 340), line);
        Rectangle(square, "Right", new Vector2(1f, .5f), Vector2.zero, new Vector2(4, 340), line);
        root.SetActive(false);

        if (!panel) return;
        ArPanelTheme.SurfaceStyle(panel.GetComponent<Image>(), ArPanelTheme.Card, true);
        ArPanelTheme.TextStyle(panel, "Title", ArPanelTheme.Foreground, true);
        ArPanelTheme.TextStyle(panel, "Caption", ArPanelTheme.Cyan);
        ArPanelTheme.TextStyle(panel, "Status", ArPanelTheme.Foreground);
        ArPanelTheme.TextStyle(panel, "RackInfo", ArPanelTheme.Muted);
        ArPanelTheme.TextStyle(panel, "Footer", ArPanelTheme.Muted);
        var rule = panel.Find("Rule")?.GetComponent<Image>();
        if (rule) rule.color = ArPanelTheme.Border;
        WorldSpacePanelDragHandle.EnablePanelInteraction(panel);
        var header = Rectangle(panel, "Scan Panel Header Drag", Vector2.up, Vector2.zero, Vector2.zero, Color.clear);
        header.anchorMax = Vector2.one;
        header.offsetMin = new Vector2(0f, -98f);
        header.offsetMax = new Vector2(-230f, 0f);
        header.GetComponent<Image>().raycastTarget = true;
        header.gameObject.AddComponent<WorldSpacePanelDragHandle>().Configure(panel);

        var resize = Handle("Scan Panel Resize", Vector2.right, new Vector2(-42f, 30f), new Vector2(54f, 46f));
        GlyphLine(resize, new Vector2(-9f, 9f), new Vector2(9f, -9f));
        GlyphLine(resize, new Vector2(-9f, 2f), new Vector2(-9f, 9f));
        GlyphLine(resize, new Vector2(-9f, 9f), new Vector2(-2f, 9f));
        GlyphLine(resize, new Vector2(9f, -2f), new Vector2(9f, -9f));
        GlyphLine(resize, new Vector2(9f, -9f), new Vector2(2f, -9f));
        resize.gameObject.AddComponent<WorldSpacePanelResizeHandle>().Configure(panel);

        if (!rack) return;
        minimize = Handle("Minimize Scan Panel", Vector2.one, new Vector2(-45f, -39f), new Vector2(46f, 42f));
        GlyphLine(minimize, new Vector2(-9f, 0f), new Vector2(9f, 0f));
        var sessionButton = panel.Find("SignOutButton") as RectTransform;
        if (sessionButton) sessionButton.anchoredPosition += new Vector2(-55f, 0f);
        // Keep the auth form above the minimize control while credentials are being entered.
        var signIn = panel.Find("NativeSignInGate");
        if (signIn) minimize.SetSiblingIndex(signIn.GetSiblingIndex());
        var hide = minimize.gameObject.AddComponent<Button>();
        hide.targetGraphic = minimize.GetComponent<Image>();
        hide.onClick.AddListener(Minimize);
        minimize.gameObject.SetActive(false);
        dock = CreateDock(owner);
    }

    public void ShowSearch()
    {
        if (dock) dock.gameObject.SetActive(false);
        if (panel) panel.gameObject.SetActive(false);
        square.gameObject.SetActive(true);
        placePanel = true;
    }

    public void ShowPanel()
    {
        if (dock) dock.gameObject.SetActive(false);
        square.gameObject.SetActive(false);
        if (panel) panel.gameObject.SetActive(true);
    }

    public void SetRackVisible(bool visible)
    {
        if (minimize) minimize.gameObject.SetActive(visible);
        if (!visible && dock) dock.gameObject.SetActive(false);
    }

    public void UpdatePose(Transform eye)
    {
        if (Searching)
        {
            square.SetPositionAndRotation(eye.TransformPoint(Vector3.forward), eye.rotation);
        }
        else if (dock && dock.gameObject.activeSelf)
        {
            PlaceDock(eye);
        }
        else if (placePanel && panel && panel.gameObject.activeSelf)
        {
            PlacePanel(eye, false);
        }
    }

    public void PlacePanel(Transform eye, bool beside)
    {
        if (!panel) return;
        var offset = beside ? new Vector3(-.9f, -.12f, 1.25f) : new Vector3(0f, -.10f, 1.15f);
        panel.SetPositionAndRotation(eye.TransformPoint(offset), eye.rotation);
        placePanel = false;
    }

    public static bool IsInsideSquare(Vector3 eyeSpace)
    {
        if (eyeSpace.z <= .1f) return false;
        float halfWidth = eyeSpace.z * AimHalfWidthAtOneMetre;
        return Mathf.Abs(eyeSpace.x) <= halfWidth && Mathf.Abs(eyeSpace.y) <= halfWidth;
    }

    private void Minimize()
    {
        if (!dock || !rack.gameObject.activeInHierarchy) return;
        PlaceDock(Camera.main ? Camera.main.transform : null);
        panel.gameObject.SetActive(false);
        dock.gameObject.SetActive(true);
    }

    private void PlaceDock(Transform eye)
    {
        var position = rack.TransformPoint(dockAnchor) + rack.right * .14f - rack.forward * .055f;
        var direction = eye ? Vector3.ProjectOnPlane(position - eye.position, Vector3.up) : rack.forward;
        var rotation = direction.sqrMagnitude > .0001f ? Quaternion.LookRotation(direction, Vector3.up) : rack.rotation;
        dock.SetPositionAndRotation(position, rotation);
    }

    private RectTransform CreateDock(Transform owner)
    {
        var root = new GameObject("Rack Scan Dock", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
        var rect = root.GetComponent<RectTransform>();
        rect.SetParent(owner, false);
        rect.localScale = Vector3.one * .001f;
        rect.sizeDelta = new Vector2(92f, 92f);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 30;

        var background = root.AddComponent<Image>();
        ArPanelTheme.CircleStyle(background, ArPanelTheme.Cyan);
        var fill = Rectangle(rect, "Scan button fill", Vector2.one * .5f, Vector2.zero, new Vector2(86f, 86f), ArPanelTheme.Surface);
        ArPanelTheme.CircleStyle(fill.GetComponent<Image>(), ArPanelTheme.Surface);
        for (int x = -1; x <= 1; x += 2)
        for (int y = -1; y <= 1; y += 2)
        {
            var corner = new Vector2(x * 19f, y * 16f);
            GlyphLine(rect, corner, new Vector2(x * 9f, corner.y));
            GlyphLine(rect, corner, new Vector2(corner.x, y * 7f));
        }
        GlyphLine(rect, new Vector2(-13f, 0f), new Vector2(13f, 0f));
        var open = root.AddComponent<Button>();
        open.targetGraphic = fill.GetComponent<Image>();
        open.onClick.AddListener(ShowPanel);

        var pointable = root.AddComponent<PointableCanvas>();
        pointable.InjectCanvas(canvas);
        var plane = root.AddComponent<PlaneSurface>();
        var clipper = root.AddComponent<BoundsClipper>();
        clipper.Size = new Vector3(rect.rect.width, rect.rect.height, .01f);
        var surface = root.AddComponent<ClippedPlaneSurface>();
        surface.InjectAllClippedPlaneSurface(plane, new[] { clipper });
        var ray = root.AddComponent<RayInteractable>();
        ray.InjectAllRayInteractable(surface);
        ray.InjectOptionalSelectSurface(plane);
        ray.InjectOptionalPointableElement(pointable);
        WorldSpacePanelDragHandle.EnablePoke(pointable);
        root.SetActive(false);
        return rect;
    }

    private RectTransform Handle(string name, Vector2 anchor, Vector2 position, Vector2 size)
    {
        var handle = Rectangle(panel, name, anchor, position, size, ArPanelTheme.Raised);
        var handleImage = handle.GetComponent<Image>();
        ArPanelTheme.SurfaceStyle(handleImage, ArPanelTheme.Raised, true);
        handleImage.raycastTarget = true;
        return handle;
    }

    private static void GlyphLine(RectTransform parent, Vector2 start, Vector2 end)
    {
        var delta = end - start;
        var line = Rectangle(parent, "Icon stroke", Vector2.one * .5f, (start + end) / 2f,
            new Vector2(delta.magnitude + 3f, 3f), ArPanelTheme.Ice);
        line.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
    }

    private static RectTransform Rectangle(RectTransform parent, string name, Vector2 anchor,
        Vector2 position, Vector2 size, Color color)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        var rect = image.rectTransform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        image.color = color;
        image.raycastTarget = false;
        return rect;
    }
}
