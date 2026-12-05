using UnityEngine;

// Tableau électrique du local technique : trois disjoncteurs.
// Éclairage, Ventilation (à allumer en début de journée) et Prises paillasses (à couper si un appareil fait des étincelles).
public class PowerPanel : MonoBehaviour
{
    [SerializeField] private ElectricalFault fault;
    [SerializeField] private ToxicCloud toxicCloud;
    [SerializeField] private GasLeak gasLeak;

    private Light[] buildingLights;

    private void Start()
    {
        // Lumières pilotées par le disjoncteur Éclairage (pas les panneaux SORTIE ni la lampe torche)
        var list = new System.Collections.Generic.List<Light>();
        foreach (Light light in FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (light.type != LightType.Directional && light.GetComponentInParent<BlackoutImmune>() == null) list.Add(light);
        buildingLights = list.ToArray();
    }

    public void OnBreaker(Breaker breaker)
    {
        ScenarioManager sm = ScenarioManager.Instance;

        switch (breaker.Id)
        {
            case "ventilation":
                bool gasPresent = (toxicCloud != null && toxicCloud.GasInAir) || (gasLeak != null && gasLeak.GasInAir);
                if (VentilationSystem.Instance != null)
                {
                    // On ne repasse pas en mode normal si l'extraction d'urgence tourne
                    if (!breaker.On) VentilationSystem.Instance.SetMode(VentilationSystem.Mode.Off);
                    else if (!VentilationSystem.Instance.Running) VentilationSystem.Instance.SetMode(VentilationSystem.Mode.Normal);
                }
                if (breaker.On)
                {
                    sm?.onFeedback.Invoke("Ventilation en marche");
                    sm?.CompleteWhenCurrent("ventilation");
                }
                else
                {
                    sm?.CancelReady("ventilation");
                    if (gasPresent) sm?.ReportMistake("Ne coupez jamais la ventilation pendant un dégagement de gaz !");
                    else sm?.onFeedback.Invoke("Ventilation arrêtée");
                }
                break;

            case "prises":
                if (!breaker.On && fault != null && fault.Faulty)
                {
                    fault.CutPower();
                    sm?.onFeedback.Invoke("Prises coupées : l'appareil ne fait plus d'étincelles");
                    sm?.CompleteWhenCurrent("couper");
                }
                else sm?.onFeedback.Invoke(breaker.On ? "Prises des paillasses alimentées" : "Prises des paillasses coupées");
                break;

            case "eclairage":
                if (buildingLights != null)
                    foreach (Light light in buildingLights) if (light != null) light.enabled = breaker.On;
                // Éclairage précalculé (lightmaps) : on le retire / remet aussi
                if (!breaker.On) BakedLighting.Off();
                else if (fault == null || fault.PowerOn) BakedLighting.On();
                sm?.onFeedback.Invoke(breaker.On ? "Éclairage allumé" : "Éclairage coupé");
                break;
        }
    }
}
