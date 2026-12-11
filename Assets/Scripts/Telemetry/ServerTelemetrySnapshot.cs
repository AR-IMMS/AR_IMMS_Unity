using System;
using System.Collections.Generic;

public readonly struct ServerTelemetryPoint
{
    public readonly DateTime TimestampUtc;
    public readonly float CpuPercent;
    public readonly float MemoryPercent;
    public readonly float TemperatureCelsius;

    public ServerTelemetryPoint(DateTime timestampUtc, float cpuPercent, float memoryPercent, float temperatureCelsius)
    {
        TimestampUtc = timestampUtc;
        CpuPercent = cpuPercent;
        MemoryPercent = memoryPercent;
        TemperatureCelsius = temperatureCelsius;
    }
}

public sealed class ServerTelemetrySnapshot
{
    public string NodeId { get; }
    public string Hostname { get; }
    public float CpuPercent { get; }
    public float MemoryPercent { get; }
    public float TemperatureCelsius { get; }
    public string Status { get; }
    public DateTime TimestampUtc { get; }
    public IReadOnlyList<ServerTelemetryPoint> History { get; }

    public ServerTelemetrySnapshot(string nodeId, string hostname, float cpuPercent,
        float memoryPercent, float temperatureCelsius, string status, DateTime timestampUtc,
        IReadOnlyList<ServerTelemetryPoint> history = null)
    {
        NodeId = nodeId;
        Hostname = hostname;
        CpuPercent = cpuPercent;
        MemoryPercent = memoryPercent;
        TemperatureCelsius = temperatureCelsius;
        Status = status;
        TimestampUtc = timestampUtc;
        History = history ?? Array.Empty<ServerTelemetryPoint>();
    }
}
