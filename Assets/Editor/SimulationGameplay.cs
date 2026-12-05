using System.Collections.Generic;
using System.IO;
using TMPro;
using Unity.AI.Navigation;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UIElements;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Menu Tools > VR > Build Full Simulation
// Construit toute la simulation dans la scène VR ouverte : nouvelles pièces, journée de travail,
// urgences, hotte, ventilation, tableau électrique, badges, signalisation d'évacuation, puis recuit du NavMesh.
// Relançable : l'ancien objet "Simulation" est supprimé et reconstruit.
public static partial class SimulationBuilder
{
    private const string RootName = "Simulation";
    private const string ScenarioFolder = "Assets/Scenarios";
    private static readonly List<string> report = new List<string>();

    [MenuItem("Tools/VR/Build Full Simulation")]
    public static void Build()
    {
        report.Clear();
        var scene = EditorSceneManager.GetActiveScene();

        // Nettoyage d'une construction précédente
        foreach (string name in new[] { RootName, "Collègue", "Emergency Systems" })
        {
            GameObject old = Kit.Find(name);
            if (old != null) Object.DestroyImmediate(old);
        }

        CreateMaterials();
        Kit.EnsureFolder(ScenarioFolder);

        // ---------- Références existantes ----------
        XROrigin origin = Kit.First<XROrigin>();
        NPCRoam technician = Kit.First<NPCRoam>();
        LabAccident accident = Kit.First<LabAccident>();
        BreakableFlask flask = Kit.First<BreakableFlask>();
        AlarmButton alarm = Kit.First<AlarmButton>();
        ScenarioManager manager = Kit.First<ScenarioManager>();
        TaskListUI taskUI = Kit.First<TaskListUI>();
        ModeSwitcher modeSwitcher = Kit.First<ModeSwitcher>();
        if (origin == null || technician == null || manager == null)
        {
            Debug.LogError("Ouvrez la scène VR (XR Origin, NPC et ScenarioManager nécessaires).");
            return;
        }

        var root = new GameObject(RootName).transform;

        // ---------- 1. Bâtiment ----------
        ClearLabDoorway();
        BuildBuilding(root);
        BuildLabEmergencyExit(root);
        Physics.SyncTransforms();

        // ---------- 2. Scénarios ----------
        ScenarioDefinition workday = CreateWorkday();
        List<ScenarioDefinition> emergencies = CreateEmergencies();
        ScenarioDefinition toxic = CreateToxicRelease();
        AssetDatabase.SaveAssets();

        // ---------- 3. Systèmes du bâtiment ----------
        var systems = new GameObject("Systèmes").transform;
        systems.SetParent(root, false);
        systems.gameObject.AddComponent<VentilationSystem>();
        ScenarioDirector director = systems.gameObject.AddComponent<ScenarioDirector>();

        // ---------- 4. Labo ----------
        Transform lab = Kit.Group(root, "Équipements du labo", Vector3.zero).transform;
        Vector3 accidentPos = flask != null ? flask.transform.position : new Vector3(2.5f, 1f, 5.8f);

        BuildCeilingFans(lab);
        ToxicCloud cloud;
        BuildFumeHood(lab, director, toxic, out cloud);
        ExtractionButtonAt(lab, new Vector3(2.12f, 1.4f, 1.0f), Vector3.left);
        PhoneAt(lab, new Vector3(2.12f, 1.35f, 2.5f), Vector3.left);
        GasLeak gas = BuildGasLeak(lab, accidentPos);
        LightSwitch lightSwitch = LightSwitchAt(lab, new Vector3(1.35f, 1.2f, 0.13f), Vector3.forward, gas);
        BuildFlashlight(lab, new Vector3(2.12f, 1.1f, 3.5f), Vector3.left);
        List<RaycastHit> wallsNearAccident = Walls(Kit.FloorPoint(accidentPos));
        // Douche oculaire à l'entrée du labo, à côté de la hotte (poste de sécurité)
        EyewashStation eyewash = BuildEyewash(lab, new RaycastHit { point = new Vector3(-6.375f, 1.3f, 3.65f), normal = Vector3.right });
        BuildWindow(lab, Pick(wallsNearAccident, 1, accidentPos), gas);
        ElectricalFault fault = BuildSparkingDevice(lab, accidentPos);
        Kit.Set(lightSwitch, "power", fault);
        Kit.Set(technician, "eyewash", eyewash);

        // ---------- 5. Pièces de l'extension ----------
        BuildPowerPanel(root, fault, cloud, gas);
        BuildBottles(root);
        MovePPE();

        // Le feu : fumée, et il reste visible pendant une panne
        GameObject fireObject = Kit.Find("Fire Hazard");
        GameObject extinguisher = Kit.Find("Extincteur");
        if (fireObject != null) AddSmoke(fireObject);
        UpgradeExtinguisher(extinguisher);
        Decor(root);
        if (alarm != null && alarm.GetComponent<BlackoutImmune>() == null) alarm.gameObject.AddComponent<BlackoutImmune>();
        if (fireObject != null && fireObject.GetComponent<BlackoutImmune>() == null) fireObject.AddComponent<BlackoutImmune>();

        // ---------- 6. Départ à l'accueil, panneau de choix ----------
        Vector3 start = new Vector3(9.3f, FloorTop, -3.2f);
        origin.transform.SetPositionAndRotation(start, Quaternion.Euler(0f, 270f, 0f));
        GameObject desktopPlayer = Kit.Find("Player");
        if (desktopPlayer != null) desktopPlayer.transform.SetPositionAndRotation(start + Vector3.up * 1f, Quaternion.Euler(0f, 270f, 0f));
        BuildStartBoard(root, director, workday, emergencies);

        // ---------- 7. Évacuation ----------
        Transform exitPoint = new SerializedObject(technician).FindProperty("exitPoint").objectReferenceValue as Transform;
        if (exitPoint == null) { exitPoint = new GameObject("Sortie (evacuation)").transform; Kit.Set(technician, "exitPoint", exitPoint); }
        exitPoint.position = AssemblyPosition + new Vector3(1f, 0f, 0f);
        BuildAssemblyPoint(root);
        ExitSigns(root);

        // ---------- 8. NavMesh (nouvelles pièces + extérieur) ----------
        BakeNavMesh();
        BuildExitArrows(root);

        // ---------- 9. Collègue ----------
        PanickedColleague colleague = BuildColleague(technician, exitPoint, accidentPos);

        // ---------- 10. Directeur ----------
        var dso = new SerializedObject(director);
        dso.FindProperty("workday").objectReferenceValue = workday;
        SetList(dso.FindProperty("scenarios"), emergencies.ConvertAll(s => (Object)s));
        dso.FindProperty("technician").objectReferenceValue = technician;
        dso.FindProperty("colleague").objectReferenceValue = colleague;
        dso.FindProperty("accident").objectReferenceValue = accident;
        SetList(dso.FindProperty("fireObjects"), new List<Object> { fireObject, extinguisher });
        dso.FindProperty("gasLeak").objectReferenceValue = gas;
        dso.FindProperty("electricalFault").objectReferenceValue = fault;
        dso.ApplyModifiedPropertiesWithoutUndo();

        // ---------- Réalisme : CO2, couloir enfumé, fumée, accroupi, voix ----------
        GameObject co2 = BuildExtinguishers(root, extinguisher);
        GameObject blocked = BuildBlockedPath(root);
        WireRealism(director, blocked, co2);
        BuildSmokeAndCrouch(systems, origin);
        BuildVoices();

        SetupVRHud(taskUI, modeSwitcher);
        TuneMovementAndGrabbing();
        BuildTeleportation(root);
        BuildSockets(root, extinguisher);

        // ---------- 11. Manettes VR : sélection = même action que la touche E ----------
        foreach (var b in Kit.All<ScenarioButton>()) Kit.ConnectSelect(b.gameObject, b.Interact);
        foreach (var k in Kit.All<PhoneKey>()) Kit.ConnectSelect(k.gameObject, k.Interact);
        foreach (var v in Kit.All<GasValve>()) Kit.ConnectSelect(v.gameObject, v.Interact);
        foreach (var w in Kit.All<LabWindow>()) Kit.ConnectSelect(w.gameObject, w.Interact);
        foreach (var s in Kit.All<LightSwitch>()) Kit.ConnectSelect(s.gameObject, s.Interact);
        foreach (var e in Kit.All<EyewashStation>()) Kit.ConnectSelect(e.gameObject, e.Interact);
        foreach (var d in Kit.All<SparkingDevice>()) Kit.ConnectSelect(d.gameObject, d.Interact);
        foreach (var c in Kit.All<PanickedColleague>()) Kit.ConnectSelect(c.gameObject, c.Interact);
        foreach (var r in Kit.All<BadgeReader>()) Kit.ConnectSelect(r.gameObject, r.Interact);
        foreach (var br in Kit.All<Breaker>()) Kit.ConnectSelect(br.gameObject, br.Interact);
        foreach (var x in Kit.All<ExtractionButton>()) Kit.ConnectSelect(x.gameObject, x.Interact);
        foreach (var m in Kit.All<MixingStation>()) Kit.ConnectSelect(m.gameObject, m.Interact);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        report.Insert(0, "Simulation construite");
        File.WriteAllText("simulation_build.txt", string.Join("\n", report));
        Debug.Log(string.Join("\n", report));
    }

