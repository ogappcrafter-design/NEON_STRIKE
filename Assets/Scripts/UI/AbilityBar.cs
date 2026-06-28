// Assets/Scripts/UI/AbilityBar.cs
// Neon Strike — ABILITY BAR
// Q/W/E/R slots with cooldown sweep + key hint. Reads BaseHero.GetCooldownRatio
// (the uniform HUD surface) and forwards input to BaseHero.CastAbility, casting
// at the mouse-ground position for skillshots/ground-targeted abilities.
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class AbilityBar : MonoBehaviour
{
    [System.Serializable]
    public class Slot
    {
        public Image icon;
        public Image cooldownSweep;   // radial fill (Image type = Filled)
        public TMP_Text keyHint;
        public KeyCode key = KeyCode.Q;
    }

    public Slot[] slots = new Slot[4];   // Q W E R
    public LayerMask groundMask = ~0;
    public Camera cam;

    private BaseHero hero;

    public void Bind(BaseHero h)
    {
        hero = h;
        string[] keys = { "Q", "W", "E", "R" };
        for (int i = 0; i < slots.Length; i++)
            if (slots[i]?.keyHint != null) slots[i].keyHint.text = keys[i];
    }

    void Awake() { if (cam == null) cam = Camera.main; }

    void Update()
    {
        if (hero == null) return;

        for (int i = 0; i < slots.Length; i++)
        {
            var s = slots[i];
            if (s?.cooldownSweep != null) s.cooldownSweep.fillAmount = hero.GetCooldownRatio(i);
            if (Input.GetKeyDown(s.key) && hero.IsOwner)
                hero.CastAbility(i, MouseGroundPoint());
        }
    }

    private Vector3 MouseGroundPoint()
    {
        if (cam == null) return hero.transform.position + hero.transform.forward * 5f;
        Ray ray = cam.ScreenPointToRay(Input.mousePosition);
        if (Physics.Raycast(ray, out var hit, 200f, groundMask)) return hit.point;
        return hero.transform.position + hero.transform.forward * 5f;
    }
}
