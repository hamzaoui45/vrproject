using System.Collections;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

// Test automatique en mode Play : on joue les actions du joueur par code et on note ce qui se passe.
[InitializeOnLoad]
public static class SimulationSelfTest
{
    private const string Key = "SimSelfTestMode";

    static SimulationSelfTest()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            string mode = EditorPrefs.GetString(Key, "");
            if (string.IsNullOrEmpty(mode)) return;
            EditorPrefs.DeleteKey(Key);
            var runner = new GameObject("SelfTest").AddComponent<SelfTestRunner>();
            runner.mode = mode;
        };
    }

    [MenuItem("Tools/VR/Self Test/Journée correcte")] public static void Workday() => Run("workday");
    [MenuItem("Tools/VR/Self Test/Mauvais mélange")] public static void Toxic() => Run("toxic");
    [MenuItem("Tools/VR/Self Test/Exercice panne")] public static void Electrical() => Run("electrical");
    [MenuItem("Tools/VR/Self Test/HUD")] public static void Hud() => Run("hud");
    [MenuItem("Tools/VR/Self Test/Mécanismes VR")] public static void Mechanics() => Run("vr");

    private static void Run(string mode)
    {
        EditorPrefs.SetString(Key, mode);
        EditorApplication.EnterPlaymode();
    }
}

public class SelfTestRunner : MonoBehaviour
{
    public string mode;
    private readonly StringBuilder log = new StringBuilder();
    private ScenarioManager sm;

    private void Log(string s)
    {
        log.AppendLine("[" + Time.time.ToString("F1") + "] " + s);
        File.WriteAllText("selftest_" + mode + ".txt", log.ToString());
    }

    private IEnumerator Start()
    {
        yield return null;
        yield return null;
        sm = ScenarioManager.Instance;
        sm.onFeedback.AddListener(m => Log("   feedback: " + m));
        sm.onWrongAction.AddListener(() => Log("   !! erreur comptée"));
        sm.onScenarioStarted.AddListener(() => Log("== scénario : " + sm.Current?.title + " (" + sm.Steps.Count + " étapes)"));
        sm.onScenarioFinished.AddListener(() => Log("== SCÉNARIO TERMINÉ"));
        var director = FindAnyObjectByType<ScenarioDirector>();
        Application.logMessageReceived += (msg, stack, type) =>
        {
            if (type == LogType.Error || type == LogType.Exception) Log("   ERREUR CONSOLE : " + msg);
        };
        Log("Mode test : " + mode + " | caméra : " + (Camera.main ? Camera.main.name : "aucune"));

        if (mode == "workday") yield return Workday(director, false);
        else if (mode == "toxic") yield return Workday(director, true);
        else if (mode == "electrical") yield return Electrical(director);
        else if (mode == "hud") yield return Hud(director);
        else if (mode == "vr") yield return Mechanics(director);

        ScreenCapture.CaptureScreenshot("selftest_" + mode + ".png");
        yield return new WaitForSeconds(0.5f);
        Log("FIN DU TEST");
    }

    // Les 4 mécanismes VR demandés : locomotion, téléportation, saisie, sockets
    private IEnumerator Mechanics(ScenarioDirector director)
    {
        director.StartWorkday();
        yield return new WaitForSeconds(1f);

        // Locomotion
        foreach (var name in new[] { "DynamicMoveProvider", "ContinuousTurnProvider", "SnapTurnProvider", "TeleportationProvider" })
        {
            MonoBehaviour b = null;
            foreach (var m in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)) if (m.GetType().Name == name) b = m;
            Log("Locomotion " + name + " : " + (b != null && b.isActiveAndEnabled ? "actif" : "ABSENT"));
        }

