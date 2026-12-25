// Assets/NeonStrike/Scripts/UI/TouchControls.cs
// We Who Remain — mobile MOBA buttons that talk to YOUR hero (found at runtime).
//
// AbilityButton: TAP = quick-cast (auto-aims nearest enemy hero).
//                DRAG = aim; release to cast where you aimed. Drag back to center to cancel.
// AttackButton:  HOLD = keep basic-attacking the best target in range.

using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Unity.Netcode;


public static class LocalHero
{
    private static HeroController cached;
    public static HeroController Controller
    {
        get
        {
            if (cached != null) return cached;
            var nm = NetworkManager.Singleton;
            if (nm == null || nm.LocalClient == null || nm.LocalClient.PlayerObject == null) return null;
            cached = nm.LocalClient.PlayerObject.GetComponent<HeroController>();
            return cached;
        }
    }
}
