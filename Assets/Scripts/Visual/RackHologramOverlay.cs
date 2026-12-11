using System;
using System.Collections.Generic;
using Oculus.Interaction;
using UnityEngine;

public sealed class RackHologramOverlay : MonoBehaviour
{
    [Range(.12f, .5f)] [SerializeField] private float selectedOpacity = .31f;

    private readonly Dictionary<Renderer, bool> originalVisibility = new();
    private readonly Dictionary<ServerNode, LineRenderer> outlines = new();
    private readonly Dictionary<RayInteractable, Action<PointerEvent>> rayHandlers = new();
    private readonly Dictionary<int, SpriteRenderer> rayGlows = new();
    private Texture2D glowTexture;
    private Sprite glowSprite;
    private Material selectedMaterial;
    private Material outlineMaterial;
    private readonly Dictionary<Renderer, Material[]> originalMaterials = new();
    private ServerNode selectedNode;
    private bool physicalOverlay;

    private void OnEnable()
    {
        foreach (var node in GetComponentsInChildren<ServerNode>(true))
        {
            var faceplate = FindFaceplate(node);
            if (!faceplate) continue;
            foreach (var ray in node.GetComponentsInChildren<RayInteractable>(true))
            {
                Action<PointerEvent> handler = pointer => UpdateRayGlow(faceplate, pointer);
                ray.WhenPointerEventRaised += handler;
                rayHandlers.Add(ray, handler);
            }
        }
    }

    private void OnDisable()
    {
        foreach (var pair in rayHandlers)
            if (pair.Key) pair.Key.WhenPointerEventRaised -= pair.Value;
        rayHandlers.Clear();
        foreach (var glow in rayGlows.Values)
            if (glow) glow.enabled = false;
    }

    private void UpdateRayGlow(MeshFilter faceplate, PointerEvent pointer)
    {
        rayGlows.TryGetValue(pointer.Identifier, out var glow);
        if (pointer.Type is PointerEventType.Unhover or PointerEventType.Cancel or PointerEventType.Select)
        {
            if (glow && glow.transform.parent == faceplate.transform) glow.enabled = false;
            return;
        }
        if (pointer.Type is not (PointerEventType.Hover or PointerEventType.Move)) return;
        if (pointer.Pose == Pose.identity) return;

        if (!glow)
        {
            var marker = new GameObject("SelectedNodeRayGlow");
            glow = marker.AddComponent<SpriteRenderer>();
            glow.sprite = GetGlowSprite();
            rayGlows[pointer.Identifier] = glow;
        }

        var face = faceplate.transform;
        var bounds = faceplate.sharedMesh.bounds;
        var hit = face.InverseTransformPoint(pointer.Pose.position);
        var width = bounds.size.x * .3f;
        var height = bounds.size.y * .85f;
        glow.gameObject.layer = face.gameObject.layer;
        glow.transform.SetParent(face, false);
        glow.transform.localRotation = Quaternion.identity;
        glow.transform.localScale = new Vector3(width, height, 1f);
        glow.transform.localPosition = new Vector3(
            Mathf.Clamp(hit.x, bounds.min.x + width / 2, bounds.max.x - width / 2),
            Mathf.Clamp(hit.y, bounds.min.y + height / 2, bounds.max.y - height / 2), bounds.min.z);
        glow.transform.position -= face.forward * .004f;
        glow.enabled = true;
    }

