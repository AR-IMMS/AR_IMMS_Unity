using Oculus.Interaction;
using Oculus.Interaction.Surfaces;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class WorldSpacePanelDragHandle : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [SerializeField] private RectTransform panel;

    private Plane dragPlane;
    private Vector3 grabOffset;
    private int? dragPointer;

    public void Configure(RectTransform target) => panel = target;

    public static void EnablePanelInteraction(RectTransform panel)
    {
        if (!EnablePoke(panel.GetComponentInChildren<PointableCanvas>(true))) return;

        // Keep the drag target behind the controls so a tap or a Grafana swipe stays with that control.
        var background = new GameObject("Panel Drag Background", typeof(RectTransform), typeof(Image));
        var rect = (RectTransform)background.transform;
        rect.SetParent(panel, false);
        rect.SetAsFirstSibling();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        background.GetComponent<Image>().color = Color.clear;
        background.AddComponent<WorldSpacePanelDragHandle>().Configure(panel);
    }

    public static bool EnablePoke(PointableCanvas pointable)
    {
        // Share the ray surface and canvas so touch follows the same bounds after a move or resize.
        if (!pointable || pointable.GetComponent<PokeInteractable>()) return false;
        var surface = pointable.GetComponentInChildren<ClippedPlaneSurface>(true);
        if (!surface) return false;
        var poke = pointable.gameObject.AddComponent<PokeInteractable>();
        poke.InjectAllPokeInteractable(surface);
        poke.InjectOptionalPointableElement(pointable);
        poke.EnterHoverNormal = .03f;
        poke.ExitHoverNormal = .05f;
        poke.CancelSelectTangent = .03f;
        poke.PositionPinning = new PokeInteractable.PositionPinningConfig { Enabled = false };
        return true;
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        var eventCamera = eventData.pressEventCamera ? eventData.pressEventCamera : Camera.main;
        if (!panel || !eventCamera || dragPointer.HasValue) return;

        dragPlane = new Plane(panel.forward, panel.position);
        var ray = eventCamera.ScreenPointToRay(eventData.position);
        if (!dragPlane.Raycast(ray, out var distance)) return;

        grabOffset = panel.position - ray.GetPoint(distance);
        dragPointer = eventData.pointerId;
    }

    public void OnDrag(PointerEventData eventData)
    {
        var eventCamera = eventData.pressEventCamera ? eventData.pressEventCamera : Camera.main;
        if (dragPointer != eventData.pointerId || !eventCamera) return;

        var ray = eventCamera.ScreenPointToRay(eventData.position);
        if (dragPlane.Raycast(ray, out var distance)) panel.position = ray.GetPoint(distance) + grabOffset;
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (dragPointer == eventData.pointerId) dragPointer = null;
    }

    private void OnDisable() => dragPointer = null;

#if UNITY_EDITOR
    [ContextMenu("Validate Drag Setup")]
    private void ValidateDragSetup()
    {
        Debug.Assert(panel, "The panel RectTransform is required.", this);
        var graphic = GetComponent<Graphic>();
        Debug.Assert(graphic && graphic.raycastTarget, "The drag handle needs a raycastable Graphic.", this);
    }
#endif
}
