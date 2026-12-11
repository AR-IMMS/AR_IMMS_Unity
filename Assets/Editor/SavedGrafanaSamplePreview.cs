using UnityEditor;
using UnityEngine;

public static class SavedGrafanaSamplePreview
{
    [MenuItem("Tools/DatacenterXR/Preview Saved Grafana Charts")]
    private static void Open()
    {
        if (!EditorApplication.isPlaying)
        {
            Debug.LogWarning("Press Play in MRLab, then run Preview Saved Grafana Charts.");
            return;
        }
        var startup = Object.FindAnyObjectByType<RackQrStartup>(FindObjectsInactive.Include);
        var manager = Object.FindAnyObjectByType<ServerDashboardWindowManager>(FindObjectsInactive.Include);
        if (!startup || !manager)
        {
            Debug.LogError("MRLab scanner or dashboard manager is missing.");
            return;
        }
        startup.ShowSavedSampleInEditor();
        foreach (var node in Object.FindObjectsByType<ServerNode>(FindObjectsInactive.Include))
        {
            if (node.NodeId != "node-01") continue;
            manager.OpenWindow(node);
            Debug.Log("Saved Grafana sample preview: node-01. Select another rack node to compare charts.");
            return;
        }
        Debug.LogError("node-01 is missing from MRLab.");
    }
}