    // =====================================================================
    // Scénarios (assets ScriptableObject)
    // =====================================================================

    private static ScenarioDefinition CreateWorkday()
    {
        return Scenario("0_JourneeDeTravail", "Journée de travail", ScenarioDefinition.Hazard.None, 900f, "198",
            "Vous commencez votre journée au laboratoire de chimie. Votre badge est sur le présentoir lumineux à côté de la porte sécurisée. Suivez la liste des tâches et restez vigilant : un incident peut arriver à tout moment.",
            true,
            ("badge_entree", "Accueil : prendre votre badge (présentoir jaune) et badger"),
            ("lunettes", "Vestiaire : mettre les lunettes"),
            ("gants", "Vestiaire : enfiler les gants"),
            ("blouse", "Vestiaire : mettre la blouse"),
            ("ventilation", "Local technique : enclencher la ventilation"),
            ("prendre_hcl", "Réserve : prendre l'acide chlorhydrique (HCl)"),
            ("prendre_naoh", "Réserve : prendre la soude (NaOH)"),
            ("badge_labo", "Badger pour entrer au laboratoire"),
            ("melange", "Hotte : verser HCl puis NaOH (neutralisation)"));
    }

    private static List<ScenarioDefinition> CreateEmergencies()
    {
        return new List<ScenarioDefinition>
        {
            Scenario("1_FuiteChimique", "Fuite chimique", ScenarioDefinition.Hazard.ChemicalSpill, 360f, "190",
                "Un produit toxique s'est renversé. Protégez-vous avant d'approcher, donnez l'alerte, secourez la victime, contenez la fuite puis évacuez.", false,
                ("lunettes", "Mettre les lunettes de protection"),
                ("gants", "Enfiler les gants"),
                ("blouse", "Mettre la blouse"),
                ("alarme", "Déclencher l'alarme"),
                ("secourir", "Secourir le technicien"),
                ("evacuer", "Évacuer le technicien vers l'extérieur"),
                ("appeler", "Appeler le service d'urgence adapté"),
                ("absorber", "Absorber le produit avec le kit"),
                ("rassemblement", "Rejoindre le point de rassemblement")),

            Scenario("2_Incendie", "Incendie", ScenarioDefinition.Hazard.Fire, 300f, "198",
                "Un départ de feu se déclare près de la paillasse. Alertez, appelez les secours, éteignez le feu tant qu'il est petit, mettez la victime à l'abri et évacuez.", false,
                ("alarme", "Déclencher l'alarme"),
                ("appeler", "Appeler le service d'urgence adapté"),
                ("eteindre", "Éteindre le feu avec l'extincteur"),
                ("secourir", "Secourir le technicien"),
                ("evacuer", "Évacuer le technicien vers l'extérieur"),
                ("rassemblement", "Rejoindre le point de rassemblement")),

            Scenario("3_FuiteGaz", "Fuite de gaz", ScenarioDefinition.Hazard.GasLeak, 300f, "198",
                "Une odeur de gaz se répand dans le labo. Coupez l'arrivée de gaz, aérez, ne provoquez aucune étincelle, puis évacuez tout le monde.", false,
                ("fermer_gaz", "Fermer la vanne de gaz"),
                ("aerer", "Ouvrir la fenêtre pour aérer"),
                ("alarme", "Déclencher l'alarme"),
                ("appeler", "Appeler le service d'urgence adapté"),
                ("rassemblement", "Rejoindre le point de rassemblement")),

            Scenario("4_ProjectionOculaire", "Projection dans les yeux", ScenarioDefinition.Hazard.EyeSplash, 240f, "190",
                "Le technicien a reçu du produit dans les yeux. Guidez-le vers la douche oculaire, rincez, appelez les secours et accompagnez-le dehors.", false,
                ("guider", "Guider le technicien vers la douche oculaire"),
                ("rincer", "Rincer ses yeux à la douche oculaire"),
                ("appeler", "Appeler le service d'urgence adapté"),
                ("evacuer", "Accompagner le technicien vers l'extérieur")),

            Scenario("5_PanneElectrique", "Panne électrique", ScenarioDefinition.Hazard.Electrical, 300f, "198",
                "Un appareil fait des étincelles et le courant saute. Ne touchez pas l'appareil : prenez la lampe torche, coupez les prises au local technique, alertez et évacuez.", false,
                ("lampe", "Prendre la lampe torche (près de la porte du labo)"),
                ("couper", "Local technique : couper les prises des paillasses"),
                ("alarme", "Déclencher l'alarme"),
                ("rassemblement", "Évacuer en suivant les panneaux SORTIE")),
        };
    }

    private static ScenarioDefinition CreateToxicRelease()
    {
        return Scenario("6_DegagementToxique", "Dégagement toxique", ScenarioDefinition.Hazard.ToxicRelease, 240f, "198",
            "Le mélange a libéré un gaz toxique (chlore). Alertez, lancez l'extraction d'urgence, appelez les secours et faites sortir tout le monde.", false,
            ("alarme", "Déclencher l'alarme"),
            ("extraction", "Activer l'extraction d'urgence (près de la porte)"),
            ("appeler", "Appeler le service d'urgence adapté"),
            ("rassemblement", "Rejoindre le point de rassemblement"));
    }

    private static ScenarioDefinition Scenario(string file, string title, ScenarioDefinition.Hazard hazard, float time,
        string number, string briefing, bool isWorkday, params (string id, string text)[] steps)
    {
        string path = ScenarioFolder + "/" + file + ".asset";
        var def = AssetDatabase.LoadAssetAtPath<ScenarioDefinition>(path);
        if (def == null)
        {
            def = ScriptableObject.CreateInstance<ScenarioDefinition>();
            AssetDatabase.CreateAsset(def, path);
        }
        def.title = title;
        def.hazard = hazard;
        def.timeLimit = time;
        def.emergencyNumber = number;
        def.briefing = briefing;
        def.isWorkday = isWorkday;
        def.steps = new List<ScenarioManager.Step>();
        foreach (var s in steps) def.steps.Add(new ScenarioManager.Step { id = s.id, description = s.text });
        EditorUtility.SetDirty(def);
        return def;
    }

    // =====================================================================
    // Panneau d'accueil
    // =====================================================================

