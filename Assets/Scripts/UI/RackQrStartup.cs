using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Meta.XR.MRUtilityKit;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Networking;
using UnityEngine.UI;

public sealed class RackQrStartup : MonoBehaviour
{
    public const string DemoRackCode = "ARIMMS-DEMO-RACK";
    public string AssetApiBaseUrl => assetApiBaseUrl;
    public bool HasScannedRack => !string.IsNullOrEmpty(scannedCode);

    [Serializable]
    private sealed class RackNodeMapping
    {
        public string unityNodeId;
        public string expectedAssetId;
        public int expectedUPosition;
    }

    [Header("Scene")]
    [SerializeField] private MRUK mruk;
    [SerializeField] private GameObject rackModel;
    [SerializeField] private RectTransform panel;
    [SerializeField] private TMP_Text statusText;
    [SerializeField] private TMP_Text rackText;
    [SerializeField] private TMP_InputField manualCode;
    [SerializeField] private Button submitButton;
    [SerializeField] private Button scanAgainButton;
    [SerializeField] private Button repositionButton;
    [SerializeField] private RackHologramOverlay hologramOverlay;
    [SerializeField] private Button overlayButton;
    [SerializeField] private GameObject calibrationControls;
    [SerializeField] private Button leftButton;
    [SerializeField] private Button rightButton;
    [SerializeField] private Button downButton;
    [SerializeField] private Button upButton;
    [SerializeField] private Button backButton;
    [SerializeField] private Button forwardButton;
    [SerializeField] private Button yawLeftButton;
    [SerializeField] private Button yawRightButton;
    [SerializeField] private Button flipButton;
    [SerializeField] private Button smallerButton;
    [SerializeField] private Button largerButton;

    [Header("Set after the backend handoff")]
    [SerializeField] private string assetApiBaseUrl;
    [SerializeField] private string expectedRackId;
    [Tooltip("Optional normalized QR value for this rack's guest overview. Core still verifies it after sign-in.")]
    [SerializeField] private string guestRackCode;
    [Tooltip("Map each of the eight existing ServerNode IDs to its canonical Core Asset ID.")]
    [SerializeField] private RackNodeMapping[] nodeAssets;
    [Tooltip("Optional regular expression with one capture group for the resolver value. Empty means the full QR payload.")]
    [SerializeField] private string qrValuePattern;
    [Header("Physical demo alignment (QR at front centre of laptop rack)")]
    [SerializeField] private Vector3 qrToRackOffsetMetres;
    [SerializeField] private float qrYawOffsetDegrees;
    [Range(.2f, 1.5f)] [SerializeField] private float modelScaleMultiplier = .45f;

    private string accessToken;
    private string scannedCode;
    private string verifiedRackId;
    private bool guestRackRecognized;
    private RackNativeSignIn signIn;
    private ServerDashboardWindowManager dashboard;
    private bool busy;
    private int authRevision;
    private Vector3 qrPosition;
    private Quaternion qrRotation;
    private Vector3 baseRackScale;
    private Vector3 rackFrontAnchorLocal;
    private bool hasQrPose;
    private bool overlayAligned;
    private Action<string> nodeScan;
    private RackScanPresentation scanView;
    private Vector2 retryButtonPosition;
    private float searchEndsAt;
    private float nextTrackableCheck;
    private readonly List<MRUKTrackable> visibleTrackables = new();
    private readonly Dictionary<string, JObject> verifiedAssets = new(StringComparer.Ordinal);

    internal int WorkSessionRevision => authRevision;

    public JObject GetVerifiedAsset(string nodeId) =>
        TryGetWorkSession(nodeId, out _, out _, out var assetId) && verifiedAssets.TryGetValue(assetId, out var asset)
            ? asset : null;