        // Téléportation : on demande un saut vers le point « Vestiaire »
        var provider = FindAnyObjectByType<TeleportationProvider>();
        var origin = FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
        Log("Zones de téléportation : " + FindObjectsByType<TeleportationArea>(FindObjectsSortMode.None).Length
            + " | points : " + FindObjectsByType<TeleportationAnchor>(FindObjectsSortMode.None).Length);
        TeleportationAnchor target = null;
        foreach (var a in FindObjectsByType<TeleportationAnchor>(FindObjectsSortMode.None)) if (a.name.Contains("Vestiaire")) target = a;
        if (provider != null && origin != null && target != null)
        {
            Vector3 before = origin.transform.position;
            provider.QueueTeleportRequest(new TeleportRequest { destinationPosition = target.transform.position, destinationRotation = target.transform.rotation, matchOrientation = MatchOrientation.TargetUpAndForward });
            yield return new WaitForSeconds(0.5f);
            Log("Téléportation : " + before.ToString("F1") + " -> " + origin.transform.position.ToString("F1") + " (cible " + target.transform.position.ToString("F1") + ")");
        }

        // Saisie
        Log("Objets saisissables (XR Grab) : " + FindObjectsByType<XRGrabInteractable>(FindObjectsSortMode.None).Length);

        // Sockets
        var manager = FindAnyObjectByType<XRInteractionManager>();
        foreach (var s in FindObjectsByType<XRSocketInteractor>(FindObjectsSortMode.None))
            Log("Socket " + s.name + " : " + (s.hasSelection ? "contient " + s.interactablesSelected[0].transform.name : "vide"));

        // Socket de la hotte : poser HCl puis NaOH = neutralisation
        XRSocketInteractor left = null, right = null;
        foreach (var s in FindObjectsByType<XRSocketInteractor>(FindObjectsSortMode.None))
        { if (s.name.Contains("gauche")) left = s; if (s.name.Contains("droite")) right = s; }
        XRGrabInteractable hcl = null, naoh = null;
        foreach (var b in FindObjectsByType<ChemicalBottle>(FindObjectsSortMode.None))
        { if (b.Chemical == Chemical.HCl) hcl = b.GetComponent<XRGrabInteractable>(); if (b.Chemical == Chemical.NaOH) naoh = b.GetComponent<XRGrabInteractable>(); }
        if (manager != null && left != null && right != null && hcl != null && naoh != null)
        {
            manager.SelectEnter((IXRSelectInteractor)left, (IXRSelectInteractable)hcl);
            yield return new WaitForSeconds(0.5f);
            manager.SelectEnter((IXRSelectInteractor)right, (IXRSelectInteractable)naoh);
            yield return new WaitForSeconds(0.5f);
            Log("Hotte : support gauche " + (left.hasSelection ? "occupé" : "vide") + ", droite " + (right.hasSelection ? "occupé" : "vide")
                + " | HCl versé " + hcl.GetComponent<ChemicalBottle>().Poured + ", NaOH versé " + naoh.GetComponent<ChemicalBottle>().Poured);
        }
        else Log("XX socket de hotte ou flacon introuvable");

