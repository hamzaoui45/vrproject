using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Hotte : plaque chauffante sous le bécher, écran (contenu, °C, pH), bouton RINCER,
// affiche des incompatibilités chimiques ; nouvelle tâche « chauffer » dans la journée de travail.
public static class HoodLabSetup
{
    [MenuItem("Tools/VR/Installer plaque chauffante (hotte)")]
    public static void Install()
    {
        var log = new System.Text.StringBuilder();
        var station = Object.FindAnyObjectByType<MixingStation>(FindObjectsInactive.Include);
        if (station == null) { Debug.LogError("Pas de MixingStation"); return; }
        Transform root = station.transform;
        Transform beaker = root.Find("Bécher");
        Transform liquid = root.Find("Liquide");
        Transform vapor = root.Find("Vapeur");
        Vector3 b = beaker.position;
        float worktop = beaker.GetComponent<Renderer>().bounds.min.y;
        const float H = 0.06f;

        Transform old = root.Find("Plaque chauffante");
        if (old == null)
        {
            // Le bécher, son liquide, la vapeur et la zone de versement montent sur la plaque
            foreach (Transform t in new[] { beaker, liquid, vapor }) if (t != null) t.position += Vector3.up * H;
            var box = root.GetComponent<BoxCollider>();
            if (box != null && box.isTrigger) box.center += root.InverseTransformVector(Vector3.up * H);
        }
        else Object.DestroyImmediate(old.gameObject);
        foreach (string n in new[] { "Écran bécher", "Bouton RINCER", "Affiche incompatibilités" })
        { var o = root.Find(n); if (o != null) Object.DestroyImmediate(o.gameObject); }

        Material body = Kit.Mat("Plaque_Corps", new Color(0.82f, 0.83f, 0.85f), 0.5f, 0.3f);
        Material glass = Kit.Mat("Plaque_Vitro", new Color(0.08f, 0.08f, 0.09f), 0.9f);
        Material knobMat = Kit.Mat("Plaque_Bouton", new Color(0.15f, 0.15f, 0.17f), 0.4f);
        Material dark = Kit.Mat("Ecran_Fond", new Color(0.03f, 0.06f, 0.09f), 0.6f);
        Material red = Kit.Mat("Bouton_Rouge", new Color(0.8f, 0.12f, 0.1f), 0.5f);
        Material poster = Kit.Mat("Affiche_Jaune", new Color(1f, 0.85f, 0.2f), 0.2f);

        // ---- Plaque chauffante (l'avant de la hotte est vers +X) ----
        GameObject plate = Kit.Group(root, "Plaque chauffante", new Vector3(b.x, worktop, b.z), 90f);   // +Z local = vers l'utilisateur
        Kit.Box(plate, "Corps", new Vector3(0f, H * 0.5f, 0f), new Vector3(0.24f, H, 0.24f), body, true);
        GameObject top = Kit.Prim(plate, "Dessus vitrocéramique", PrimitiveType.Cylinder, new Vector3(0f, H + 0.002f, -0.01f), new Vector3(0.19f, 0.002f, 0.19f), glass, false);
        Kit.Label(plate.transform, "HOT PLATE", new Vector3(0f, 0.045f, 0.1205f), new Vector2(0.1f, 0.02f), new Color(0.1f, 0.1f, 0.12f), 0.015f);
        GameObject knobGo = new GameObject("Bouton chauffe");
        knobGo.transform.SetParent(plate.transform, false);
        knobGo.transform.localPosition = new Vector3(0.06f, 0.025f, 0.125f);
        GameObject knobVisual = Kit.Prim(knobGo, "Molette", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.035f, 0.008f, 0.035f), knobMat, false);
        knobVisual.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        Kit.Box(knobVisual, "Repère", new Vector3(0f, 1.05f, 0.35f), new Vector3(0.15f, 0.2f, 0.4f), Kit.Mat("Repere_Blanc", Color.white, 0.3f), false);
        Kit.AddBoxCollider(knobGo, Vector3.zero, new Vector3(0.07f, 0.07f, 0.06f));
        var knob = knobGo.AddComponent<HotPlateKnob>();
        new SerializedObjectHelper(knob).Set("station", station);
        Kit.ConnectSelect(knobGo, knob.Interact);
        Kit.Label(plate.transform, "OFF / LOW / HIGH", new Vector3(0.06f, 0.05f, 0.1205f), new Vector2(0.08f, 0.012f), new Color(0.1f, 0.1f, 0.12f), 0.01f);
        log.AppendLine("Plaque chauffante sous le bécher, bouton de chauffe");

        // ---- Écran sur la paroi droite de la hotte (face à l'intérieur, +Z) ----
        GameObject screen = Kit.Group(root, "Écran bécher", new Vector3(b.x - 0.1f, worktop + 0.65f, 1.705f), 0f);
        Kit.Box(screen, "Fond", new Vector3(0f, 0f, 0f), new Vector3(0.6f, 0.36f, 0.01f), dark, false);
        TMP_Text text = Kit.Label(screen.transform, "BEAKER", new Vector3(0f, 0f, 0.0065f), new Vector2(0.57f, 0.33f), Color.white, 0.02f);
        text.enableAutoSizing = false;
        text.fontSize = 0.33f;
        text.alignment = TextAlignmentOptions.TopLeft;
        text.fontStyle = FontStyles.Normal;
        text.richText = true;

