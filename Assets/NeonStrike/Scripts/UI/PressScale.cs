using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Buttons squish slightly under your thumb.</summary>
public class PressScale : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    Vector3 baseScale = Vector3.one;
    void Awake() => baseScale = transform.localScale;
    public void OnPointerDown(PointerEventData e) => transform.localScale = baseScale * 0.94f;
    public void OnPointerUp(PointerEventData e) => transform.localScale = baseScale;
    public void OnPointerExit(PointerEventData e) => transform.localScale = baseScale;
}

