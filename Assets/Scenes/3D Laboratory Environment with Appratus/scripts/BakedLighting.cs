using UnityEngine;

// Éclairage précalculé (lightmaps) : on peut « l'éteindre » (panne, disjoncteur éclairage) et le rallumer.
// On remplace les lightmaps par du noir (et non par rien : sans lightmap, Unity affiche une couleur d'erreur).
public static class BakedLighting
{
    private static LightmapData[] saved;
    public static bool IsOff { get; private set; }

    public static void Off()
    {
        if (IsOff) return;
        saved = LightmapSettings.lightmaps;
        if (saved == null || saved.Length == 0) { IsOff = true; return; }
        var black = new LightmapData[saved.Length];
        for (int i = 0; i < black.Length; i++)
            black[i] = new LightmapData { lightmapColor = Texture2D.blackTexture, lightmapDir = saved[i].lightmapDir, shadowMask = saved[i].shadowMask };
        LightmapSettings.lightmaps = black;
        IsOff = true;
    }

    public static void On()
    {
        if (!IsOff) return;
        if (saved != null && saved.Length > 0) LightmapSettings.lightmaps = saved;
        IsOff = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { saved = null; IsOff = false; }
}