        // ---- Bouton RINCER près de l'évier ----
        GameObject rinse = Kit.Group(root, "Bouton RINCER", new Vector3(b.x - 0.12f, worktop + 0.22f, 1.705f), 0f);
        Kit.Box(rinse, "Boîtier", new Vector3(0f, 0f, 0.01f), new Vector3(0.12f, 0.08f, 0.02f), body, false);
        GameObject push = Kit.Prim(rinse, "Poussoir", PrimitiveType.Cylinder, new Vector3(0f, 0.005f, 0.025f), new Vector3(0.045f, 0.01f, 0.045f), red, false);
        push.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        Kit.Label(rinse.transform, "RINSE", new Vector3(0f, -0.03f, 0.0205f), new Vector2(0.1f, 0.018f), new Color(0.1f, 0.1f, 0.12f), 0.014f);
        Kit.AddBoxCollider(rinse, new Vector3(0f, 0f, 0.02f), new Vector3(0.14f, 0.1f, 0.06f));
        var rb = rinse.AddComponent<RinseButton>();
        new SerializedObjectHelper(rb).Set("station", station);
        Kit.ConnectSelect(rinse, rb.Interact);

        // ---- Affiche des incompatibilités (paroi gauche, face à l'intérieur, -Z) ----
        GameObject sign = Kit.Group(root, "Affiche incompatibilités", new Vector3(b.x - 0.08f, worktop + 0.62f, 3.098f), 180f);
        Kit.Box(sign, "Plaque", Vector3.zero, new Vector3(0.62f, 0.46f, 0.008f), poster, false);
        TMP_Text t2 = Kit.Label(sign.transform, 
            "<b>DANGER - NEVER MIX / HEAT</b>\n" +
            "Bleach + acid (HCl) -> CHLORINE gas\n" +
            "Bleach + ammonia -> CHLORAMINE gas\n" +
            "Bleach + ethanol -> CHLOROFORM\n" +
            "Ethanol + heat (78 °C) -> FIRE\n" +
            "Heated bleach / ammonia -> toxic gas\n" +
            "Acid + base: exothermic, pour slowly\n" +
            "Ventilation ON, goggles ON, never leave heating",
            new Vector3(0f, 0f, 0.005f), new Vector2(0.59f, 0.43f), new Color(0.1f, 0.08f, 0.05f), 0.02f);
        t2.enableAutoSizing = false;
        t2.fontSize = 0.3f;
        t2.alignment = TextAlignmentOptions.TopLeft;
        t2.fontStyle = FontStyles.Normal;
        log.AppendLine("Écran, bouton RINSE, affiche d'incompatibilités");

        // ---- Branchements de la hotte ----
        var so = new SerializedObject(station);
        so.FindProperty("plateTop").objectReferenceValue = top.GetComponent<Renderer>();
        so.FindProperty("display").objectReferenceValue = text;
        so.FindProperty("knob").objectReferenceValue = knobVisual.transform;
        so.FindProperty("heatStepId").stringValue = "chauffer";
        so.ApplyModifiedPropertiesWithoutUndo();

        // ---- Nouvelle tâche de la journée : test de chauffage ----
        var workday = AssetDatabase.LoadAssetAtPath<ScenarioDefinition>("Assets/Scenarios/0_JourneeDeTravail.asset");
        if (workday != null)
        {
            var wso = new SerializedObject(workday);
            var steps = wso.FindProperty("steps");
            bool has = false;
            for (int i = 0; i < steps.arraySize; i++) if (steps.GetArrayElementAtIndex(i).FindPropertyRelative("id").stringValue == "chauffer") has = true;
            for (int i = 0; i < steps.arraySize; i++)
            {
                var s = steps.GetArrayElementAtIndex(i);
                if (s.FindPropertyRelative("id").stringValue == "prendre_hcl") s.FindPropertyRelative("description").stringValue = "Storeroom (back of the building): take the hydrochloric acid (HCl)";
                if (s.FindPropertyRelative("id").stringValue == "prendre_naoh") s.FindPropertyRelative("description").stringValue = "Storeroom: take the sodium hydroxide (NaOH)";
            }
            if (!has)
            {
                steps.arraySize++;
                var s = steps.GetArrayElementAtIndex(steps.arraySize - 1);
                s.FindPropertyRelative("id").stringValue = "chauffer";
                s.FindPropertyRelative("description").stringValue = "Fume hood: heat the solution to 60 °C (hot plate LOW), then switch it OFF";
            }
            wso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(workday);
            log.AppendLine("Journée de travail : " + steps.arraySize + " tâches (test de chauffage ajouté)");
        }

        // Titre du panneau d'accueil : application de formation
        foreach (TMP_Text t in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.text == "LAB SIMULATION") { t.text = "LAB SAFETY TRAINING"; EditorUtility.SetDirty(t); log.AppendLine("Titre du panneau : LAB SAFETY TRAINING"); }

        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        EditorSceneManager.SaveOpenScenes();
        AssetDatabase.SaveAssets();
        File.WriteAllText("hood_setup.txt", log.ToString());
        Debug.Log(log.ToString());
    }

    private class SerializedObjectHelper
    {
        private readonly SerializedObject so;
        public SerializedObjectHelper(Object o) { so = new SerializedObject(o); }
        public void Set(string prop, Object value) { so.FindProperty(prop).objectReferenceValue = value; so.ApplyModifiedPropertiesWithoutUndo(); }
    }
}
