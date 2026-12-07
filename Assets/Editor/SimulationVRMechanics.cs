using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

// Mécanismes VR demandés : téléportation (zones + points d'ancrage) et sockets (supports).
public static partial class SimulationBuilder
{
    private static InteractionLayerMask TeleportLayer => InteractionLayerMask.GetMask("Teleport");

    // ---------- Téléportation ----------
    private static void BuildTeleportation(Transform root)
    {
        // 1. Tous les sols deviennent des zones de téléportation
        int areas = 0;
        var done = new HashSet<GameObject>();
        foreach (Collider c in Kit.All<Collider>())
        {
            if (c == null || c.isTrigger || !c.gameObject.scene.IsValid() || done.Contains(c.gameObject)) continue;
            if (c.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>() != null) continue;
            if (c.GetComponentInParent<XRBaseInteractable>() != null && c.GetComponentInParent<TeleportationArea>() == null) continue;
            Bounds b = c.bounds;
            bool floorHeight = b.max.y > -0.15f && b.max.y < FloorTop + 0.04f;
            bool flat = b.size.y < 0.4f && b.size.x * b.size.z > 3f;
            // Une zone de l'ancienne construction qui n'est plus un sol : on la retire
            if (!floorHeight || !flat)
            {
                var stale = c.GetComponent<TeleportationArea>();
                if (stale != null) Object.DestroyImmediate(stale);
                continue;
            }
            done.Add(c.gameObject);
            TeleportationArea area = c.GetComponent<TeleportationArea>();
            if (area == null) area = c.gameObject.AddComponent<TeleportationArea>();
            area.interactionLayers = TeleportLayer;
            area.colliders.Clear();
            area.colliders.Add(c);
            area.matchOrientation = MatchOrientation.WorldSpaceUp;
            EditorUtility.SetDirty(area);
            areas++;
        }
        report.Add("Téléportation : " + areas + " zones de sol");

        // 2. Points d'ancrage (pastilles bleues) aux endroits importants, orientés
        GameObject group = Kit.Group(root, "Points de téléportation", Vector3.zero);
        Material pad = Kit.Mat("Pastille_Teleport", new Color(0.15f, 0.5f, 0.95f), 0.6f, 0f, new Color(0.05f, 0.25f, 0.6f));
        var anchors = new (string name, Vector3 pos, float yaw)[]
        {
            ("Accueil", new Vector3(8.2f, FloorTop, -2.0f), 270f),
            ("Vestiaire", new Vector3(3.0f, FloorTop, -4.0f), 180f),
            ("Réserve", new Vector3(-2.0f, FloorTop, -4.2f), 180f),
            ("Local technique", new Vector3(-8.0f, FloorTop, -4.3f), 180f),
            ("Entrée du labo", new Vector3(0.0f, FloorTop, 1.6f), 0f),
            ("Hotte", new Vector3(-5.0f, FloorTop, 2.85f), 270f),
            ("Point de rassemblement", AssemblyPosition + new Vector3(2.5f, 0f, 0f), 270f),
        };
        foreach (var a in anchors)
        {
            Vector3 ground = Kit.FloorPoint(a.pos);
            GameObject anchor = Kit.Group(group.transform, "Téléport - " + a.name, ground, a.yaw);
            GameObject disc = Kit.Prim(anchor, "Pastille", PrimitiveType.Cylinder, new Vector3(0f, 0.008f, 0f), new Vector3(0.7f, 0.008f, 0.7f), pad, true);
            Kit.Box(anchor, "Flèche", new Vector3(0f, 0.018f, 0.2f), new Vector3(0.08f, 0.004f, 0.25f), white, false);
            Kit.IgnoreForNavMesh(anchor);
            var tp = anchor.AddComponent<TeleportationAnchor>();
            tp.interactionLayers = TeleportLayer;
            tp.colliders.Clear();
            tp.colliders.Add(disc.GetComponent<Collider>());
            tp.teleportAnchorTransform = anchor.transform;
            tp.matchOrientation = MatchOrientation.TargetUpAndForward;
            EditorUtility.SetDirty(tp);
        }
        report.Add("Téléportation : " + anchors.Length + " points d'ancrage");
    }

    // ---------- Sockets ----------
    private static void BuildSockets(Transform root, GameObject extinguisher)
    {
        Material ringMat = Kit.Mat("Anneau_Socket", new Color(0.2f, 0.6f, 1f), 0.6f, 0f, new Color(0.1f, 0.3f, 0.6f));
        int count = 0;

        // 1. Deux supports de flacon sur le plan de la hotte : y poser un flacon = le verser
        MixingStation station = Kit.First<MixingStation>();
        if (station != null)
        {
            foreach (float x in new[] { -0.45f, 0.45f })
            {
                Vector3 pos = station.transform.TransformPoint(new Vector3(x, 0.94f, 0.45f));
                Socket(station.transform, "Support flacon " + (x < 0 ? "gauche" : "droite"), pos, station.transform.eulerAngles.y,
                       ObjectSocket.Accepts.ChemicalBottle, station, ringMat, 0.12f, new Vector3(0f, 0.12f, 0f), null);
                count++;
            }
            Kit.Label(station.transform, "Place the bottles on the holders", new Vector3(0f, 0.86f, 0.808f), new Vector2(0.6f, 0.05f), new Color(0.1f, 0.2f, 0.4f), 0.03f);
        }

        // 2. Supports muraux des extincteurs (chacun démarre dans le sien)
        foreach (FireExtinguisher fe in Kit.All<FireExtinguisher>())
        {
            GameObject ext = fe.gameObject;
            if (ext.GetComponent<XRGrabInteractable>() == null) continue;
            bool wasActive = ext.activeSelf;
            ext.SetActive(true);                 // caché hors incendie : on le mesure visible
            Bounds b = Kit.Bounds(ext);
            ext.SetActive(wasActive);
            Socket(root, "Support " + ext.name.ToLower(), ext.transform.position, ext.transform.eulerAngles.y,
                   ObjectSocket.Accepts.FireExtinguisher, null, ringMat, 0.35f, Vector3.up * Mathf.Clamp(b.size.y * 0.5f, 0.25f, 0.4f), ext.GetComponent<XRGrabInteractable>());
            count++;
        }

        // 3. Chargeur de la lampe torche (la lampe démarre dedans)
        Flashlight lamp = Kit.First<Flashlight>();
        if (lamp != null && lamp.GetComponent<XRGrabInteractable>() != null)
        {
            Socket(root, "Chargeur lampe", lamp.transform.position, lamp.transform.eulerAngles.y,
                   ObjectSocket.Accepts.Flashlight, null, ringMat, 0.15f, Vector3.zero, lamp.GetComponent<XRGrabInteractable>());
            count++;
        }
        report.Add("Sockets : " + count);
    }