    private Sprite GetGlowSprite()
    {
        if (glowSprite) return glowSprite;
        const int size = 32;
        glowTexture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            var radius = new Vector2((x + .5f) / size * 2f - 1f, (y + .5f) / size * 2f - 1f).magnitude;
            var strength = 1f - Mathf.SmoothStep(0f, 1f, radius);
            pixels[y * size + x] = new Color(1f, Mathf.Lerp(.22f, .88f, strength), .12f, .83f * strength);
        }
        glowTexture.SetPixels(pixels);
        glowTexture.Apply(false, true);
        glowSprite = Sprite.Create(glowTexture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), size);
        return glowSprite;
    }

    public void SetPhysicalOverlay(bool value)
    {
        if (physicalOverlay == value) return;
        physicalOverlay = value;
        Refresh();
    }

    public void OnNodeHighlightChanged(ServerNode node, bool highlighted)
    {
        if (highlighted && selectedNode == node) return;
        if (!highlighted && selectedNode != node) return;
        if (highlighted) selectedNode = node;
        else if (selectedNode == node) selectedNode = null;
        Refresh();
    }

    private void Refresh()
    {
        Restore();
        var faceplate = FindFaceplate(selectedNode);
        if (physicalOverlay || selectedNode)
        {
            var root = physicalOverlay ? transform : selectedNode.transform;
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                originalVisibility.Add(renderer, renderer.forceRenderingOff);
                if (selectedNode && renderer.transform.IsChildOf(selectedNode.transform) &&
                    ((faceplate && renderer.transform == faceplate.transform) || renderer.name == "Chassis"))
                {
                    ApplyTint(renderer);
                    continue;
                }
                // Keep the selection colliders active while clearing the passthrough view.
                renderer.forceRenderingOff = true;
            }
        }
        foreach (var outline in outlines.Values)
            if (outline) outline.enabled = false;
        if (physicalOverlay)
        {
            foreach (var node in GetComponentsInChildren<ServerNode>())
                ShowOutline(node, FindFaceplate(node), node == selectedNode);
        }
        else if (selectedNode) ShowOutline(selectedNode, faceplate, true);
    }

    private static MeshFilter FindFaceplate(ServerNode node)
    {
        if (!node) return null;
        foreach (var candidate in node.GetComponentsInChildren<MeshFilter>())
            if (candidate.name == "Faceplate" && candidate.sharedMesh) return candidate;
        return null;
    }

    private void ShowOutline(ServerNode node, MeshFilter mesh, bool selected)
    {
        if (!mesh) return;
        if (!outlines.TryGetValue(node, out var outline) || !outline)
        {
            outline = CreateOutline(node, mesh);
            if (!outline) return;
            outlines[node] = outline;
        }
        outline.widthMultiplier = selected ? .007f : .003f;
        outline.startColor = outline.endColor = selected
            ? new Color(1f, .89f, .52f, .98f)
            : new Color(1f, .76f, .32f, .21f);
        outline.enabled = true;
    }

    private LineRenderer CreateOutline(ServerNode node, MeshFilter mesh)
    {
        var faceplate = mesh.transform;
        var meshBounds = mesh.sharedMesh.bounds;
        var localBounds = new Bounds();
        bool first = true;
        for (int x = 0; x < 2; x++)
        for (int y = 0; y < 2; y++)
        for (int z = 0; z < 2; z++)
        {
            var point = node.transform.InverseTransformPoint(faceplate.TransformPoint(new Vector3(
                x == 0 ? meshBounds.min.x : meshBounds.max.x,
                y == 0 ? meshBounds.min.y : meshBounds.max.y,
                z == 0 ? meshBounds.min.z : meshBounds.max.z)));
            if (first) { localBounds = new Bounds(point, Vector3.zero); first = false; }
            else localBounds.Encapsulate(point);
        }
        if (!outlineMaterial)
        {
            var shader = Shader.Find("Sprites/Default");
            if (!shader) return null;
            outlineMaterial = new Material(shader) { name = "Rack slot outline" };
        }
        var go = new GameObject("SelectedNodeOutline");
        go.transform.SetParent(node.transform, false);
        var outline = go.AddComponent<LineRenderer>();
        outline.sharedMaterial = outlineMaterial;
        outline.useWorldSpace = false;
        outline.loop = true;
        outline.positionCount = 4;
        outline.numCornerVertices = 2;
        float zFront = localBounds.min.z - .01f;
        outline.SetPosition(0, new Vector3(localBounds.min.x, localBounds.min.y, zFront));
        outline.SetPosition(1, new Vector3(localBounds.max.x, localBounds.min.y, zFront));
        outline.SetPosition(2, new Vector3(localBounds.max.x, localBounds.max.y, zFront));
        outline.SetPosition(3, new Vector3(localBounds.min.x, localBounds.max.y, zFront));
        return outline;
    }

    private void ApplyTint(Renderer shell)
    {
        if (!selectedMaterial)
        {
            var shader = Resources.Load<Shader>("RackHologram");
            if (!shader) shader = Shader.Find("Sprites/Default");
            if (!shader) return;
            selectedMaterial = new Material(shader) { name = "Selected node gold shell" };
        }
        selectedMaterial.color = new Color(1f, .66f, .18f, selectedOpacity);
        var saved = shell.sharedMaterials;
        originalMaterials.Add(shell, saved);
        var tinted = new Material[saved.Length];
        for (int i = 0; i < tinted.Length; i++) tinted[i] = selectedMaterial;
        shell.sharedMaterials = tinted;
        shell.forceRenderingOff = false;
    }

    private void Restore()
    {
        foreach (var pair in originalVisibility)
            if (pair.Key) pair.Key.forceRenderingOff = pair.Value;
        originalVisibility.Clear();
        foreach (var pair in originalMaterials)
            if (pair.Key) pair.Key.sharedMaterials = pair.Value;
        originalMaterials.Clear();
    }

    private void OnDestroy()
    {
        Restore();
        foreach (var outline in outlines.Values)
            if (outline) Destroy(outline.gameObject);
        foreach (var glow in rayGlows.Values)
            if (glow) Destroy(glow.gameObject);
        if (glowSprite) Destroy(glowSprite);
        if (glowTexture) Destroy(glowTexture);
        if (selectedMaterial) Destroy(selectedMaterial);
        if (outlineMaterial) Destroy(outlineMaterial);
    }
}
