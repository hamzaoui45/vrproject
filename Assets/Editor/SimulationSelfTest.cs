using System.Collections.Generic;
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
    [MenuItem("Tools/VR/Self Test/Visee")] public static void Aim() => Run("aim");
    [MenuItem("Tools/VR/Self Test/Passer tache")] public static void Skip() => Run("skip");
    [MenuItem("Tools/VR/Self Test/Melanges et chauffe")] public static void Mixes() => Run("mix");
    [MenuItem("Tools/VR/Self Test/Incendie réaliste")] public static void Fire() => Run("fire");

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
        else if (mode == "fire") yield return Fire(director);
        else if (mode == "aim") yield return AimTest(director);
        else if (mode == "skip") yield return SkipTest(director);
        else if (mode == "mix") yield return MixTest(director);

        ScreenCapture.CaptureScreenshot("selftest_" + mode + ".png");
        yield return new WaitForSeconds(0.5f);
        Log("FIN DU TEST");
    }

    // Incendie : feu électrique forcé, porte bloquée forcée
    private IEnumerator Fire(ScenarioDirector director)
    {
        ScenarioDirector.ForceElectrical = true;
        ScenarioDirector.ForceBlocked = true;
        int index = -1;
        for (int i = 0; i < director.Scenarios.Count; i++) if (director.Scenarios[i].hazard == ScenarioDefinition.Hazard.Fire) index = i;
        director.StartDrill(index);

        float t0 = Time.time;
        while (!FireHazard.AnyBurning && Time.time - t0 < 50f) yield return null;
        Log("Feu allumé : " + FireHazard.AnyBurning + " | classe " + FireHazard.CurrentClass + " après " + (Time.time - t0).ToString("F0") + " s");
        FireHazard fire = null;
        foreach (var f in FindObjectsByType<FireHazard>(FindObjectsSortMode.None)) if (f.IsBurning) fire = f;
        var device = FindAnyObjectByType<SparkingDevice>();
        if (fire != null && device != null) Log("Distance feu - appareil : " + Vector3.Distance(Flat(fire.transform.position), Flat(device.transform.position)).ToString("F1") + " m");

        // Voix du collègue
        yield return new WaitForSeconds(3f);
        foreach (var v in FindObjectsByType<NPCVoice>(FindObjectsSortMode.None))
        {
            var src = v.GetComponentInChildren<AudioSource>();
            Log("Voix " + v.name + " : " + (src != null && src.clip != null ? "dernier clip " + src.clip.name + (src.isPlaying ? " (en cours)" : "") : "rien joué"));
        }

        // Mauvais extincteur (poudre sur feu électrique)
        int before = FindAnyObjectByType<ScenarioScore>() != null ? 0 : 0;
        if (fire != null) fire.Spray(0.5f, FireExtinguisher.Agent.Powder);
        Log("Poudre sur feu électrique : feu toujours actif " + fire.IsBurning);

        // Propagation
        yield return new WaitForSeconds(24f);
        Log("Foyers après 24 s : " + FireHazard.BurningCount);

        // Porte bloquée + fumée
        var door = FindAnyObjectByType<ScenarioDirector>();
        SlidingDoor labDoor = null;
        foreach (var d in FindObjectsByType<SlidingDoor>(FindObjectsSortMode.None)) if (d.name == "Porte du laboratoire") labDoor = d;
        Log("Porte du labo bloquée : " + (labDoor != null && labDoor.IsBlocked));
        var cam = Camera.main;
        cam.transform.root.position = new Vector3(-3f, cam.transform.root.position.y, 8f);   // le joueur dans le labo
        yield return new WaitForSeconds(28f);
        Log("Fumée : niveau " + SmokeLayer.Level.ToString("F2") + " | bas de la couche " + SmokeLayer.Bottom.ToString("F2") + " m | tête " + cam.transform.position.y.ToString("F2") + " m | dans la fumée " + SmokeLayer.PlayerInSmoke + " | brouillard " + RenderSettings.fog);
        ScreenCapture.CaptureScreenshot("selftest_fire_debout.png");
        yield return new WaitForSeconds(0.5f);
        var crouch = FindAnyObjectByType<CrouchControl>();
        if (crouch != null) crouch.Toggle();
        yield return new WaitForSeconds(1.5f);
        Log("Accroupi : tête " + cam.transform.position.y.ToString("F2") + " m | dans la fumée " + SmokeLayer.PlayerInSmoke);
        ScreenCapture.CaptureScreenshot("selftest_fire_accroupi.png");
        yield return new WaitForSeconds(0.5f);

        // Chemin d'évacuation des PNJ avec la porte bloquée
        var agentPath = new UnityEngine.AI.NavMeshPath();
        if (NavMesh.SamplePosition(new Vector3(-3f, 0f, 8f), out NavMeshHit a, 2f, NavMesh.AllAreas) &&
            NavMesh.SamplePosition(new Vector3(-18f, 0f, -1.5f), out NavMeshHit b, 3f, NavMesh.AllAreas))
        {
            NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, agentPath);
            float minX = 99f; bool viaExit = false;
            foreach (var c in agentPath.corners) { if (Mathf.Abs(c.x + 11f) < 1.2f && Mathf.Abs(c.z - SimulationBuilder.LabExitPos.z) < 1.2f) viaExit = true; }
            Log("Chemin labo -> rassemblement : " + agentPath.status + " | par l'issue de secours du labo : " + viaExit);
        }

        // Extinction au CO2 de tous les foyers + charge de l'extincteur
        FireExtinguisher co2 = null;
        foreach (var e in Resources.FindObjectsOfTypeAll<FireExtinguisher>()) if (e.gameObject.scene.IsValid() && e.Type == FireExtinguisher.Agent.CO2) co2 = e;
        Log("Extincteur CO2 trouvé : " + (co2 != null) + (co2 != null ? " | charge " + Mathf.RoundToInt(co2.Charge01 * 100) + " %" : ""));
        foreach (var f in FindObjectsByType<FireHazard>(FindObjectsSortMode.None))
            for (int k = 0; k < 40 && f.IsBurning; k++) { f.Spray(0.2f, FireExtinguisher.Agent.CO2); yield return null; }
        Log("Tous les foyers éteints : " + !FireHazard.AnyBurning);
        yield return new WaitForSeconds(1f);
        ScenarioDirector.ForceElectrical = false;
        ScenarioDirector.ForceBlocked = false;
    }

    private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    // Visée : la main vise un objet précis ; on vérifie que les filtres le gardent et le classent premier
    private IEnumerator AimTest(ScenarioDirector director)
    {
        director.StartDrill(1);
        yield return new WaitForSeconds(1f);
        NearFarInteractor hand = null;
        foreach (var nf in FindObjectsByType<NearFarInteractor>(FindObjectsSortMode.None))
            if (nf.transform.parent != null && nf.transform.parent.name.Contains("Right")) hand = nf;
        if (hand == null) { Log("XX pas de main droite"); yield break; }
        var los = hand.GetComponent<LineOfSightFilter>();
        var aimF = hand.GetComponent<AimTargetFilter>();
        var caster = hand.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactors.Casters.CurveInteractionCaster>();
        Transform aim = caster != null && caster.castOrigin != null ? caster.castOrigin : hand.transform;
        Log("Filtres : ligne de vue " + (los != null) + ", visée " + (aimF != null) + " | origine du rayon : " + aim.name);

        var all = new List<IXRInteractable>();
        foreach (var x in FindObjectsByType<XRBaseInteractable>(FindObjectsSortMode.None))
            if (!(x is UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.BaseTeleportationInteractable)) all.Add(x);

        yield return AimCase("Flacon NaOH (étagère, visé d'en dessous)", aim, los, aimF, hand, all, FindBottle(Chemical.NaOH), new Vector3(0f, -0.35f, 0.9f));
        PhoneKey samu = null; foreach (var k in FindObjectsByType<PhoneKey>(FindObjectsSortMode.None)) if (k.name.Contains("190")) samu = k;
        yield return AimCase("Touche 190 SAMU (lampe torche à côté)", aim, los, aimF, hand, all, samu, new Vector3(-0.25f, -0.2f, 0.6f));
        yield return AimCase("Badge (présentoir)", aim, los, aimF, hand, all, FindAnyObjectByType<BadgeCard>(), new Vector3(0.3f, -0.2f, 1.2f));
        Breaker sockets = null; foreach (var b in FindObjectsByType<Breaker>(FindObjectsSortMode.None)) if (b.name.ToLower().Contains("prise") || b.name.ToLower().Contains("socket")) sockets = b;
        yield return AimCase("Disjoncteur prises", aim, los, aimF, hand, all, sockets, new Vector3(0.1f, -0.25f, 1.0f));

        // Réserve : depuis l'allée, le premier objet touché par le rayon doit être le flacon (pas une boîte invisible)
        foreach (var chem in new[] { Chemical.HCl, Chemical.NaOH })
        {
            var bottle = FindBottle(chem);
            if (bottle == null) continue;
            Vector3 eye = new Vector3(bottle.transform.position.x, 1.35f, -5.95f);
            Vector3 aimAt = bottle.transform.position + Vector3.up * 0.1f;
            var hits2 = Physics.RaycastAll(eye, (aimAt - eye).normalized, 4f, ~LayerMask.GetMask("UI", "Ignore Raycast"), QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits2, (a, c) => a.distance.CompareTo(c.distance));
            string first = hits2.Length > 0 ? hits2[0].collider.name + (hits2[0].collider.GetComponentInParent<ChemicalBottle>() != null ? " (le flacon, OK)" : " (OBSTACLE)") : "rien";
            Log("Réserve, rayon vers " + chem + " : premier objet touché = " + first);
        }

        // À travers un mur : depuis l'accueil vers la blouse du vestiaire
        EquipmentItem coat = null; foreach (var e in FindObjectsByType<EquipmentItem>(FindObjectsSortMode.None)) if (e.name.Contains("Blouse")) coat = e;
        if (coat != null)
        {
            aim.position = new Vector3(7.0f, 1.3f, -4.0f);
            aim.rotation = Quaternion.LookRotation(coat.transform.position - aim.position);
            bool seen = los.Process((IXRHoverInteractor)hand, coat.GetComponent<XRBaseInteractable>());
            Log("Blouse visée À TRAVERS le mur depuis l'accueil : acceptée " + seen + " (attendu False)");
        }
        yield return null;
    }

    private IEnumerator SkipTest(ScenarioDirector director)
    {
        director.StartDrill(1);
        yield return new WaitForSeconds(1.5f);
        var score = FindAnyObjectByType<ScenarioScore>();

        // Panneau des tâches : plus de collider actif
        int uiCols = 0;
        foreach (var doc in FindObjectsByType<UnityEngine.UIElements.UIDocument>(FindObjectsSortMode.None))
            foreach (var c in doc.GetComponentsInChildren<Collider>()) if (c.enabled) uiCols++;
        Log("Colliders actifs sur le panneau des tâches : " + uiCols + " (attendu 0)");
        int ui = LayerMask.NameToLayer("UI");
        foreach (var far in FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Interactors.Casters.CurveInteractionCaster>(FindObjectsSortMode.None))
            Log("Rayon " + far.transform.parent.name + " : calque UI ignoré " + ((far.raycastMask.value & (1 << ui)) == 0));

        // Personnages : plus de matériau fil de fer
        int wire = 0;
        foreach (var smr in FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None))
            foreach (var m in smr.sharedMaterials) if (m != null && m.shader.name.Contains("SpatialMapping")) wire++;
        Log("Matériaux fil de fer restants sur les personnages : " + wire + " (attendu 0)");

        // Objets saisissables physiques
        int vel = 0, tot = 0;
        foreach (var g in FindObjectsByType<XRGrabInteractable>(FindObjectsSortMode.None))
            if (g.GetComponent<Rigidbody>() != null) { tot++; if (g.movementType == XRBaseInteractable.MovementType.VelocityTracking) vel++; }
        Log("Objets tenus physiques (ne traversent plus les murs) : " + vel + "/" + tot);

        // Tête dans un mur : le joueur est repoussé
        var origin = FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
        if (origin != null && origin.Camera != null)
        {
            Transform head = origin.Camera.transform;
            Vector3 dir = Vector3.zero; float wallDist = 0f;
            foreach (Vector3 d in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
                if (Physics.Raycast(head.position, d, out RaycastHit h, 6f, ~LayerMask.GetMask("UI", "Ignore Raycast"), QueryTriggerInteraction.Ignore)
                    && h.collider.attachedRigidbody == null) { dir = d; wallDist = h.distance; break; }
            if (dir != Vector3.zero)
            {
                var cc = origin.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                origin.transform.position += dir * (wallDist + 0.05f);   // la tête 5 cm DANS le mur
                Physics.SyncTransforms();
                if (cc != null) cc.enabled = true;
                yield return null; yield return null; yield return null; yield return null;
                bool inside = Physics.CheckSphere(head.position, 0.1f, ~LayerMask.GetMask("UI", "Ignore Raycast"), QueryTriggerInteraction.Ignore);
                Log("Tête poussée dans un mur (" + dir + ") : encore dedans après 4 images " + inside + " (attendu False) | rayon du corps " + (cc != null ? cc.radius.ToString("F2") : "-"));
                if (cc != null) cc.enabled = false;
                origin.transform.position -= dir * (wallDist + 0.3f);
                Physics.SyncTransforms();
                if (cc != null) cc.enabled = true;
            }
            else Log("XX pas de mur trouvé autour du joueur");
        }

        // Passer des tâches : -15 points chacune, le scénario continue
        float t0 = Time.time;
        while (!FireHazard.AnyBurning && Time.time - t0 < 50f) yield return null;
        var sm = ScenarioManager.Instance;
        Log("Feu allumé : " + FireHazard.AnyBurning + " | score " + score.Score + " | tâche : " + sm.Steps[sm.CompletedSteps].id);
        while (sm.CompletedSteps < sm.Steps.Count && sm.Steps[sm.CompletedSteps].id != "eteindre")
        {
            string id = sm.Steps[sm.CompletedSteps].id;
            sm.SkipCurrentStep();
            Log("Passée : " + id + " -> score " + score.Score + " | passées " + sm.SkippedCount);
        }
        int before = FireHazard.BurningCount;
        sm.SkipCurrentStep();
        Log("Passée : eteindre -> propagation arrêtée " + FireHazard.SpreadStopped + " | score " + score.Score + " | tâche suivante : " + sm.Steps[sm.CompletedSteps].id);
        yield return new WaitForSeconds(30f);
        Log("Foyers avant " + before + " / 30 s après " + FireHazard.BurningCount + " (pas de nouveaux foyers)");
        var tech = FindAnyObjectByType<NPCRoam>();
        Vector3 p0 = tech != null ? tech.transform.position : Vector3.zero;
        sm.SkipCurrentStep();
        yield return new WaitForSeconds(8f);
        if (tech != null) Log("Technicien après « secourir » passée : a bougé de " + Vector3.Distance(p0, tech.transform.position).ToString("F1") + " m");
        Log("Liste : " + sm.CompletedSteps + "/" + sm.Steps.Count + " | score " + score.Score + " | note " + score.Grade);
    }

    private IEnumerator MixTest(ScenarioDirector director)
    {
        director.StartWorkday();
        yield return new WaitForSeconds(1f);
        if (VentilationSystem.Instance != null) VentilationSystem.Instance.SetMode(VentilationSystem.Mode.Normal);
        var st = FindAnyObjectByType<MixingStation>();
        Log("Tâches de la journée : " + ScenarioManager.Instance.Steps.Count + " | dernière : " + ScenarioManager.Instance.Steps[ScenarioManager.Instance.Steps.Count - 1].description);
        Time.timeScale = 6f;

        yield return MixCase(st, "1. HCl + NaOH puis chauffe LOW jusqu'à 60 °C puis OFF", new[] { Chemical.HCl, Chemical.NaOH }, 1, 60f, true);
        yield return MixCase(st, "2. Javel + HCl", new[] { Chemical.Javel, Chemical.HCl }, 0, 0f, false);
        yield return MixCase(st, "3. Javel + ammoniaque", new[] { Chemical.Javel, Chemical.Ammoniaque }, 0, 0f, false);
        yield return MixCase(st, "4. HCl + ammoniaque", new[] { Chemical.HCl, Chemical.Ammoniaque }, 0, 0f, false);
        yield return MixCase(st, "5. Javel seule chauffée", new[] { Chemical.Javel }, 2, 45f, false);
        yield return MixCase(st, "6. Ammoniaque chauffée (ventilation ON)", new[] { Chemical.Ammoniaque }, 1, 40f, false);
        yield return MixCase(st, "7. HCl + NaOH chauffé HIGH jusqu'à ébullition (+16 s)", new[] { Chemical.HCl, Chemical.NaOH }, 2, 100f, false, 16f);
        yield return MixCase(st, "8. Éthanol chauffé HIGH", new[] { Chemical.Ethanol }, 2, 80f, false);
        yield return new WaitForSeconds(2f);
        var fh = FindAnyObjectByType<FireHazard>();
        Log("Feu allumé après l'éthanol : " + FireHazard.AnyBurning + (fh != null ? " à " + fh.transform.position.ToString("F1") + " (hotte " + st.transform.position.ToString("F1") + ")" : ""));
        Time.timeScale = 1f;
    }

    private IEnumerator MixCase(MixingStation st, string label, Chemical[] chems, int heater, float untilTemp, bool switchOff, float extraSeconds = 0f)
    {
        st.Rinse();
        yield return null;
        int mistakesBefore = 0; foreach (var e in ScenarioManager.Instance.History) if (!e.ok) mistakesBefore++;
        foreach (var c in chems)
        {
            ChemicalBottle b = null;
            foreach (var x in Resources.FindObjectsOfTypeAll<ChemicalBottle>()) if (x.gameObject.scene.IsValid() && x.Chemical == c) b = x;
            if (b != null) st.PourBottle(b);
            yield return null;
        }
        if (heater > 0)
        {
            st.SetHeater(heater);
            float t0 = Time.time;
            while (!st.Failed && st.Temperature < untilTemp - 0.5f && Time.time - t0 < 120f) yield return null;
            if (extraSeconds > 0f) { float t1 = Time.time; while (!st.Failed && Time.time - t1 < extraSeconds) yield return null; }
            if (switchOff) st.SetHeater(0);
        }
        yield return null;
        int mistakesAfter = 0; foreach (var e in ScenarioManager.Instance.History) if (!e.ok) mistakesAfter++;
        Log(label + " -> " + Mathf.RoundToInt(st.Temperature) + " °C, pH " + Mathf.RoundToInt(st.PH) + ", échec " + st.Failed + ", neutralisé " + st.Neutralized + ", erreurs +" + (mistakesAfter - mistakesBefore) + " | « " + st.LastEvent + " »");
    }

    private Component FindBottle(Chemical c)
    {
        foreach (var b in FindObjectsByType<ChemicalBottle>(FindObjectsSortMode.None)) if (b.Chemical == c) return b;
        return null;
    }

    // Place l'origine du rayon devant la cible (décalage dans le repère « devant l'objet ») et vise son centre
    private IEnumerator AimCase(string label, Transform aim, LineOfSightFilter los, AimTargetFilter aimF, NearFarInteractor hand, List<IXRInteractable> all, Component target, Vector3 offset)
    {
        if (target == null) { Log("XX " + label + " : introuvable"); yield break; }
        Bounds b = new Bounds(target.transform.position, Vector3.zero);
        foreach (var c in target.GetComponentsInChildren<Collider>()) if (!c.isTrigger) b.Encapsulate(c.bounds);
        Camera cam = Camera.main;
        // devant l'objet = du côté de la pièce : on part de la direction objet -> centre de la pièce la plus dégagée
        Vector3 front = target.transform.forward;
        Vector3 from = b.center + front * offset.z + Vector3.up * offset.y + Vector3.Cross(Vector3.up, front) * offset.x;
        if (Physics.Linecast(from, b.center, out RaycastHit block) && !block.collider.transform.IsChildOf(target.transform))
        {
            front = -front;   // l'avant était contre le mur : on essaie l'autre côté
            from = b.center + front * offset.z + Vector3.up * offset.y + Vector3.Cross(Vector3.up, front) * offset.x;
        }
        aim.position = from;
        aim.rotation = Quaternion.LookRotation(b.center - from);
        XRBaseInteractable xi = target.GetComponentInParent<XRBaseInteractable>();
        bool visible = los == null || los.Process((IXRHoverInteractor)hand, xi);
        // candidats : tout ce qui est dans un cône de 14° (comme le vrai rayon)
        var cands = new List<IXRInteractable>();
        foreach (var x in all)
        {
            Vector3 to = ((Component)x).transform.position - from;
            if (to.magnitude < 6f && Vector3.Angle(aim.forward, to) < 20f && (los == null || los.Process((IXRHoverInteractor)hand, (IXRHoverInteractable)x))) cands.Add(x);
        }
        if (!cands.Contains(xi)) cands.Add(xi);
        var ranked = new List<IXRInteractable>();
        if (aimF != null) aimF.Process(hand, cands, ranked); else ranked.AddRange(cands);
        string first = ranked.Count > 0 ? ((Component)ranked[0]).name : "-";
        string prompt = target.GetComponentInParent<IInteractable>()?.Prompt;
        Log(label + " : visible " + visible + " | choisi en premier : " + first + (ranked.Count > 0 && ReferenceEquals(ranked[0], xi) ? " (OK)" : " (FAUX, attendu " + target.name + ")")
            + " | candidats " + cands.Count + " | prompt « " + prompt + " »");
        yield return null;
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

        // Visée tolérante : le badge est visé depuis l'accueil, la blouse derrière le mur ne l'est pas
        var los = FindAnyObjectByType<LineOfSightFilter>();
        if (los != null && origin != null)
        {
            origin.transform.position = new Vector3(7.0f, origin.transform.position.y, -5.0f);
            yield return new WaitForSeconds(0.3f);
            var nf = los.GetComponent<NearFarInteractor>();
            var badge = FindAnyObjectByType<BadgeCard>();
            EquipmentItem coat = null;
            foreach (var e in FindObjectsByType<EquipmentItem>(FindObjectsSortMode.None)) if (e.name.Contains("Blouse")) coat = e;
            bool seesBadge = badge != null && los.Process((IXRHoverInteractor)nf, badge.GetComponent<XRBaseInteractable>());
            bool seesCoat = coat != null && los.Process((IXRHoverInteractor)nf, coat.GetComponent<XRBaseInteractable>());
            Log("Ligne de vue depuis l'accueil (main " + los.transform.position.ToString("F1") + ") : badge visible " + seesBadge + " | blouse derrière le mur visible " + seesCoat);
            origin.transform.position = new Vector3(3.0f, origin.transform.position.y, -4.0f);
            yield return new WaitForSeconds(0.3f);
            bool coatNear = coat != null && los.Process((IXRHoverInteractor)nf, coat.GetComponent<XRBaseInteractable>());
            Log("Depuis le vestiaire : blouse visible " + coatNear);
        }

        // Saisie réelle avec la main droite (objet physique « velocity tracking ») : l'objet suit la main
        var manager = FindAnyObjectByType<XRInteractionManager>();
        NearFarInteractor rightHand = null;
        foreach (var nf2 in FindObjectsByType<NearFarInteractor>(FindObjectsSortMode.None))
            if (nf2.transform.parent != null && nf2.transform.parent.name.Contains("Right")) rightHand = nf2;
        var goggles = FindAnyObjectByType<EquipmentItem>();
        XRGrabInteractable grabbed = null;
        float bestD = 4f;
        foreach (var g in FindObjectsByType<XRGrabInteractable>(FindObjectsSortMode.None))
        {
            if (rightHand == null || g.GetComponent<Rigidbody>() == null || g.isSelected) continue;
            float d = Vector3.Distance(g.transform.position, rightHand.transform.position);
            if (d < bestD) { bestD = d; grabbed = g; }
        }
        if (manager != null && rightHand != null && grabbed != null)
        {
            // la main est pointée vers l'objet (comme un joueur qui le vise)
            var cst = rightHand.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactors.Casters.CurveInteractionCaster>();
            if (cst != null && cst.castOrigin != null) cst.castOrigin.rotation = Quaternion.LookRotation(grabbed.transform.position - cst.castOrigin.position);
            Vector3 start = grabbed.transform.position;
            manager.SelectEnter((IXRSelectInteractor)rightHand, (IXRSelectInteractable)grabbed);
            yield return new WaitForSeconds(1f);
            float gap = -1f;
            if (grabbed.isSelected)
            {
                Transform attach = rightHand.GetAttachTransform(grabbed);
                gap = Vector3.Distance(grabbed.GetAttachTransform(rightHand).position, attach.position);
            }
            Log("Saisie de « " + grabbed.name + " » : tenu " + grabbed.isSelected + " | mode " + grabbed.movementType + " | écart objet-main " + gap.ToString("F2") + " m | déplacé de " + Vector3.Distance(start, grabbed.transform.position).ToString("F1") + " m");
            if (grabbed.isSelected) manager.SelectExit((IXRSelectInteractor)rightHand, (IXRSelectInteractable)grabbed);
            yield return new WaitForSeconds(1f);
            Log("Lâché : tenu " + grabbed.isSelected + " | tombe/repose à " + grabbed.transform.position.ToString("F2"));
        }
        else Log("XX test de saisie impossible");

        // Déplacement : le corps bute contre un mur
        var body = origin != null ? origin.GetComponent<CharacterController>() : null;
        if (body != null)
        {
            Vector3 p0 = origin.transform.position;
            for (int i = 0; i < 60; i++) { body.Move(Vector3.left * 0.1f); yield return null; }
            Log("Marche 6 m vers un mur : avancé de " + Vector3.Distance(p0, origin.transform.position).ToString("F1") + " m (bloqué par le mur si < 6)");
        }

        // Sockets
        foreach (var s in FindObjectsByType<XRSocketInteractor>(FindObjectsSortMode.None))
            Log("Socket " + s.name + " : " + (s.hasSelection ? "contient " + s.interactablesSelected[0].transform.name : "vide"));

        // Filtrage par Interaction Layers (cours ch.6 §3.2) : chaque socket n'accepte que son type d'objet
        if (manager != null)
        {
            var testObjs = new List<XRGrabInteractable>();
            foreach (var b in FindObjectsByType<ChemicalBottle>(FindObjectsSortMode.None)) { testObjs.Add(b.GetComponent<XRGrabInteractable>()); break; }
            foreach (var fe in Resources.FindObjectsOfTypeAll<FireExtinguisher>()) if (fe.gameObject.scene.IsValid()) { testObjs.Add(fe.GetComponent<XRGrabInteractable>()); break; }
            var lamp = FindAnyObjectByType<Flashlight>(); if (lamp != null) testObjs.Add(lamp.GetComponent<XRGrabInteractable>());
            int ok = 0, refused = 0;
            foreach (var s in FindObjectsByType<XRSocketInteractor>(FindObjectsSortMode.None))
            {
                var line = new StringBuilder("Socket " + s.name + " :");
                foreach (var o in testObjs)
                {
                    if (o == null) continue;
                    bool overlap = (s.interactionLayers.value & o.interactionLayers.value) != 0;
                    line.Append(" " + o.name + (overlap ? " ACCEPTÉ" : " refusé") + ";");
                    if (overlap) ok++; else refused++;
                }
                Log(line.ToString());
            }
            Log("Couples socket/objet : " + ok + " acceptés, " + refused + " refusés");
        }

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
            Vector3 home = bracket.transform.position;
            // Comme un joueur : la main droite saisit l'extincteur (il quitte le support)
            if (origin != null) { origin.transform.position = home + new Vector3(0f, 0f, -1.2f) - Vector3.up * (home.y - origin.transform.position.y); }
            yield return new WaitForSeconds(0.3f);
            var cst2 = rightHand.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactors.Casters.CurveInteractionCaster>();
            if (cst2 != null && cst2.castOrigin != null) cst2.castOrigin.rotation = Quaternion.LookRotation(ext.transform.position + Vector3.up * 0.3f - cst2.castOrigin.position);   // la main vise l'extincteur
            Log("   avant : main tient " + rightHand.interactablesSelected.Count + " | possible " + manager.IsSelectPossible((IXRSelectInteractor)rightHand, (IXRSelectInteractable)ext) + " | ext " + ext.transform.name + " actif " + ext.transform.gameObject.activeInHierarchy);
            manager.SelectEnter((IXRSelectInteractor)rightHand, (IXRSelectInteractable)ext);
            Log("   juste après : dans la main " + rightHand.IsSelecting((IXRSelectInteractable)ext) + " | support " + bracket.hasSelection);
            yield return null;
            Log("   1 image après : dans la main " + rightHand.IsSelecting((IXRSelectInteractable)ext) + " | support " + bracket.hasSelection);
            yield return new WaitForSeconds(1f);
            Log("Extincteur pris en main : dans la main " + rightHand.IsSelecting((IXRSelectInteractable)ext) + " | support " + (bracket.hasSelection ? "occupé" : "vide"));
            // On le lâche dans la zone du support : il s'y range
            manager.SelectExit((IXRSelectInteractor)rightHand, (IXRSelectInteractable)ext);
            Vector3 zoneCenter = bracket.transform.TransformPoint(bracket.GetComponent<SphereCollider>().center);
            var extRb = ext.transform.GetComponent<Rigidbody>();
            if (extRb != null) { extRb.linearVelocity = Vector3.zero; extRb.angularVelocity = Vector3.zero; extRb.position = zoneCenter; }
            ext.transform.position = zoneCenter;   // relâché dans la zone du support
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
        if (!wrongMix)
        {
            hood.SetHeater(1);
            Time.timeScale = 6f;
            float th = 0f;
            while (hood.Temperature < 60f && th < 20f) { th += Time.unscaledDeltaTime; yield return null; }
            Time.timeScale = 1f;
            yield return Step("Chauffe 60 °C puis OFF (" + Mathf.RoundToInt(hood.Temperature) + " °C)", () => hood.SetHeater(0));
        }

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
        Log("   lightmaps : " + LightmapSettings.lightmaps.Length + " | noir : " + BakedLighting.IsOff);
        Transform me = Camera.main.transform.root;
        Vector3 home = me.position;
        me.position = GameObject.Find("Point de rassemblement").transform.position + new Vector3(3f, 0f, 3f);
        yield return null; yield return null;
        ScreenCapture.CaptureScreenshot("selftest_panne_dehors_sans_alarme.png");
        yield return new WaitForSeconds(0.5f);
        me.position = home;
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
        yield return null; yield return null;
        ScreenCapture.CaptureScreenshot("selftest_panne_dehors_alarme.png");
        Log("   soleil : " + (RenderSettings.sun != null ? RenderSettings.sun.color + " x" + RenderSettings.sun.intensity : "aucun") + " | ambiance " + RenderSettings.ambientMode + " | brouillard " + RenderSettings.fog + " " + RenderSettings.fogColor);
        yield return new WaitForSeconds(0.5f);
        Time.timeScale = 4f;
        float t = 0f;
        while (sm.CompletedSteps < sm.Steps.Count && t < 45f) { t += Time.unscaledDeltaTime; yield return null; }
        Time.timeScale = 1f;
        foreach (MonoBehaviour b in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            if (b is IEvacuee e) Log("   " + e.DisplayName + " : à évacuer=" + e.MustEvacuate + " dehors=" + e.IsSafe + " pos=" + b.transform.position.ToString("F1"));
        Log("Étapes : " + sm.CompletedSteps + "/" + sm.Steps.Count);
        var score = FindAnyObjectByType<ScenarioScore>();
        Log("Score : " + score.Score + " note " + score.Grade + " erreurs " + score.Mistakes);
        yield return new WaitForSeconds(0.5f);
        var sh = RenderSettings.ambientProbe;
        Log("   fin : soleil " + (RenderSettings.sun != null ? RenderSettings.sun.color + " x" + RenderSettings.sun.intensity + " actif " + RenderSettings.sun.enabled : "aucun")
            + " | ambiance SH0 r" + sh[0, 0].ToString("F2") + " g" + sh[1, 0].ToString("F2") + " b" + sh[2, 0].ToString("F2")
            + " | brouillard " + RenderSettings.fog + " " + RenderSettings.fogColor + " d" + RenderSettings.fogDensity + " | reflet " + RenderSettings.reflectionIntensity);
        yield return new WaitForSeconds(0.5f);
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
