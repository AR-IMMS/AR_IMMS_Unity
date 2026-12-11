using UnityEngine;

/// <summary>A visible mock cable route between one server and one numbered rack port.</summary>
[RequireComponent(typeof(LineRenderer))]
public sealed class ConnectionRoute : MonoBehaviour
{
    [SerializeField] private Transform rack;
    [SerializeField] private Transform source;
    [SerializeField] private Transform destination;
    [SerializeField] private Transform guideSource;
    [SerializeField] private Renderer sourceMarker;
    [SerializeField] private Renderer guideSourceMarker;
    [SerializeField] private Renderer destinationMarker;
    [SerializeField] private LineRenderer guide;
    [SerializeField] private bool networkRoute;
    [SerializeField] private int lane;
    [SerializeField] private Color idleColor = new(.12f, .23f, .29f, .55f);
    [SerializeField] private Color selectedColor = new(.05f, .8f, 1f, 1f);

    private readonly Vector3[] networkPoints = new Vector3[6];
    private readonly Vector3[] powerPoints = new Vector3[6];
    private readonly Vector3[] guideNetworkPoints = new Vector3[6];
    private readonly Vector3[] guidePowerPoints = new Vector3[5];
    private LineRenderer cable;
    private bool selected;

    public void Configure(Transform rackRoot, Transform from, Transform to,
        Renderer fromMarker, Renderer toMarker, Transform frontSource,
        Renderer frontMarker, LineRenderer frontGuide, bool isNetwork, int routeLane,
        Color restingColor, Color highlightColor)
    {
        rack = rackRoot;
        source = from;
        destination = to;
        guideSource = frontSource;
        sourceMarker = fromMarker;
        guideSourceMarker = frontMarker;
        destinationMarker = toMarker;
        guide = frontGuide;
        networkRoute = isNetwork;
        lane = routeLane;
        idleColor = restingColor;
        selectedColor = highlightColor;
        cable = GetComponent<LineRenderer>();
        cable.useWorldSpace = true;
        Draw();
        SetHighlighted(false);
    }

    private void Awake()
    {
        cable = GetComponent<LineRenderer>();
        ApplyAppearance();
    }

    private void LateUpdate() => Draw();

    public void SetHighlighted(bool value)
    {
        selected = value;
        ApplyAppearance();
    }

    private void ApplyAppearance()
    {
        if (!cable) cable = GetComponent<LineRenderer>();
        if (cable)
        {
            var color = selected ? selectedColor : idleColor;
            cable.startColor = color;
            cable.endColor = color;
            cable.startWidth = selected ? .016f : .006f;
            cable.endWidth = selected ? .016f : .006f;
        }
        if (sourceMarker) sourceMarker.enabled = selected;
        if (guideSourceMarker) guideSourceMarker.enabled = selected;
        if (destinationMarker) destinationMarker.enabled = selected;
        if (guide)
        {
            guide.enabled = selected;
            guide.startColor = selectedColor;
            guide.endColor = selectedColor;
            guide.startWidth = .014f;
            guide.endWidth = .014f;
        }
    }

    private void Draw()
    {
        if (!rack || !source || !destination) return;
        if (!cable) cable = GetComponent<LineRenderer>();
        if (!cable) return;

        var start = rack.InverseTransformPoint(source.position);
        var end = rack.InverseTransformPoint(destination.position);
        if (networkRoute)
        {
            // A separate right-hand vertical cable lane keeps all eight routes readable.
            float channelX = -.20f + lane * .004f;
            float channelZ = .79f - lane * .009f;
            networkPoints[0] = source.position;
            networkPoints[1] = rack.TransformPoint(new Vector3(channelX, start.y, start.z));
            networkPoints[2] = rack.TransformPoint(new Vector3(channelX, start.y, channelZ));
            networkPoints[3] = rack.TransformPoint(new Vector3(channelX, end.y, channelZ));
            networkPoints[4] = rack.TransformPoint(new Vector3(end.x, end.y, channelZ));
            networkPoints[5] = destination.position;
            cable.positionCount = networkPoints.Length;
            cable.SetPositions(networkPoints);
        }
        else
        {
            // Power runs toward the assigned A or B PDU, then follows that strip.
            float channelZ = .72f - lane * .008f;
            float sideX = end.x < -.7f ? -1.32f : -.18f;
            powerPoints[0] = source.position;
            powerPoints[1] = rack.TransformPoint(new Vector3(sideX, start.y, start.z));
            powerPoints[2] = rack.TransformPoint(new Vector3(sideX, start.y, channelZ));
            powerPoints[3] = rack.TransformPoint(new Vector3(sideX, end.y, channelZ));
            powerPoints[4] = rack.TransformPoint(new Vector3(end.x, end.y, channelZ));
            powerPoints[5] = destination.position;
            cable.positionCount = powerPoints.Length;
            cable.SetPositions(powerPoints);
        }

        if (!guide || !guideSource) return;
        var front = rack.InverseTransformPoint(guideSource.position);
        if (networkRoute)
        {
            float x = -.25f + lane * .006f;
            float z = .69f - lane * .008f;
            guideNetworkPoints[0] = guideSource.position;
            guideNetworkPoints[1] = rack.TransformPoint(new Vector3(front.x, front.y, z));
            guideNetworkPoints[2] = rack.TransformPoint(new Vector3(x, front.y, z));
            guideNetworkPoints[3] = rack.TransformPoint(new Vector3(x, end.y, z));
            guideNetworkPoints[4] = rack.TransformPoint(new Vector3(end.x, end.y, z));
            guideNetworkPoints[5] = destination.position;
            guide.positionCount = guideNetworkPoints.Length;
            guide.SetPositions(guideNetworkPoints);
        }
        else
        {
            float z = .66f - lane * .008f;
            guidePowerPoints[0] = guideSource.position;
            guidePowerPoints[1] = rack.TransformPoint(new Vector3(front.x, front.y, z));
            guidePowerPoints[2] = rack.TransformPoint(new Vector3(end.x, front.y, z));
            guidePowerPoints[3] = rack.TransformPoint(new Vector3(end.x, end.y, z));
            guidePowerPoints[4] = destination.position;
            guide.positionCount = guidePowerPoints.Length;
            guide.SetPositions(guidePowerPoints);
        }
    }
}
