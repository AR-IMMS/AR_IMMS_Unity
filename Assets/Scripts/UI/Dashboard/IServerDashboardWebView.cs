public interface IServerDashboardWebView
{
    bool IsAvailable { get; }
    string UnavailableReason { get; }
    bool TryOpen(string url, out string error);
}
