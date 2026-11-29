using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Unity.Netcode;


public class AttackButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    public void OnPointerDown(PointerEventData e) => LocalHero.Controller?.OnAttackButton(true);
    public void OnPointerUp(PointerEventData e)   => LocalHero.Controller?.OnAttackButton(false);
    void OnDisable() => LocalHero.Controller?.OnAttackButton(false);
}
