using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class LocalGrafanaPanel : MonoBehaviour, IPointerDownHandler, IPointerClickHandler,
    IBeginDragHandler, IDragHandler, IEndDragHandler
{
    private const int Width = 1280;
    private const int Height = 800;
    private const string DashboardPath = "/d/arimms-saved-nodes/ar-imms-saved-node-samples";
    private RawImage page;
    private TMP_Text status;
#if UNITY_ANDROID && !UNITY_EDITOR
    private AndroidJavaObject web;
    private Texture2D texture;
    private float nextCapture, loadDeadline;
    private bool receivedFrame;
    private int pointer = int.MinValue;
    private float dragY;
#endif

    public static bool IsLocalDashboard(Uri uri) =>
        uri != null && uri.IsAbsoluteUri && uri.Scheme == Uri.UriSchemeHttp &&
        uri.Host == "127.0.0.1" && uri.Port == 44258 && uri.AbsolutePath == DashboardPath &&
        string.IsNullOrEmpty(uri.UserInfo) && string.IsNullOrEmpty(uri.Fragment);

    public static LocalGrafanaPanel Open(ServerDashboardView view, string url)
    {
        var rect = Region(view.WindowRect, "Local Grafana", new Vector2(12, 51), new Vector2(-12, -103));
        ArPanelTheme.SurfaceStyle(rect.gameObject.AddComponent<Image>(), ArPanelTheme.Card, true);
        var panel = rect.gameObject.AddComponent<LocalGrafanaPanel>();
        panel.Draw(rect, view.Node.NodeId);
        panel.Load(url);
        return panel;
    }

    public void Close()
    {
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    private void Draw(RectTransform root, string node)
    {
        var header = Region(root, "Header", new Vector2(18, -42), new Vector2(-123, -6));
        header.anchorMin = new Vector2(0, 1);
        header.offsetMin = new Vector2(18, -42);
        Label(header, "Grafana  /  " + node, 22, TextAlignmentOptions.MidlineLeft).fontStyle = FontStyles.Bold;

        AddButton(root, "Close", Vector2.one, new Vector2(-106, -42), new Vector2(-12, -6), Close);
        AddButton(root, "Scroll up", Vector2.right, new Vector2(-236, 8), new Vector2(-126, 42),
            () => Scroll(.5f, .7f, -.65f));
        AddButton(root, "Scroll down", Vector2.right, new Vector2(-118, 8), new Vector2(-8, 42),
            () => Scroll(.5f, .7f, .65f));

        var body = Region(root, "Page area", new Vector2(12, 48), new Vector2(-12, -48));
        var viewport = Region(body, "Grafana page", Vector2.zero, Vector2.zero);
        var fit = viewport.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fit.aspectRatio = (float)Width / Height;
        page = viewport.gameObject.AddComponent<RawImage>();
        page.color = ArPanelTheme.Background;
        page.uvRect = new Rect(0, 1, 1, -1);
        status = Label(Region(body, "Status", new Vector2(20, 12), new Vector2(-20, -12)),
            "Loading local Grafana…", 22, TextAlignmentOptions.Center);
    }

    private void Load(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || !IsLocalDashboard(uri))
        {
            status.text = "The local Grafana dashboard URL is invalid.";
            return;
        }
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            web = new AndroidJavaObject("org.arimms.quest.LocalGrafanaWebView", activity, url, Width, Height);
            texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false) { name = "Local Grafana view" };
            loadDeadline = Time.unscaledTime + 25f;
        }
        catch (AndroidJavaException)
        {
            Stop("The Android Grafana WebView could not start.");
        }
#else
        status.text = "The embedded Grafana sample is available on the Quest build.";
