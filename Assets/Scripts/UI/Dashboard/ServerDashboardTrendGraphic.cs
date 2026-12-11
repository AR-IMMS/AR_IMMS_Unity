using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed class ServerDashboardTrendGraphic : Graphic
{
    private static readonly Color[] Traces =
    {
        ArPanelTheme.Cyan,
        ArPanelTheme.Green,
        ArPanelTheme.Amber
    };

    private IReadOnlyList<ServerTelemetryPoint> samples = Array.Empty<ServerTelemetryPoint>();
    private bool stale;

    public void SetSamples(IReadOnlyList<ServerTelemetryPoint> points, bool isStale)
    {
        samples = points ?? Array.Empty<ServerTelemetryPoint>();
        stale = isStale;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        var rect = rectTransform.rect;
        float width = (rect.width - 68f) / 3f;
        float bottom = rect.yMin + 29f;
        float top = rect.yMax - 44f;
        if (width <= 0f || top <= bottom) return;

        for (int metric = 0; metric < 3; metric++)
        {
            float left = rect.xMin + 18f + metric * (width + 16f);
            for (int line = 0; line <= 2; line++)
            {
                float y = Mathf.Lerp(bottom, top, line / 2f);
                AddLine(mesh, new Vector2(left, y), new Vector2(left + width, y), ArPanelTheme.Border, 1f);
            }

            var color = stale ? ArPanelTheme.Offline : Traces[metric];
            Vector2? previous = null;
            for (int index = 0; index < samples.Count; index++)
            {
                float value = metric switch
                {
                    0 => samples[index].CpuPercent,
                    1 => samples[index].MemoryPercent,
                    _ => samples[index].TemperatureCelsius
                };
                if (float.IsNaN(value) || float.IsInfinity(value))
                {
                    previous = null;
                    continue;
                }

                float x = left + width;
                if (samples.Count > 1)
                {
                    double span = (samples[samples.Count - 1].TimestampUtc - samples[0].TimestampUtc).TotalSeconds;
                    float fraction = span > 0
                        ? (float)((samples[index].TimestampUtc - samples[0].TimestampUtc).TotalSeconds / span)
                        : (float)index / (samples.Count - 1);
                    x = left + width * Mathf.Clamp01(fraction);
                }
                var point = new Vector2(x, Mathf.Lerp(bottom, top, Mathf.Clamp01(value / 100f)));
                if (previous.HasValue) AddLine(mesh, previous.Value, point, color, 2.5f);
                if (index == samples.Count - 1 || samples.Count == 1)
                    AddLine(mesh, point - Vector2.right * 2f, point + Vector2.right * 2f, color, 4f);
                previous = point;
            }
        }
    }

    private static void AddLine(VertexHelper mesh, Vector2 start, Vector2 end, Color color, float thickness)
    {
        var delta = end - start;
        if (delta.sqrMagnitude < .0001f) return;
        var normal = new Vector2(-delta.y, delta.x).normalized * (thickness * .5f);
        int first = mesh.currentVertCount;
        AddVertex(mesh, start - normal, color);
        AddVertex(mesh, start + normal, color);
        AddVertex(mesh, end + normal, color);
        AddVertex(mesh, end - normal, color);
        mesh.AddTriangle(first, first + 1, first + 2);
        mesh.AddTriangle(first, first + 2, first + 3);
    }

    private static void AddVertex(VertexHelper mesh, Vector2 position, Color color)
    {
        var vertex = UIVertex.simpleVert;
        vertex.position = position;
        vertex.color = color;
        mesh.AddVert(vertex);
    }

#if UNITY_EDITOR
    [ContextMenu("Validate Trend Geometry")]
    private void ValidateTrendGeometry()
    {
        var original = samples;
        samples = new[]
        {
            new ServerTelemetryPoint(DateTime.UtcNow.AddMinutes(-1), 20f, 30f, 40f),
            new ServerTelemetryPoint(DateTime.UtcNow, 70f, 60f, 50f)
        };
        using (var mesh = new VertexHelper())
        {
            OnPopulateMesh(mesh);
            Debug.Assert(mesh.currentVertCount > 36, "Two samples should draw three chart traces.", this);
        }
        samples = original;
        SetVerticesDirty();
    }
#endif
}
