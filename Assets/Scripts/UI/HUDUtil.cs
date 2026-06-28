// Assets/Scripts/UI/HUDUtil.cs
// Neon Strike — HUD UTILITIES
// Small client-side helpers shared by HUD widgets.
using Unity.Netcode;

public static class HUDUtil
{
    /// <summary>The local player's hero, or null if not spawned yet.</summary>
    public static BaseHero LocalHero()
    {
        var nm = NetworkManager.Singleton;
        if (nm == null || nm.LocalClient == null) return null;
        var po = nm.LocalClient.PlayerObject;
        return po != null ? po.GetComponent<BaseHero>() : null;
    }
}
