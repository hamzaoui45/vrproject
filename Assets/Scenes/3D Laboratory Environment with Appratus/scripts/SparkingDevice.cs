using UnityEngine;

// Appareil défectueux : le toucher pendant qu'il fait des étincelles = risque d'électrocution.
public class SparkingDevice : MonoBehaviour, IInteractable
{
    [SerializeField] private ElectricalFault fault;

    public string Prompt => "E: unplug the device";

    public void Interact()
    {
        ScenarioManager sm = ScenarioManager.Instance;
        if (sm == null) return;

        if (fault.Faulty)
            sm.ReportMistake("Electrocution danger! Cut the power at the panel first");
        else
            sm.onFeedback.Invoke("Device unplugged, safe");
    }
}
