using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class KuuppaKartRetroGraphicRaycaster : GraphicRaycaster
{
    public bool RetroActive { get; set; }
    public override void Raycast(PointerEventData eventData, List<RaycastResult> results)
    {
        Vector2 original = eventData.position;
        eventData.position = KuuppaKartRetroMode.MapPointerPosition(original, eventCamera);
        try { base.Raycast(eventData, results); }
        finally { eventData.position = original; }
    }
}