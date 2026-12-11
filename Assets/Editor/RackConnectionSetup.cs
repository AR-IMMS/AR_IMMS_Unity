using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class RackConnectionSetup
{
    private const string Work = "D:/Fall 2026/DatacenterXR/.codex_tmp/rack_work_20261111";
    private const string Flag = Work + "/connections_setup.flag";
    private const string Report = Work + "/connections_setup_result.txt";
    private const string Materials = "Assets/Materials/Datacenter/RackImported";

    static RackConnectionSetup() { EditorApplication.delayCall += ApplyIfRequested; }

    private static void ApplyIfRequested()
    {
        if (!File.Exists(Flag)) return;
        File.Delete(Flag);
        var report = new StringBuilder();
        try
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/MRLab.unity" || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException($"Expected clean MRLab edit scene; scene={scene.path}, dirty={scene.isDirty}, playing={EditorApplication.isPlayingOrWillChangePlaymode}");

            var rack = GameObject.Find("Rack_01")?.transform;
            var servers = rack?.Find("Servers");
            var network = rack?.Find("NetworkSystem");
            var power = rack?.Find("PowerSystem");
            var panel = network?.Find("FrontNetworkPanel");
            if (!rack || !servers || !network || !power || !panel || servers.childCount != 8)
                throw new InvalidOperationException("Expected eight servers, switch panel, and both PDUs in Rack_01.");

            var metal = Mat("RackDetail_Face");
            var recess = Mat("RackDetail_Recess");
            var blue = Mat("RackDetail_Blue");
            var amber = Mat("RackDetail_AmberLED");
            var red = EnsureMaterial("RackDetail_RedLED", new Color(.9f, .07f, .12f), new Color(.35f, .01f, .02f));
            var cableMaterial = EnsureCableMaterial();

            // The detached 1U model has eight decorative rings but no node mapping.
            // Remove it so every visible power outlet belongs to PDU A or PDU B.
            var unrelatedPdu = power.Find("PDU_1U_Rear");
            if (unrelatedPdu) UnityEngine.Object.DestroyImmediate(unrelatedPdu.gameObject);
            report.AppendLine("Removed unmapped PDU_1U_Rear circular-socket placeholder.");

            var previousPorts = panel.Find("NumberedNetworkPorts");
            if (previousPorts) UnityEngine.Object.DestroyImmediate(previousPorts.gameObject);
            var numberedPorts = new GameObject("NumberedNetworkPorts").transform;
            numberedPorts.SetParent(panel, false);
            var portAnchors = new Transform[8];
            var portMarkers = new Renderer[8];
            for (int i = 0; i < 8; i++)
            {
                // The panel faces rack -Z, so increasing local X reads left to right.
                var anchor = new GameObject($"Gi1_0_{i + 1:00}").transform;
                anchor.SetParent(numberedPorts, false);
                anchor.localPosition = new Vector3(.379f - i * .069f, .022f, .092f);
                portAnchors[i] = anchor;
                portMarkers[i] = Box(anchor, "SelectedPortFrame", new Vector3(0, 0, -.012f),
                    new Vector3(.060f, .041f, .007f), blue, false);
                var portLabel = Text(anchor, $"{i + 1:00}", new Vector3(0, .039f, .008f), .0035f, Color.white);
                portLabel.localRotation = Quaternion.Euler(0, 180, 0);
            }
            report.AppendLine("FrontNetworkPanel: Gi1/0/01 through Gi1/0/08 anchored and numbered.");

            var outletMarkers = new System.Collections.Generic.Dictionary<string, Renderer>();
            var outlets = new System.Collections.Generic.Dictionary<string, Transform>();
            foreach (var feed in new[] { "A", "B" })
            {
                var pdu = power.Find($"PDU_{feed}_UPS_{feed}");
                if (!pdu) throw new InvalidOperationException($"Missing PDU {feed}.");
                for (int i = 1; i <= 4; i++)
                {
                    string id = $"{feed}{i:00}";
                    var outlet = pdu.Find($"Outlet_{id}");
                    if (!outlet) throw new InvalidOperationException($"Missing outlet {id}.");
                    var existing = outlet.GetComponent<Renderer>();
                    if (existing) existing.enabled = false;
                    var old = outlet.Find("IEC_C13_Socket");
                    if (old) UnityEngine.Object.DestroyImmediate(old.gameObject);
                    var socket = new GameObject("IEC_C13_Socket").transform;
                    socket.SetParent(outlet, false);
                    Box(socket, "MetalSurround", new Vector3(0, 0, -.17f), new Vector3(1.50f, .82f, .42f), metal, true);
                    Box(socket, "BlackRecess", new Vector3(0, 0, -.43f), new Vector3(1.26f, .67f, .12f), recess, true);
                    Box(socket, "GroundSlot", new Vector3(0, .15f, -.51f), new Vector3(.14f, .16f, .04f), metal, true);
                    Box(socket, "LiveSlot", new Vector3(-.29f, -.13f, -.51f), new Vector3(.14f, .16f, .04f), metal, true);
                    Box(socket, "NeutralSlot", new Vector3(.29f, -.13f, -.51f), new Vector3(.14f, .16f, .04f), metal, true);
                    outletMarkers[id] = Box(socket, "SelectedOutletFrame", new Vector3(0, 0, -.35f),
                        new Vector3(1.78f, 1.03f, .10f), feed == "A" ? amber : red, false);
                    outlets[id] = outlet;
                }
            }
            report.AppendLine("PDU A and B: eight IEC C13-style socket visuals, retaining original numbered outlet transforms.");

            var oldLabels = power.Find("OutletLabels");
            if (oldLabels) UnityEngine.Object.DestroyImmediate(oldLabels.gameObject);
            var labels = new GameObject("OutletLabels").transform;
            labels.SetParent(power, false);
            foreach (var id in outlets.Keys.OrderBy(x => x))
            {
                var pos = rack.InverseTransformPoint(outlets[id].position);
                float labelX = id[0] == 'A' ? -1.405f : -.122f;
                Text(labels, id, new Vector3(labelX, pos.y, .955f), .008f, Color.white);
            }

            var routes = new System.Collections.Generic.List<ConnectionRoute>();
            for (int i = 1; i <= 8; i++)
            {
                var node = servers.Find($"Server_{i:00}");
                var data = node?.GetComponent<ServerNode>();
                if (!data) throw new InvalidOperationException($"Server_{i:00} has no ServerNode component.");
                var expectedPort = $"Gi1/0/{i:00}";
                var expectedFeed = i % 2 == 1 ? "A" : "B";
                var expectedOutlet = $"{expectedFeed}{(i + 1) / 2:00}";
                if (data.NetworkPort != expectedPort || data.PowerOutlet != expectedOutlet || data.PowerSource != $"PDU-{expectedFeed}")
                    throw new InvalidOperationException($"Server_{i:00} data mapping differs from the expected port/outlet layout: {data.NetworkPort}, {data.PowerSource}, {data.PowerOutlet}");

                var oldAnchors = node.Find("ConnectionAnchors");
                if (oldAnchors) UnityEngine.Object.DestroyImmediate(oldAnchors.gameObject);
                var anchors = new GameObject("ConnectionAnchors").transform;
                anchors.SetParent(node, false);
                var networkAnchor = new GameObject("Rear_NIC_RJ45").transform;
                networkAnchor.SetParent(anchors, false);
                networkAnchor.localPosition = new Vector3(-.25f, .23f, -.52f);
                var nicMarker = Box(networkAnchor, "SelectedNIC", new Vector3(0, 0, .015f),
                    new Vector3(.105f, .48f, .05f), blue, false);
                Box(networkAnchor, "NIC_Frame", Vector3.zero, new Vector3(.085f, .40f, .055f), metal, true);
                Box(networkAnchor, "NIC_Recess", new Vector3(0, 0, -.033f),
                    new Vector3(.068f, .30f, .012f), recess, true);
                var powerAnchor = new GameObject("Rear_PSU_C14").transform;
                powerAnchor.SetParent(anchors, false);
                powerAnchor.localPosition = new Vector3(expectedFeed == "A" ? .36f : -.36f, -.20f, -.52f);
                var psuMarker = Box(powerAnchor, "SelectedPSU", new Vector3(0, 0, .015f),
                    new Vector3(.125f, .53f, .05f), expectedFeed == "A" ? amber : red, false);
                Box(powerAnchor, "PSU_Housing", Vector3.zero,
                    new Vector3(.105f, .44f, .06f), metal, true);
                Box(powerAnchor, "PSU_Recess", new Vector3(0, 0, -.034f),
                    new Vector3(.085f, .33f, .012f), recess, true);
                Box(powerAnchor, "PSU_Pin_1", new Vector3(0, .10f, -.043f),
                    new Vector3(.014f, .07f, .008f), metal, true);
                Box(powerAnchor, "PSU_Pin_2", new Vector3(-.025f, -.08f, -.043f),
                    new Vector3(.014f, .07f, .008f), metal, true);
                Box(powerAnchor, "PSU_Pin_3", new Vector3(.025f, -.08f, -.043f),
                    new Vector3(.014f, .07f, .008f), metal, true);
                var networkGuide = new GameObject("FrontNetworkGuide").transform;
                networkGuide.SetParent(anchors, false);
                networkGuide.localPosition = new Vector3(-.48f, .30f, .59f);
                var networkGuideMarker = Box(networkGuide, "SelectedNetworkGuide", Vector3.zero,
                    new Vector3(.035f, .23f, .035f), blue, false);
                var powerGuide = new GameObject("FrontPowerGuide").transform;
                powerGuide.SetParent(anchors, false);
                powerGuide.localPosition = new Vector3(expectedFeed == "A" ? .48f : -.48f, -.30f, .59f);
                var powerGuideMarker = Box(powerGuide, "SelectedPowerGuide", Vector3.zero,
                    new Vector3(.035f, .23f, .035f), expectedFeed == "A" ? amber : red, false);

                var serialized = new SerializedObject(data);
                var networkVisual = serialized.FindProperty("networkConnectionVisual").objectReferenceValue as GameObject;
                var powerVisual = serialized.FindProperty("powerConnectionVisual").objectReferenceValue as GameObject;
                if (!networkVisual || !powerVisual)
                    throw new InvalidOperationException($"Server_{i:00} is missing its existing connection visual references.");
                var netRoute = ConfigureRoute(networkVisual, rack, networkAnchor, portAnchors[i - 1],
                    nicMarker, portMarkers[i - 1], networkGuide, networkGuideMarker, true, i - 1, cableMaterial,
                    new Color(.08f, .24f, .29f, .5f), new Color(.02f, .78f, 1f, 1f));
                var pwrRoute = ConfigureRoute(powerVisual, rack, powerAnchor, outlets[expectedOutlet],
                    psuMarker, outletMarkers[expectedOutlet], powerGuide, powerGuideMarker, false, i - 1, cableMaterial,
                    expectedFeed == "A" ? new Color(.31f, .21f, .07f, .5f) : new Color(.28f, .07f, .09f, .5f),
                    expectedFeed == "A" ? new Color(1f, .65f, .08f, 1f) : new Color(1f, .19f, .25f, 1f));
                routes.Add(netRoute);
                routes.Add(pwrRoute);
                report.AppendLine($"Server_{i:00}: {expectedPort} on ToR-SW-01; {expectedOutlet} on PDU-{expectedFeed} / UPS-{expectedFeed}");
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save MRLab.unity.");
            report.AppendLine($"SAVED Assets/Scenes/MRLab.unity; routes={routes.Count}; compiling={EditorApplication.isCompiling}");
            Capture(rack, "connections_idle.png");
            routes[4].SetHighlighted(true); // Server_03 network route
            Capture(rack, "connection_network_selected.png");
            routes[4].SetHighlighted(false);
            routes[5].SetHighlighted(true); // Server_03 power route
            Capture(rack, "connection_power_selected.png");
            routes[5].SetHighlighted(false);
            CapturePduDetail(rack);
            File.WriteAllText(Report, report.ToString());
            Debug.Log("RACK_CONNECTION_SETUP_COMPLETE " + Report);
        }
        catch (Exception e)
        {
            report.AppendLine("FAILED " + e);
            File.WriteAllText(Report, report.ToString());
            Debug.LogException(e);
        }
    }

    private static Material Mat(string name)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>($"{Materials}/{name}.mat");
        if (!mat) throw new FileNotFoundException("Rack material missing", name);
        return mat;
    }

    private static Material EnsureMaterial(string name, Color color, Color emission)
    {
        var path = $"{Materials}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!mat)
        {
            mat = new Material(Shader.Find("Standard")) { name = name };
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.color = color;
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", emission);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material EnsureCableMaterial()
    {
        var path = $"{Materials}/RackCableTrace.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!mat)
        {
            mat = new Material(Shader.Find("Sprites/Default")) { name = "RackCableTrace" };
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.color = Color.white;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Renderer Box(Transform parent, string name, Vector3 localPosition, Vector3 localScale, Material mat, bool enabled)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localScale = localScale;
        var renderer = go.GetComponent<Renderer>();
        renderer.sharedMaterial = mat;
        renderer.enabled = enabled;
        return renderer;
    }

    private static Transform Text(Transform parent, string value, Vector3 localPosition, float size, Color color)
    {
        var go = new GameObject("Label_" + value);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        var text = go.AddComponent<TextMesh>();
        text.text = value;
        text.fontSize = 64;
        text.characterSize = size;
        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;
        text.color = color;
        return go.transform;
    }

    private static ConnectionRoute ConfigureRoute(GameObject visual, Transform rack, Transform source, Transform target,
        Renderer sourceMarker, Renderer targetMarker, Transform guideSource, Renderer guideMarker,
        bool network, int lane, Material material, Color idle, Color selected)
    {
        visual.SetActive(true);
        var line = visual.GetComponent<LineRenderer>();
        if (!line) throw new InvalidOperationException("Existing connection visual has no LineRenderer: " + visual.name);
        line.sharedMaterial = material;
        line.numCornerVertices = 4;
        line.numCapVertices = 4;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        var oldGuide = visual.transform.Find("SelectedARTrace");
        if (oldGuide) UnityEngine.Object.DestroyImmediate(oldGuide.gameObject);
        var guideObject = new GameObject("SelectedARTrace");
        guideObject.transform.SetParent(visual.transform, false);
        var guide = guideObject.AddComponent<LineRenderer>();
        guide.sharedMaterial = material;
        guide.useWorldSpace = true;
        guide.numCornerVertices = 4;
        guide.numCapVertices = 4;
        guide.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        guide.receiveShadows = false;
        var route = visual.GetComponent<ConnectionRoute>();
        if (!route) route = visual.AddComponent<ConnectionRoute>();
        route.Configure(rack, source, target, sourceMarker, targetMarker,
            guideSource, guideMarker, guide, network, lane, idle, selected);
        return route;
    }

    private static void Capture(Transform rack, string filename)
    {
        var go = new GameObject("TemporaryRackConnectionCamera", typeof(Camera));
        var camera = go.GetComponent<Camera>();
        camera.transform.position = rack.TransformPoint(new Vector3(-.764f, 1.2f, -2.6f));
        camera.transform.LookAt(rack.TransformPoint(new Vector3(-.764f, 1.15f, 1.45f)));
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.16f, .2f, .25f);
        camera.fieldOfView = 46f;
        camera.nearClipPlane = .03f;
        camera.farClipPlane = 100f;
        var target = new RenderTexture(1200, 1200, 24);
        var previous = RenderTexture.active;
        camera.targetTexture = target;
        camera.Render();
        RenderTexture.active = target;
        var image = new Texture2D(1200, 1200, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, 1200, 1200), 0, 0);
        image.Apply();
        File.WriteAllBytes(Work + "/" + filename, image.EncodeToPNG());
        RenderTexture.active = previous;
        camera.targetTexture = null;
        UnityEngine.Object.DestroyImmediate(image);
        UnityEngine.Object.DestroyImmediate(target);
        UnityEngine.Object.DestroyImmediate(go);
    }

    private static void CapturePduDetail(Transform rack)
    {
        var go = new GameObject("TemporaryPDUDetailCamera", typeof(Camera));
        var camera = go.GetComponent<Camera>();
        camera.transform.position = rack.TransformPoint(new Vector3(-1.19f, .92f, -.65f));
        camera.transform.LookAt(rack.TransformPoint(new Vector3(-1.295f, .92f, 1.04f)));
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.16f, .2f, .25f);
        camera.fieldOfView = 34f;
        camera.nearClipPlane = .03f;
        camera.farClipPlane = 100f;
        var target = new RenderTexture(1200, 900, 24);
        var previous = RenderTexture.active;
        camera.targetTexture = target;
        camera.Render();
        RenderTexture.active = target;
        var image = new Texture2D(1200, 900, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, 1200, 900), 0, 0);
        image.Apply();
        File.WriteAllBytes(Work + "/pdu_outlet_detail.png", image.EncodeToPNG());
        RenderTexture.active = previous;
        camera.targetTexture = null;
        UnityEngine.Object.DestroyImmediate(image);
        UnityEngine.Object.DestroyImmediate(target);
        UnityEngine.Object.DestroyImmediate(go);
    }
}
