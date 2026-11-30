using System.Collections.Generic;
using UnityEngine;

// Point de rassemblement : quand le joueur y arrive, on fait l'appel.
// L'étape n'est validée que si tout le monde est sorti.
public class AssemblyPoint : MonoBehaviour
{
    [SerializeField] private float radius = 2.5f;
    [SerializeField] private string stepId = "rassemblement";

    private float nextCheck;
    private float nextWarning;

    private void Update()
    {
        if (Time.time < nextCheck) return;
        nextCheck = Time.time + 0.5f;

        ScenarioManager sm = ScenarioManager.Instance;
        Camera cam = Camera.main;
        if (sm == null || cam == null || !sm.IsCurrentStep(stepId)) return;

        // Le joueur (sa tête) est-il dans la zone ? On ignore la hauteur.
        Vector3 offset = cam.transform.position - transform.position;
        offset.y = 0f;
        if (offset.magnitude > radius) return;

        // Appel : qui manque ?
        List<string> missing = new List<string>();
        foreach (MonoBehaviour behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
        {
            if (behaviour is IEvacuee person && person.MustEvacuate && !person.IsSafe)
                missing.Add(person.DisplayName);
        }

        if (missing.Count > 0)
        {
            if (Time.time < nextWarning) return;
            nextWarning = Time.time + 5f;
            sm.onFeedback.Invoke("Appel : il manque " + string.Join(" et ", missing) + " !");
            return;
        }

        sm.onFeedback.Invoke("Appel : tout le monde est présent");
        sm.TryCompleteStep(stepId);
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, radius);
    }
}
