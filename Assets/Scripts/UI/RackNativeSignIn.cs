using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Networking;
using UnityEngine.UI;

public sealed class RackNativeSignIn : MonoBehaviour
{
    [SerializeField] private RackQrStartup rackQr;
    [SerializeField] private GameObject signInGate;
    [SerializeField] private TMP_InputField identifierInput;
    [SerializeField] private TMP_InputField passwordInput;
    [SerializeField] private TMP_Text statusText;
    [SerializeField] private Button signInButton;
    [SerializeField] private Button signOutButton;

    private string accessToken;
    private string refreshToken;
    private DateTimeOffset refreshAtUtc;
    private bool busy;
    private TMP_Text sessionButtonLabel;

    private void Awake()
    {
        if (signInGate)
        {
            ArPanelTheme.SurfaceStyle(signInGate.GetComponent<Image>(), ArPanelTheme.Card);
            ArPanelTheme.TextStyle(signInGate.transform, "Title", ArPanelTheme.Foreground, true);
            ArPanelTheme.TextStyle(signInGate.transform, "Caption", ArPanelTheme.Cyan);
            ArPanelTheme.TextStyle(signInGate.transform, "AuthStatus", ArPanelTheme.Muted);
        }
        ArPanelTheme.InputStyle(identifierInput);
        ArPanelTheme.InputStyle(passwordInput);
        ArPanelTheme.ButtonStyle(signInButton, ArPanelTheme.Cyan);
        ArPanelTheme.ButtonStyle(signOutButton);
        if (signInButton) signInButton.onClick.AddListener(SignIn);
        if (signOutButton)
        {
            sessionButtonLabel = signOutButton.GetComponentInChildren<TMP_Text>(true);
            signOutButton.onClick.AddListener(SessionButtonPressed);
            if (signInGate)
            {
                var back = Instantiate(signOutButton, signInGate.transform);
                back.name = "BackButton";
                back.onClick = new Button.ButtonClickedEvent();
                back.onClick.AddListener(() => { if (!busy) CloseGate(); });
                var label = back.GetComponentInChildren<TMP_Text>(true);
                if (label) label.text = "BACK";
                back.gameObject.SetActive(true);
            }
        }
        if (signInGate) signInGate.SetActive(false);
        SetRackScanned(false);
    }

    public void SetRackScanned(bool scanned)
    {
        bool signedIn = !string.IsNullOrEmpty(accessToken);
        if (sessionButtonLabel) sessionButtonLabel.text = signedIn ? "SIGN OUT" : "SIGN IN";
        if (signOutButton) signOutButton.gameObject.SetActive(scanned || signedIn);
    }

    public void RequestSignIn()
    {
        if (busy || !string.IsNullOrEmpty(accessToken) || !signInGate) return;
        if (passwordInput) passwordInput.text = "";
        SetStatus("SIGN IN TO VERIFY THE RACK AND OPEN LIVE DETAILS");
        signInGate.SetActive(true);
    }

    private void SessionButtonPressed()
    {
        if (string.IsNullOrEmpty(accessToken)) RequestSignIn();
        else SignOut();
    }

    private void Update()
    {
        if (!busy && !string.IsNullOrEmpty(refreshToken) && DateTimeOffset.UtcNow >= refreshAtUtc)
            StartCoroutine(Refresh());
    }

    private void SignIn()
    {
        if (busy || !rackQr) return;
        var identifier = identifierInput ? identifierInput.text.Trim() : "";
        var password = passwordInput ? passwordInput.text : "";
        if (string.IsNullOrEmpty(identifier) || string.IsNullOrEmpty(password))
        {
            SetStatus("Enter your username and password.");
            return;
        }
        if (!TryGetCoreUrl("/api/v1/auth/login", out var url)) return;
        ReleaseTextInput();
        if (passwordInput) passwordInput.text = "";
        StartCoroutine(Login(url, identifier, password));
    }

    private IEnumerator Login(string url, string identifier, string password)
    {
        busy = true;
        SetStatus("SIGNING IN...");
        using (var request = JsonPost(url, new JObject { ["identifier"] = identifier, ["password"] = password }))
        {
            yield return request.SendWebRequest();
            if (request.result != UnityWebRequest.Result.Success)
            {
                SetStatus(request.responseCode == 429 ? "Too many attempts. Wait and try again." :
                    request.responseCode == 401 ? "Sign-in failed. Check your credentials." :
                    "Sign-in unavailable. Check the Core URL and network.");
            }
            else if (!TryReadTokenSet(request.downloadHandler.text, DateTimeOffset.UtcNow,
                out var newAccess, out var newRefresh, out var expiresIn, out var mustChangePassword))
            {
                SetStatus("Core returned an invalid sign-in response.");
            }
            else if (mustChangePassword)
            {
                SetStatus("Change your password in the operator web app, then sign in again.");
                StartCoroutine(RevokeSession(newAccess));
            }
            else
            {
                AcceptTokens(newAccess, newRefresh, expiresIn);
            }
        }
        busy = false;
    }

