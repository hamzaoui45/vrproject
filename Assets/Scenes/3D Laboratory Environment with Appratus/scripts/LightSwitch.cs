using UnityEngine;

// Interrupteur : pendant une fuite de gaz, l'actionner fait une étincelle -> grave erreur.
public class LightSwitch : MonoBehaviour, IInteractable
{
    [SerializeField] private GasLeak gas;
    [SerializeField] private ElectricalFault power;
    [SerializeField] private ParticleSystem spark;

    public string Prompt => "E: flip the light switch";

    public void Interact()
    {
        ScenarioManager sm = ScenarioManager.Instance;
        if (sm == null) return;

        if (gas != null && gas.GasInAir)
        {
            if (spark != null) spark.Play();
            sm.ReportMistake("Spark! Never use a switch during a gas leak");
            return;
        }

        if (power != null && !power.PowerOn)
            sm.onFeedback.Invoke("No power");
        else
            sm.onFeedback.Invoke("The light is already on");
    }
}
