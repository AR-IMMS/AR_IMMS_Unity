using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class WorldSpacePanelResizeHandle : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [SerializeField] private RectTransform panel;
    [SerializeField, Range(.5f, 1f)] private float minimumScale = .75f;
    [SerializeField, Range(1f, 2f)] private float maximumScale = 1.5f;

    private Plane dragPlane;
    private Vector3 pointerStart;
    private Vector3 scaleStart;
    private Vector3 baseScale;
    private Vector3 fixedTopLeft;
    private bool dragging;

    public void Configure(RectTransform target)
    {
        panel = target;
        if (panel) baseScale = panel.localScale;
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        var eventCamera = eventData.pressEventCamera ? eventData.pressEventCamera : Camera.main;
        if (!panel || !eventCamera) return;

        dragPlane = new Plane(panel.forward, panel.position);
        var ray = eventCamera.ScreenPointToRay(eventData.position);
        if (!dragPlane.Raycast(ray, out var distance)) return;

        pointerStart = ray.GetPoint(distance);
        scaleStart = panel.localScale;
        if (baseScale.sqrMagnitude < .000001f) baseScale = scaleStart;
        fixedTopLeft = panel.TransformPoint(new Vector3(panel.rect.xMin, panel.rect.yMax));
        dragging = true;
    }

    public void OnDrag(PointerEventData eventData)
    {
        var eventCamera = eventData.pressEventCamera ? eventData.pressEventCamera : Camera.main;
        if (!dragging || !eventCamera || !panel) return;

        var ray = eventCamera.ScreenPointToRay(eventData.position);
        if (!dragPlane.Raycast(ray, out var distance)) return;

        var worldDelta = ray.GetPoint(distance) - pointerStart;
        float worldWidth = Mathf.Max(panel.rect.width * Mathf.Abs(panel.lossyScale.x), .00001f);
        float worldHeight = Mathf.Max(panel.rect.height * Mathf.Abs(panel.lossyScale.y), .00001f);
        float resizeDelta = (Vector3.Dot(worldDelta, panel.right) / worldWidth -
                             Vector3.Dot(worldDelta, panel.up) / worldHeight) * .5f;
        float startMultiplier = Mathf.Abs(scaleStart.x / baseScale.x);
        float multiplier = Mathf.Clamp(startMultiplier * (1f + resizeDelta), minimumScale, maximumScale);
        panel.localScale = baseScale * multiplier;
        panel.position += fixedTopLeft - panel.TransformPoint(new Vector3(panel.rect.xMin, panel.rect.yMax));
    }

    public void OnEndDrag(PointerEventData eventData) => dragging = false;

#if UNITY_EDITOR
    [ContextMenu("Validate Resize Setup")]
    private void ValidateResizeSetup()
    {
        Debug.Assert(panel, "The panel RectTransform is required.", this);
        Debug.Assert(minimumScale > 0f && maximumScale >= minimumScale,
            "Resize scale limits are invalid.", this);
        var graphic = GetComponent<Graphic>();
        Debug.Assert(graphic && graphic.raycastTarget, "The resize handle needs a raycastable Graphic.", this);
    }
#endif
}