        // Extincteur : caché hors incendie, on l'affiche comme le fait le scénario « Incendie »
        foreach (var fe in Resources.FindObjectsOfTypeAll<FireExtinguisher>())
            if (fe.gameObject.scene.IsValid() && !fe.gameObject.activeSelf) fe.gameObject.SetActive(true);
        yield return new WaitForSeconds(1.5f);
        // Extincteur : on le sort du support puis il y revient
        XRSocketInteractor bracket = null;
        foreach (var s in FindObjectsByType<XRSocketInteractor>(FindObjectsSortMode.None)) if (s.name.Contains("extincteur")) bracket = s;
        if (bracket != null && bracket.hasSelection && manager != null)
        {
            var ext = bracket.interactablesSelected[0];
            manager.SelectExit((IXRSelectInteractor)bracket, ext);
            Vector3 home = bracket.transform.position;
            ext.transform.position = home + new Vector3(1.5f, 1f, 0f);       // emporté plus loin
            yield return new WaitForSeconds(1f);
            Log("Extincteur retiré : support " + (bracket.hasSelection ? "occupé" : "vide"));
            ext.transform.position = home + Vector3.up * 0.1f;                // ramené au support
            yield return new WaitForSeconds(1.5f);
            Log("Extincteur reposé : support " + (bracket.hasSelection ? "occupé" : "vide"));
            var eg = ext as XRGrabInteractable;
            var rb = ext.transform.GetComponent<Rigidbody>();
            var zone = bracket.GetComponent<SphereCollider>();
            Log("   diag : survolé " + bracket.interactablesHovered.Count + " | pos " + ext.transform.position.ToString("F2")
                + " | zone " + bracket.transform.TransformPoint(zone.center).ToString("F2") + " r" + zone.radius
                + " | couches objet " + eg.interactionLayers.value + " socket " + bracket.interactionLayers.value
                + " | kinematic " + (rb != null && rb.isKinematic) + " | colliders " + eg.colliders.Count);
        }
        yield return new WaitForSeconds(0.5f);
    }

    private IEnumerator Workday(ScenarioDirector director, bool wrongMix)
    {
        director.StartWorkday();
        yield return Step("Prendre le badge", () => FindAnyObjectByType<BadgeCard>().Interact());
        yield return Step("Lecteur accueil", () => Reader("badge_entree").Interact());
        foreach (string id in new[] { "lunettes", "gants", "blouse" })
            yield return Step("EPI " + id, () => Equipment(id).Interact());
        yield return Step("Disjoncteur ventilation", () => Breaker("ventilation").Interact());
        yield return new WaitForSeconds(1f);
        Log("   ventilation : " + VentilationSystem.Instance.CurrentMode);

        if (wrongMix) yield return Step("Prendre Javel (erreur)", () => Bottle(Chemical.Javel).Interact());
        yield return Step("Prendre HCl", () => Bottle(Chemical.HCl).Interact());
        yield return Step("Prendre NaOH", () => Bottle(Chemical.NaOH).Interact());
        yield return Step("Lecteur labo", () => Reader("badge_labo").Interact());
        var hood = FindAnyObjectByType<MixingStation>();
        yield return Step("Verser 1", () => hood.Interact());
        yield return Step("Verser 2", () => hood.Interact());

        // Attente de l'urgence (accélérée)
        Time.timeScale = 4f;
        float t = 0f;
        while (!sm.InEmergency && t < 40f) { t += Time.unscaledDeltaTime; yield return null; }
        Time.timeScale = 1f;
        Log("Urgence en cours : " + (sm.InEmergency ? sm.Current.title : "AUCUNE") + " | étape actuelle : " + Current());
        yield return new WaitForSeconds(3f);
        Log("   portes ouvertes (labo) : " + DoorOpen("Porte du laboratoire"));
    }

    private IEnumerator Hud(ScenarioDirector director)
    {
        director.StartWorkday();
        yield return new WaitForSeconds(2f);
        var doc = FindAnyObjectByType<UnityEngine.UIElements.UIDocument>();
        var cam = Camera.main.transform;
        Log("HUD objet=" + doc.name + " actif=" + doc.isActiveAndEnabled + " pos=" + doc.transform.position.ToString("F2") + " scale=" + doc.transform.lossyScale.ToString("F5"));
        Log("panel=" + doc.panelSettings.name + " mode=" + doc.panelSettings.renderMode + " taille=" + doc.worldSpaceSizeMode + " " + doc.worldSpaceSize);
        Log("camera pos=" + cam.position.ToString("F2") + " fwd=" + cam.forward.ToString("F2") + " distance HUD=" + Vector3.Distance(cam.position, doc.transform.position).ToString("F2"));
        var root = doc.rootVisualElement;
        Log("racine panel=" + (root.panel != null) + " worldBound=" + root.worldBound + " enfants=" + root.childCount);
        var follower = doc.GetComponent<HudFollower>();
        Log("follower actif=" + (follower != null && follower.enabled));
        foreach (var r in doc.GetComponentsInChildren<Renderer>()) Log("renderer " + r.name);
    }

    private IEnumerator Electrical(ScenarioDirector director)
    {
        director.StartDrill(4);
        Time.timeScale = 3f;
        yield return new WaitForSeconds(10f);
        Time.timeScale = 1f;
        var fault = FindAnyObjectByType<ElectricalFault>();
        Log("   appareil en panne : " + fault.Faulty);
        yield return Step("Toucher l'appareil (erreur)", () => FindAnyObjectByType<SparkingDevice>().Interact());
        yield return Step("Prendre la lampe", () => FindAnyObjectByType<Flashlight>().Interact());
        yield return Step("Couper les prises", () => Breaker("prises").Interact());
        Log("   appareil en panne après coupure : " + fault.Faulty);
        yield return Step("Alarme", () => FindAnyObjectByType<AlarmButton>().Interact());
        yield return Step("Rassurer le collègue", () => FindAnyObjectByType<PanickedColleague>().Interact());

        // Le joueur va au point de rassemblement
        Transform player = Camera.main.transform.root;
        player.position = GameObject.Find("Point de rassemblement").transform.position + new Vector3(0.5f, 0f, 0.5f);
        Log("   joueur téléporté au point de rassemblement");
        Time.timeScale = 4f;
        float t = 0f;
        while (sm.CompletedSteps < sm.Steps.Count && t < 45f) { t += Time.unscaledDeltaTime; yield return null; }
        Time.timeScale = 1f;
        foreach (MonoBehaviour b in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            if (b is IEvacuee e) Log("   " + e.DisplayName + " : à évacuer=" + e.MustEvacuate + " dehors=" + e.IsSafe + " pos=" + b.transform.position.ToString("F1"));
        Log("Étapes : " + sm.CompletedSteps + "/" + sm.Steps.Count);
        var score = FindAnyObjectByType<ScenarioScore>();
        Log("Score : " + score.Score + " note " + score.Grade + " erreurs " + score.Mistakes);
        yield return new WaitForSeconds(1f);
    }

    private IEnumerator Step(string label, System.Action action)
    {
        int before = sm.CompletedSteps;
        try { action(); }
        catch (System.Exception e) { Log("XX " + label + " : EXCEPTION " + e.Message); }
        yield return new WaitForSeconds(0.3f);
        Log(label + " -> étapes " + before + " -> " + sm.CompletedSteps + " | maintenant : " + Current());
    }

    private string Current() => sm.CompletedSteps < sm.Steps.Count ? sm.Steps[sm.CompletedSteps].id : "(fini)";

    private BadgeReader Reader(string step)
    {
        foreach (var r in FindObjectsByType<BadgeReader>(FindObjectsSortMode.None))
            if (Field(r, "stepId") == step) return r;
        return null;
    }

    private EquipmentItem Equipment(string id)
    {
        foreach (var e in FindObjectsByType<EquipmentItem>(FindObjectsSortMode.None))
            if (Field(e, "equipmentId").Trim().ToLowerInvariant() == id) return e;
        return null;
    }

    private Breaker Breaker(string id)
    {
        foreach (var b in FindObjectsByType<Breaker>(FindObjectsSortMode.None))
            if (b.Id == id) return b;
        return null;
    }

    private ChemicalBottle Bottle(Chemical c)
    {
        foreach (var b in FindObjectsByType<ChemicalBottle>(FindObjectsSortMode.None))
            if (b.Chemical == c) return b;
        return null;
    }

    private bool DoorOpen(string name)
    {
        var door = GameObject.Find(name);
        if (door == null) return false;
        Transform panel = door.transform.Find("Battant");
        return panel != null && panel.localPosition.magnitude > 0.5f;
    }

    private static string Field(Object o, string name)
    {
        var f = o.GetType().GetField(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        return f != null ? (string)f.GetValue(o) : "";
    }
}
