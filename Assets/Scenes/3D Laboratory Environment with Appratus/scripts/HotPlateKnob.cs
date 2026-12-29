using UnityEngine;

// Bouton de la plaque chauffante : OFF -> LOW -> HIGH -> OFF (gâchette / grip en VR, E au clavier)
public class HotPlateKnob : MonoBehaviour, IInteractable
{
    [SerializeField] private MixingStation station;
    private static readonly string[] Next = { "LOW", "HIGH", "OFF" };

    public string Prompt => station == null ? "" : "E: hot plate -> " + Next[station.HeaterLevel] + "  (" + Mathf.RoundToInt(station.Temperature) + " °C)";

    public void Bind(MixingStation s) => station = s;

    public void Interact()
    {
        if (station != null) station.CycleHeater();
    }
}