    private static void Socket(Transform parent, string name, Vector3 attachPos, float yaw, ObjectSocket.Accepts accepts,
                               MixingStation station, Material ringMat, float radius, Vector3 zoneOffset, XRGrabInteractable startWith)
    {
        GameObject go = Kit.Group(parent, name, attachPos, yaw);
        Kit.IgnoreForNavMesh(go);
        // Zone de détection (trigger) autour de l'objet
        var zone = go.AddComponent<SphereCollider>();
        zone.isTrigger = true;
        zone.radius = radius;
        zone.center = go.transform.InverseTransformVector(zoneOffset);
        // Anneau visible
        GameObject ring = Kit.Prim(go, "Anneau", PrimitiveType.Cylinder, new Vector3(0f, 0.003f, 0f), new Vector3(0.11f, 0.003f, 0.11f), ringMat, false);
        if (accepts != ObjectSocket.Accepts.ChemicalBottle) ring.transform.localScale = new Vector3(0.2f, 0.003f, 0.2f);

        var socket = go.AddComponent<XRSocketInteractor>();
        socket.attachTransform = go.transform;
        socket.showInteractableHoverMeshes = true;
        socket.recycleDelayTime = 0.5f;
        if (startWith != null) socket.startingSelectedInteractable = startWith;

        var filter = go.AddComponent<ObjectSocket>();
        var so = new SerializedObject(filter);
        so.FindProperty("accepts").enumValueIndex = (int)accepts;
        so.FindProperty("station").objectReferenceValue = station;
        so.FindProperty("ring").objectReferenceValue = ring.GetComponent<Renderer>();
        so.FindProperty("label").stringValue = name;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ---------- Interaction plus tolérante ----------
    // Cône de visée plus large, sphère de saisie plus grande, zones de clic agrandies,
    // et un filtre de ligne de vue pour ne jamais attraper à travers un mur.
    private static void TuneInteractionReach()
    {
        int interactors = 0;
        foreach (NearFarInteractor nf in Kit.All<NearFarInteractor>())
        {
            if (nf.GetComponent<LineOfSightFilter>() == null) nf.gameObject.AddComponent<LineOfSightFilter>();
            if (nf.GetComponent<AimTargetFilter>() == null) nf.gameObject.AddComponent<AimTargetFilter>();
            interactors++;
        }
        foreach (MonoBehaviour b in Kit.All<MonoBehaviour>())
        {
            if (b == null) continue;
            string type = b.GetType().Name;
            var so = new SerializedObject(b);
            if (type == "CurveInteractionCaster")
            {
                SetFloat(so, "m_ConeCastAngle", 14f);       // 6° -> 14° : on vise « à peu près »
                SetFloat(so, "m_SphereCastRadius", 0.15f);
            }
            else if (type == "SphereInteractionCaster") SetFloat(so, "m_CastRadius", 0.1f);   // toucher avec la main : 10 cm (sinon un objet proche « vole » la visée)
            else if (type == "PlayerInteractor") SetFloat(so, "range", 3.5f);
            else continue;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // Petites cibles (lecteurs, interrupteur, vanne, bouton d'extraction...) : zone de clic d'au moins 25 cm
        int enlarged = 0;
        foreach (XRSimpleInteractable si in Kit.All<XRSimpleInteractable>())
        {
            if (si.GetComponent<PhoneKey>() || si.GetComponent<ScenarioButton>() || si.GetComponent<NPCRoam>() || si.GetComponent<PanickedColleague>()) continue;
            foreach (BoxCollider box in si.GetComponentsInChildren<BoxCollider>())
            {
                if (box.isTrigger || box.GetComponentInParent<XRSimpleInteractable>() != si) continue;
                Vector3 s = box.transform.lossyScale;
                Vector3 size = box.size;
                Vector3 min = new Vector3(0.25f / Mathf.Max(Mathf.Abs(s.x), 0.0001f), 0.25f / Mathf.Max(Mathf.Abs(s.y), 0.0001f), 0.2f / Mathf.Max(Mathf.Abs(s.z), 0.0001f));
                Vector3 bigger = Vector3.Max(size, min);
                if (bigger != size) { box.size = bigger; enlarged++; EditorUtility.SetDirty(box); }
            }
        }
        report.Add("Visée tolérante : " + interactors + " mains (cône 14°, centre du rayon prioritaire, ligne de vue), " + enlarged + " zones agrandies");
    }

    private static void SetFloat(SerializedObject so, string name, float value)
    {
        SerializedProperty p = so.FindProperty(name);
        if (p != null) p.floatValue = value;
    }
}
