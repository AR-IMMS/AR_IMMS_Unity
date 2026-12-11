using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class ServerDashboardVisualSetup
{
    public const string PrefabPath = "Assets/Prefabs/UI/ServerDashboardWindow.prefab";

    private static readonly Color Canvas = ArPanelTheme.Card;
    private static readonly Color Surface = ArPanelTheme.Surface;
    private static readonly Color Raised = ArPanelTheme.Raised;
    private static readonly Color Border = ArPanelTheme.Border;
    private static readonly Color Primary = ArPanelTheme.Foreground;
    private static readonly Color Secondary = ArPanelTheme.Muted;
    private static readonly Color Accent = ArPanelTheme.Cyan;

    [MenuItem("Tools/DatacenterXR/Rebuild Server Dashboard Prefab")]
    public static void Rebuild()
    {
        Directory.CreateDirectory("Assets/Prefabs/UI");
        var root = Ui("ServerDashboardWindow", null, Canvas);
        var rect = root.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(920, 620);
        root.transform.localScale = Vector3.one * .001f;
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 20;
        root.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 10;
        root.AddComponent<GraphicRaycaster>();
        var rayTemplate = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Packages/com.meta.xr.sdk.interaction/Editor/QuickActions/Templates/Template_RayInteraction.prefab");
        if (!rayTemplate) throw new FileNotFoundException("Meta ray canvas template is missing.");
        var rayInteraction = (GameObject)PrefabUtility.InstantiatePrefab(rayTemplate, root.transform);
        rayInteraction.name = "ISDK_RayCanvasInteraction";
        var rayRect = rayInteraction.GetComponent<RectTransform>();
        rayRect.localPosition = Vector3.zero;
        rayRect.localRotation = Quaternion.identity;
        rayRect.localScale = Vector3.one;
        rayRect.anchorMin = Vector2.zero;
        rayRect.anchorMax = Vector2.one;
        rayRect.sizeDelta = Vector2.zero;
        rayInteraction.GetComponent<Oculus.Interaction.PointableCanvas>().InjectCanvas(canvas);
        var outline = root.AddComponent<Outline>();
        outline.effectColor = Border;
        outline.effectDistance = new Vector2(2, -2);

        var header = Ui("HeaderDragSurface", rect, Surface);
        Set(header, 18, -18, 902, -96);
        var hostname = Text("Hostname", header.transform, "WORKER-01", 31, Primary, TextAlignmentOptions.TopLeft);
        Set(hostname.gameObject, 24, -15, 610, -55);
        hostname.fontStyle = FontStyles.Bold;
        var node = Text("NodeMeta", header.transform, "NODE-01  /  DATACENTER TELEMETRY", 13, Secondary, TextAlignmentOptions.BottomLeft);
        Set(node.gameObject, 25, -54, 610, -78);
        node.characterSpacing = 2;
        var status = Ui("Status", header.transform, ArPanelTheme.Raised);
        Set(status, 562, -25, 692, -67);
        var statusText = Text("StatusText", status.transform, "HEALTHY", 14, Primary, TextAlignmentOptions.Center);
        Stretch(statusText.rectTransform);
        var refresh = Button("RefreshButton", header.transform, "REFRESH", 706, -25, 88, 42, Raised, Primary);
        var close = Button("CloseButton", header.transform, "×", 808, -25, 50, 42, Raised, Primary);

        var cpu = MetricCard("CPU", rect, 18, -116, "32%", "WARN 85  /  CRIT 95");
        var memory = MetricCard("MEMORY", rect, 318, -116, "54%", "WARN 85  /  CRIT 95");
        var temperature = MetricCard("TEMPERATURE", rect, 618, -116, "43°C", "WARN 70  /  CRIT 80");

        var sample = Ui("SampleContext", rect, Surface);
        Set(sample, 18, -318, 902, -454);
        var trends = new GameObject("TelemetryTrends", typeof(RectTransform),
            typeof(CanvasRenderer), typeof(ServerDashboardTrendGraphic));
        trends.transform.SetParent(sample.transform, false);
        Stretch(trends.GetComponent<RectTransform>());
        trends.GetComponent<ServerDashboardTrendGraphic>().raycastTarget = false;
        var sampleLabel = Text("SampleLabel", sample.transform, "CPU / HISTORY", 13, Accent, TextAlignmentOptions.TopLeft);
        Set(sampleLabel.gameObject, 22, -9, 276, -34);
        sampleLabel.characterSpacing = 2;
        var memoryLabel = Text("MemoryHistoryLabel", sample.transform, "MEMORY / HISTORY", 13, ArPanelTheme.Green, TextAlignmentOptions.TopLeft);
        Set(memoryLabel.gameObject, 318, -9, 576, -34);
        var temperatureLabel = Text("TemperatureHistoryLabel", sample.transform, "TEMPERATURE / HISTORY", 13, ArPanelTheme.Amber, TextAlignmentOptions.TopLeft);
        Set(temperatureLabel.gameObject, 618, -9, 880, -34);
        var updated = Text("Updated", sample.transform, "UPDATED  NOT LOADED", 16, Primary, TextAlignmentOptions.TopLeft);
        Set(updated.gameObject, 22, -111, 620, -133);
        var history = Text("HistoryNote", sample.transform, "WAITING FOR TREND", 12, Secondary, TextAlignmentOptions.BottomLeft);
        Set(history.gameObject, 660, -111, 880, -133);

        var context = Text("Context", rect, "Select Network or Power to trace this node.", 14, Secondary, TextAlignmentOptions.TopLeft);
        Set(context.gameObject, 26, -477, 474, -527);
        var dashboard = Button("DashboardButton", rect, "DASHBOARD N/A", 490, -475, 152, 46, Raised, Primary);
        dashboard.interactable = false;
        var network = Button("NetworkButton", rect, "NETWORK", 656, -475, 110, 46, Raised, Primary);
        var power = Button("PowerButton", rect, "POWER", 780, -475, 110, 46, Raised, Primary);
        var footer = Text("Footer", rect, "GRAFANA FRAME  /  300S FRESHNESS POLICY", 12, Secondary, TextAlignmentOptions.BottomLeft);
        Set(footer.gameObject, 22, -563, 740, -602);
        footer.characterSpacing = 1.5f;
        var resize = Ui("ResizeHandle", rect, Raised);
        Set(resize, 862, -562, 902, -602);
        var resizeGlyph = Text("ResizeGlyph", resize.transform, "///", 16, Accent, TextAlignmentOptions.Center);
        Stretch(resizeGlyph.rectTransform);

        var view = root.AddComponent<ServerDashboardView>();
        var serialized = new SerializedObject(view);
        SetRef(serialized, "windowRect", rect);
        SetRef(serialized, "headerDragSurface", header.GetComponent<Image>());
        SetRef(serialized, "resizeHandle", resize.GetComponent<RectTransform>());
        SetRef(serialized, "focusOutline", outline);
        SetRef(serialized, "hostnameText", hostname);
        SetRef(serialized, "nodeText", node);
        SetRef(serialized, "statusText", statusText);
        SetRef(serialized, "statusBackground", status.GetComponent<Image>());
        SetRef(serialized, "updatedText", updated);
        SetRef(serialized, "contextText", context);
        SetMetric(serialized.FindProperty("cpuMetric"), cpu);
        SetMetric(serialized.FindProperty("memoryMetric"), memory);
        SetMetric(serialized.FindProperty("temperatureMetric"), temperature);
        SetRef(serialized, "refreshButton", refresh);
        SetRef(serialized, "dashboardButton", dashboard);
        SetRef(serialized, "networkButton", network);
        SetRef(serialized, "powerButton", power);
        SetRef(serialized, "closeButton", close);
        serialized.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        Debug.Log("SERVER_DASHBOARD_PREFAB_READY " + PrefabPath);
    }

    private static MetricParts MetricCard(string label, RectTransform parent, float left, float top, string value, string note)
    {
        var card = Ui(label + "Card", parent, Surface);
        Set(card, left, top, left + 284, top - 178);
        var labelText = Text("Label", card.transform, label, 13, Secondary, TextAlignmentOptions.TopLeft);
        Set(labelText.gameObject, 20, -18, 264, -46);
        labelText.characterSpacing = 2;
        var valueText = Text("Value", card.transform, value, 43, Primary, TextAlignmentOptions.TopLeft);
        Set(valueText.gameObject, 20, -53, 264, -112);
        valueText.fontStyle = FontStyles.Bold;
        var noteText = Text("Note", card.transform, note, 11, Secondary, TextAlignmentOptions.TopLeft);
        Set(noteText.gameObject, 20, -116, 264, -142);
        var track = Ui("Track", card.transform, Raised);
        Set(track, 20, -151, 264, -163);
        var fill = Ui("Fill", track.transform, Accent);
        var fillRect = fill.GetComponent<RectTransform>();
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = new Vector2(.32f, 1);
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;
        return new MetricParts(valueText, noteText, fillRect, fill.GetComponent<Image>());
    }

    private static GameObject Ui(string name, Transform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = color;
        return go;
    }

    private static TextMeshProUGUI Text(string name, Transform parent, string text, float size, Color color, TextAlignmentOptions alignment)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var label = go.GetComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = size;
        label.color = color;
        label.alignment = alignment;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.raycastTarget = false;
        return label;
    }

    private static Button Button(string name, Transform parent, string text, float left, float top, float width, float height, Color color, Color textColor)
    {
        var go = Ui(name, parent, color);
        Set(go, left, top, left + width, top - height);
        var button = go.AddComponent<Button>();
        button.targetGraphic = go.GetComponent<Image>();
        var label = Text("Label", go.transform, text, 13, textColor, TextAlignmentOptions.Center);
        Stretch(label.rectTransform);
        return button;
    }

    private static void Set(GameObject go, float left, float top, float right, float bottom)
    {
        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0, 1);
        rect.anchorMax = new Vector2(0, 1);
        rect.pivot = new Vector2(0, 1);
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(right, top);
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void SetRef(SerializedObject serialized, string property, Object value) =>
        serialized.FindProperty(property).objectReferenceValue = value;

    private static void SetMetric(SerializedProperty property, MetricParts metric)
    {
        property.FindPropertyRelative("value").objectReferenceValue = metric.Value;
        property.FindPropertyRelative("note").objectReferenceValue = metric.Note;
        property.FindPropertyRelative("fill").objectReferenceValue = metric.Fill;
        property.FindPropertyRelative("accent").objectReferenceValue = metric.Accent;
    }

    private readonly struct MetricParts
    {
        public readonly TMP_Text Value;
        public readonly TMP_Text Note;
        public readonly RectTransform Fill;
        public readonly Image Accent;

        public MetricParts(TMP_Text value, TMP_Text note, RectTransform fill, Image accent)
        {
            Value = value;
            Note = note;
            Fill = fill;
            Accent = accent;
        }
    }
}
