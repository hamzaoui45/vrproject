using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Panne électrique : un appareil fait des étincelles, les lumières clignotent puis s'éteignent.
// Seuls les panneaux SORTIE (émissifs), la lampe torche et l'alarme restent visibles.
public class ElectricalFault : MonoBehaviour
{
    [SerializeField] private ParticleSystem sparks;
    [SerializeField] private Light sparkLight;
    [SerializeField] private float flickerDuration = 1.5f;
    [SerializeField] private Color darkAmbient = new Color(0.02f, 0.02f, 0.03f);

    private AudioSource crackle;
    private bool faulty;
    private bool powerCut;
    private readonly List<Light> sceneLights = new List<Light>();

    public bool Faulty => faulty;
    public bool PowerOn => !powerCut;

    private void Awake()
    {
        crackle = SoundFactory.Source3D(gameObject, SoundFactory.Crackle("Etincelles", 3f, 0.6f), true, 10f);
        if (sparks != null) sparks.Stop();
        if (sparkLight != null) sparkLight.enabled = false;
    }

    public void StartFault()
    {
        if (faulty || powerCut) return;
        faulty = true;
        if (sparks != null) sparks.Play();
        if (sparkLight != null) sparkLight.enabled = true;
        crackle.Play();
        StartCoroutine(Blackout());
    }

    private IEnumerator Blackout()
    {
        // Toutes les lumières de la scène sauf celles marquées BlackoutImmune
        foreach (Light light in FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (light.enabled && light.type != LightType.Directional && light.GetComponentInParent<BlackoutImmune>() == null) sceneLights.Add(light);

        // Clignotement
        for (float t = 0f; t < flickerDuration; t += 0.12f)
        {
            bool on = Random.value > 0.5f;
            foreach (Light light in sceneLights) light.enabled = on;
            yield return new WaitForSeconds(0.12f);
        }

        // Noir : lumières éteintes, éclairage précalculé et ambiance retirés
        foreach (Light light in sceneLights) light.enabled = false;
        BakedLighting.Off();
        SphericalHarmonicsL2 dark = new SphericalHarmonicsL2();
        dark.AddAmbientLight(darkAmbient);
        RenderSettings.ambientProbe = dark;
        RenderSettings.reflectionIntensity = 0.05f;

        ScenarioManager.Instance?.onFeedback.Invoke("Panne de courant ! Suivez les panneaux SORTIE");
    }

    // Appelée par le tableau électrique
    public bool CutPower()
    {
        if (powerCut) return false;
        powerCut = true;
        faulty = false;
        if (sparks != null) sparks.Stop();
        if (sparkLight != null) sparkLight.enabled = false;
        crackle.Stop();
        return true;
    }

    private void Update()
    {
        // La lumière des étincelles scintille
        if (faulty && sparkLight != null)
            sparkLight.intensity = Random.Range(0.5f, 4f);
    }
}