    private static void BuildStartBoard(Transform parent, ScenarioDirector director, ScenarioDefinition workday, List<ScenarioDefinition> drills)
    {
        GameObject board = Kit.Group(parent, "Panneau d'accueil", boardAnchor.position, 90f);
        Material buttonBlue = Kit.Mat("Bouton", new Color(0.12f, 0.35f, 0.75f), 0.5f, 0f, new Color(0.02f, 0.06f, 0.15f));
        Material buttonGreen = Kit.Mat("Bouton_Vert", new Color(0.1f, 0.55f, 0.25f), 0.5f, 0f, new Color(0.02f, 0.12f, 0.04f));

        Kit.Box(board, "Panneau", new Vector3(0f, 1.5f, 0f), new Vector3(1.5f, 1.3f, 0.04f), white, true);
        Kit.Box(board, "Bandeau", new Vector3(0f, 2.05f, 0.022f), new Vector3(1.5f, 0.2f, 0.005f), signBlue, false);
        Kit.Box(board, "Pied G", new Vector3(-0.6f, 0.42f, -0.02f), new Vector3(0.05f, 0.85f, 0.05f), metalGrey, false);
        Kit.Box(board, "Pied D", new Vector3(0.6f, 0.42f, -0.02f), new Vector3(0.05f, 0.85f, 0.05f), metalGrey, false);
        Kit.Box(board, "Socle", new Vector3(0f, 0.02f, -0.02f), new Vector3(1.4f, 0.04f, 0.4f), metalGrey, false);

        TMP_Text title = Kit.Label(board.transform, "SIMULATION - LABORATOIRE", new Vector3(0f, 2.05f, 0.026f), new Vector2(1.4f, 0.14f), Color.white, 0.12f);
        TMP_Text text = Kit.Label(board.transform, "", new Vector3(0f, 1.45f, 0.025f), new Vector2(1.35f, 0.9f), new Color(0.08f, 0.12f, 0.25f), 0.09f);

        var buttons = new GameObject("Boutons");
        buttons.transform.SetParent(board.transform, false);
        Button(buttons, director, ScenarioButton.Workday, "Journée de travail", new Vector3(0f, 1.82f, 0.035f), new Vector3(1.36f, 0.2f, 0.04f), buttonGreen);
        Kit.Label(buttons.transform, "EXERCICES D'URGENCE", new Vector3(0f, 1.64f, 0.025f), new Vector2(1.3f, 0.08f), new Color(0.1f, 0.25f, 0.55f), 0.06f);

        for (int i = 0; i <= drills.Count; i++)
        {
            bool random = i == drills.Count;
            string label = random ? "Au hasard" : drills[i].title;
            Vector3 pos = new Vector3(i % 2 == 0 ? -0.36f : 0.36f, 1.48f - (i / 2) * 0.18f, 0.035f);
            Button(buttons, director, random ? ScenarioButton.RandomDrill : i, label, pos, new Vector3(0.64f, 0.14f, 0.04f), buttonBlue);
        }

        var dso = new SerializedObject(director);
        dso.FindProperty("buttons").objectReferenceValue = buttons;
        dso.FindProperty("boardTitle").objectReferenceValue = title;
        dso.FindProperty("boardText").objectReferenceValue = text;
        dso.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Button(GameObject parent, ScenarioDirector director, int index, string label, Vector3 pos, Vector3 size, Material mat)
    {
        GameObject button = Kit.Box(parent, "Bouton " + label, pos, size, mat, true);
        Kit.Label(button.transform, label.ToUpper(), new Vector3(0f, 0f, 0.52f), new Vector2(0.92f, 0.7f), Color.white, 0.06f, true);
        var sb = button.AddComponent<ScenarioButton>();
        var so = new SerializedObject(sb);
        so.FindProperty("director").objectReferenceValue = director;
        so.FindProperty("scenarioIndex").intValue = index;
        so.FindProperty("label").stringValue = label;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // =====================================================================
    // Labo : ventilateurs, hotte, bouton d'extraction, téléphone, interrupteur, lampe
    // =====================================================================

    private static void BuildCeilingFans(Transform parent)
    {
        foreach (Vector3 p in new[] { new Vector3(-6.0f, 4.2f, 6.2f), new Vector3(1.0f, 4.2f, 12.8f), new Vector3(4.6f, 4.2f, 10.4f), new Vector3(-7.5f, 4.2f, 12.5f) })
        {
            GameObject fan = Kit.Group(parent, "Extracteur plafond", p);
            Kit.Prim(fan, "Grille", PrimitiveType.Cylinder, new Vector3(0f, -0.13f, 0f), new Vector3(0.95f, 0.004f, 0.95f), Kit.Transparent("Grille", new Color(0.85f, 0.86f, 0.88f, 0.3f)), false);
            FanVisual(fan, 0.9f);
        }
        report.Add("4 extracteurs au plafond du labo");
    }

    private static void BuildFumeHood(Transform parent, ScenarioDirector director, ScenarioDefinition toxic, out ToxicCloud cloud)
    {
        // Contre le mur ouest de l'entrée du labo, face à la pièce (+X)
        GameObject hood = Kit.Group(parent, "Hotte aspirante", new Vector3(-6.37f, FloorTop, 2.4f), 90f);
        Material epoxy = Kit.Mat("Plan_Epoxy", new Color(0.5f, 0.53f, 0.56f), 0.6f);

        Kit.Box(hood, "Meuble", new Vector3(0f, 0.45f, 0.4f), new Vector3(1.5f, 0.9f, 0.8f), white, true);
        Kit.Box(hood, "Portes meuble", new Vector3(0f, 0.45f, 0.802f), new Vector3(0.01f, 0.8f, 0.005f), dark, false);
        Kit.Box(hood, "Plan de travail", new Vector3(0f, 0.92f, 0.41f), new Vector3(1.5f, 0.04f, 0.82f), epoxy, true);
        Kit.Box(hood, "Côté G", new Vector3(-0.725f, 1.6f, 0.4f), new Vector3(0.05f, 1.32f, 0.8f), white, false);
        Kit.Box(hood, "Côté D", new Vector3(0.725f, 1.6f, 0.4f), new Vector3(0.05f, 1.32f, 0.8f), white, false);
        Kit.Box(hood, "Fond", new Vector3(0f, 1.6f, 0.04f), new Vector3(1.4f, 1.32f, 0.04f), Kit.Mat("Gris_Clair", new Color(0.8f, 0.82f, 0.84f), 0.5f), false);
        Kit.Box(hood, "Caisson haut", new Vector3(0f, 2.48f, 0.4f), new Vector3(1.5f, 0.45f, 0.8f), white, false);
        Kit.Box(hood, "Vitre", new Vector3(0f, 2.12f, 0.79f), new Vector3(1.4f, 0.4f, 0.02f), glass, false);
        Kit.Box(hood, "Barre vitre", new Vector3(0f, 1.91f, 0.8f), new Vector3(1.42f, 0.04f, 0.04f), metalGrey, false);
        Kit.Prim(hood, "Gaine", PrimitiveType.Cylinder, new Vector3(0f, 3.5f, 0.35f), new Vector3(0.32f, 0.8f, 0.32f), metalGrey, false);
        Kit.Label(hood.transform, "HOTTE ASPIRANTE", new Vector3(0f, 2.5f, 0.805f), new Vector2(1.2f, 0.15f), new Color(0.1f, 0.2f, 0.4f), 0.12f);
        Kit.Box(hood, "Néon", new Vector3(0f, 2.24f, 0.4f), new Vector3(1.2f, 0.02f, 0.06f), lampMat, false);

        // Protocole affiché au fond de la hotte
        Kit.Label(hood.transform,
            "PROTOCOLE - NEUTRALISATION\n1. Ventilation EN MARCHE\n2. Verser l'acide HCl\n3. Verser la soude NaOH\n\nINTERDIT : eau de Javel + acide ou ammoniaque\n(dégagement de gaz toxique)",
            new Vector3(0f, 1.5f, 0.065f), new Vector2(1.25f, 0.62f), new Color(0.1f, 0.1f, 0.15f), 0.06f);

        // Bécher en verre et son liquide
        Kit.Prim(hood, "Bécher", PrimitiveType.Cylinder, new Vector3(0f, 1.05f, 0.45f), new Vector3(0.18f, 0.11f, 0.18f), glass, false);
        GameObject liquid = Kit.Prim(hood, "Liquide", PrimitiveType.Cylinder, new Vector3(0f, 1.03f, 0.45f), new Vector3(0.16f, 0.08f, 0.16f),
            Kit.Mat("Liquide", new Color(0.9f, 0.95f, 1f), 0.9f), false);
        ParticleSystem steam = Kit.Particles(hood, "Vapeur", new Vector3(0f, 1.18f, 0.45f), new Vector3(-90f, 0f, 0f),
            2f, 0.25f, 0.12f, 12f, new Color(1f, 1f, 1f, 0.35f), 10f, 0.05f, -0.02f, 60);
        Kit.CloudLook(steam, 0.08f, 0.16f, 3f);

        // Nuage toxique en cas de mauvais mélange
        GameObject cloudObject = Kit.Group(parent, "Nuage toxique", hood.transform.TransformPoint(new Vector3(0f, 1.3f, 0.7f)));
        ParticleSystem gasParticles = Kit.Particles(cloudObject, "Chlore", Vector3.zero, new Vector3(-90f, 0f, 0f),
            9f, 0.45f, 1.0f, 0f, new Color(0.75f, 0.9f, 0.25f, 0.22f), 70f, 0.4f, -0.005f, 500);
        Kit.CloudLook(gasParticles, 0.8f, 1.8f, 2.5f);
        cloud = cloudObject.AddComponent<ToxicCloud>();
        Kit.Set(cloud, "cloud", gasParticles);

        // Zone de versement (VR : on approche le flacon du bécher)
        Kit.AddBoxCollider(hood, new Vector3(0f, 1.3f, 0.45f), new Vector3(0.45f, 0.45f, 0.45f), true);

        var station = hood.AddComponent<MixingStation>();
        var so = new SerializedObject(station);
        so.FindProperty("liquid").objectReferenceValue = liquid.transform;
        so.FindProperty("liquidRenderer").objectReferenceValue = liquid.GetComponent<Renderer>();
        so.FindProperty("steam").objectReferenceValue = steam;
        so.FindProperty("toxicCloud").objectReferenceValue = cloud;
        so.FindProperty("director").objectReferenceValue = director;
        so.FindProperty("toxicScenario").objectReferenceValue = toxic;
        so.FindProperty("fullHeight").floatValue = 0.16f;
        so.ApplyModifiedPropertiesWithoutUndo();
        DetailHood(hood);
        report.Add("Hotte : " + hood.transform.position.ToString("F1"));
    }

    private static void ExtractionButtonAt(Transform parent, Vector3 pos, Vector3 facing)
    {
        GameObject box = Kit.Group(parent, "Extraction d'urgence", pos, Quaternion.LookRotation(facing).eulerAngles.y);
        Kit.Box(box, "Boîtier", new Vector3(0f, 0f, 0.03f), new Vector3(0.24f, 0.24f, 0.06f), signYellow, false);
        GameObject cap = Kit.Prim(box, "Champignon", PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.075f), new Vector3(0.11f, 0.02f, 0.11f), signRed, false);
        cap.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        Kit.Label(box.transform, "EXTRACTION\nD'URGENCE", new Vector3(0f, 0.19f, 0.01f), new Vector2(0.3f, 0.1f), Color.black, 0.05f);
        Kit.Box(box, "Plaque", new Vector3(0f, 0.19f, 0.005f), new Vector3(0.32f, 0.11f, 0.008f), white, false);
        Kit.AddBoxCollider(box, new Vector3(0f, 0.05f, 0.05f), new Vector3(0.3f, 0.4f, 0.12f));
        var button = box.AddComponent<ExtractionButton>();
        Kit.Set(button, "cap", cap.transform);
    }

    private static void PhoneAt(Transform parent, Vector3 pos, Vector3 facing)
    {
        GameObject phone = Kit.Group(parent, "Téléphone d'urgence", pos, Quaternion.LookRotation(facing).eulerAngles.y);
        Kit.Box(phone, "Boîtier", new Vector3(0f, 0f, 0.04f), new Vector3(0.3f, 0.45f, 0.08f), signRed, false);
        Kit.Label(phone.transform, "URGENCE", new Vector3(0f, 0.17f, 0.085f), new Vector2(0.26f, 0.07f), Color.white, 0.06f);
        var emergencyPhone = phone.AddComponent<EmergencyPhone>();

        string[,] keys = { { "198", "Protection civile" }, { "190", "SAMU" }, { "197", "Police" } };
        for (int i = 0; i < 3; i++)
        {
            GameObject key = Kit.Box(phone, "Touche " + keys[i, 0], new Vector3(0f, 0.07f - i * 0.1f, 0.09f), new Vector3(0.26f, 0.08f, 0.03f), white, true);
            Kit.Label(key.transform, keys[i, 0] + "  " + keys[i, 1], new Vector3(0f, 0f, 0.52f), new Vector2(0.95f, 0.8f), Color.black, 0.04f, true);
            var pk = key.AddComponent<PhoneKey>();
            var so = new SerializedObject(pk);
            so.FindProperty("phone").objectReferenceValue = emergencyPhone;
            so.FindProperty("number").stringValue = keys[i, 0];
            so.FindProperty("service").stringValue = keys[i, 1];
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    private static LightSwitch LightSwitchAt(Transform parent, Vector3 pos, Vector3 facing, GasLeak gas)
    {
        GameObject sw = Kit.Group(parent, "Interrupteur", pos, Quaternion.LookRotation(facing).eulerAngles.y);
        Kit.Box(sw, "Plaque", new Vector3(0f, 0f, 0.01f), new Vector3(0.09f, 0.13f, 0.02f), white, false);
        Kit.Box(sw, "Bascule", new Vector3(0f, 0.01f, 0.025f), new Vector3(0.035f, 0.05f, 0.015f), dark, false);
        Kit.AddBoxCollider(sw, new Vector3(0f, 0f, 0.02f), new Vector3(0.12f, 0.16f, 0.05f));
        ParticleSystem spark = Kit.Sparks(sw, "Étincelle", new Vector3(0f, 0f, 0.05f), false);
        var ls = sw.AddComponent<LightSwitch>();
        Kit.Set(ls, "gas", gas);
        Kit.Set(ls, "spark", spark);
        return ls;
    }

    private static void BuildFlashlight(Transform parent, Vector3 pos, Vector3 facing)
    {
        // Petite tablette murale avec la lampe de secours
        GameObject shelf = Kit.Group(parent, "Support lampe", pos, Quaternion.LookRotation(facing).eulerAngles.y);
        shelf.AddComponent<BlackoutImmune>();
        Kit.Box(shelf, "Tablette", new Vector3(0f, -0.02f, 0.1f), new Vector3(0.35f, 0.02f, 0.2f), metalGrey, true);
        Kit.Box(shelf, "Plaque", new Vector3(0f, 0.2f, 0.005f), new Vector3(0.35f, 0.12f, 0.01f), signGreen, false);
        Kit.Label(shelf.transform, "LAMPE DE SECOURS", new Vector3(0f, 0.2f, 0.012f), new Vector2(0.32f, 0.08f), Color.white, 0.04f);

        GameObject lamp = Kit.Group(shelf.transform, "Lampe torche", shelf.transform.TransformPoint(new Vector3(0f, 0.025f, 0.1f)), 0f);
        lamp.transform.rotation = Quaternion.LookRotation(Vector3.Cross(Vector3.up, facing));
        lamp.AddComponent<BlackoutImmune>();
        Kit.Prim(lamp, "Corps", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.04f, 0.09f, 0.04f), signYellow, true)
            .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        Kit.Prim(lamp, "Tête", PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.1f), new Vector3(0.065f, 0.025f, 0.065f), dark, false)
            .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        var beam = new GameObject("Faisceau");
        beam.transform.SetParent(lamp.transform, false);
        beam.transform.localPosition = new Vector3(0f, 0f, 0.13f);
        var spot = beam.AddComponent<Light>();
        spot.type = LightType.Spot;
        spot.range = 15f;
        spot.spotAngle = 55f;
        spot.intensity = 6f;
        spot.color = new Color(1f, 0.96f, 0.85f);
        spot.shadows = LightShadows.None;
        var flashlight = lamp.AddComponent<Flashlight>();
        Kit.Grab(lamp, flashlight.OnTaken, 0.4f);
    }

    // =====================================================================
    // Pièces : tableau électrique, flacons, EPI
    // =====================================================================

    private static void BuildPowerPanel(Transform parent, ElectricalFault fault, ToxicCloud cloud, GasLeak gas)
    {
        GameObject panel = Kit.Group(parent, "Tableau électrique général", new Vector3(-10.86f, FloorTop + 1.3f, -5.5f), 90f);
        panel.AddComponent<BlackoutImmune>();
        Kit.Box(panel, "Armoire", new Vector3(0f, 0f, 0.12f), new Vector3(1.3f, 1.4f, 0.24f), Kit.Mat("Armoire_Elec", new Color(0.82f, 0.83f, 0.8f), 0.4f), false);
        Kit.Box(panel, "Bandeau", new Vector3(0f, 0.55f, 0.245f), new Vector3(1.2f, 0.16f, 0.005f), signYellow, false);
        Kit.Label(panel.transform, "TABLEAU GÉNÉRAL BASSE TENSION", new Vector3(0f, 0.55f, 0.25f), new Vector2(1.1f, 0.12f), Color.black, 0.07f);

        var powerPanel = panel.AddComponent<PowerPanel>();
        Kit.Set(powerPanel, "fault", fault);
        Kit.Set(powerPanel, "toxicCloud", cloud);
        Kit.Set(powerPanel, "gasLeak", gas);

        string[,] breakers = { { "eclairage", "Éclairage", "1" }, { "ventilation", "Ventilation", "0" }, { "prises", "Prises paillasses", "1" } };
        for (int i = 0; i < 3; i++)
        {
            float x = -0.4f + i * 0.4f;
            GameObject b = Kit.Group(panel.transform, "Disjoncteur " + breakers[i, 1], panel.transform.TransformPoint(new Vector3(x, 0.05f, 0.25f)), 0f);
            b.transform.localRotation = Quaternion.identity;
            Kit.Box(b, "Socle", new Vector3(0f, 0f, 0f), new Vector3(0.22f, 0.35f, 0.04f), white, false);
            var lever = new GameObject("Levier");
            lever.transform.SetParent(b.transform, false);
            lever.transform.localPosition = new Vector3(0f, 0f, 0.03f);
            Kit.Box(lever, "Manette", new Vector3(0f, 0.08f, 0.02f), new Vector3(0.07f, 0.16f, 0.05f), signRed, false);
            GameObject led = Kit.Box(b, "Voyant", new Vector3(0f, -0.22f, 0.01f), new Vector3(0.05f, 0.05f, 0.02f), ledRed, false);
            Kit.Label(b.transform, breakers[i, 1].ToUpper(), new Vector3(0f, 0.25f, 0.005f), new Vector2(0.36f, 0.08f), Color.black, 0.045f);
            Kit.AddBoxCollider(b, new Vector3(0f, 0f, 0.04f), new Vector3(0.3f, 0.5f, 0.12f));

            var breaker = b.AddComponent<Breaker>();
            var so = new SerializedObject(breaker);
            so.FindProperty("panel").objectReferenceValue = powerPanel;
            so.FindProperty("id").stringValue = breakers[i, 0];
            so.FindProperty("label").stringValue = breakers[i, 1].ToLower();
            so.FindProperty("on").boolValue = breakers[i, 2] == "1";
            so.FindProperty("lever").objectReferenceValue = lever.transform;
            so.FindProperty("led").objectReferenceValue = led.GetComponent<Renderer>();
            so.FindProperty("ledOn").objectReferenceValue = ledGreen;
            so.FindProperty("ledOff").objectReferenceValue = ledRed;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        DetailPowerPanel(panel);
        report.Add("Tableau électrique : " + panel.transform.position.ToString("F1"));
    }

    private static void BuildBottles(Transform parent)
    {
        GameObject group = Kit.Group(parent, "Produits chimiques", Vector3.zero);
        var bottles = new (Chemical chem, string name, string label, string step, Color band, Color liquid)[]
        {
            (Chemical.HCl, "Acide chlorhydrique (HCl)", "HCl 1M\nCORROSIF", "prendre_hcl", new Color(0.85f, 0.15f, 0.1f), new Color(0.95f, 0.95f, 0.9f)),
            (Chemical.Javel, "Eau de Javel (NaClO)", "EAU DE\nJAVEL", "", new Color(0.85f, 0.8f, 0.15f), new Color(0.85f, 0.9f, 0.5f)),
            (Chemical.NaOH, "Soude (NaOH)", "NaOH 1M\nCORROSIF", "prendre_naoh", new Color(0.15f, 0.35f, 0.85f), new Color(0.9f, 0.92f, 1f)),
            (Chemical.Ammoniaque, "Ammoniaque (NH3)", "AMMONIAQUE\nNH3", "", new Color(0.55f, 0.25f, 0.7f), new Color(0.9f, 0.9f, 1f)),
            (Chemical.Ethanol, "Éthanol", "ÉTHANOL\nINFLAMMABLE", "", new Color(0.95f, 0.5f, 0.1f), new Color(0.95f, 0.95f, 0.95f)),
        };

        for (int i = 0; i < bottles.Length && i < shelfSlots.Count; i++)
        {
            var b = bottles[i];
            var slot = shelfSlots[i];
            Vector3 onShelf = slot.pos;
            GameObject bottle = Kit.Group(group.transform, "Flacon " + b.name, onShelf, Quaternion.LookRotation(slot.facing).eulerAngles.y);
            Kit.Prim(bottle, "Corps", PrimitiveType.Cylinder, new Vector3(0f, 0.1f, 0f), new Vector3(0.08f, 0.1f, 0.08f),
                Kit.Mat("Plastique_Blanc", new Color(0.95f, 0.95f, 0.93f), 0.6f), false);
            Kit.Prim(bottle, "Bouchon", PrimitiveType.Cylinder, new Vector3(0f, 0.215f, 0f), new Vector3(0.04f, 0.015f, 0.04f),
                Kit.Mat("Bouchon_" + i, b.band, 0.5f), false);
            Kit.Prim(bottle, "Bande", PrimitiveType.Cylinder, new Vector3(0f, 0.1f, 0f), new Vector3(0.082f, 0.04f, 0.082f),
                Kit.Mat("Bande_" + i, b.band, 0.4f), false);
            Kit.Label(bottle.transform, b.label, new Vector3(0f, 0.1f, 0.043f), new Vector2(0.075f, 0.07f), Color.white, 0.018f);
            Kit.AddBoxCollider(bottle, new Vector3(0f, 0.11f, 0f), new Vector3(0.1f, 0.22f, 0.1f));

            var cb = bottle.AddComponent<ChemicalBottle>();
            var so = new SerializedObject(cb);
            so.FindProperty("chemical").enumValueIndex = (int)b.chem;
            so.FindProperty("displayName").stringValue = b.name;
            so.FindProperty("stepId").stringValue = b.step;
            so.FindProperty("liquidColor").colorValue = b.liquid;
            so.ApplyModifiedPropertiesWithoutUndo();
            Kit.Grab(bottle, cb.OnTaken, 0.5f);
        }
        report.Add("Flacons à la réserve : " + bottles.Length);
    }

    private static void MovePPE()
    {
        foreach (EquipmentItem item in Kit.All<EquipmentItem>())
        {
            if (item.transform.IsChildOf(Kit.Find(RootName).transform)) continue;
            string id = new SerializedObject(item).FindProperty("equipmentId").stringValue.Trim().ToLowerInvariant();

            if (id == "lunettes" && ppeSpots.TryGetValue(id, out Vector3 spot))
            {
                item.transform.position = new Vector3(spot.x, spot.y + 0.01f, spot.z);
                report.Add("EPI lunettes -> vestiaire");
            }
            else if (id == "gants" || id == "blouse")
            {
                // Les anciens modèles (gants de boxe, veste) sont remplacés par du vrai matériel de labo
                item.gameObject.SetActive(false);
            }
        }
        Transform room = Kit.Find(RootName).transform;
        BuildGloveBox(room, new Vector3(3.6f, FloorTop + 0.475f, -5.4f));
        // Mur ouest du vestiaire : rien d'interactif derrière (l'ancien emplacement était juste derrière le présentoir à badges)
        BuildLabCoat(room, new Vector3(0.64f, FloorTop + 1.9f, -3.95f), 90f);
    }

    // Boîte distributrice de gants nitrile bleus (un gant dépasse de l'ouverture)
    private static void BuildGloveBox(Transform parent, Vector3 benchTop)
    {
        Material card = Kit.Mat("Carton_Blanc", new Color(0.95f, 0.96f, 0.98f), 0.2f);
        Material nitrile = Kit.Mat("Nitrile_Bleu", new Color(0.25f, 0.45f, 0.9f), 0.45f);

        GameObject box = Kit.Group(parent, "Boîte de gants nitrile", benchTop, 0f);
        Kit.Box(box, "Carton", new Vector3(0f, 0.065f, 0f), new Vector3(0.25f, 0.13f, 0.12f), card, false);
        Kit.Box(box, "Bandeau", new Vector3(0f, 0.04f, 0.0605f), new Vector3(0.25f, 0.035f, 0.002f), nitrile, false);
        Kit.Label(box.transform, "GANTS NITRILE  -  TAILLE M", new Vector3(0f, 0.04f, 0.062f), new Vector2(0.23f, 0.03f), Color.white, 0.02f);
        Kit.Box(box, "Ouverture", new Vector3(0f, 0.1305f, 0f), new Vector3(0.12f, 0.002f, 0.05f), dark, false);

        // Le gant qui dépasse : paume + 4 doigts + pouce
        GameObject glove = Kit.Group(box.transform, "Gant", box.transform.TransformPoint(new Vector3(0f, 0.15f, 0f)), 180f);
        glove.transform.localRotation = Quaternion.Euler(-15f, 0f, 10f);
        Kit.Prim(glove, "Paume", PrimitiveType.Sphere, new Vector3(0f, 0f, 0f), new Vector3(0.08f, 0.05f, 0.02f), nitrile, false);
        for (int i = 0; i < 4; i++)
        {
            GameObject finger = Kit.Prim(glove, "Doigt", PrimitiveType.Capsule, new Vector3(-0.027f + i * 0.018f, 0.045f + (i == 1 || i == 2 ? 0.006f : 0f), 0f),
                new Vector3(0.014f, 0.022f, 0.014f), nitrile, false);
            finger.transform.localRotation = Quaternion.Euler(0f, 0f, (i - 1.5f) * -6f);
        }
        GameObject thumb = Kit.Prim(glove, "Pouce", PrimitiveType.Capsule, new Vector3(0.045f, 0.0f, 0f), new Vector3(0.015f, 0.018f, 0.015f), nitrile, false);
        thumb.transform.localRotation = Quaternion.Euler(0f, 0f, -55f);

        Kit.AddBoxCollider(box, new Vector3(0f, 0.09f, 0f), new Vector3(0.27f, 0.2f, 0.14f));
        var item = box.AddComponent<EquipmentItem>();
        var so = new SerializedObject(item);
        so.FindProperty("equipmentId").stringValue = "gants";
        so.FindProperty("displayName").stringValue = "des gants nitrile";
        so.ApplyModifiedPropertiesWithoutUndo();
        Kit.ConnectSelect(box, item.Interact);
        report.Add("Gants : boîte de gants nitrile");
    }

    // Blouse de labo blanche sur un cintre accroché au mur (face à la pièce)
    private static void BuildLabCoat(Transform parent, Vector3 hookPos, float yaw)
    {
        Material cotton = Kit.Mat("Coton_Blanc", new Color(0.96f, 0.96f, 0.95f), 0.08f);
        Material seam = Kit.Mat("Couture_Gris", new Color(0.82f, 0.83f, 0.85f), 0.1f);

        GameObject coat = Kit.Group(parent, "Blouse de laboratoire", hookPos, yaw);   // face vers la pièce
        // Cintre et crochet
        Kit.Prim(coat, "Crochet", PrimitiveType.Cylinder, new Vector3(0f, 0.03f, 0.03f), new Vector3(0.012f, 0.035f, 0.012f), metalGrey, false);
        GameObject hangerL = Kit.Box(coat, "Cintre G", new Vector3(-0.11f, -0.04f, 0.03f), new Vector3(0.24f, 0.015f, 0.015f), wood, false);
        hangerL.transform.localRotation = Quaternion.Euler(0f, 0f, -18f);
        GameObject hangerR = Kit.Box(coat, "Cintre D", new Vector3(0.11f, -0.04f, 0.03f), new Vector3(0.24f, 0.015f, 0.015f), wood, false);
        hangerR.transform.localRotation = Quaternion.Euler(0f, 0f, 18f);

        // Corps de la blouse (épaules inclinées, devant, dos)
        Kit.Box(coat, "Corps", new Vector3(0f, -0.52f, 0.03f), new Vector3(0.48f, 0.9f, 0.08f), cotton, false);
        GameObject shoulderL = Kit.Box(coat, "Épaule G", new Vector3(-0.17f, -0.09f, 0.03f), new Vector3(0.2f, 0.07f, 0.08f), cotton, false);
        shoulderL.transform.localRotation = Quaternion.Euler(0f, 0f, -18f);
        GameObject shoulderR = Kit.Box(coat, "Épaule D", new Vector3(0.17f, -0.09f, 0.03f), new Vector3(0.2f, 0.07f, 0.08f), cotton, false);
        shoulderR.transform.localRotation = Quaternion.Euler(0f, 0f, 18f);
        Kit.Box(coat, "Bas", new Vector3(0f, -1.0f, 0.03f), new Vector3(0.52f, 0.1f, 0.08f), cotton, false);

        // Manches qui pendent le long du corps
        foreach (float side in new[] { -1f, 1f })
        {
            GameObject sleeve = Kit.Prim(coat, "Manche", PrimitiveType.Capsule, new Vector3(side * 0.28f, -0.43f, 0.04f), new Vector3(0.11f, 0.32f, 0.1f), cotton, false);
            sleeve.transform.localRotation = Quaternion.Euler(0f, 0f, side * 6f);
            Kit.Prim(coat, "Poignet", PrimitiveType.Cylinder, new Vector3(side * 0.305f, -0.72f, 0.04f), new Vector3(0.1f, 0.015f, 0.09f), seam, false);
        }

        // Col en V, boutonnière, poche avec stylo et badge nominatif (côté pièce = -Z local)
        GameObject lapelL = Kit.Box(coat, "Col G", new Vector3(-0.06f, -0.2f, 0.074f), new Vector3(0.05f, 0.24f, 0.01f), seam, false);
        lapelL.transform.localRotation = Quaternion.Euler(0f, 0f, 20f);
        GameObject lapelR = Kit.Box(coat, "Col D", new Vector3(0.06f, -0.2f, 0.074f), new Vector3(0.05f, 0.24f, 0.01f), seam, false);
        lapelR.transform.localRotation = Quaternion.Euler(0f, 0f, -20f);
        Kit.Box(coat, "Fermeture", new Vector3(0f, -0.62f, 0.074f), new Vector3(0.012f, 0.72f, 0.004f), seam, false);
        for (int i = 0; i < 4; i++)
            Kit.Prim(coat, "Bouton", PrimitiveType.Cylinder, new Vector3(0.02f, -0.38f - i * 0.17f, 0.076f), new Vector3(0.018f, 0.003f, 0.018f), seam, false)
                .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        Kit.Box(coat, "Poche", new Vector3(-0.13f, -0.34f, 0.074f), new Vector3(0.11f, 0.12f, 0.004f), seam, false);
        Kit.Prim(coat, "Stylo", PrimitiveType.Cylinder, new Vector3(-0.15f, -0.27f, 0.078f), new Vector3(0.008f, 0.05f, 0.008f), Kit.Mat("Stylo_Bleu", new Color(0.1f, 0.2f, 0.7f), 0.5f), false);
        Kit.Box(coat, "Badge nominatif", new Vector3(0.13f, -0.3f, 0.074f), new Vector3(0.08f, 0.03f, 0.004f), signBlue, false);
        Kit.Box(coat, "Poche basse G", new Vector3(-0.14f, -0.82f, 0.074f), new Vector3(0.13f, 0.13f, 0.004f), seam, false);
        Kit.Box(coat, "Poche basse D", new Vector3(0.14f, -0.82f, 0.074f), new Vector3(0.13f, 0.13f, 0.004f), seam, false);

        Kit.AddBoxCollider(coat, new Vector3(0f, -0.52f, 0.02f), new Vector3(0.62f, 1.1f, 0.14f));
        var item = coat.AddComponent<EquipmentItem>();
        var so = new SerializedObject(item);
        so.FindProperty("equipmentId").stringValue = "blouse";
        so.FindProperty("displayName").stringValue = "la blouse";
        so.ApplyModifiedPropertiesWithoutUndo();
        Kit.ConnectSelect(coat, item.Interact);
        report.Add("Blouse : blouse blanche sur cintre");
    }

    // =====================================================================
    // Évacuation
    // =====================================================================

    private static void BuildAssemblyPoint(Transform parent)
    {
        GameObject point = Kit.Group(parent, "Point de rassemblement", AssemblyPosition);
        point.AddComponent<AssemblyPoint>();
        point.AddComponent<BlackoutImmune>();
        GameObject disc = Kit.Prim(point, "Zone", PrimitiveType.Cylinder, new Vector3(0f, 0.01f, 0f), new Vector3(4f, 0.005f, 4f),
            Kit.Mat("Zone_Rassemblement", new Color(0.1f, 0.55f, 0.25f), 0.2f, 0f, new Color(0.02f, 0.15f, 0.05f)), false);
        disc.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        GameObject post = Kit.Group(point.transform, "Panneau", AssemblyPosition + new Vector3(0f, 0f, 2.3f), 90f);
        Kit.Box(post, "Poteau", new Vector3(0f, 1.1f, 0f), new Vector3(0.06f, 2.2f, 0.06f), dark, false);
        Kit.Box(post, "Plaque", new Vector3(0f, 2.0f, 0.04f), new Vector3(1.0f, 0.5f, 0.02f), signGreen, false);
        Kit.Label(post.transform, "POINT DE\nRASSEMBLEMENT", new Vector3(0f, 2.0f, 0.055f), new Vector2(0.9f, 0.42f), Color.white, 0.16f);
    }

    private static void ExitSigns(Transform parent)
    {
        GameObject group = Kit.Group(parent, "Panneaux SORTIE", Vector3.zero);
        group.AddComponent<BlackoutImmune>();
        ExitSign(group.transform, new Vector3(0f, DoorHeight + 0.3f, 0.16f), Vector3.forward);          // labo -> couloir
        ExitSign(group.transform, new Vector3(-10.84f, DoorHeight + 0.3f, -1.5f), Vector3.right);       // sortie de secours
        ExitSign(group.transform, new Vector3(5.36f, DoorHeight + 0.3f, -1.5f), Vector3.left);          // couloir côté accueil
        ExitSign(group.transform, new Vector3(5.64f, DoorHeight + 0.3f, -1.5f), Vector3.right);         // accueil
    }

    private static void ExitSign(Transform parent, Vector3 pos, Vector3 facing)
    {
        GameObject sign = Kit.Group(parent, "SORTIE", pos, Quaternion.LookRotation(facing).eulerAngles.y);
        Kit.Box(sign, "Boîtier", Vector3.zero, new Vector3(0.6f, 0.22f, 0.05f), signGreen, false);
        Kit.Label(sign.transform, "SORTIE", new Vector3(0f, 0f, 0.03f), new Vector2(0.5f, 0.17f), Color.white, 0.17f);
        Kit.PointLight(sign, new Vector3(0f, -0.25f, 0.25f), new Color(0.3f, 1f, 0.45f), 0.8f, 3f);
    }

    private static void BuildExitArrows(Transform parent)
    {
        GameObject group = Kit.Group(parent, "Flèches d'évacuation", Vector3.zero);
        group.AddComponent<BlackoutImmune>();
        var placed = new List<Vector3>();
        {
            // Passage par l'issue de secours du labo
            var through = new NavMeshPath();
            if (NavMesh.SamplePosition(new Vector3(-9f, 0f, LabExitPos.z), out NavMeshHit hc, 1.5f, NavMesh.AllAreas) &&
                NavMesh.SamplePosition(new Vector3(-14f, 0f, LabExitPos.z), out NavMeshHit hd, 1.5f, NavMesh.AllAreas))
            {
                NavMesh.CalculatePath(hc.position, hd.position, NavMesh.AllAreas, through);
                report.Add("Issue de secours du labo traversable : " + through.status + " (" + through.corners.Length + " points)");
            }
            else report.Add("Issue de secours du labo : pas de NavMesh de part et d'autre");
        }
        foreach (Vector3 from in new[] { new Vector3(-2f, FloorTop, 10f), new Vector3(8.5f, FloorTop, -3f), new Vector3(-7.75f, FloorTop, -5.5f), new Vector3(3f, FloorTop, -5.5f), new Vector3(-2f, FloorTop, -5.5f) })
        {
            if (!NavMesh.SamplePosition(from, out NavMeshHit a, 2f, NavMesh.AllAreas)) continue;
            if (!NavMesh.SamplePosition(AssemblyPosition, out NavMeshHit b, 3f, NavMesh.AllAreas)) continue;
            var path = new NavMeshPath();
            NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path);
            report.Add("Chemin d'évacuation depuis " + from.ToString("F0") + " : " + path.status);

            Vector3[] c = path.corners;
            float carried = 0.8f;
            for (int i = 0; i < c.Length - 1; i++)
            {
                Vector3 dir = Kit.Flat(c[i + 1] - c[i]);
                float length = Vector3.Distance(new Vector3(c[i].x, 0f, c[i].z), new Vector3(c[i + 1].x, 0f, c[i + 1].z));
                for (float d = carried; d < length; d += 2f)
                {
                    Vector3 pos = Vector3.Lerp(c[i], c[i + 1], d / length);
                    pos.y = (pos.x < -11f ? 0f : FloorTop) + 0.012f;
                    if (placed.Exists(p => Vector3.Distance(p, pos) < 1.2f)) continue;
                    placed.Add(pos);
                    Arrow(group.transform, pos, dir);
                }
                carried = Mathf.Repeat(carried - length, 2f);
            }
        }
        report.Add("Flèches SORTIE : " + placed.Count);
    }

    private static void Arrow(Transform parent, Vector3 position, Vector3 dir)
    {
        GameObject arrow = Kit.Group(parent, "Flèche", position, Quaternion.LookRotation(dir).eulerAngles.y);
        Kit.Box(arrow, "Tige", new Vector3(0f, 0f, -0.08f), new Vector3(0.08f, 0.008f, 0.36f), signGreen, false);
        GameObject left = Kit.Box(arrow, "Pointe G", new Vector3(-0.07f, 0f, 0.1f), new Vector3(0.07f, 0.008f, 0.25f), signGreen, false);
        left.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
        GameObject right = Kit.Box(arrow, "Pointe D", new Vector3(0.07f, 0f, 0.1f), new Vector3(0.07f, 0.008f, 0.25f), signGreen, false);
        right.transform.localRotation = Quaternion.Euler(0f, -45f, 0f);
    }

    private static void BakeNavMesh()
    {
        NavMeshSurface surface = Kit.First<NavMeshSurface>();
        if (surface == null) { report.Add("Pas de NavMeshSurface !"); return; }

        surface.BuildNavMesh();
        string path = Kit.Root + "Scenes/NavMesh-Simulation.asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(surface.navMeshData, path);
        EditorUtility.SetDirty(surface);
        var tri = NavMesh.CalculateTriangulation();
        report.Add("NavMesh recuit : " + tri.vertices.Length + " sommets");
    }

    // =====================================================================
    // Objets du scénario d'urgence (dans le labo)
    // =====================================================================

    private static GasLeak BuildGasLeak(Transform parent, Vector3 accidentPos)
    {
        Vector3 top = Kit.SurfacePoint(accidentPos + new Vector3(0.35f, 0f, 0.15f));
        GameObject valve = Kit.Group(parent, "Vanne de gaz", top);
        Kit.Prim(valve, "Tuyau", PrimitiveType.Cylinder, new Vector3(0f, 0.08f, 0f), new Vector3(0.03f, 0.08f, 0.03f), signYellow, false);
        var handle = new GameObject("Poignée");
        handle.transform.SetParent(valve.transform, false);
        handle.transform.localPosition = new Vector3(0f, 0.17f, 0f);
        Kit.Box(handle, "Barre", new Vector3(0f, 0f, 0.04f), new Vector3(0.025f, 0.02f, 0.12f), signYellow, false);
        Kit.AddBoxCollider(valve, new Vector3(0f, 0.1f, 0.02f), new Vector3(0.18f, 0.22f, 0.2f));

        GameObject leakObject = Kit.Group(parent, "Fuite de gaz", top + Vector3.up * 0.1f);
        ParticleSystem cloud = Kit.Particles(leakObject, "Nuage", Vector3.zero, new Vector3(-90f, 0f, 0f),
            7f, 0.35f, 1.0f, 0f, new Color(0.55f, 0.95f, 0.35f, 0.18f), 60f, 0.4f, -0.01f, 400);
        Kit.CloudLook(cloud, 0.6f, 1.4f, 2.2f);
        var gas = leakObject.AddComponent<GasLeak>();
        Kit.Set(gas, "cloud", cloud);

        var gv = valve.AddComponent<GasValve>();
        Kit.Set(gv, "leak", gas);
        Kit.Set(gv, "handle", handle.transform);
        return gas;
    }

    private static ElectricalFault BuildSparkingDevice(Transform parent, Vector3 accidentPos)
    {
        Vector3 top = Kit.SurfacePoint(accidentPos + new Vector3(-0.4f, 0f, -0.1f));
        GameObject device = Kit.Group(parent, "Appareil défectueux", top);
        device.AddComponent<BlackoutImmune>();
        Kit.Box(device, "Boîtier", new Vector3(0f, 0.1f, 0f), new Vector3(0.3f, 0.2f, 0.25f), metalGrey, false);
        Kit.Box(device, "Écran", new Vector3(0f, 0.12f, 0.126f), new Vector3(0.18f, 0.08f, 0.005f), dark, false);
        Kit.Box(device, "Câble", new Vector3(0.18f, 0.02f, 0f), new Vector3(0.1f, 0.02f, 0.02f), dark, false);
        Kit.AddBoxCollider(device, new Vector3(0f, 0.1f, 0f), new Vector3(0.32f, 0.22f, 0.27f));
        ParticleSystem sparks = Kit.Sparks(device, "Étincelles", new Vector3(0.15f, 0.12f, 0f), true);
        Light light = Kit.PointLight(device, new Vector3(0.15f, 0.25f, 0f), new Color(0.6f, 0.8f, 1f), 2f, 3f);

        var fault = device.AddComponent<ElectricalFault>();
        Kit.Set(fault, "sparks", sparks);
        Kit.Set(fault, "sparkLight", light);
        var sd = device.AddComponent<SparkingDevice>();
        Kit.Set(sd, "fault", fault);
        return fault;
    }

    private static EyewashStation BuildEyewash(Transform parent, RaycastHit wall)
    {
        Vector3 normal = Kit.Flat(wall.normal);
        Vector3 basePos = Kit.FloorPoint(wall.point + normal * 0.3f);
        GameObject station = Kit.Group(parent, "Douche oculaire", basePos, Quaternion.LookRotation(normal).eulerAngles.y);

        Kit.Prim(station, "Pied", PrimitiveType.Cylinder, new Vector3(0f, 0.5f, 0f), new Vector3(0.1f, 0.5f, 0.1f), metalGrey, false);
        Kit.Prim(station, "Vasque", PrimitiveType.Cylinder, new Vector3(0f, 1.0f, 0f), new Vector3(0.4f, 0.03f, 0.4f), white, false);
        Kit.Prim(station, "Buse G", PrimitiveType.Cylinder, new Vector3(-0.07f, 1.05f, 0f), new Vector3(0.04f, 0.04f, 0.04f), signGreen, false);
        Kit.Prim(station, "Buse D", PrimitiveType.Cylinder, new Vector3(0.07f, 1.05f, 0f), new Vector3(0.04f, 0.04f, 0.04f), signGreen, false);
        Kit.Box(station, "Plaque", new Vector3(0f, 1.75f, -0.18f), new Vector3(0.55f, 0.25f, 0.02f), signGreen, false);
        Kit.Label(station.transform, "DOUCHE\nOCULAIRE", new Vector3(0f, 1.75f, -0.165f), new Vector2(0.5f, 0.22f), Color.white, 0.09f);
        ParticleSystem water = Kit.Particles(station, "Eau", new Vector3(0f, 1.06f, 0f), new Vector3(-90f, 0f, 0f),
            0.45f, 1.6f, 0.04f, 120f, new Color(0.7f, 0.85f, 1f, 0.8f), 12f, 0.08f, 1.2f, 300);

        var stand = new GameObject("Place de la victime");
        stand.transform.SetParent(station.transform, false);
        stand.transform.localPosition = new Vector3(0f, 0f, 0.7f);

        Kit.AddBoxCollider(station, new Vector3(0f, 0.8f, 0f), new Vector3(0.45f, 1.6f, 0.45f));
        DetailEyewash(station);
        var ew = station.AddComponent<EyewashStation>();
        Kit.Set(ew, "water", water);
        Kit.Set(ew, "standPoint", stand.transform);
        report.Add("Douche oculaire : " + station.transform.position.ToString("F1"));
        return ew;
    }

    private static void BuildWindow(Transform parent, RaycastHit wall, GasLeak gas)
    {
        Vector3 normal = Kit.Flat(wall.normal);
        Vector3 floor = Kit.FloorPoint(wall.point + normal * 0.3f);
        GameObject window = Kit.Group(parent, "Fenêtre", new Vector3(wall.point.x, floor.y + 1.5f, wall.point.z) + normal * 0.01f, Quaternion.LookRotation(normal).eulerAngles.y);
        Kit.Box(window, "Haut", new Vector3(0f, 0.46f, 0.03f), new Vector3(1.0f, 0.06f, 0.06f), frameMat, false);
        Kit.Box(window, "Bas", new Vector3(0f, -0.46f, 0.03f), new Vector3(1.0f, 0.06f, 0.06f), frameMat, false);
        Kit.Box(window, "Gauche", new Vector3(-0.48f, 0f, 0.03f), new Vector3(0.06f, 0.9f, 0.06f), frameMat, false);
        Kit.Box(window, "Droite", new Vector3(0.48f, 0f, 0.03f), new Vector3(0.06f, 0.9f, 0.06f), frameMat, false);
        Kit.Box(window, "Ciel", new Vector3(0f, 0f, 0.005f), new Vector3(0.9f, 0.86f, 0.005f), Kit.Mat("Ciel", new Color(0.55f, 0.75f, 0.95f), 0.3f, 0f, new Color(0.35f, 0.5f, 0.7f)), false);
        var hinge = new GameObject("Charnière");
        hinge.transform.SetParent(window.transform, false);
        hinge.transform.localPosition = new Vector3(-0.45f, 0f, 0.04f);
        Kit.Box(hinge, "Vitre", new Vector3(0.45f, 0f, 0f), new Vector3(0.9f, 0.86f, 0.015f), glass, false);
        Kit.Box(hinge, "Poignée", new Vector3(0.82f, 0f, 0.02f), new Vector3(0.02f, 0.12f, 0.02f), frameMat, false);
        Kit.AddBoxCollider(window, new Vector3(0f, 0f, 0.04f), new Vector3(1.0f, 0.95f, 0.08f));
        var lw = window.AddComponent<LabWindow>();
        Kit.Set(lw, "hinge", hinge.transform);
        Kit.Set(lw, "leak", gas);
    }

    private static PanickedColleague BuildColleague(NPCRoam technician, Transform exitPoint, Vector3 accidentPos)
    {
        GameObject copy = Object.Instantiate(technician.gameObject);
        copy.name = "Collègue";
        Object.DestroyImmediate(copy.GetComponent<NPCRoam>());
        var oldInteractable = copy.GetComponent<XRSimpleInteractable>();
        if (oldInteractable != null) Object.DestroyImmediate(oldInteractable);

        // Une place dans le labo, loin de l'accident
        Vector3 best = new Vector3(-6f, FloorTop, 13f);
        float bestScore = float.MinValue;
        for (int i = 0; i < 80; i++)
        {
            var candidate = new Vector3(Random.Range(-10f, 6f), FloorTop, Random.Range(5f, 16f));
            if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 1f, NavMesh.AllAreas)) continue;
            float score = Vector3.Distance(hit.position, accidentPos);
            if (score > bestScore && score < 12f) { bestScore = score; best = hit.position; }
        }
        copy.transform.position = best;

