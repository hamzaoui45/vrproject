using System.Collections.Generic;
using UnityEngine;

// Un scénario d'urgence = un asset (ScriptableObject) : titre, consignes, type de danger et étapes.
// Ajouter une urgence = créer un nouvel asset, sans écrire de code.
[CreateAssetMenu(fileName = "Scenario", menuName = "XR Emergency/Scenario")]
public class ScenarioDefinition : ScriptableObject
{
    public enum Hazard { None, ChemicalSpill, Fire, GasLeak, EyeSplash, Electrical, ToxicRelease }

    public string title = "Nouvelle urgence";
    [TextArea(2, 5)] public string briefing;
    public Hazard hazard;
    public bool isWorkday;                      // journée de travail normale (pas de chrono, pas d'écran de fin)
    public float timeLimit = 300f;
    public string emergencyNumber = "198";      // numéro à composer sur le téléphone
    public List<ScenarioManager.Step> steps = new List<ScenarioManager.Step>();
}
