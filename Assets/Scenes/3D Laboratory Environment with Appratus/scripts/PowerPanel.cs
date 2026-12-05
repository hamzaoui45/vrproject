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
                    sm?.onFeedback.Invoke("Ventilation on");
                    sm?.CompleteWhenCurrent("ventilation");
                }
                else
                {
                    sm?.CancelReady("ventilation");
                    if (gasPresent) sm?.ReportMistake("Never turn off the ventilation during a gas release!");
                    else sm?.onFeedback.Invoke("Ventilation off");
                }
                break;

            case "prises":
                if (!breaker.On && fault != null && fault.Faulty)
                {
                    fault.CutPower();
                    sm?.onFeedback.Invoke("Sockets off: the device has stopped sparking");
                    sm?.CompleteWhenCurrent("couper");
                }
                else sm?.onFeedback.Invoke(breaker.On ? "Bench sockets on" : "Bench sockets off");
                break;

            case "eclairage":
                if (buildingLights != null)
                    foreach (Light light in buildingLights) if (light != null) light.enabled = breaker.On;
                // Éclairage précalculé (lightmaps) : on le retire / remet aussi
                if (!breaker.On) BakedLighting.Off();
                else if (fault == null || fault.PowerOn) BakedLighting.On();
                sm?.onFeedback.Invoke(breaker.On ? "Lights on" : "Lights off");
                break;
        }
    }
}