        foreach (Renderer r in copy.GetComponentsInChildren<Renderer>())
        {
            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null) continue;
                string path = Kit.MaterialFolder + "/Collegue_" + mats[i].name + ".mat";
                Material tinted = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (tinted == null)
                {
                    tinted = new Material(mats[i]);
                    if (tinted.HasProperty("_BaseColor")) tinted.SetColor("_BaseColor", tinted.GetColor("_BaseColor") * new Color(0.55f, 0.7f, 1f));
                    else if (tinted.HasProperty("_Color")) tinted.SetColor("_Color", tinted.GetColor("_Color") * new Color(0.55f, 0.7f, 1f));
                    AssetDatabase.CreateAsset(tinted, path);
                }
                mats[i] = tinted;
            }
            r.sharedMaterials = mats;
        }

        var colleague = copy.AddComponent<PanickedColleague>();
        Kit.Set(colleague, "exitPoint", exitPoint);
        report.Add("Collègue : " + best.ToString("F1"));
        return colleague;
    }

    private static void AddSmoke(GameObject fireObject)
    {
        Transform old = fireObject.transform.Find("Fumée");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        ParticleSystem smoke = Kit.Particles(fireObject, "Fumée", new Vector3(0f, 0.8f, 0f), new Vector3(-90f, 0f, 0f),
            7f, 0.7f, 1.2f, 18f, new Color(0.12f, 0.12f, 0.12f, 0.55f), 25f, 0.3f, -0.03f, 300);
        Kit.CloudLook(smoke, 0.8f, 1.6f, 3f);
        smoke.Stop();
        Kit.Set(fireObject.GetComponent<FireHazard>(), "smoke", smoke);
    }

    // =====================================================================
    // HUD en VR (UI Toolkit dans le monde)
    // =====================================================================

    private static void SetupVRHud(TaskListUI taskUI, ModeSwitcher modeSwitcher)
    {
        if (taskUI == null || modeSwitcher == null) return;
        UIDocument doc = taskUI.GetComponent<UIDocument>();

        string screenPath = AssetDatabase.GetAssetPath(doc.panelSettings);
        string worldPath = "Assets/UI/LabPanelSettings_World.asset";
        if (AssetDatabase.LoadAssetAtPath<PanelSettings>(worldPath) == null) AssetDatabase.CopyAsset(screenPath, worldPath);
        PanelSettings world = AssetDatabase.LoadAssetAtPath<PanelSettings>(worldPath);
        world.renderMode = PanelRenderMode.WorldSpace;
        EditorUtility.SetDirty(world);

        doc.worldSpaceSizeMode = WorldSpaceSizeMode.Fixed;
        doc.worldSpaceSize = new Vector2(1920f, 1080f);
        EditorUtility.SetDirty(doc);

        GameObject go = taskUI.gameObject;
        HudFollower follower = go.GetComponent<HudFollower>();
        if (follower == null) follower = go.AddComponent<HudFollower>();
        follower.enabled = false;
        var fso = new SerializedObject(follower);
        fso.FindProperty("distance").floatValue = 1.0f;
        fso.FindProperty("heightOffset").floatValue = -0.1f;
        fso.FindProperty("worldScale").floatValue = 0.07f;
        fso.ApplyModifiedPropertiesWithoutUndo();
        VRHoverPrompts hover = go.GetComponent<VRHoverPrompts>();
        if (hover == null) hover = go.AddComponent<VRHoverPrompts>();
        Kit.Set(hover, "promptUI", go.GetComponent<InteractionPromptUI>());

        var mso = new SerializedObject(modeSwitcher);
        mso.FindProperty("hud").objectReferenceValue = doc;
        mso.FindProperty("worldSpacePanel").objectReferenceValue = world;
        mso.FindProperty("hudFollower").objectReferenceValue = follower;
        mso.FindProperty("hoverPrompts").objectReferenceValue = hover;
        mso.ApplyModifiedPropertiesWithoutUndo();
    }

    // =====================================================================
    // Déplacement plus rapide et prise en main plus fluide
    // =====================================================================

    private static void TuneMovementAndGrabbing()
    {
        foreach (MonoBehaviour b in Kit.All<MonoBehaviour>())
        {
            if (b == null) continue;
            string type = b.GetType().Name;
            var so = new SerializedObject(b);

            // Simulateur clavier : marche à ~3 m/s (0,2 x 15) au lieu de 1 m/s
            if (type == "XRInteractionSimulator")
            {
                so.FindProperty("m_BodyTranslateMultiplier").floatValue = 15f;
                so.FindProperty("m_RotateXSensitivity").floatValue = 0.3f;
                so.FindProperty("m_RotateYSensitivity").floatValue = 0.3f;
            }
            // Casque réel : joystick plus rapide
            else if (type == "ContinuousMoveProvider" || type == "DynamicMoveProvider") so.FindProperty("m_MoveSpeed").floatValue = 3.5f;
            else if (type == "ContinuousTurnProvider") so.FindProperty("m_TurnSpeed").floatValue = 90f;
            // Mode clavier / souris
            else if (type == "PlayerMotor") so.FindProperty("moveSpeed").floatValue = 5.5f;
            else continue;
            so.ApplyModifiedPropertiesWithoutUndo();
            report.Add("Vitesse réglée : " + type);
        }

        // Objets qu'on saisit : on les prend là où on les vise, ils suivent la main en douceur
        foreach (XRGrabInteractable grab in Kit.All<XRGrabInteractable>())
        {
            grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            grab.useDynamicAttach = false;     // l'objet vient dans la main
            grab.smoothPosition = true;
            grab.smoothPositionAmount = 15f;
            grab.smoothRotation = true;
            grab.smoothRotationAmount = 15f;
            grab.attachEaseInTime = 0.15f;     // arrive en douceur dans la main
            grab.throwOnDetach = false;        // en lâchant, l'objet tombe au lieu d'être lancé
            EditorUtility.SetDirty(grab);

            Rigidbody body = grab.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                EditorUtility.SetDirty(body);
            }
        }
        report.Add("Saisie fluide : " + Kit.All<XRGrabInteractable>().Length + " objets");
    }

    // =====================================================================
    // Outils
    // =====================================================================

    // Les meubles du labo qui sont devant la nouvelle porte sont décalés de 1,75 m
    private static void ClearLabDoorway()
    {
        var doorway = new Bounds(new Vector3(0f, 1.1f, 0.8f), new Vector3(1.6f, 2.0f, 1.4f));
        foreach (GameObject go in Kit.All<GameObject>())
        {
            if (go.transform.parent != null || !go.activeInHierarchy || !go.scene.IsValid()) continue;
            if (go.name.StartsWith("wall") || go.name.StartsWith("floor") || go.name.StartsWith("roof") || go.name == RootName) continue;
            Bounds b = Kit.Bounds(go);
            if (b.size.magnitude < 0.01f || b.size.x > 5f || b.size.z > 5f) continue;
            if (!b.Intersects(doorway)) continue;
            go.transform.position += new Vector3(-1.75f, 0f, 0f);
            report.Add("Meuble décalé de la porte du labo : " + go.name);
        }
    }

    private static List<RaycastHit> Walls(Vector3 floor)
    {
        var hits = new List<RaycastHit>();
        for (int i = 0; i < 16; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward;
            if (Physics.Raycast(floor + Vector3.up * 1.3f, dir, out RaycastHit hit, 10f, ~0, QueryTriggerInteraction.Ignore)
                && Mathf.Abs(hit.normal.y) < 0.3f && hit.distance > 0.6f
                && hit.collider.GetComponentInParent<NPCRoam>() == null
                && hit.collider.GetComponentInParent<MixingStation>() == null)
                hits.Add(hit);
        }
        hits.Sort((a, b) => a.distance.CompareTo(b.distance));
        return hits;
    }

    private static RaycastHit Pick(List<RaycastHit> walls, int index, Vector3 origin)
    {
        var distinct = new List<RaycastHit>();
        foreach (RaycastHit h in walls)
        {
            bool same = false;
            foreach (RaycastHit d in distinct)
                if (Vector3.Dot(h.normal, d.normal) > 0.9f) same = true;
            if (!same) distinct.Add(h);
        }
        if (distinct.Count == 0)
            return new RaycastHit { point = origin + Vector3.forward * 2f + Vector3.up * 1.3f, normal = Vector3.back };
        return distinct[Mathf.Min(index, distinct.Count - 1)];
    }

    private static void SetList(SerializedProperty list, List<Object> values)
    {
        list.arraySize = values.Count;
        for (int i = 0; i < values.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }
}
