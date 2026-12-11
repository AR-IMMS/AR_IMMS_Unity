using System.IO;
using Meta.XR.MRUtilityKit;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class RackQrStartupSetup
{
    [MenuItem("Tools/DatacenterXR/Set Up Rack QR Startup")]
    public static void SetUp()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.name != "MRLab") throw new System.InvalidOperationException("Open MRLab before setup.");
        var rack = GameObject.Find("Rack_01");
        var runtime = GameObject.Find("DatacenterRuntime");
        if (!rack || !runtime) throw new System.InvalidOperationException("Rack_01 or DatacenterRuntime is missing.");
        if (Object.FindAnyObjectByType<RackQrStartup>(FindObjectsInactive.Include))
            throw new System.InvalidOperationException("Rack QR startup is already installed.");

        var root = new GameObject("RackQRStartup");
        root.transform.SetParent(runtime.transform, false);
        var mruk = root.AddComponent<MRUK>();
        mruk.EnableWorldLock = false;
        mruk.SceneSettings = new MRUK.MRUKSettings { LoadSceneOnStartup = false };
        var config = mruk.SceneSettings.TrackerConfiguration;
        config.QRCodeTrackingEnabled = true;
        mruk.SceneSettings.TrackerConfiguration = config;

        var canvasGo = Ui("RackQRPanel", null, ArPanelTheme.Card);
        canvasGo.transform.SetParent(root.transform, false);
        var panel = canvasGo.GetComponent<RectTransform>();
        panel.sizeDelta = new Vector2(760, 370);
        panel.localScale = Vector3.one * .00145f;
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 30;
        canvasGo.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 10;
        canvasGo.AddComponent<GraphicRaycaster>();
        var rayTemplate = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Packages/com.meta.xr.sdk.interaction/Editor/QuickActions/Templates/Template_RayInteraction.prefab");
        if (!rayTemplate) throw new FileNotFoundException("Meta ray canvas template is missing.");
        var ray = (GameObject)PrefabUtility.InstantiatePrefab(rayTemplate, panel);
        ray.name = "ISDK_RayCanvasInteraction";
        var rayRect = ray.GetComponent<RectTransform>();
        rayRect.localPosition = Vector3.zero;
        rayRect.localRotation = Quaternion.identity;
        rayRect.localScale = Vector3.one;
        rayRect.anchorMin = Vector2.zero;
        rayRect.anchorMax = Vector2.one;
        rayRect.offsetMin = Vector2.zero;
        rayRect.offsetMax = Vector2.zero;
        ray.GetComponent<Oculus.Interaction.PointableCanvas>().InjectCanvas(canvas);

        var title = Text("Title", panel, "SCAN RACK QR", 31, ArPanelTheme.Foreground);
        Set(title.rectTransform, 32, -22, 700, -68);
        var caption = Text("Caption", panel, "ASSET & TOPOLOGY  /  VERIFIED RACK ENTRY", 13, ArPanelTheme.Cyan);
        Set(caption.rectTransform, 32, -65, 700, -90);
        var rule = Ui("Rule", panel, ArPanelTheme.Border);
        Set(rule.GetComponent<RectTransform>(), 32, -98, 728, -100);
        var status = Text("Status", panel, "LOOK AT THE RACK QR", 20, ArPanelTheme.Foreground);
        status.textWrappingMode = TextWrappingModes.Normal;
        Set(status.rectTransform, 32, -117, 710, -172);
        var rackInfo = Text("RackInfo", panel, "RACK IDENTITY / NOT VERIFIED", 15, ArPanelTheme.Muted);
        rackInfo.textWrappingMode = TextWrappingModes.Normal;
        Set(rackInfo.rectTransform, 32, -184, 710, -258);

        var inputGo = Ui("ManualCode", panel, ArPanelTheme.Background);
        Set(inputGo.GetComponent<RectTransform>(), 32, -280, 506, -332);
        var input = inputGo.AddComponent<TMP_InputField>();
        input.targetGraphic = inputGo.GetComponent<Image>();
        input.lineType = TMP_InputField.LineType.SingleLine;
        input.characterLimit = 2048;
        var textArea = new GameObject("TextArea", typeof(RectTransform), typeof(RectMask2D));
        textArea.transform.SetParent(inputGo.transform, false);
        var areaRect = textArea.GetComponent<RectTransform>();
        areaRect.anchorMin = Vector2.zero;
        areaRect.anchorMax = Vector2.one;
        areaRect.offsetMin = new Vector2(15, 5);
        areaRect.offsetMax = new Vector2(-15, -5);
        var inputText = Text("Text", areaRect, "", 18, ArPanelTheme.Foreground);
        Stretch(inputText.rectTransform);
        var placeholder = Text("Placeholder", areaRect, "Enter QR code manually", 17, ArPanelTheme.Muted);
        Stretch(placeholder.rectTransform);
        input.textViewport = areaRect;
        input.textComponent = inputText;
        input.placeholder = placeholder;

        var submit = Button("VerifyButton", panel, "VERIFY", 522, -280, 206, 52);
        var again = Button("ScanAgainButton", panel, "SCAN ANOTHER", 32, -280, 220, 52);
        var reposition = Button("RepositionButton", panel, "MOVE RACK HERE", 270, -280, 220, 52);
        var footer = Text("Footer", panel, "MODEL APPEARS BESIDE YOU AFTER BACKEND VERIFICATION", 12, ArPanelTheme.Muted);
        Set(footer.rectTransform, 32, -344, 720, -363);

        var scanner = root.AddComponent<RackQrStartup>();
        var so = new SerializedObject(scanner);
        Ref(so, "mruk", mruk);
        Ref(so, "rackModel", rack);
        Ref(so, "panel", panel);
        Ref(so, "statusText", status);
        Ref(so, "rackText", rackInfo);
        Ref(so, "manualCode", input);
        Ref(so, "submitButton", submit);
        Ref(so, "scanAgainButton", again);
        Ref(so, "repositionButton", reposition);
        so.ApplyModifiedPropertiesWithoutUndo();
        AddNativeSignIn(root, panel, scanner);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("RACK_QR_STARTUP_READY: set HTTPS Asset API URL and Expected Rack ID on RackQRStartup; inject a human token at runtime.");
    }

    [MenuItem("Tools/DatacenterXR/Add Native Sign-In To Rack")]
    public static void InstallNativeSignIn()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.name != "MRLab") throw new System.InvalidOperationException("Open MRLab before setup.");
        var scanner = Object.FindAnyObjectByType<RackQrStartup>(FindObjectsInactive.Include);
        var panel = scanner ? scanner.transform.Find("RackQRPanel")?.GetComponent<RectTransform>() : null;
        if (!scanner || !panel) throw new System.InvalidOperationException("Rack QR startup panel is missing.");
        if (scanner.GetComponent<RackNativeSignIn>()) return;
        AddNativeSignIn(scanner.gameObject, panel, scanner);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("RACK_NATIVE_SIGN_IN_READY: set the HTTPS Core API origin on RackQRStartup.");
    }

    private static void AddNativeSignIn(GameObject root, RectTransform panel, RackQrStartup scanner)
    {
        var signOut = Button("SignOutButton", panel, "SIGN OUT", 600, -20, 128, 38);
        signOut.gameObject.SetActive(false);
        var gate = Ui("NativeSignInGate", panel, ArPanelTheme.Card);
        Stretch(gate.GetComponent<RectTransform>());
        var title = Text("Title", gate.transform, "SIGN IN", 31, ArPanelTheme.Foreground);
        Set(title.rectTransform, 32, -22, 728, -68);
        var caption = Text("Caption", gate.transform, "AR-IMMS CORE  /  TECHNICIAN ACCESS", 13, ArPanelTheme.Cyan);
        Set(caption.rectTransform, 32, -68, 728, -94);
        var identifier = AuthInput("Identifier", gate.transform, "Username or email", -112, false);
        var password = AuthInput("Password", gate.transform, "Password", -178, true);
        var signIn = Button("SignInButton", gate.transform, "SIGN IN", 32, -250, 696, 52);
        var status = Text("AuthStatus", gate.transform, "SIGN IN TO VERIFY THE RACK", 16, ArPanelTheme.Muted);
        status.textWrappingMode = TextWrappingModes.Normal;
        Set(status.rectTransform, 32, -315, 728, -357);

        var auth = root.AddComponent<RackNativeSignIn>();
        var so = new SerializedObject(auth);
        Ref(so, "rackQr", scanner);
        Ref(so, "signInGate", gate);
        Ref(so, "identifierInput", identifier);
        Ref(so, "passwordInput", password);
        Ref(so, "statusText", status);
        Ref(so, "signInButton", signIn);
        Ref(so, "signOutButton", signOut);
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static TMP_InputField AuthInput(string name, Transform parent, string hint, float top, bool secret)
    {
        var go = Ui(name, parent, ArPanelTheme.Background);
        Set(go.GetComponent<RectTransform>(), 32, top, 728, top - 52);
        var input = go.AddComponent<TMP_InputField>();
        input.targetGraphic = go.GetComponent<Image>();
        input.lineType = TMP_InputField.LineType.SingleLine;
        input.contentType = secret ? TMP_InputField.ContentType.Password : TMP_InputField.ContentType.Standard;
        var area = new GameObject("TextArea", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
        area.SetParent(go.transform, false);
        area.anchorMin = Vector2.zero;
        area.anchorMax = Vector2.one;
        area.offsetMin = new Vector2(15, 5);
        area.offsetMax = new Vector2(-15, -5);
        var value = Text("Text", area, "", 18, ArPanelTheme.Foreground);
        Stretch(value.rectTransform);
        var placeholder = Text("Placeholder", area, hint, 17, ArPanelTheme.Muted);
        Stretch(placeholder.rectTransform);
        input.textViewport = area;
        input.textComponent = value;
        input.placeholder = placeholder;
        return input;
    }

    [MenuItem("Tools/DatacenterXR/Check Rack QR Parser")]
    public static void CheckParser()
    {
        Debug.Assert(RackQrStartup.TryExtractValue("rack-123", "", out var raw) && raw == "rack-123");
        Debug.Assert(RackQrStartup.TryExtractValue("https://example.test/rack/ABC", @"/rack/([^/?#]+)", out var captured) && captured == "ABC");
        Debug.Assert(!RackQrStartup.TryExtractValue("bad", @"/rack/([^/?#]+)", out _));
        Debug.Assert(!RackQrStartup.TryExtractValue(new string('x', 129), "", out _));
        var valid = JObject.Parse("{\"target_type\":\"rack\",\"target_id\":\"R1\",\"target\":{\"id\":\"R1\",\"name\":\"Rack A\",\"u_capacity\":42}}");
        Debug.Assert(RackQrStartup.TryReadRack(valid, "R1", out _, out _, out _));
        Debug.Assert(!RackQrStartup.TryReadRack(valid, "R2", out _, out _, out _));
        valid["target_type"] = "asset";
        Debug.Assert(!RackQrStartup.TryReadRack(valid, "R1", out _, out _, out _));
        Debug.Log("RACK_QR_PARSER_OK");
    }

    private static GameObject Ui(string name, Transform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = color;
        return go;
    }

    private static TextMeshProUGUI Text(string name, Transform parent, string value, int size, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var text = go.GetComponent<TextMeshProUGUI>();
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.raycastTarget = false;
        return text;
    }

    private static Button Button(string name, Transform parent, string label, float x, float y, float w, float h)
    {
        var go = Ui(name, parent, ArPanelTheme.Raised);
        Set(go.GetComponent<RectTransform>(), x, y, x + w, y - h);
        var button = go.AddComponent<Button>();
        button.targetGraphic = go.GetComponent<Image>();
        var text = Text("Label", go.transform, label, 15, ArPanelTheme.Foreground);
        text.alignment = TextAlignmentOptions.Center;
        Stretch(text.rectTransform);
        return button;
    }

    private static void Set(RectTransform rect, float left, float top, float right, float bottom)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(right, top);
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static void Ref(SerializedObject so, string name, Object value) => so.FindProperty(name).objectReferenceValue = value;
}
