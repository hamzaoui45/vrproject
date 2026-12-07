using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Casters;

// Au lancement de la scène : chaque main VR vise « au centre du rayon », ne traverse pas les murs,
// et ne déclenche par le toucher que ce qui est vraiment contre la main (10 cm).
// (Fait au démarrage pour fonctionner même sans reconstruire la scène.)
public static class InteractionSetup
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Apply()
    {
        if (Object.FindAnyObjectByType<AimHighlighter>() == null) new GameObject("Surbrillance de visée").AddComponent<AimHighlighter>();
        foreach (NearFarInteractor hand in Object.FindObjectsByType<NearFarInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (hand.GetComponent<LineOfSightFilter>() == null) hand.gameObject.AddComponent<LineOfSightFilter>();
            if (hand.GetComponent<AimTargetFilter>() == null) hand.gameObject.AddComponent<AimTargetFilter>();
            foreach (SphereInteractionCaster near in hand.GetComponentsInChildren<SphereInteractionCaster>(true)) near.castRadius = 0.1f;
            foreach (CurveInteractionCaster far in hand.GetComponentsInChildren<CurveInteractionCaster>(true)) far.coneCastAngle = 14f;
        }
    }
}
