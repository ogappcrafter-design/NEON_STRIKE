using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Unity.Netcode;


public class AttackButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    public void OnPointerDown(PointerEventData e)
    {
        LocalHero.Controller?.OnAttackButton(true);
        NeonZap.Fire((RectTransform)transform, new Color(1f, 0.18f, 0.47f), 0.7f);
    }
    public void OnPointerUp(PointerEventData e)   => LocalHero.Controller?.OnAttackButton(false);
    void OnDisable() => LocalHero.Controller?.OnAttackButton(false);
}
