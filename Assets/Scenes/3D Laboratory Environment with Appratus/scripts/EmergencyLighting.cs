using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Éclairage d'urgence : quand l'alarme sonne, le labo passe au rouge et clignote.
// Quand l'alarme s'arrête, on remet l'éclairage d'origine.
public class EmergencyLighting : MonoBehaviour
{
    [SerializeField] private AlarmButton alarm;

    [Header("Couleur et pulsation")]
    [SerializeField] private Color emergencyColor = new Color(1f, 0.08f, 0.05f);
    [SerializeField] private float pulseSpeed = 4f;            // vitesse du clignotement
    [SerializeField] private float minPulse = 0.25f;           // intensité minimale (× intensité d'origine)
    [SerializeField] private float maxPulse = 1.2f;            // intensité maximale

    [Header("Ambiance")]
    [SerializeField] private float ambientStrength = 0.35f;    // lumière ambiante rouge
    [SerializeField] private bool addHaze = true;              // brume rougeâtre (produit toxique)
    [SerializeField] private float hazeDensity = 0.02f;

    [Header("Lumières précalculées (si la scène est bakée)")]
    [SerializeField] private float addedLightIntensity = 2.5f;
    [SerializeField] private float addedLightRange = 6f;

    // Lumière modifiable avec ses réglages d'origine
    private struct SavedLight
    {
        public Light light;
        public Color color;
        public float intensity;
    }

    private readonly List<SavedLight> lights = new List<SavedLight>();
    private readonly List<Light> addedLights = new List<Light>();

    // Ambiance d'origine
    private SphericalHarmonicsL2 savedAmbientProbe;
    private bool savedFog;
    private Color savedFogColor;
    private FogMode savedFogMode;
    private float savedFogDensity;

    private bool active;

    private void Awake()
    {
        // Si l'alarme n'est pas renseignée dans l'Inspector, on la cherche dans la scène
        if (alarm == null) alarm = FindFirstObjectByType<AlarmButton>();
    }

    private void OnEnable()
    {
        if (alarm == null) return;
        alarm.onPressed.AddListener(TurnOn);
        alarm.onStopped.AddListener(TurnOff);
    }

    private void OnDisable()
    {
        if (alarm != null)
        {
            alarm.onPressed.RemoveListener(TurnOn);
            alarm.onStopped.RemoveListener(TurnOff);
        }
        if (active) TurnOff();
    }

    private void Start()
    {
        // On retrouve toutes les lumières de la scène et on mémorise leurs réglages
        Light[] sceneLights = FindObjectsByType<Light>(FindObjectsSortMode.None);
        foreach (Light light in sceneLights)
        {
            // Le gyrophare de l'alarme est déjà rouge : on ne le touche pas
            if (light.color.r > 0.8f && light.color.g < 0.3f) continue;

            bool baked = light.bakingOutput.isBaked && light.bakingOutput.lightmapBakeType == LightmapBakeType.Baked;
            if (baked)
            {
                // Une lumière précalculée ne change pas en jeu : on ajoute une lumière rouge temps réel à sa place
                addedLights.Add(CreateEmergencyLight(light.transform));
            }
            else
            {
                lights.Add(new SavedLight { light = light, color = light.color, intensity = light.intensity });
            }
        }
    }

    private Light CreateEmergencyLight(Transform parent)
    {
        GameObject go = new GameObject("Emergency Light");
        go.transform.SetParent(parent, false);

        Light added = go.AddComponent<Light>();
        added.type = LightType.Point;
        added.color = emergencyColor;
        added.range = addedLightRange;
        added.intensity = 0f;
        added.shadows = LightShadows.None;
        added.enabled = false;
        return added;
    }

    // Alarme déclenchée
    private void TurnOn()
    {
        if (active) return;
        active = true;

        // Sauvegarde de l'ambiance d'origine
        savedAmbientProbe = RenderSettings.ambientProbe;
        savedFog = RenderSettings.fog;
        savedFogColor = RenderSettings.fogColor;
        savedFogMode = RenderSettings.fogMode;
        savedFogDensity = RenderSettings.fogDensity;

        foreach (SavedLight saved in lights) saved.light.color = emergencyColor;
        foreach (Light added in addedLights) added.enabled = true;

        if (addHaze)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = hazeDensity;
        }
    }

    // Alarme arrêtée : on remet tout comme avant
    private void TurnOff()
    {
        if (!active) return;
        active = false;

        foreach (SavedLight saved in lights)
        {
            if (saved.light == null) continue;
            saved.light.color = saved.color;
            saved.light.intensity = saved.intensity;
        }
        foreach (Light added in addedLights)
        {
            if (added != null) added.enabled = false;
        }

        RenderSettings.ambientProbe = savedAmbientProbe;
        RenderSettings.fog = savedFog;
        RenderSettings.fogColor = savedFogColor;
        RenderSettings.fogMode = savedFogMode;
        RenderSettings.fogDensity = savedFogDensity;
    }

    private void Update()
    {
        if (!active) return;

        // Pulsation entre minPulse et maxPulse (sinus ramené entre 0 et 1)
        float t = (Mathf.Sin(Time.time * pulseSpeed) + 1f) * 0.5f;
        float pulse = Mathf.Lerp(minPulse, maxPulse, t);

        foreach (SavedLight saved in lights)
        {
            if (saved.light != null) saved.light.intensity = saved.intensity * pulse;
        }
        foreach (Light added in addedLights)
        {
            if (added != null) added.intensity = addedLightIntensity * pulse;
        }

        // Lumière ambiante rouge qui pulse aussi
        SphericalHarmonicsL2 ambient = new SphericalHarmonicsL2();
        ambient.AddAmbientLight(emergencyColor * ambientStrength * pulse);
        RenderSettings.ambientProbe = ambient;

        if (addHaze) RenderSettings.fogColor = emergencyColor * 0.25f * pulse;
    }
}