    private IEnumerator Refresh()
    {
        if (!TryGetCoreUrl("/api/v1/auth/refresh", out var url))
        {
            ClearSession("Core URL unavailable. Sign in again.");
            yield break;
        }
        busy = true;
        using (var request = JsonPost(url, new JObject { ["refresh_token"] = refreshToken }))
        {
            yield return request.SendWebRequest();
            // A lost refresh response may have rotated the token; never retry the old token.
            if (request.result != UnityWebRequest.Result.Success ||
                !TryReadTokenSet(request.downloadHandler.text, DateTimeOffset.UtcNow,
                    out var newAccess, out var newRefresh, out var expiresIn, out var mustChangePassword) ||
                mustChangePassword)
                ClearSession("Session ended. Sign in again.");
            else
                AcceptTokens(newAccess, newRefresh, expiresIn);
        }
        busy = false;
    }

    private void SignOut()
    {
        if (busy) return;
        var previousToken = accessToken;
        ClearSession("SIGNED OUT");
        if (!string.IsNullOrEmpty(previousToken)) StartCoroutine(RevokeSession(previousToken));
    }

    private IEnumerator RevokeSession(string token)
    {
        if (!TryGetCoreUrl("/api/v1/auth/logout", out var url)) yield break;
        using (var request = JsonPost(url, null))
        {
            request.SetRequestHeader("Authorization", "Bearer " + token);
            yield return request.SendWebRequest();
        }
    }

    private void AcceptTokens(string newAccess, string newRefresh, int expiresIn)
    {
        bool sameSession = !string.IsNullOrEmpty(refreshToken);
        accessToken = newAccess;
        refreshToken = newRefresh;
        refreshAtUtc = DateTimeOffset.UtcNow.AddSeconds(Math.Max(1, expiresIn - 60));
        CloseGate();
        SetRackScanned(true);
        if (sameSession) rackQr.RefreshAccessToken(accessToken);
        else rackQr.SetAccessToken(accessToken);
    }

    private void ClearSession(string status)
    {
        accessToken = refreshToken = null;
        if (rackQr) rackQr.SetAccessToken(null);
        CloseGate();
        SetRackScanned(rackQr && rackQr.HasScannedRack);
        SetStatus(status);
    }

    private void SetStatus(string status)
    {
        if (statusText) statusText.text = status;
    }

    private void ReleaseTextInput()
    {
        if (identifierInput) identifierInput.DeactivateInputField();
        if (passwordInput) passwordInput.DeactivateInputField();
        var events = EventSystem.current;
        if (events && events.currentSelectedGameObject && signInGate &&
            events.currentSelectedGameObject.transform.IsChildOf(signInGate.transform))
            events.SetSelectedGameObject(null);
    }

    private void CloseGate()
    {
        ReleaseTextInput();
        if (passwordInput) passwordInput.text = "";
        if (signInGate) signInGate.SetActive(false);
    }

    private bool TryGetCoreUrl(string path, out string url)
    {
        url = null;
        if (!rackQr || !RackQrStartup.IsCoreOrigin(rackQr.AssetApiBaseUrl))
        {
            SetStatus("Set the HTTPS Core API origin in RackQRStartup.");
            return false;
        }
        url = rackQr.AssetApiBaseUrl.TrimEnd('/') + path;
        return true;
    }

    private static UnityWebRequest JsonPost(string url, JObject body)
    {
        var request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST)
        {
            downloadHandler = new DownloadHandlerBuffer(),
            uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body?.ToString(Newtonsoft.Json.Formatting.None) ?? "")),
            timeout = 10
        };
        request.SetRequestHeader("Accept", "application/json");
        request.SetRequestHeader("Content-Type", "application/json");
        return request;
    }

    public static bool TryReadTokenSet(string json, DateTimeOffset now, out string access,
        out string refresh, out int expiresIn, out bool mustChangePassword)
    {
        access = refresh = null;
        expiresIn = 0;
        mustChangePassword = false;
        try
        {
            using var text = new StringReader(json);
            using var reader = new JsonTextReader(text) { DateParseHandling = DateParseHandling.None };
            var data = JObject.Load(reader)["data"];
            access = data?["access_token"]?.Value<string>();
            refresh = data?["refresh_token"]?.Value<string>();
            expiresIn = data?["expires_in"]?.Value<int>() ?? 0;
            var change = data?["must_change_password"];
            return !string.IsNullOrWhiteSpace(access) && !string.IsNullOrWhiteSpace(refresh) &&
                data?["token_type"]?.Value<string>() == "Bearer" && expiresIn > 0 &&
                change?.Type == JTokenType.Boolean &&
                bool.TryParse(change.ToString(), out mustChangePassword) &&
                DateTimeOffset.TryParse(data["refresh_expires_at"]?.Value<string>(),
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out var absoluteExpiry) &&
                absoluteExpiry > now;
        }
        catch (Exception) { return false; }
    }
}