#endif
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private void Update()
    {
        if (web == null || Time.unscaledTime < nextCapture) return;
        nextCapture = Time.unscaledTime + .25f;
        try
        {
            var error = web.Call<string>("getError");
            if (!string.IsNullOrEmpty(error)) { Stop(error); return; }
            var pixels = web.Call<byte[]>("takeFrame");
            if (pixels != null && pixels.Length == Width * Height * 4)
            {
                texture.LoadRawTextureData(pixels);
                texture.Apply(false);
                if (!receivedFrame)
                {
                    receivedFrame = true;
                    page.texture = texture;
                    page.color = Color.white;
                    status.gameObject.SetActive(false);
                }
            }
            if (!receivedFrame && Time.unscaledTime >= loadDeadline)
            {
                Stop("Grafana timed out. Check the USB connection and reopen the dashboard.");
                return;
            }
            web.Call("requestFrame");
        }
        catch (AndroidJavaException)
        {
            Stop("The Grafana view stopped. Close it and try again.");
        }
    }

    private void Stop(string message)
    {
        Release();
        page.color = ArPanelTheme.Background;
        status.text = message;
        status.gameObject.SetActive(true);
    }

    private void Release()
    {
        if (web == null) return;
        try { web.Call("dispose"); }
        catch (AndroidJavaException) { }
        finally
        {
            web.Dispose();
            web = null;
            pointer = int.MinValue;
        }
    }

    private void OnDestroy()
    {
        Release();
        if (texture) Destroy(texture);
    }
#endif

    public void OnPointerDown(PointerEventData eventData)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (web != null && receivedFrame && Locate(eventData, eventData.position, out var where) &&
            InsidePage(where)) pointer = eventData.pointerId;
#endif
    }

    public void OnPointerClick(PointerEventData eventData)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (web == null || pointer != eventData.pointerId) return;
        pointer = int.MinValue;
        if (Locate(eventData, eventData.position, out var where) && InsidePage(where))
            web.Call("tap", where.x * (Width - 1), where.y * (Height - 1));
#endif
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (pointer != eventData.pointerId || !Locate(eventData, eventData.pressPosition, out var where)) return;
        dragY = where.y;
        eventData.eligibleForClick = false;
#endif
    }

    public void OnDrag(PointerEventData eventData)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (pointer != eventData.pointerId || !Locate(eventData, eventData.position, out var where)) return;
        float displacement = dragY - where.y;
        if (Mathf.Abs(displacement) < .01f) return;
        dragY = where.y;
        Scroll(Mathf.Clamp(where.x, .01f, .99f), Mathf.Clamp(where.y, .01f, .99f), displacement);
#endif
    }

    public void OnEndDrag(PointerEventData eventData)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (pointer == eventData.pointerId) pointer = int.MinValue;
#endif
    }

    private void Scroll(float x, float y, float displacement)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (web != null && receivedFrame) web.Call("scroll", x, y, displacement);
#endif
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private bool Locate(PointerEventData eventData, Vector2 screen, out Vector2 where)
    {
        where = default;
        var camera = eventData.pressEventCamera ? eventData.pressEventCamera : Camera.main;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(page.rectTransform,
            screen, camera, out var point)) return false;
        var bounds = page.rectTransform.rect;
        where = new Vector2((point.x - bounds.xMin) / bounds.width, (bounds.yMax - point.y) / bounds.height);
        return true;
    }

    private static bool InsidePage(Vector2 where) =>
        where.x >= 0 && where.x <= 1 && where.y >= 0 && where.y <= 1;
#endif

    private static void AddButton(RectTransform parent, string label, Vector2 anchor, Vector2 min,
        Vector2 max, UnityEngine.Events.UnityAction action)
    {
        var rect = Region(parent, label, min, max);
        rect.anchorMin = rect.anchorMax = anchor;
        rect.offsetMin = min;
        rect.offsetMax = max;
        var image = rect.gameObject.AddComponent<Image>();
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(action);
        Label(Region(rect, "Label", Vector2.zero, Vector2.zero), label, 17, TextAlignmentOptions.Center);
        ArPanelTheme.ButtonStyle(button);
    }

    private static RectTransform Region(RectTransform parent, string name, Vector2 min, Vector2 max)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = min;
        rect.offsetMax = max;
        return rect;
    }

    private static TMP_Text Label(RectTransform rect, string value, float size, TextAlignmentOptions alignment)
    {
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.text = value;
        label.fontSize = size;
        label.alignment = alignment;
        label.color = ArPanelTheme.Foreground;
        label.raycastTarget = false;
        return label;
    }
}
