// Assets/Scripts/Core/VirtualJoystick.cs
using UnityEngine;
using UnityEngine.EventSystems;

public class VirtualJoystick : MonoBehaviour, IDragHandler, IPointerUpHandler, IPointerDownHandler
{
    public RectTransform joystickBackground;
    public RectTransform joystickHandle;
    private Vector2 inputVector;

    [HideInInspector]
    public Vector2 InputDirection { get { return inputVector; } }

    void Awake() { ResolveRefs(); }

    void ResolveRefs()
    {
        if (joystickBackground == null)
            joystickBackground = GetComponent<RectTransform>();
        if (joystickHandle == null && transform.childCount > 0)
            joystickHandle = transform.GetChild(0).GetComponent<RectTransform>();
    }

    // If the HUD is hidden mid-touch (death screen, menu), never leave the hero walking on a stuck stick
    void OnDisable() { ResetStick(); }

    void ResetStick()
    {
        inputVector = Vector2.zero;
        if (joystickHandle != null) joystickHandle.anchoredPosition = Vector2.zero;
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (joystickBackground == null || joystickHandle == null) ResolveRefs();
        if (joystickBackground == null) return;

        Vector2 pos;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                joystickBackground, eventData.position, eventData.pressEventCamera, out pos))
            return;

        // rect.size is correct for any anchor setup (sizeDelta is not when anchors stretch)
        Vector2 radius = joystickBackground.rect.size * 0.5f;
        if (radius.x <= 0f || radius.y <= 0f) return;

        inputVector = new Vector2(pos.x / radius.x, pos.y / radius.y);
        if (inputVector.magnitude > 1.0f) inputVector = inputVector.normalized;

        if (joystickHandle != null)
            joystickHandle.anchoredPosition = new Vector2(inputVector.x * radius.x, inputVector.y * radius.y);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        OnDrag(eventData);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        ResetStick();
    }
}
