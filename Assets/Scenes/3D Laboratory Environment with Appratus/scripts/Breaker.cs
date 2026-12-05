using UnityEngine;

// Un disjoncteur du tableau électrique : un levier haut (marche) / bas (arrêt) et un voyant.
public class Breaker : MonoBehaviour, IInteractable
{
    [SerializeField] private PowerPanel panel;
    [SerializeField] private string id = "ventilation";
    [SerializeField] private string label = "Ventilation";
    [SerializeField] private bool on;
    [SerializeField] private Transform lever;
    [SerializeField] private Renderer led;
    [SerializeField] private Material ledOn;
    [SerializeField] private Material ledOff;

    private AudioSource click;

    public string Id => id;
    public bool On => on;
    public string Prompt => "E: " + (on ? "switch off " : "switch on ") + label;

    private void Awake()
    {
        click = SoundFactory.Source3D(gameObject, SoundFactory.Beep("Clac", 140f, 0.08f, 0.6f), false, 6f);
        Refresh();
    }

    public void Interact()
    {
        on = !on;
        click.Play();
        Refresh();
        panel.OnBreaker(this);
    }

    private void Refresh()
    {
        if (lever != null) lever.localRotation = Quaternion.Euler(on ? -35f : 35f, 0f, 0f);
        if (led != null) led.sharedMaterial = on ? ledOn : ledOff;
    }
}
