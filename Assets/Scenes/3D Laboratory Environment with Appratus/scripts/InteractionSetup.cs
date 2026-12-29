using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Casters;

// Au lancement de la scène (fonctionne sans reconstruire la scène) :
//  - chaque main VR vise « au centre du rayon », ne traverse pas les murs, et le panneau des tâches
//    (invisible pour la physique) ne bloque plus le rayon,
//  - le joueur VR ne traverse plus les murs / meubles (corps + tête),
//  - on peut passer une tâche bloquée (avec pénalité),
//  - les personnages qui avaient un matériau « fil de fer » reçoivent un vrai matériau.
public static class InteractionSetup
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Apply()
    {
        if (Object.FindAnyObjectByType<AimHighlighter>() == null) new GameObject("Surbrillance de visée").AddComponent<AimHighlighter>();
        if (Object.FindAnyObjectByType<SkipTaskInput>() == null) new GameObject("Passer une tâche").AddComponent<SkipTaskInput>();
        if (Object.FindAnyObjectByType<StepGuide>() == null) new GameObject("Guide de la tâche").AddComponent<StepGuide>();
        if (Object.FindAnyObjectByType<PlayerHazardEffects>() == null) new GameObject("Effets des dangers sur le joueur").AddComponent<PlayerHazardEffects>();

        // Tests au clavier : raccourcis alignés sur les boutons du casque (seulement avec le simulateur XR)
        GameObject sim = GameObject.Find("XR Interaction Simulator");
        if (sim != null && sim.activeInHierarchy && Object.FindAnyObjectByType<SimulatorKeys>() == null)
            new GameObject("Raccourcis simulateur").AddComponent<SimulatorKeys>();

        int ui = LayerMask.NameToLayer("UI");
        foreach (NearFarInteractor hand in Object.FindObjectsByType<NearFarInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            // Saisie à distance : l'objet vient DANS la main (mode Near, cours ch.6) au lieu de rester au bout
            // du rayon, où il traversait les murs et le sol quand on bougeait
            hand.farAttachMode = UnityEngine.XR.Interaction.Toolkit.Attachment.InteractorFarAttachMode.Near;
            if (hand.GetComponent<LineOfSightFilter>() == null) hand.gameObject.AddComponent<LineOfSightFilter>();
            // Objet tenu : le joystick sert à marcher / tourner, il ne doit pas faire tourner ni avancer
            // l'objet dans la main (option « manipulation » du rig de démo XRI, qui le faisait tourner)
            foreach (var attach in (hand.transform.parent != null ? hand.transform.parent : hand.transform).GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Attachment.InteractionAttachController>(true))
                attach.useManipulationInput = false;
            if (hand.GetComponent<AimTargetFilter>() == null) hand.gameObject.AddComponent<AimTargetFilter>();
            if (hand.GetComponent<TriggerPress>() == null) hand.gameObject.AddComponent<TriggerPress>();   // gâchette = appuyer sur un bouton
            if (hand.transform.parent != null && hand.transform.parent.name.Contains("Left") && hand.transform.parent.GetComponent<ControlsHelpPanel>() == null)
                hand.transform.parent.gameObject.AddComponent<ControlsHelpPanel>();                        // aide des commandes sur la main gauche
            foreach (SphereInteractionCaster near in hand.GetComponentsInChildren<SphereInteractionCaster>(true)) near.castRadius = 0.1f;
            foreach (CurveInteractionCaster far in hand.GetComponentsInChildren<CurveInteractionCaster>(true))
            {
                far.coneCastAngle = 14f;
                if (ui >= 0) far.raycastMask &= ~(1 << ui);   // le rayon passe à travers le panneau des tâches
            }
        }

        // A / X servent à passer une tâche : le saut du rig (bouton A) est désactivé, inutile dans un labo
        foreach (var jump in Object.FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Locomotion.Jump.JumpProvider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            jump.gameObject.SetActive(false);

        // Joueur VR : collisions du corps et de la tête
        CharacterController rigBody = null;
        foreach (XROrigin origin in Object.FindObjectsByType<XROrigin>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (origin.GetComponent<HeadCollision>() == null) origin.gameObject.AddComponent<HeadCollision>();
            rigBody = origin.GetComponent<CharacterController>();
        }

        // Objets à saisir : ils gardent le mode de saisie direct (fiable même pour une saisie à distance :
        // un objet « physique » tiré vers la main restait coincé contre les étagères), mais ils ne
        // traversent plus le sol une fois lâchés et ne poussent pas le joueur.
        foreach (XRGrabInteractable grab in Object.FindObjectsByType<XRGrabInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Rigidbody rb = grab.GetComponent<Rigidbody>();
            if (rb == null) continue;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            if (rigBody != null)
                foreach (Collider c in grab.GetComponentsInChildren<Collider>(true))
                    if (!c.isTrigger) Physics.IgnoreCollision(c, rigBody, true);   // l'objet tenu ne pousse pas le joueur
        }

        FixWireframeCharacters();

        // Application de formation (pas un jeu) : titre du panneau d'accueil
        foreach (TMPro.TMP_Text t in Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.text == "LAB SIMULATION") t.text = "LAB SAFETY TRAINING";
    }

    private static void FixWireframeCharacters()
    {
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null) return;
        foreach (SkinnedMeshRenderer smr in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Material[] mats = smr.sharedMaterials;
            bool changed = false;
            bool colleague = smr.GetComponentInParent<PanickedColleague>() != null;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null || mats[i].shader == null || !mats[i].shader.name.Contains("SpatialMapping")) continue;
                var m = new Material(lit) { name = (colleague ? "Collègue" : "Technicien") + " " + i };
                Color c = colleague ? new Color(0.36f, 0.52f, 0.85f) : new Color(0.86f, 0.88f, 0.9f);   // chemise bleue / blouse blanche
                if (mats.Length > 1 && i == 1) c = new Color(0.8f, 0.62f, 0.5f);
                if (mats.Length > 2 && i >= 2) c = new Color(0.22f, 0.22f, 0.26f);
                m.SetColor("_BaseColor", c);
                m.SetFloat("_Smoothness", 0.25f);
                mats[i] = m;
                changed = true;
            }
            if (changed) smr.sharedMaterials = mats;
        }
    }
}
