using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Réalisme : issue de secours du labo, couloir enfumé, couche de fumée, accroupi,
// extincteurs poudre / CO2 avec manomètre, voix des personnages.
public static partial class SimulationBuilder
{
    private const string VoiceFolder = "Assets/Audio/Voix/";
    public static readonly Vector3 LabExitPos = new Vector3(-11f, 0f, 6.01f);
    private static GameObject blockedPathObject;

    // ---------- 1. Issue de secours dans le mur ouest du labo (avant la cuisson du NavMesh) ----------
    private static void BuildLabEmergencyExit(Transform root)
    {
        // Remise en état : le banc du mur ouest (déplacé par une version précédente) et son pan de mur
        var original = new Dictionary<string, float> { { "shelf (8)", 9.32f }, { "Box02 (4)", 9.287f }, { "Box02 (5)", 10.472f }, { "drawer handle (16)", 10.485f } };
        foreach (GameObject go in Kit.All<GameObject>())
        {
            if (go.transform.parent != null || !go.scene.IsValid()) continue;
            string baseName = go.name.Replace(" [déplacé]", "");
            if (original.TryGetValue(baseName, out float z0))
            {
                go.name = baseName;
                Vector3 p0 = go.transform.position;
                go.transform.position = new Vector3(p0.x, p0.y, z0);
            }
            if (go.name.StartsWith("wall01"))
            {
                Renderer r = go.GetComponentInChildren<Renderer>(true);
                if (r == null) continue;
                Bounds b = r.bounds;
                bool westWall = b.center.x < -10.7f && b.center.x > -11.3f;
                // Pan z 8,1-12,4 : on le remet ; pan z 3,9-8,1 : remplacé par le mur avec la porte
                if (westWall && b.center.z > 9f && b.center.z < 11.5f) go.SetActive(true);
                if (westWall && b.center.z > 5f && b.center.z < 7f) go.SetActive(false);
            }
        }

        GameObject group = Kit.Group(root, "Issue de secours du labo", Vector3.zero);
        WallLine(group.transform, new Vector3(-11f, 0f, 3.89f), new Vector3(-11f, 0f, 8.14f), LabExitPos.z - 3.89f);
        Door(group.transform, "Porte issue de secours labo", LabExitPos, Vector3.forward, false);
        // Seuil : relie le sol du labo au parking (sinon un trou de 10 cm coupe le NavMesh)
        Kit.Box(group, "Seuil", new Vector3(-11.1f, FloorTop / 2f, LabExitPos.z), new Vector3(1.4f, FloorTop, 1.6f), frameMat, true);

        Physics.SyncTransforms();
        var doorway = new Bounds(new Vector3(-10.2f, 1.0f, LabExitPos.z), new Vector3(1.4f, 1.8f, 1.3f));
        foreach (Collider c in Physics.OverlapBox(doorway.center, doorway.extents, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
            if (!c.transform.IsChildOf(group.transform)) report.Add("  obstacle devant l'issue : " + c.name + " / " + c.transform.root.name);

        // Signalisation
        ExitSign(group.transform, new Vector3(-10.84f, DoorHeight + 0.3f, LabExitPos.z), Vector3.right);
        Kit.Sign(group.transform, "Plaque issue", new Vector3(-10.85f, 1.55f, LabExitPos.z + 1.05f), Vector3.right, new Vector2(0.5f, 0.32f),
            "EMERGENCY\nEXIT", signGreen, Color.white, 0.09f);
        report.Add("Issue de secours du labo : " + LabExitPos);
    }

    // ---------- 2. Couloir enfumé devant la porte du labo (activé au hasard pendant un incendie) ----------
    private static GameObject BuildBlockedPath(Transform root)
    {
        GameObject group = Kit.Group(root, "Couloir enfumé (sortie bloquée)", new Vector3(0f, FloorTop, -1.3f));
        ParticleSystem wall = Kit.Particles(group, "Fumée épaisse", new Vector3(0f, 0.2f, 0f), new Vector3(-90f, 0f, 0f),
            6f, 0.6f, 1.4f, 25f, new Color(0.12f, 0.11f, 0.1f, 0.75f), 40f, 1.1f, -0.02f, 400);
        Kit.CloudLook(wall, 1.2f, 2.4f, 2f);
        ParticleSystem flames = Kit.Particles(group, "Flammes", new Vector3(0.6f, 0.05f, 0.2f), new Vector3(-90f, 0f, 0f),
            0.9f, 1.4f, 0.35f, 40f, new Color(1f, 0.55f, 0.1f, 0.9f), 15f, 0.25f, 0f, 120);
        Kit.PointLight(group, new Vector3(0.6f, 0.6f, 0.2f), new Color(1f, 0.5f, 0.15f), 3f, 6f);
        group.AddComponent<BlackoutImmune>();
        group.SetActive(false);
        return group;
    }

    // ---------- 3. Couche de fumée + accroupi ----------
    private static void BuildSmokeAndCrouch(Transform systems, Unity.XR.CoreUtils.XROrigin origin)
    {
        GameObject smoke = Kit.Group(systems, "Couche de fumée", Vector3.zero);
        Material smokeMat = SmokeMaterial();
        GameObject under = Kit.Prim(smoke, "Dessous (vu d'en bas)", PrimitiveType.Quad, new Vector3(-0.25f, 4f, 4.5f), new Vector3(21.5f, 25f, 1f), smokeMat, false);
        under.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
        GameObject over = Kit.Prim(smoke, "Dessus", PrimitiveType.Quad, new Vector3(-0.25f, 4f, 4.5f), new Vector3(21.5f, 25f, 1f), smokeMat, false);
        over.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        Kit.IgnoreForNavMesh(smoke);
        var layer = smoke.AddComponent<SmokeLayer>();
        var so = new SerializedObject(layer);
        so.FindProperty("layerTop").objectReferenceValue = under.transform;
        so.FindProperty("layerBottom").objectReferenceValue = over.transform;
        so.FindProperty("coughClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(VoiceFolder + "toux.wav");
        so.ApplyModifiedPropertiesWithoutUndo();

        // Accroupi : casque (Camera Offset) et mode clavier (caméra du joueur)
        if (origin != null && origin.CameraFloorOffsetObject != null)
        {
            var crouch = origin.GetComponent<CrouchControl>();
            if (crouch == null) crouch = origin.gameObject.AddComponent<CrouchControl>();
            Kit.Set(crouch, "viewPoint", origin.CameraFloorOffsetObject.transform);
        }
        GameObject desktop = Kit.Find("Player");
        if (desktop != null)
        {
            Camera cam = desktop.GetComponentInChildren<Camera>(true);
            var crouch = desktop.GetComponent<CrouchControl>();
            if (crouch == null) crouch = desktop.AddComponent<CrouchControl>();
            if (cam != null) Kit.Set(crouch, "viewPoint", cam.transform);
        }
        report.Add("Fumée qui descend + accroupi (F / Y / B)");
    }

    // Fumée : matériau non éclairé (sinon les plafonniers la rendent claire), transparent, double face
    private static Material SmokeMaterial()
    {
        string path = Kit.MaterialFolder + "/Fumee_Couche.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
        if (mat == null || mat.shader != unlit)
        {
            if (mat != null) AssetDatabase.DeleteAsset(path);
            mat = new Material(unlit);
            AssetDatabase.CreateAsset(mat, path);
        }
        Color c = new Color(0.1f, 0.095f, 0.09f, 0.93f);
        mat.SetColor("_BaseColor", c);
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 0f);
        mat.SetFloat("_Cull", 0f);
        mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // ---------- Noms affichés en anglais (valeurs enregistrées dans la scène) ----------
    private static void EnglishDisplayNames()
    {
        foreach (var t in Kit.All<NPCRoam>()) SetName(t, "displayName", "the technician");
        foreach (var c in Kit.All<PanickedColleague>()) SetName(c, "displayName", "your colleague");
        foreach (var e in Kit.All<EquipmentItem>())
        {
            string id = new SerializedObject(e).FindProperty("equipmentId").stringValue;
            if (id == "lunettes") SetName(e, "displayName", "safety goggles");
            else if (id == "gants") SetName(e, "displayName", "nitrile gloves");
            else if (id == "blouse") SetName(e, "displayName", "the lab coat");
        }
    }

    private static void SetName(Object target, string property, string value)
    {
        var so = new SerializedObject(target);
        var p = so.FindProperty(property);
        if (p == null) return;
        p.stringValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ---------- 4. Voix ----------
    private static void BuildVoices()
    {
        foreach (var t in Kit.All<NPCRoam>())
            SetVoice(t.gameObject, new Dictionary<string, string[]>
            {
                { "bonjour", new[] { "tech_bonjour" } }, { "vertige", new[] { "tech_vertige" } }, { "aide", new[] { "tech_aide" } },
                { "yeux", new[] { "tech_yeux" } }, { "douche", new[] { "tech_douche" } }, { "rince", new[] { "tech_rince" } },
                { "evacuer", new[] { "tech_evacuer" } }, { "releve", new[] { "tech_releve" } }, { "feu", new[] { "tech_feu" } },
            });
        foreach (var c in Kit.All<PanickedColleague>())
            SetVoice(c.gameObject, new Dictionary<string, string[]>
            {
                { "panique", new[] { "collegue_panique_1", "collegue_panique_2", "collegue_panique_3" } },
                { "fumee", new[] { "collegue_fumee" } }, { "rassure", new[] { "collegue_rassure" } }, { "merci", new[] { "collegue_merci" } },
            });
    }

    private static void SetVoice(GameObject npc, Dictionary<string, string[]> lines)
    {
        var voice = npc.GetComponent<NPCVoice>();
        if (voice != null) Object.DestroyImmediate(voice);
        voice = npc.AddComponent<NPCVoice>();
        var so = new SerializedObject(voice);
        SerializedProperty list = so.FindProperty("lines");
        list.ClearArray();
        int i = 0, clips = 0;
        foreach (var kv in lines)
        {
            list.InsertArrayElementAtIndex(i);
            SerializedProperty line = list.GetArrayElementAtIndex(i);
            line.FindPropertyRelative("key").stringValue = kv.Key;
            SerializedProperty arr = line.FindPropertyRelative("clips");
            arr.ClearArray();
            for (int k = 0; k < kv.Value.Length; k++)
            {
                arr.InsertArrayElementAtIndex(k);
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(VoiceFolder + kv.Value[k] + ".wav");
                arr.GetArrayElementAtIndex(k).objectReferenceValue = clip;
                if (clip != null) clips++;
            }
            i++;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        report.Add("Voix " + npc.name + " : " + clips + " clips");
    }

    // ---------- 5. Extincteurs poudre + CO2, manomètre ----------
    private static GameObject BuildExtinguishers(Transform root, GameObject powder)
    {
        if (powder == null) return null;
        bool wasActive = powder.activeSelf;
        powder.SetActive(true);

        // Le CO2 : copie de l'extincteur à poudre, à côté
        GameObject co2 = Object.Instantiate(powder, root);
        co2.name = "Extincteur CO2";
        co2.transform.position = new Vector3(powder.transform.position.x + 0.6f, powder.transform.position.y, powder.transform.position.z);   // même sol, 60 cm à côté
        co2.transform.rotation = powder.transform.rotation;

        Dress(powder, FireExtinguisher.Agent.Powder, "ABC POWDER", new Color(0.12f, 0.3f, 0.75f), 14f);
        Dress(co2, FireExtinguisher.Agent.CO2, "CO2\nelectrical fires", new Color(0.05f, 0.05f, 0.05f), 12f);

        // Panneau explicatif au-dessus
        // Panneau sur pied derrière les deux extincteurs, tourné vers la pièce
        Vector3 standPos = new Vector3((powder.transform.position.x + co2.transform.position.x) / 2f, powder.transform.position.y, powder.transform.position.z - 0.35f);
        GameObject stand = Kit.Group(root, "Pied panneau extincteurs", standPos, 0f);
        Kit.Box(stand, "Mât", new Vector3(0f, 0.65f, 0f), new Vector3(0.04f, 1.3f, 0.04f), metalGrey, false);
        Kit.Prim(stand, "Socle", PrimitiveType.Cylinder, new Vector3(0f, 0.01f, 0f), new Vector3(0.3f, 0.01f, 0.3f), metalGrey, false);
        Kit.Sign(stand.transform, "Panneau extincteurs", standPos + new Vector3(0f, 1.45f, 0.03f), Vector3.forward,
            new Vector2(0.9f, 0.32f), "EXTINGUISHERS\nPowder: solvent, paper  |  CO2: electrical", signRed, Color.white, 0.06f);

        powder.SetActive(wasActive);
        co2.SetActive(wasActive);
        report.Add("Extincteurs : poudre + CO2 avec manomètre");
        return co2;
    }

    private static void Dress(GameObject ext, FireExtinguisher.Agent agent, string label, Color band, float capacity)
    {
        foreach (string old in new[] { "Manomètre", "Bande", "Étiquette" })
        {
            Transform t = ext.transform.Find(old);
            if (t != null) Object.DestroyImmediate(t.gameObject);
        }
        Transform model = ext.transform.Find("Modèle");
        Bounds b = Kit.Bounds(model != null ? model.gameObject : ext);
        float h = b.size.y;
        float r = Mathf.Max(0.06f, Mathf.Min(b.size.x, b.size.z) * 0.5f);
        Vector3 front = ext.transform.forward;
        Vector3 top = new Vector3(b.center.x, b.max.y, b.center.z);

        // Bande de couleur + étiquette (bleu = poudre, noir = CO2)
        GameObject bandGo = Kit.Prim(ext, "Bande", PrimitiveType.Cylinder, Vector3.zero, new Vector3(r * 2.08f, h * 0.06f, r * 2.08f),
            Kit.Mat("Bande_" + agent, band, 0.4f), false);
        bandGo.transform.position = new Vector3(b.center.x, b.min.y + h * 0.62f, b.center.z);
        GameObject tag = Kit.Group(ext.transform, "Étiquette", new Vector3(b.center.x, b.min.y + h * 0.45f, b.center.z) + front * (r + 0.006f),
            Quaternion.LookRotation(front).eulerAngles.y);
        Kit.Box(tag, "Fond", Vector3.zero, new Vector3(r * 1.5f, h * 0.16f, 0.004f), white, false);
        Kit.Label(tag.transform, label, new Vector3(0f, 0f, 0.004f), new Vector2(r * 1.4f, h * 0.14f), agent == FireExtinguisher.Agent.CO2 ? Color.black : new Color(0.1f, 0.2f, 0.6f), 0.03f);

        // Manomètre (cadran + aiguille) près de la tête
        GameObject gauge = Kit.Group(ext.transform, "Manomètre", top - Vector3.up * h * 0.12f + front * (r * 0.9f), Quaternion.LookRotation(front).eulerAngles.y);
        Kit.Prim(gauge, "Cadran", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.05f, 0.006f, 0.05f), white, false)
            .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        Kit.Box(gauge, "Zone rouge", new Vector3(-0.013f, -0.012f, 0.007f), new Vector3(0.012f, 0.008f, 0.002f), signRed, false);
        Kit.Box(gauge, "Zone verte", new Vector3(0.013f, -0.012f, 0.007f), new Vector3(0.012f, 0.008f, 0.002f), signGreen, false);
        GameObject pivot = Kit.Group(gauge.transform, "Aiguille", gauge.transform.position + gauge.transform.forward * 0.008f, gauge.transform.eulerAngles.y);
        Kit.Box(pivot, "Tige", new Vector3(0f, 0.01f, 0f), new Vector3(0.003f, 0.02f, 0.002f), dark, false);

        var fe = ext.GetComponent<FireExtinguisher>();
        if (fe != null)
        {
            var so = new SerializedObject(fe);
            so.FindProperty("agent").enumValueIndex = (int)agent;
            so.FindProperty("capacity").floatValue = capacity;
            so.FindProperty("gaugeNeedle").objectReferenceValue = pivot.transform;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    // ---------- 6. Câblage du directeur ----------
    private static void WireRealism(ScenarioDirector director, GameObject blocked, GameObject co2)
    {
        var so = new SerializedObject(director);
        so.FindProperty("mainLabDoor").objectReferenceValue = labDoor;
        so.FindProperty("blockedPath").objectReferenceValue = blocked;
        SparkingDevice device = Kit.First<SparkingDevice>();
        so.FindProperty("electricalFireSpot").objectReferenceValue = device != null ? device.transform : null;
        SerializedProperty fires = so.FindProperty("fireObjects");
        if (co2 != null)
        {
            fires.InsertArrayElementAtIndex(fires.arraySize);
            fires.GetArrayElementAtIndex(fires.arraySize - 1).objectReferenceValue = co2;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
