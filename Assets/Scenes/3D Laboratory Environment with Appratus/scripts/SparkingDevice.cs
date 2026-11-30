using UnityEngine;

// Appareil défectueux : le toucher pendant qu'il fait des étincelles = risque d'électrocution.
public class SparkingDevice : MonoBehaviour, IInteractable
{
    [SerializeField] private ElectricalFault fault;

    public string Prompt => "E : débrancher l'appareil";

    public void Interact()
    {
        ScenarioManager sm = ScenarioManager.Instance;
        if (sm == null) return;

        if (fault.Faulty)
            sm.ReportMistake("Danger d'électrocution ! Coupez d'abord le courant au tableau");
        else
            sm.onFeedback.Invoke("Appareil débranché, sans danger");
    }
}
