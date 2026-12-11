using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class RackHologramSetup
{
    [MenuItem("Tools/DatacenterXR/Install Rack Hologram Controls")]
    public static void Install()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.name != "MRLab") throw new System.InvalidOperationException("Open MRLab first.");
        var rack = GameObject.Find("Rack_01");
        var startup = GameObject.Find("RackQRStartup");
        if (!rack || !startup) throw new System.InvalidOperationException("Rack or QR startup is missing.");
        var existingControls = startup.transform.Find("RackQRPanel/CalibrationControls");
        if (existingControls)
        {
            if (!existingControls.Find("FlipButton"))
            {
                var flip = Button("FlipButton", existingControls, "FLIP FRONT 180°", 32, -518, 220, 36);
                var existingScanner = startup.GetComponent<RackQrStartup>();
                var existingSo = new SerializedObject(existingScanner);
                Ref(existingSo, "flipButton", flip);
                existingSo.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            return;
        }

        var overlay = rack.GetComponent<RackHologramOverlay>();
        if (!overlay) overlay = rack.AddComponent<RackHologramOverlay>();
        var panel = startup.transform.Find("RackQRPanel").GetComponent<RectTransform>();
        panel.sizeDelta = new Vector2(760, 590);
        var footer = panel.Find("Footer").GetComponent<RectTransform>();
        Set(footer, 32, -563, 720, -582);
        var overlayButton = Button("OverlayAtQRButton", panel, "OVERLAY AT QR", 522, -280, 206, 52);

        var controls = new GameObject("CalibrationControls", typeof(RectTransform));
        controls.transform.SetParent(panel, false);
        var controlsRect = controls.GetComponent<RectTransform>();
        controlsRect.anchorMin = Vector2.zero;
        controlsRect.anchorMax = Vector2.one;
        controlsRect.offsetMin = controlsRect.offsetMax = Vector2.zero;
        var label = Text("CalibrationLabel", controlsRect,
            "ALIGNMENT  /  NUDGE 2 CM, TURN 2°, OR ADJUST SCALE", 13);
        Set(label.rectTransform, 32, -356, 720, -379);
        var buttons = new[]
        {
            Button("LeftButton", controlsRect, "LEFT", 32, -394, 128, 48),
            Button("RightButton", controlsRect, "RIGHT", 174, -394, 128, 48),
            Button("UpButton", controlsRect, "UP", 316, -394, 128, 48),
            Button("DownButton", controlsRect, "DOWN", 458, -394, 128, 48),
            Button("NearButton", controlsRect, "NEAR", 600, -394, 128, 48),
            Button("FarButton", controlsRect, "FAR", 32, -456, 128, 48),
            Button("YawLeftButton", controlsRect, "TURN -", 174, -456, 128, 48),
            Button("YawRightButton", controlsRect, "TURN +", 316, -456, 128, 48),
            Button("SmallerButton", controlsRect, "SIZE -", 458, -456, 128, 48),
            Button("LargerButton", controlsRect, "SIZE +", 600, -456, 128, 48),
            Button("FlipButton", controlsRect, "FLIP FRONT 180°", 32, -518, 220, 36)
        };
        var scanner = startup.GetComponent<RackQrStartup>();
        var so = new SerializedObject(scanner);
        Ref(so, "hologramOverlay", overlay);
        Ref(so, "overlayButton", overlayButton);
        Ref(so, "calibrationControls", controls);
        string[] fields = { "leftButton", "rightButton", "upButton", "downButton", "forwardButton",
            "backButton", "yawLeftButton", "yawRightButton", "smallerButton", "largerButton", "flipButton" };
        for (int i = 0; i < fields.Length; i++) Ref(so, fields[i], buttons[i]);
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("RACK_HOLOGRAM_READY: scan a QR on the front centre of the physical laptop rack, then tune alignment in the panel.");
    }

    private static Button Button(string name, Transform parent, string label, float x, float y, float w, float h)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = Hex("324957");
        Set(go.GetComponent<RectTransform>(), x, y, x + w, y - h);
        var button = go.GetComponent<Button>();
        button.targetGraphic = go.GetComponent<Image>();
        var text = Text("Label", go.transform, label, 14);
        text.alignment = TextAlignmentOptions.Center;
        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.one;
        text.rectTransform.offsetMin = text.rectTransform.offsetMax = Vector2.zero;
        return button;
    }

    private static TextMeshProUGUI Text(string name, Transform parent, string value, int size)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var text = go.GetComponent<TextMeshProUGUI>();
        text.text = value;
        text.fontSize = size;
        text.color = Hex("F3F1EA");
        text.raycastTarget = false;
        return text;
    }

    private static void Set(RectTransform rect, float left, float top, float right, float bottom)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(right, top);
    }

    private static Color Hex(string value) => ColorUtility.TryParseHtmlString("#" + value, out var color) ? color : Color.magenta;
    private static void Ref(SerializedObject so, string name, Object value) => so.FindProperty(name).objectReferenceValue = value;
}