    public static bool IsCoreOrigin(string value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var origin) ||
            origin.AbsolutePath != "/" || !string.IsNullOrEmpty(origin.UserInfo) ||
            !string.IsNullOrEmpty(origin.Query) || !string.IsNullOrEmpty(origin.Fragment)) return false;
#if UNITY_EDITOR
        if (origin.IsLoopback && origin.Scheme == Uri.UriSchemeHttp) return true;
#endif
        return origin.Scheme == Uri.UriSchemeHttps;
    }

    public bool TryGetWorkSession(string nodeId, out string origin, out string token, out string assetId)
    {
        origin = assetApiBaseUrl;
        token = accessToken;
        assetId = null;
        if (string.IsNullOrEmpty(verifiedRackId) || string.IsNullOrEmpty(token) || nodeAssets == null) return false;
        foreach (var map in nodeAssets)
        {
            if (map == null || map.unityNodeId != nodeId) continue;
            assetId = map.expectedAssetId;
            return !string.IsNullOrEmpty(assetId);
        }
        return false;
    }

    public bool BeginNodeScan(Action<string> result)
    {
        if (string.IsNullOrEmpty(verifiedRackId) || !mruk || !mruk.QRCodeTrackingSupported || result == null)
            return false;
        nodeScan = result;
        EnableTracking(true);
        return true;
    }

    public void EndNodeScan()
    {
        if (nodeScan == null) return;
        nodeScan = null;
        EnableTracking(false);
    }

    private void Awake()
    {
        var rackBounds = rackModel ? FindRackFrontBounds() : default;
        scanView = new RackScanPresentation(panel, transform, rackModel ? rackModel.transform : null, rackBounds);
        ArPanelTheme.InputStyle(manualCode);
        ArPanelTheme.ButtonStyle(submitButton, ArPanelTheme.Cyan);
        if (calibrationControls) ArPanelTheme.SurfaceStyle(calibrationControls.GetComponent<Image>(), ArPanelTheme.Surface);
        foreach (var button in new[] { scanAgainButton, repositionButton, overlayButton, leftButton, rightButton, downButton, upButton,
                     backButton, forwardButton, yawLeftButton, yawRightButton, flipButton, smallerButton, largerButton })
            ArPanelTheme.ButtonStyle(button);
        if (scanAgainButton)
        {
            retryButtonPosition = ((RectTransform)scanAgainButton.transform).anchoredPosition;
            scanAgainButton.gameObject.SetActive(true);
        }
        signIn = GetComponent<RackNativeSignIn>();
        dashboard = FindAnyObjectByType<ServerDashboardWindowManager>(FindObjectsInactive.Include);
        if (dashboard) dashboard.SetRackAccess(false, RequestDetails);
        if (rackModel)
        {
            baseRackScale = rackModel.transform.localScale;
            rackFrontAnchorLocal = new Vector3(rackBounds.center.x, rackBounds.center.y, rackBounds.min.z);
        }
        if (rackModel) rackModel.SetActive(false);
        if (submitButton) submitButton.onClick.AddListener(SubmitManualCode);
        if (scanAgainButton) scanAgainButton.onClick.AddListener(ScanAgain);
        if (repositionButton) repositionButton.onClick.AddListener(Reposition);
        if (overlayButton) overlayButton.onClick.AddListener(AlignToQr);
        if (leftButton) leftButton.onClick.AddListener(() => Nudge(new Vector3(-.02f, 0, 0)));
        if (rightButton) rightButton.onClick.AddListener(() => Nudge(new Vector3(.02f, 0, 0)));
        if (downButton) downButton.onClick.AddListener(() => Nudge(new Vector3(0, -.02f, 0)));
        if (upButton) upButton.onClick.AddListener(() => Nudge(new Vector3(0, .02f, 0)));
        if (backButton) backButton.onClick.AddListener(() => Nudge(new Vector3(0, 0, -.02f)));
        if (forwardButton) forwardButton.onClick.AddListener(() => Nudge(new Vector3(0, 0, .02f)));
        if (yawLeftButton) yawLeftButton.onClick.AddListener(() => Turn(-2f));
        if (yawRightButton) yawRightButton.onClick.AddListener(() => Turn(2f));
        if (flipButton) flipButton.onClick.AddListener(() => Turn(180f));
        if (smallerButton) smallerButton.onClick.AddListener(() => Resize(-.025f));
        if (largerButton) largerButton.onClick.AddListener(() => Resize(.025f));
        SetStatus("LOOK AT THE RACK QR\nEnter its code below if scanning is unavailable.");
        if (rackText) rackText.text = "RACK IDENTITY / NOT VERIFIED";
        SetButtons(false);
    }

    private void Start()
    {
        if (mruk && mruk.SceneSettings != null)
            mruk.SceneSettings.TrackableAdded.AddListener(OnTrackableAdded);
        BeginRackSearch();
    }

    private void LateUpdate()
    {
        var camera = Camera.main;
        if (!camera) return;
        var eye = camera.transform;
        scanView.UpdatePose(eye);
        if (!scanView.Searching) return;
        if (Time.unscaledTime >= searchEndsAt)
        {
            string message = !UnityEngine.Android.Permission.HasUserAuthorizedPermission(OVRPermissionsRequester.ScenePermission)
                ? "Allow Spatial Data for this app in Quest Settings, then scan again."
                : !mruk.QRCodeTrackingSupported
                    ? "QR tracking is unavailable. Scan again or enter the rack code."
                    : "No QR found in the square. Scan again or enter the rack code.";
            StopRackSearch();
            SetStatus(message);
            return;
        }
        if (Time.unscaledTime < nextTrackableCheck) return;
        nextTrackableCheck = Time.unscaledTime + .1f;
        mruk.GetTrackables(visibleTrackables);
        MRUKTrackable nearest = null;
        float nearestToCenter = float.PositiveInfinity;
        foreach (var trackable in visibleTrackables)
        {
            if (trackable.TrackableType != OVRAnchor.TrackableType.QRCode) continue;
            var offset = eye.InverseTransformPoint(trackable.transform.position);
            if (!RackScanPresentation.IsInsideSquare(offset)) continue;
            float score = (offset.x * offset.x + offset.y * offset.y) / (offset.z * offset.z);
            if (score >= nearestToCenter) continue;
            nearestToCenter = score;
            nearest = trackable;
        }
        if (!nearest) return;
        qrPosition = nearest.transform.position;
        qrRotation = nearest.transform.rotation;
        hasQrPose = true;
        Resolve(nearest.MarkerPayloadString);
    }

    private void BeginRackSearch()
    {
        if (!Application.isMobilePlatform || !mruk || mruk.SceneSettings == null)
        {
            StopRackSearch();
            SetStatus("QR tracking is unavailable here. Enter the rack code.");
            return;
        }
        searchEndsAt = Time.unscaledTime + 18f;
        nextTrackableCheck = Time.unscaledTime;
        scanView.ShowSearch();
        EnableTracking(true);
    }

    private void StopRackSearch()
    {
        EnableTracking(false);
        visibleTrackables.Clear();
        scanView.ShowPanel();
    }

    private void OnDestroy()
    {
        if (mruk && mruk.SceneSettings != null)
            mruk.SceneSettings.TrackableAdded.RemoveListener(OnTrackableAdded);
    }

    // The sign-in owner supplies the short-lived human token at runtime; it is never serialized.
    public void SetAccessToken(string token)
    {
        EndNodeScan();
        accessToken = token;
        authRevision++;
        if (!string.IsNullOrEmpty(verifiedRackId)) ClearRackTelemetry();
        verifiedRackId = null;
        verifiedAssets.Clear();
        if (dashboard)
        {
            dashboard.SetRackAccess(false, RequestDetails);
            dashboard.SetAccessToken(token);
        }
        if (HasScannedRack && guestRackRecognized) ShowGuestRack();
        if (string.IsNullOrEmpty(token) || !HasScannedRack) return;
        VerifyScannedRack();
    }

    // Rotating a token for the same native session keeps the verified rack visible.
    public void RefreshAccessToken(string token)
    {
        if (string.IsNullOrWhiteSpace(token)) { SetAccessToken(null); return; }
        accessToken = token;
        if (dashboard) dashboard.SetAccessToken(token);
    }

    private void OnTrackableAdded(MRUKTrackable trackable)
    {
        if (nodeScan == null || !trackable || trackable.TrackableType != OVRAnchor.TrackableType.QRCode ||
            !TryExtractValue(trackable.MarkerPayloadString, qrValuePattern, out var code) || code == scannedCode) return;
        var callback = nodeScan;
        EndNodeScan();
        callback(code);
    }

    private void SubmitManualCode()
    {
        if (busy || guestRackRecognized) return;
        scannedCode = null;
        if (signIn) signIn.SetRackScanned(false);
        hasQrPose = false;
        string code = manualCode ? manualCode.text : null;
        if (manualCode)
        {
            manualCode.DeactivateInputField();
            var events = EventSystem.current;
            if (events && events.currentSelectedGameObject == manualCode.gameObject)
                events.SetSelectedGameObject(null);
        }
        Resolve(code);
    }

    private void Resolve(string payload)
    {
        if (busy || HasScannedRack) return;
        StopRackSearch();
        var demo = string.Equals(payload?.Trim(), DemoRackCode, StringComparison.Ordinal);
        if (!TryExtractValue(payload, demo ? null : qrValuePattern, out var value))
        {
            hasQrPose = false;
            SetButtons(false);
            SetStatus("That QR code could not be read as a rack label. Scan again or enter the rack code.");
            return;
        }
        scannedCode = value;
        guestRackRecognized = IsGuestRackCode(value, guestRackCode);
        if (signIn) signIn.SetRackScanned(true);
        SetButtons(false);
        if (guestRackRecognized) ShowGuestRack();
        else SetStatus("Rack QR not recognized for preview. Scan again, enter its code, or sign in to verify.");
        if (!string.IsNullOrEmpty(accessToken)) VerifyScannedRack();
    }

    public static bool IsGuestRackCode(string code, string configuredCode) =>
        !string.IsNullOrWhiteSpace(code) && (code == DemoRackCode || code == configuredCode?.Trim());

    private void RequestDetails()
    {
        if (!HasScannedRack) return;
        if (string.IsNullOrEmpty(accessToken))
        {
            scanView.ShowPanel();
            if (signIn) signIn.RequestSignIn();
            return;
        }
        VerifyScannedRack();
    }

    private void VerifyScannedRack()
    {
        if (busy || string.IsNullOrEmpty(accessToken) || !HasScannedRack ||
            !string.IsNullOrEmpty(verifiedRackId)) return;
        if (scannedCode == DemoRackCode)
        {
            SetStatus("DEMO RACK / SCAN A CORE RACK LABEL TO OPEN LIVE DETAILS");
            return;
        }
        if (string.IsNullOrWhiteSpace(expectedRackId) || !IsCoreOrigin(assetApiBaseUrl))
        {
            SetStatus("Set the HTTPS Asset API URL and this model's Rack ID in the Inspector.");
            return;
        }
        if (!HasNodeMappings())
        {
            SetStatus("Configure all eight Core Asset IDs and U positions before opening this rack.");
            return;
        }
        StartCoroutine(ResolveRack(scannedCode));
    }

    private IEnumerator ResolveRack(string value)
    {
        busy = true;
        int requestAuthRevision = authRevision;
        SetStatus("VERIFYING RACK IDENTITY...");
        var url = assetApiBaseUrl.TrimEnd('/') + "/api/v1/asset-topology/qr/" + Uri.EscapeDataString(value);
        bool rackValid = false;
        string rackName = null, rackLocation = null;
        int rackCapacity = 0;
        using (var request = UnityWebRequest.Get(url))
        {
            request.timeout = 10;
            request.SetRequestHeader("Accept", "application/json");
            request.SetRequestHeader("Authorization", "Bearer " + accessToken);
            yield return request.SendWebRequest();
            if (requestAuthRevision != authRevision) { busy = false; yield break; }
            if (request.result != UnityWebRequest.Result.Success)
            {
                SetStatus(request.responseCode == 401 || request.responseCode == 403
                    ? "Access denied. Sign in with asset:read permission."
                    : "Rack lookup failed. Check the code, network, then retry.");
            }
            else
            {
                try
                {
                    var response = JObject.Parse(request.downloadHandler.text);
                    rackValid = TryReadRack(response, expectedRackId,
                        out rackName, out rackLocation, out rackCapacity);
                    if (!rackValid) SetStatus("This code does not resolve to the configured rack.");
                }
                catch (Exception)
                {
                    SetStatus("The Rack API response is invalid. Ask the backend owner to check its contract.");
                }
            }
        }
        if (rackValid)
            yield return VerifyNodesAndShowRack(rackName, rackLocation, rackCapacity, requestAuthRevision);
        busy = false;
    }

    private bool HasNodeMappings()
    {
        if (!rackModel || nodeAssets == null || nodeAssets.Length != 8) return false;
        var sceneNodes = rackModel.GetComponentsInChildren<ServerNode>(true);
        if (sceneNodes.Length != 8) return false;
        var sceneIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var node in sceneNodes) sceneIds.Add(node.NodeId);
        var mappedIds = new HashSet<string>(StringComparer.Ordinal);
        var assetIds = new HashSet<string>(StringComparer.Ordinal);
        var positions = new HashSet<int>();
        foreach (var mapping in nodeAssets)
            if (mapping == null || !sceneIds.Contains(mapping.unityNodeId) ||
                string.IsNullOrWhiteSpace(mapping.expectedAssetId) ||
                mapping.expectedUPosition < 1 || !positions.Add(mapping.expectedUPosition) ||
                !mappedIds.Add(mapping.unityNodeId) || !assetIds.Add(mapping.expectedAssetId)) return false;
        return sceneIds.Count == 8 && mappedIds.Count == 8;
    }

    private IEnumerator VerifyNodesAndShowRack(string name, string location, int capacity, int requestAuthRevision)
    {
        SetStatus("VERIFYING EIGHT SERVER ASSETS...");
        var assets = new JArray();
        string cursor = null;
        var cursors = new HashSet<string>(StringComparer.Ordinal);
        do
        {
            var url = assetApiBaseUrl.TrimEnd('/') +
                "/api/v1/asset-topology/assets?asset_type=NODE&rack_id=" +
                Uri.EscapeDataString(expectedRackId) + "&page_size=100" +
                (cursor == null ? "" : "&cursor=" + Uri.EscapeDataString(cursor));
            using (var request = UnityWebRequest.Get(url))
            {
                request.timeout = 10;
                request.SetRequestHeader("Accept", "application/json");
                request.SetRequestHeader("Authorization", "Bearer " + accessToken);
                yield return request.SendWebRequest();
                if (requestAuthRevision != authRevision) yield break;
                if (request.result != UnityWebRequest.Result.Success)
                {
                    SetStatus(request.responseCode == 401 || request.responseCode == 403
                        ? "Server Asset lookup denied. Sign in with asset:read permission."
                        : "Server Asset lookup failed. Check network, then retry.");
                    yield break;
                }
                bool pageValid = true;
                try
                {
                    var page = JObject.Parse(request.downloadHandler.text);
                    if (page["data"] is not JArray rows ||
                        page["pagination"]?["type"]?.Value<string>() != "cursor" ||
                        page["pagination"]?["next_cursor"] == null)
                        throw new FormatException();
                    foreach (var row in rows) assets.Add(row);
                    cursor = page["pagination"]["next_cursor"].Type == JTokenType.Null
                        ? null : page["pagination"]["next_cursor"].Value<string>();
                    if (cursor != null && cursor.Length == 0) throw new FormatException();
                }
                catch (Exception)
                {
                    SetStatus("The Asset list response is invalid. Check the Core API contract.");
                    pageValid = false;
                }
                if (!pageValid) yield break;
            }
            if (assets.Count > 8 || (cursor != null && !cursors.Add(cursor)))
            {
                SetStatus("Rack Asset list is unexpected or pagination repeats. Check the registry.");
                yield break;
            }
        } while (cursor != null);

        var expectedIds = new string[8];
        var expectedPositions = new int[8];
        for (int i = 0; i < 8; i++)
        {
            expectedIds[i] = nodeAssets[i].expectedAssetId;
            expectedPositions[i] = nodeAssets[i].expectedUPosition;
        }
        if (!TryValidateRackAssets(assets, expectedRackId, expectedIds, expectedPositions))
        {
            SetStatus("Rack Node Assets do not match the eight configured IDs and U positions.");
            yield break;
        }
        verifiedAssets.Clear();
        foreach (JObject asset in assets) verifiedAssets.Add(asset.Value<string>("id"), asset);
        verifiedRackId = expectedRackId;
        guestRackRecognized = true;
        ShowRackModel();
        if (dashboard) dashboard.SetRackAccess(true, RequestDetails);
        if (rackText) rackText.text = $"{name}\nID  {verifiedRackId}\n{location}  /  {capacity}U";
        SetStatus("RACK AND EIGHT NODES VERIFIED  /  SELECT A SERVER");
    }

    public static bool TryValidateRackAssets(JArray assets, string rackId, string[] expectedIds,
        int[] expectedPositions)
    {
        if (assets == null || assets.Count != 8 || string.IsNullOrWhiteSpace(rackId) ||
            expectedIds == null || expectedIds.Length != 8 ||
            expectedPositions == null || expectedPositions.Length != 8) return false;
        var actual = new Dictionary<string, int>(StringComparer.Ordinal);
        var positions = new HashSet<int>();
        foreach (var asset in assets)
        {
            if (asset is not JObject item || item["current_placement"] is not JObject placement ||
                !int.TryParse(placement["u_position"]?.ToString(), out var position)) return false;
            var id = item["id"]?.Value<string>();
            var state = item["lifecycle_state"]?.Value<string>();
            if (string.IsNullOrWhiteSpace(id) || item["asset_type"]?.Value<string>() != "NODE" ||
                (state != "ACTIVE" && state != "MAINTENANCE") ||
                placement["rack_id"]?.Value<string>() != rackId ||
                position < 1 || !positions.Add(position) || !actual.TryAdd(id, position)) return false;
        }
        for (int i = 0; i < 8; i++)
            if (string.IsNullOrWhiteSpace(expectedIds[i]) ||
                !actual.Remove(expectedIds[i], out var position) ||
                position != expectedPositions[i]) return false;
        return actual.Count == 0;
    }

    public static bool TryExtractValue(string payload, string pattern, out string value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(payload) || payload.Length > 2048) return false;
        try
        {
            value = string.IsNullOrWhiteSpace(pattern) ? payload.Trim() :
                Regex.Match(payload, pattern, RegexOptions.CultureInvariant,
                    TimeSpan.FromMilliseconds(100)).Groups[1].Value.Trim();
            return value.Length > 0 && value.Length <= 128;
        }
        catch (ArgumentException) { return false; }
        catch (RegexMatchTimeoutException) { return false; }
    }

    public static bool TryReadRack(JObject response, string expectedId,
        out string name, out string location, out int capacity)
    {
        name = location = null;
        capacity = 0;
        var body = response?["data"] ?? response;
        var target = body?["target"];
        var id = body?["target_id"]?.Value<string>();
        if (body?["target_type"]?.Value<string>() != "rack" ||
            string.IsNullOrWhiteSpace(expectedId) || id != expectedId ||
            target?["id"]?.Value<string>() != id) return false;
        name = target["name"]?.Value<string>();
        location = target["location_label"]?.Value<string>() ?? "LOCATION UNKNOWN";
        capacity = target["u_capacity"]?.Value<int>() ?? 0;
        return !string.IsNullOrWhiteSpace(name) && capacity > 0;
    }

    private void ScanAgain()
    {
        if (busy) return;
        EndNodeScan();
        if (dashboard)
        {
            dashboard.CloseAll();
            dashboard.SetRackAccess(false, RequestDetails);
        }
        var legacyUi = FindAnyObjectByType<UIManager>(FindObjectsInactive.Include);
        if (legacyUi && legacyUi.isActiveAndEnabled) legacyUi.HideServerInfo();
        if (!string.IsNullOrEmpty(verifiedRackId)) ClearRackTelemetry();
        verifiedRackId = null;
        verifiedAssets.Clear();
        scannedCode = null;
        guestRackRecognized = false;
        if (signIn) signIn.SetRackScanned(false);
        hasQrPose = false;
        overlayAligned = false;
        if (manualCode) manualCode.text = "";
        if (hologramOverlay) hologramOverlay.SetPhysicalOverlay(false);
        if (rackModel) rackModel.SetActive(false);
        if (rackText) rackText.text = "RACK IDENTITY / NOT VERIFIED";
        SetButtons(false);
        BeginRackSearch();
    }

