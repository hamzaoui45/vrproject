using UnityEngine;

// Bouton 3D du panneau d'accueil : E (clavier) ou Grip (manette VR).
public class ScenarioButton : MonoBehaviour, IInteractable
{
    public const int Workday = -2;
    public const int RandomDrill = -1;
    public const int FreeLab = -3;     // expérience libre : mélanges au choix, réactions aléatoires

    [SerializeField] private ScenarioDirector director;
    [SerializeField] private int scenarioIndex = Workday;    // -2 = journée, -1 = exercice au hasard, 0+ = exercice
    [SerializeField] private string label = "Work day";

    public string Prompt => "E: start '" + label + "'";

    public void Interact()
    {
        // Le bouton s'enfonce un peu
        transform.localPosition += transform.localRotation * new Vector3(0f, 0f, -0.02f);

        if (scenarioIndex == Workday) director.StartWorkday();
        else if (scenarioIndex == FreeLab) director.StartFreeLab();
        else director.StartDrill(scenarioIndex);
    }
}
