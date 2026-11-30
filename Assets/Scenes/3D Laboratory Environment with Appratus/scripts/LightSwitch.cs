using UnityEngine;

// Interrupteur : pendant une fuite de gaz, l'actionner fait une étincelle -> grave erreur.
public class LightSwitch : MonoBehaviour, IInteractable
{
    [SerializeField] private GasLeak gas;
    [SerializeField] private ElectricalFault power;
    [SerializeField] private ParticleSystem spark;

    public string Prompt => "E : actionner l'interrupteur";

    public void Interact()
    {
        ScenarioManager sm = ScenarioManager.Instance;
        if (sm == null) return;

        if (gas != null && gas.GasInAir)
        {
            if (spark != null) spark.Play();
            sm.ReportMistake("Étincelle ! Jamais d'interrupteur pendant une fuite de gaz");
            return;
        }

        if (power != null && !power.PowerOn)
            sm.onFeedback.Invoke("Pas de courant");
        else
            sm.onFeedback.Invoke("La lumière est déjà allumée");
    }
}