#if UNITY_EDITOR
    public void ShowSavedSampleInEditor()
    {
        if (busy) return;
        ScanAgain();
        scannedCode = DemoRackCode;
        guestRackRecognized = true;
        hasQrPose = false;
        StopRackSearch();
        ShowRackModel();
        if (dashboard) dashboard.SetRackAccess(false, RequestDetails, true);
        if (rackText) rackText.text = "SAMPLE RACK / IDENTITY NOT VERIFIED";
        SetStatus("SAVED GRAFANA SAMPLE / NO LIVE CONNECTION");
    }
#endif

    private void ShowGuestRack()
    {
        ShowRackModel();
        if (rackText) rackText.text = "RACK OVERVIEW / LOCAL MODEL ONLY";
        SetStatus("SELECT A SERVER / SIGN IN FOR VERIFIED DETAILS");
    }

    private void ClearRackTelemetry()
    {
        if (!rackModel) return;
        foreach (var node in rackModel.GetComponentsInChildren<ServerNode>(true)) node.ClearTelemetry();
    }

    private void ShowRackModel()
    {
        if (!rackModel) return;
        if (!rackModel.activeSelf)
        {
            rackModel.SetActive(true);
            rackModel.transform.localScale = baseRackScale;
            PlaceRack();
            if (Camera.main) scanView.PlacePanel(Camera.main.transform, true);
            if (hasQrPose) AlignToQr();
        }
        SetButtons(true);
    }

    private void Reposition()
    {
        if (!rackModel || !rackModel.activeSelf) return;
        overlayAligned = false;
        if (hologramOverlay) hologramOverlay.SetPhysicalOverlay(false);
        rackModel.transform.localScale = baseRackScale;
        PlaceRack();
        SetButtons(true);
    }

    private void AlignToQr()
    {
        if (!hasQrPose || !rackModel || !rackModel.activeSelf) return;
        overlayAligned = true;
        ApplyQrAlignment();
        if (hologramOverlay) hologramOverlay.SetPhysicalOverlay(true);
        SetStatus("HOLOGRAM ALIGNED  /  FINE TUNE UNTIL IT MATCHES THE LAPTOP RACK");
        SetButtons(true);
    }

    private void ApplyQrAlignment()
    {
        var normal = Vector3.ProjectOnPlane(qrRotation * Vector3.forward, Vector3.up).normalized;
        if (normal.sqrMagnitude < .01f) return;
        var rotation = Quaternion.LookRotation(-normal, Vector3.up) *
            Quaternion.Euler(0, qrYawOffsetDegrees, 0);
        rackModel.transform.localScale = baseRackScale * modelScaleMultiplier;
        rackModel.transform.rotation = rotation;
        var markerTarget = qrPosition + qrRotation * qrToRackOffsetMetres;
        rackModel.transform.position = markerTarget - rackModel.transform.TransformVector(rackFrontAnchorLocal);
    }

    private void Nudge(Vector3 delta)
    {
        if (!overlayAligned) return;
        qrToRackOffsetMetres += delta;
        ApplyQrAlignment();
    }

    private void Turn(float degrees)
    {
        if (!overlayAligned) return;
        qrYawOffsetDegrees += degrees;
        ApplyQrAlignment();
    }

    private void Resize(float delta)
    {
        if (!overlayAligned) return;
        modelScaleMultiplier = Mathf.Clamp(modelScaleMultiplier + delta, .2f, 1.5f);
        ApplyQrAlignment();
    }

    private Bounds FindRackFrontBounds()
    {
        var nodes = rackModel.GetComponentsInChildren<ServerNode>(true);
        var bounds = new Bounds();
        bool found = false;
        foreach (var node in nodes)
        foreach (var renderer in node.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer.name != "Faceplate" || !renderer.gameObject.activeInHierarchy) continue;
            var world = renderer.bounds;
            for (int x = 0; x < 2; x++)
            for (int y = 0; y < 2; y++)
            for (int z = 0; z < 2; z++)
            {
                var corner = rackModel.transform.InverseTransformPoint(new Vector3(
                    x == 0 ? world.min.x : world.max.x,
                    y == 0 ? world.min.y : world.max.y,
                    z == 0 ? world.min.z : world.max.z));
                if (!found) { bounds = new Bounds(corner, Vector3.zero); found = true; }
                else bounds.Encapsulate(corner);
            }
        }
        return bounds;
    }

    private void PlaceRack()
    {
        if (!rackModel || !Camera.main) return;
        var eye = Camera.main.transform;
        var forward = Vector3.ProjectOnPlane(eye.forward, Vector3.up).normalized;
        var right = Vector3.Cross(Vector3.up, forward);
        var target = eye.position + forward * 2.0f + right * .7f;
        target.y = eye.position.y - .25f;
        var renderers = rackModel.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) { rackModel.transform.position = target; return; }
        var bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        rackModel.transform.position += target - bounds.center;
    }

    private void EnableTracking(bool enabled)
    {
        if (!mruk || mruk.SceneSettings == null) return;
        var config = mruk.SceneSettings.TrackerConfiguration;
        config.QRCodeTrackingEnabled = enabled;
        mruk.SceneSettings.TrackerConfiguration = config;
    }

    private void SetStatus(string message) { if (statusText) statusText.text = message; }
    private void SetButtons(bool rackVisible)
    {
        scanView.SetRackVisible(rackVisible);
        if (scanAgainButton)
            ((RectTransform)scanAgainButton.transform).anchoredPosition =
                retryButtonPosition + (rackVisible ? Vector2.zero : new Vector2(0f, -64f));
        if (repositionButton) repositionButton.gameObject.SetActive(rackVisible);
        if (submitButton) submitButton.gameObject.SetActive(!rackVisible);
        if (manualCode) manualCode.gameObject.SetActive(!rackVisible);
        if (overlayButton) overlayButton.gameObject.SetActive(rackVisible && hasQrPose && !overlayAligned);
        if (calibrationControls) calibrationControls.SetActive(rackVisible && overlayAligned);
    }
}
