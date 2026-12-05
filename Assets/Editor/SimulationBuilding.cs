using System.Collections.Generic;
using UnityEngine;

// Construction de l'extension du bâtiment (accueil, couloir, vestiaire, réserve, local technique, extérieur)
// avec les mêmes murs, sols et plafonds que le labo (prefabs wall01, floor, roof).
public static partial class SimulationBuilder
{
    public const float DoorWidth = 1.4f;
    public const float DoorHeight = 2.4f;
    public const float WallHeight = 4.25f;
    public const float FloorTop = 0.068f;

    // Plan (mètres) : le labo existant est au nord (z > 0)
    public static readonly Rect Corridor = Rect.MinMaxRect(-11f, -3f, 5.5f, 0f);
    public static readonly Rect Hall = Rect.MinMaxRect(5.5f, -7f, 10.5f, 0f);
    public static readonly Rect Lockers = Rect.MinMaxRect(0.5f, -8f, 5.5f, -3f);
    public static readonly Rect Storage = Rect.MinMaxRect(-4.5f, -8f, 0.5f, -3f);
    public static readonly Rect Technical = Rect.MinMaxRect(-11f, -8f, -4.5f, -3f);
    public static readonly Vector3 AssemblyPosition = new Vector3(-18f, 0f, -1.5f);

    // Portes (centre au sol)
    public static readonly Vector3 LabDoorPos = new Vector3(0f, 0f, 0f);
    public static readonly Vector3 EntranceDoorPos = new Vector3(5.5f, 0f, -1.5f);
    public static readonly Vector3 ExitDoorPos = new Vector3(-11f, 0f, -1.5f);
    public static readonly Vector3 LockersDoorPos = new Vector3(3f, 0f, -3f);
    public static readonly Vector3 StorageDoorPos = new Vector3(-2f, 0f, -3f);
    public static readonly Vector3 TechnicalDoorPos = new Vector3(-7.75f, 0f, -3f);

    private static Material wallPaint, doorMetal, doorGlass, frameMat, ledIdle, ledGreen, ledRed, signBlue, signGreen,
        signYellow, signRed, white, dark, metalGrey, lockerBlue, wood, lampMat, asphalt, grass, plant, glass;

    private static void CreateMaterials()
    {
        doorMetal = Kit.Mat("Porte_Metal", new Color(0.62f, 0.66f, 0.7f), 0.6f, 0.6f);
        doorGlass = Kit.Transparent("Porte_Vitre", new Color(0.75f, 0.88f, 0.95f, 0.35f));
        glass = Kit.Transparent("Verre", new Color(0.85f, 0.93f, 1f, 0.25f));
        frameMat = Kit.Mat("Cadre", new Color(0.74f, 0.76f, 0.79f), 0.6f, 0.6f);
        ledIdle = Kit.Mat("LED_Attente", new Color(0.9f, 0.5f, 0.1f), 0.8f, 0f, new Color(1.2f, 0.6f, 0.1f));
        ledGreen = Kit.Mat("LED_Vert", new Color(0.1f, 0.9f, 0.2f), 0.8f, 0f, new Color(0.2f, 2f, 0.3f));
        ledRed = Kit.Mat("LED_Rouge", new Color(0.9f, 0.1f, 0.1f), 0.8f, 0f, new Color(2f, 0.1f, 0.1f));
        signBlue = Kit.Mat("Panneau_Bleu", new Color(0.05f, 0.25f, 0.55f), 0.5f);
        signGreen = Kit.Mat("Panneau_Vert", new Color(0.05f, 0.6f, 0.2f), 0.5f, 0f, new Color(0.05f, 0.9f, 0.25f));
        signYellow = Kit.Mat("Panneau_Jaune", new Color(0.98f, 0.8f, 0.05f), 0.5f);
        signRed = Kit.Mat("Panneau_Rouge", new Color(0.8f, 0.08f, 0.08f), 0.5f);
        white = Kit.Mat("Blanc", new Color(0.93f, 0.93f, 0.93f), 0.5f);
        dark = Kit.Mat("Noir", new Color(0.33f, 0.35f, 0.38f), 0.45f, 0.3f);
        metalGrey = Kit.Mat("Metal_Gris", new Color(0.55f, 0.57f, 0.6f), 0.6f, 0.7f);
        lockerBlue = Kit.Mat("Casier_Bleu", new Color(0.18f, 0.32f, 0.5f), 0.55f, 0.5f);
        wood = Kit.Mat("Bois", new Color(0.55f, 0.38f, 0.22f), 0.35f);
        lampMat = Kit.Mat("Plafonnier", new Color(1f, 1f, 0.97f), 0.2f, 0f, new Color(2.2f, 2.2f, 2.1f));
        asphalt = Kit.Mat("Bitume", new Color(0.24f, 0.25f, 0.26f), 0.15f);
        grass = Kit.Mat("Herbe", new Color(0.25f, 0.45f, 0.18f), 0.1f);
        plant = Kit.Mat("Plante", new Color(0.15f, 0.5f, 0.2f), 0.2f);
    }

    // ---------------------------------------------------------------
    // Bâtiment
    // ---------------------------------------------------------------
    private static readonly List<SlidingDoor> doors = new List<SlidingDoor>();
    private static SlidingDoor labDoor, entranceDoor;

    private static void BuildBuilding(Transform root)
    {
        doors.Clear();
        GameObject building = Kit.Group(root, "Bâtiment (extension)", Vector3.zero).gameObject;
        Transform walls = Kit.Group(building.transform, "Murs", Vector3.zero).transform;

        // L'ancien mur du labo à l'emplacement de la porte est remplacé
        foreach (GameObject go in Kit.All<GameObject>())
            if (go.name == "wall01" && go.transform.parent == null && Vector3.Distance(go.transform.position, Vector3.zero) < 0.1f)
                go.SetActive(false);

        // Mur nord du couloir (le labo est derrière), avec la porte du labo
        WallLine(walls, new Vector3(-11f, 0f, 0f), new Vector3(-6.43f, 0f, 0f));
        WallLine(walls, new Vector3(-2.13f, 0f, 0f), new Vector3(2.13f, 0f, 0f), 2.13f);
        WallLine(walls, new Vector3(2.13f, 0f, 0f), new Vector3(10.5f, 0f, 0f));
        // Fermeture entre le couloir et le mur ouest du labo
        WallLine(walls, new Vector3(-11f, 0f, 0f), new Vector3(-11f, 0f, 4.0f));
        // Mur ouest : sortie de secours vers l'extérieur
        WallLine(walls, new Vector3(-11f, 0f, -8f), new Vector3(-11f, 0f, 0f), 6.5f);
        // Mur sud du couloir : portes du local technique, de la réserve et du vestiaire
        WallLine(walls, new Vector3(-11f, 0f, -3f), new Vector3(5.5f, 0f, -3f), 3.25f, 9.0f, 14.0f);
        // Cloisons entre les pièces
        WallLine(walls, new Vector3(-4.5f, 0f, -8f), new Vector3(-4.5f, 0f, -3f));
        WallLine(walls, new Vector3(0.5f, 0f, -8f), new Vector3(0.5f, 0f, -3f));
        // Mur sud des pièces
        WallLine(walls, new Vector3(-11f, 0f, -8f), new Vector3(5.5f, 0f, -8f));
        // Mur entre accueil et couloir/vestiaire (porte badge)
        WallLine(walls, new Vector3(5.5f, 0f, -8f), new Vector3(5.5f, 0f, 0f), 6.5f);
        // Accueil
        WallLine(walls, new Vector3(5.5f, 0f, -7f), new Vector3(10.5f, 0f, -7f));
        WallLine(walls, new Vector3(10.5f, 0f, -7f), new Vector3(10.5f, 0f, 0f));

        // Sols et plafonds
        GameObject floor = Kit.Prefab("floor", building.transform, Vector3.zero, 0f, Vector3.one);
        if (floor != null)
        {
            floor.name = "Sol extension";
            Kit.FitXZ(floor, -11f, 10.5f, -8f, 0f, FloorTop - 0.002f);
        }
        Ceiling(building.transform, -11f, 10.5f, -8f, 0f);

        // Extérieur
        GameObject outside = Kit.Group(root, "Extérieur", Vector3.zero).gameObject;
        GameObject ground = Kit.Box(outside, "Parking", new Vector3(-19f, -0.05f, 1f), new Vector3(16f, 0.1f, 30f), asphalt, true);
        Kit.Box(outside, "Pelouse", new Vector3(-28.5f, -0.04f, 1f), new Vector3(3f, 0.1f, 30f), grass, true);
        // Marquage au sol
        for (int i = 0; i < 6; i++)
            Kit.Box(outside, "Marquage", new Vector3(-22f, 0.002f, -10f + i * 3.2f), new Vector3(4f, 0.005f, 0.1f), white, false);

        // Portes
        labDoor = Door(building.transform, "Porte du laboratoire", LabDoorPos, Vector3.right, true);
        entranceDoor = Door(building.transform, "Porte d'accès sécurisé", EntranceDoorPos, Vector3.forward, true);
        Door(building.transform, "Sortie de secours", ExitDoorPos, Vector3.forward, false);
        Door(building.transform, "Porte vestiaire", LockersDoorPos, Vector3.right, false);
        Door(building.transform, "Porte réserve", StorageDoorPos, Vector3.right, false);
        Door(building.transform, "Porte local technique", TechnicalDoorPos, Vector3.right, false);

        // Panneaux de porte (côté couloir)
        Vector3 up = Vector3.up * (DoorHeight + 0.35f);
        Kit.Sign(building.transform, "Panneau labo", LabDoorPos + up + new Vector3(0f, 0f, -0.15f), Vector3.back, new Vector2(1.5f, 0.3f), "LABORATOIRE DE CHIMIE\nACCÈS RÉSERVÉ - EPI OBLIGATOIRES", signBlue, Color.white, 0.12f);
        Kit.Sign(building.transform, "Panneau vestiaire", LockersDoorPos + up + new Vector3(0f, 0f, 0.15f), Vector3.forward, new Vector2(1.1f, 0.25f), "VESTIAIRE", signBlue, Color.white, 0.14f);
        Kit.Sign(building.transform, "Panneau réserve", StorageDoorPos + up + new Vector3(0f, 0f, 0.15f), Vector3.forward, new Vector2(1.5f, 0.3f), "RÉSERVE\nPRODUITS CHIMIQUES", signBlue, Color.white, 0.12f);
        Kit.Sign(building.transform, "Panneau local technique", TechnicalDoorPos + up + new Vector3(0f, 0f, 0.15f), Vector3.forward, new Vector2(1.4f, 0.3f), "LOCAL TECHNIQUE\nDANGER ÉLECTRIQUE", signYellow, Color.black, 0.12f);
        Kit.Sign(building.transform, "Panneau accueil", EntranceDoorPos + up + new Vector3(0.15f, 0.45f, 0f), Vector3.right, new Vector2(1.4f, 0.3f), "ZONE SÉCURISÉE\nBADGE OBLIGATOIRE", signRed, Color.white, 0.12f);
        HazardDiamond(building.transform, StorageDoorPos + new Vector3(1.05f, 1.6f, 0.14f), Vector3.forward, "TOXIQUE");
        HazardDiamond(building.transform, StorageDoorPos + new Vector3(-1.05f, 1.6f, 0.14f), Vector3.forward, "CORROSIF");
        HazardDiamond(building.transform, TechnicalDoorPos + new Vector3(1.05f, 1.6f, 0.14f), Vector3.forward, "HAUTE\nTENSION");

        // Lecteurs de badge : accueil -> couloir et couloir -> labo (des deux côtés)
        readerEntrance = Reader(building.transform, entranceDoor, EntranceDoorPos + new Vector3(0.14f, 1.3f, -1.05f), Vector3.right, "badge_entree", "zone sécurisée");
        Reader(building.transform, entranceDoor, EntranceDoorPos + new Vector3(-0.14f, 1.3f, 1.05f), Vector3.left, "", "accueil");
        readerLab = Reader(building.transform, labDoor, LabDoorPos + new Vector3(1.05f, 1.3f, -0.14f), Vector3.back, "badge_labo", "laboratoire");
        Reader(building.transform, labDoor, LabDoorPos + new Vector3(1.05f, 1.3f, 0.14f), Vector3.forward, "", "couloir");

        // Éclairage
        Transform lights = Kit.Group(building.transform, "Éclairage", Vector3.zero).transform;
        for (float x = -8.5f; x < 5f; x += 4.5f) Fixture(lights, new Vector3(x, 0f, -1.5f), 3.2f, 7f);
        Fixture(lights, new Vector3(8f, 0f, -2f), 3.6f, 8f);
        Fixture(lights, new Vector3(8f, 0f, -5.3f), 3.2f, 7f);
        Fixture(lights, new Vector3(3f, 0f, -5.5f), 3.4f, 7f);
        Fixture(lights, new Vector3(-2f, 0f, -5.5f), 3.4f, 7f);
        Fixture(lights, new Vector3(-7.75f, 0f, -5.5f), 3.2f, 8f);

        BuildHall(building.transform);
        BuildCorridor(building.transform);
        BuildLockerRoom(building.transform);
        BuildStorage(building.transform);
        BuildTechnicalRoom(building.transform);
    }

    // Mur droit de a à b, avec des ouvertures de porte (distance depuis a)
    private static void WallLine(Transform parent, Vector3 a, Vector3 b, params float[] doorCenters)
    {
        Vector3 dir = b - a;
        float length = dir.magnitude;
        dir /= length;
        float yaw = Mathf.Abs(dir.x) > 0.5f ? 0f : 90f;

        var openings = new List<float>(doorCenters);
        openings.Sort();
        float cursor = 0f;
        foreach (float d in openings)
        {
            WallSegment(parent, a, dir, cursor, d - DoorWidth / 2f, yaw, 0f, WallHeight);
            WallSegment(parent, a, dir, d - DoorWidth / 2f, d + DoorWidth / 2f, yaw, DoorHeight, WallHeight);   // linteau
            cursor = d + DoorWidth / 2f;
        }
        WallSegment(parent, a, dir, cursor, length, yaw, 0f, WallHeight);
    }

    private static void WallSegment(Transform parent, Vector3 a, Vector3 dir, float from, float to, float yaw, float bottom, float top)
    {
        if (to - from < 0.05f) return;
        Vector3 center = a + dir * ((from + to) / 2f) + Vector3.up * bottom;
        var scale = new Vector3((to - from) / 4.25f, (top - bottom) / 4.25f, 1f);
        GameObject wall = Kit.Prefab("wall01", parent, center, yaw, scale);
        if (wall != null) wall.name = "Mur";
    }

    private static void Ceiling(Transform parent, float minX, float maxX, float minZ, float maxZ)
    {
        Transform ceiling = Kit.Group(parent, "Plafond", Vector3.zero).transform;
        int nx = Mathf.CeilToInt((maxX - minX) / 2.69f);
        int nz = Mathf.CeilToInt((maxZ - minZ) / 2.69f);
        float sx = (maxX - minX) / nx;
        float sz = (maxZ - minZ) / nz;
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < nz; j++)
            {
                GameObject tile = Kit.Prefab("roof", ceiling, Vector3.zero, 0f, Vector3.one);
                if (tile == null) return;
                Kit.FitXZ(tile, minX + i * sx, minX + (i + 1) * sx, minZ + j * sz, minZ + (j + 1) * sz, 4.30f);
            }
    }

    // Porte coulissante : cadre + battant vitré qui glisse dans le mur
    private static SlidingDoor Door(Transform parent, string name, Vector3 center, Vector3 along, bool badge)
    {
        Vector3 normal = Vector3.Cross(Vector3.up, along);
        GameObject root = Kit.Group(parent, name, center, Quaternion.LookRotation(normal).eulerAngles.y);

        float w = DoorWidth;
        float h = DoorHeight;
        Kit.Box(root, "Montant G", new Vector3(-w / 2f - 0.04f, h / 2f, 0f), new Vector3(0.08f, h, 0.3f), frameMat, false);
        Kit.Box(root, "Montant D", new Vector3(w / 2f + 0.04f, h / 2f, 0f), new Vector3(0.08f, h, 0.3f), frameMat, false);
        Kit.Box(root, "Traverse", new Vector3(0f, h + 0.04f, 0f), new Vector3(w + 0.16f, 0.08f, 0.3f), frameMat, false);

        var panel = new GameObject("Battant");
        panel.transform.SetParent(root.transform, false);
        Kit.Box(panel, "Tôle", new Vector3(0f, h / 2f, 0f), new Vector3(w - 0.02f, h - 0.02f, 0.05f), doorMetal, true);
        Kit.Box(panel, "Hublot", new Vector3(0f, h * 0.68f, 0f), new Vector3(0.5f, 0.6f, 0.055f), doorGlass, false);
        Kit.Box(panel, "Poignée", new Vector3(-w / 2f + 0.15f, 1.05f, 0.05f), new Vector3(0.03f, 0.35f, 0.04f), dark, false);
        Kit.Box(panel, "Poignée 2", new Vector3(-w / 2f + 0.15f, 1.05f, -0.05f), new Vector3(0.03f, 0.35f, 0.04f), dark, false);
        if (badge) Kit.Box(panel, "Bande", new Vector3(0f, 0.25f, 0f), new Vector3(w - 0.02f, 0.06f, 0.056f), signRed, false);
        Kit.IgnoreForNavMesh(panel);

        var door = root.AddComponent<SlidingDoor>();
        var so = new UnityEditor.SerializedObject(door);
        so.FindProperty("panel").objectReferenceValue = panel.transform;
        so.FindProperty("openOffset").vector3Value = new Vector3(w - 0.08f, 0f, 0f);
        so.FindProperty("requiresBadge").boolValue = badge;
        so.ApplyModifiedPropertiesWithoutUndo();
        doors.Add(door);
        return door;
    }

    private static BadgeReader readerEntrance, readerLab;

    private static BadgeReader Reader(Transform parent, SlidingDoor door, Vector3 position, Vector3 facing, string stepId, string zone)
    {
        var root = new GameObject("Lecteur de badge");
        root.transform.SetParent(parent, false);
        root.transform.position = position;
        root.transform.rotation = Quaternion.LookRotation(facing);
        Kit.Box(root, "Boîtier", Vector3.zero, new Vector3(0.1f, 0.15f, 0.03f), white, false);
        GameObject led = Kit.Box(root, "Voyant", new Vector3(0f, 0.05f, 0.017f), new Vector3(0.05f, 0.012f, 0.005f), ledIdle, false);
        Kit.Box(root, "Zone", new Vector3(0f, -0.015f, 0.016f), new Vector3(0.07f, 0.07f, 0.004f), metalGrey, false);
        Kit.Label(root.transform, "BADGE", new Vector3(0f, -0.06f, 0.017f), new Vector2(0.08f, 0.02f), new Color(0.1f, 0.15f, 0.3f), 0.02f);
        Kit.AddBoxCollider(root, Vector3.zero, new Vector3(0.12f, 0.17f, 0.06f));
        Kit.AddBoxCollider(root, new Vector3(0f, 0f, 0.06f), new Vector3(0.22f, 0.25f, 0.16f), true);   // zone où l'on passe le badge (VR)

        var reader = root.AddComponent<BadgeReader>();
        var so = new UnityEditor.SerializedObject(reader);
        so.FindProperty("door").objectReferenceValue = door;
        so.FindProperty("led").objectReferenceValue = led.GetComponent<Renderer>();
        so.FindProperty("ledIdle").objectReferenceValue = ledIdle;
        so.FindProperty("ledOk").objectReferenceValue = ledGreen;
        so.FindProperty("ledRefused").objectReferenceValue = ledRed;
        so.FindProperty("stepId").stringValue = stepId;
        so.FindProperty("zoneName").stringValue = zone;
        so.ApplyModifiedPropertiesWithoutUndo();
        return reader;
    }

    private static void Fixture(Transform parent, Vector3 floorPos, float intensity, float range)
    {
        GameObject fixture = Kit.Group(parent, "Plafonnier", new Vector3(floorPos.x, 4.22f, floorPos.z));
        GameObject lamp = Kit.Prefab("CeilingLight_Baked", fixture.transform, fixture.transform.position, 0f, Vector3.one);
        if (lamp != null)
        {
            foreach (Light l in lamp.GetComponentsInChildren<Light>()) l.enabled = false;   // notre lumière temps réel éclaire
            Bounds lb = Kit.Bounds(lamp);
            if (lb.size.x > 0.01f) lamp.transform.localScale *= 1.2f / Mathf.Max(lb.size.x, lb.size.z);
            lb = Kit.Bounds(lamp);
            lamp.transform.position += new Vector3(0f, 4.29f - lb.max.y, 0f);
        }
        else
        {
            Kit.Box(fixture, "Dalle", Vector3.zero, new Vector3(1.2f, 0.04f, 0.3f), lampMat, false);
            Kit.Box(fixture, "Cadre", new Vector3(0f, 0.01f, 0f), new Vector3(1.26f, 0.03f, 0.36f), metalGrey, false);
        }
        Kit.PointLight(fixture, new Vector3(0f, -0.35f, 0f), new Color(1f, 0.97f, 0.92f), intensity, range);
    }

    private static void HazardDiamond(Transform parent, Vector3 position, Vector3 facing, string text)
    {
        var root = new GameObject("Pictogramme " + text);
        root.transform.SetParent(parent, false);
        root.transform.position = position;
        root.transform.rotation = Quaternion.LookRotation(facing);
        GameObject outer = Kit.Box(root, "Bord", Vector3.zero, new Vector3(0.3f, 0.3f, 0.01f), signRed, false);
        outer.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        GameObject inner = Kit.Box(root, "Fond", new Vector3(0f, 0f, 0.004f), new Vector3(0.25f, 0.25f, 0.01f), white, false);
        inner.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        Kit.Label(root.transform, text, new Vector3(0f, 0f, 0.011f), new Vector2(0.24f, 0.12f), Color.black, 0.05f);
    }

    // ---------------------------------------------------------------
    // Pièces
    // ---------------------------------------------------------------
    private static GameObject badgeObject;
    private static Transform boardAnchor;

    private static void BuildHall(Transform parent)
    {
        GameObject hall = Kit.Group(parent, "Accueil", Vector3.zero).gameObject;

        // Comptoir d'accueil
        GameObject desk = Kit.Prefab("table with drawers", hall.transform, new Vector3(8.6f, FloorTop, -6.1f), 0f, Vector3.one);
        Kit.Prefab("chair", hall.transform, new Vector3(8.6f, FloorTop, -5.0f), 180f, Vector3.one * 0.85f);
        float deskTop = desk != null ? Kit.Bounds(desk).max.y : 1.07f;

        // Présentoir à badges sur le mur, juste à côté de la porte sécurisée (bien visible)
        GameObject station = Kit.Group(hall.transform, "Présentoir à badges", new Vector3(5.63f, FloorTop + 1.3f, -5.0f), 90f);
        Kit.Box(station, "Plaque", new Vector3(0f, 0f, 0.01f), new Vector3(0.45f, 0.55f, 0.02f), signBlue, false);
        Kit.Label(station.transform, "RETRAIT\nDES BADGES", new Vector3(0f, 0.19f, 0.022f), new Vector2(0.4f, 0.13f), Color.white, 0.06f);
        Kit.Box(station, "Tablette", new Vector3(0f, -0.08f, 0.07f), new Vector3(0.36f, 0.02f, 0.12f), metalGrey, true);

        // Cadre lumineux jaune autour du badge (disparaît quand on le prend)
        GameObject highlight = new GameObject("Repère lumineux");
        highlight.transform.SetParent(station.transform, false);
        Material glow = Kit.Mat("Repere_Badge", new Color(1f, 0.85f, 0.1f), 0.3f, 0f, new Color(0.5f, 0.4f, 0.05f));
        Kit.Box(highlight, "Haut", new Vector3(0f, 0.09f, 0.022f), new Vector3(0.3f, 0.015f, 0.005f), glow, false);
        Kit.Box(highlight, "Bas", new Vector3(0f, -0.065f, 0.022f), new Vector3(0.3f, 0.015f, 0.005f), glow, false);
        Kit.Box(highlight, "Gauche", new Vector3(-0.145f, 0.012f, 0.022f), new Vector3(0.015f, 0.17f, 0.005f), glow, false);
        Kit.Box(highlight, "Droite", new Vector3(0.145f, 0.012f, 0.022f), new Vector3(0.015f, 0.17f, 0.005f), glow, false);
        Kit.PointLight(highlight, new Vector3(0f, 0f, 0.15f), new Color(1f, 0.85f, 0.4f), 0.12f, 0.5f);
        Kit.Label(highlight.transform, "VOTRE BADGE", new Vector3(0f, -0.2f, 0.022f), new Vector2(0.4f, 0.06f), new Color(1f, 0.9f, 0.3f), 0.05f);

        // Le badge, posé debout sur la tablette, face à la pièce (plus grand qu'un vrai pour être bien visible)
        badgeObject = Kit.Group(station.transform, "Badge", station.transform.TransformPoint(new Vector3(0f, 0.012f, 0.06f)), 0f);
        badgeObject.transform.localRotation = Quaternion.Euler(80f, 0f, 0f);
        Kit.Box(badgeObject, "Carte", new Vector3(0f, 0.002f, 0f), new Vector3(0.13f, 0.005f, 0.08f), white, false);
        Kit.Box(badgeObject, "Bande", new Vector3(0f, 0.0035f, 0.025f), new Vector3(0.13f, 0.002f, 0.022f), signBlue, false);
        Kit.Box(badgeObject, "Photo", new Vector3(-0.038f, 0.0035f, -0.012f), new Vector3(0.033f, 0.002f, 0.04f), metalGrey, false);
        Kit.Box(badgeObject, "Cordon", new Vector3(0f, 0.002f, 0.06f), new Vector3(0.02f, 0.003f, 0.04f), signRed, false);
        Kit.AddBoxCollider(badgeObject, new Vector3(0f, 0.02f, 0f), new Vector3(0.24f, 0.08f, 0.17f));   // zone de saisie plus large que la carte
        var card = badgeObject.AddComponent<BadgeCard>();
        Kit.Set(card, "highlight", highlight);
        Kit.Grab(badgeObject, card.Take, 0.05f);
        badgeObject.GetComponent<Rigidbody>().isKinematic = true;   // il ne tombe pas avant d'être pris

        // Plantes et bancs d'attente
        Plant(hall.transform, new Vector3(10.0f, FloorTop, -0.6f));
        Plant(hall.transform, new Vector3(6.1f, FloorTop, -6.5f));
        Bench(hall.transform, new Vector3(10.05f, FloorTop, -3.5f), 90f);

        // Affiches
        Kit.Sign(hall.transform, "Bienvenue", new Vector3(10.37f, 2.9f, -3.5f), Vector3.left, new Vector2(2.6f, 0.5f),
            "LABORATOIRE DE CHIMIE\nACCUEIL", signBlue, Color.white, 0.25f);
        Kit.Sign(hall.transform, "Consignes", new Vector3(7.8f, 1.75f, -6.87f), Vector3.forward, new Vector2(1.6f, 1.1f),
            "CONSIGNES DE SÉCURITÉ\n\n1. Badge obligatoire\n2. EPI au vestiaire avant le labo\n3. Ventilation en marche avant toute manipulation\n4. Ne jamais mélanger eau de Javel et acide\n5. Alarme : évacuer vers le point de rassemblement",
            white, new Color(0.1f, 0.1f, 0.15f), 0.07f);

        boardAnchor = Kit.Group(hall.transform, "Place du panneau", new Vector3(7.3f, FloorTop, -3.2f), 90f).transform;
    }

    private static void BuildCorridor(Transform parent)
    {
        GameObject corridor = Kit.Group(parent, "Couloir", Vector3.zero).gameObject;
        Kit.Sign(corridor.transform, "Plan d'évacuation", new Vector3(-5.2f, 1.6f, -2.86f), Vector3.forward, new Vector2(1.1f, 0.75f),
            "PLAN D'ÉVACUATION\n\nEn cas d'alarme : suivez les flèches vertes\nvers la SORTIE DE SECOURS (ouest)\npuis le POINT DE RASSEMBLEMENT", white, new Color(0.05f, 0.35f, 0.1f), 0.06f);
        Bench(corridor.transform, new Vector3(0.9f, FloorTop, -2.65f), 0f);
        Plant(corridor.transform, new Vector3(4.9f, FloorTop, -2.6f));
    }

    private static readonly Dictionary<string, Vector3> ppeSpots = new Dictionary<string, Vector3>();

    private static void BuildLockerRoom(Transform parent)
    {
        GameObject room = Kit.Group(parent, "Vestiaire", Vector3.zero).gameObject;

        // Rangée de casiers contre le mur sud (modèle du pack si importé)
        if (LockerModels(room.transform)) { }
        else for (int i = 0; i < 7; i++)
        {
            float x = 1.0f + i * 0.6f;
            GameObject locker = Kit.Group(room.transform, "Casier", new Vector3(x, FloorTop, -7.6f));
            Kit.Box(locker, "Caisson", new Vector3(0f, 0.95f, 0f), new Vector3(0.56f, 1.9f, 0.5f), lockerBlue, true);
            Kit.Box(locker, "Porte", new Vector3(0f, 0.97f, 0.252f), new Vector3(0.5f, 1.8f, 0.01f), lockerBlue, false);
            Kit.Box(locker, "Aération", new Vector3(0f, 1.6f, 0.258f), new Vector3(0.3f, 0.12f, 0.005f), dark, false);
            Kit.Box(locker, "Poignée", new Vector3(0.18f, 1.0f, 0.262f), new Vector3(0.025f, 0.12f, 0.02f), metalGrey, false);
            Kit.Label(locker.transform, (i + 1).ToString(), new Vector3(0f, 1.78f, 0.26f), new Vector2(0.1f, 0.06f), Color.white, 0.05f);
        }
        Bench(room.transform, new Vector3(3.0f, FloorTop, -5.4f), 0f);

        // Patère murale pour la blouse
        Kit.Box(room, "Patère", new Vector3(0.65f, FloorTop + 1.95f, -3.95f), new Vector3(0.05f, 0.03f, 0.3f), metalGrey, false);

        ppeSpots["lunettes"] = new Vector3(2.7f, FloorTop + 0.5f, -5.4f);
        ppeSpots["gants"] = new Vector3(3.6f, FloorTop + 0.5f, -5.4f);
        ppeSpots["blouse"] = new Vector3(0.9f, 1.2f, -3.95f);

        Kit.Sign(room.transform, "EPI", new Vector3(0.64f, 1.8f, -5.5f), Vector3.right, new Vector2(1.2f, 0.7f),
            "EPI OBLIGATOIRES\n\nLunettes de protection\nGants nitrile\nBlouse en coton", signBlue, Color.white, 0.09f);
        Kit.Box(room, "Miroir", new Vector3(5.36f, 1.5f, -6.8f), new Vector3(0.02f, 1.0f, 0.6f), Kit.Mat("Miroir", new Color(0.8f, 0.85f, 0.9f), 0.98f, 1f), false);
    }

    private static bool LockerModels(Transform parent)
    {
        // Le modèle du pack est un bloc de 3 casiers dont les portes regardent +X : on le tourne vers la pièce (+Z)
        GameObject probe = Model("Locker_Base", parent, new Vector3(3.0f, FloorTop, -7.6f), LockerYaw, 1.9f);
        if (probe == null) return false;
        Bounds pb = Kit.Bounds(probe);
        float width = pb.size.x, depth = pb.size.z;
        Object.DestroyImmediate(probe);

        int count = Mathf.Clamp(Mathf.FloorToInt(4.4f / width), 1, 6);
        float z = -8.0f + depth / 2f + 0.03f;                // contre le mur sud
        for (int i = 0; i < count; i++)
        {
            float x = 3.0f + (i - (count - 1) / 2f) * width;
            GameObject locker = Model("Locker_Base", parent, new Vector3(x, FloorTop, z), LockerYaw, 1.9f);
            Repaint(locker, "Casier", new Color(0.25f, 0.42f, 0.62f));
            EnsureColliders(locker);
        }
        report.Add("Casiers : " + count + " blocs du pack (" + width.ToString("F2") + " m)");
        return true;
    }

    public static float LockerYaw = 270f;
    public static float ShelfYaw = 0f;

    private static readonly List<(Vector3 pos, Vector3 facing)> shelfSlots = new List<(Vector3, Vector3)>();

    private static void BuildStorage(Transform parent)
    {
        GameObject room = Kit.Group(parent, "Réserve", Vector3.zero).gameObject;
        shelfSlots.Clear();

        GameObject south = ShelfUnit(room.transform, new Vector3(-2.0f, FloorTop, -7.6f), 0f);
        GameObject west = ShelfUnit(room.transform, new Vector3(-4.1f, FloorTop, -5.5f), 90f);
        Physics.SyncTransforms();

        // Niveaux réels des tablettes (mesurés sur le modèle)
        List<float> southLevels = ShelfLevels(south), westLevels = ShelfLevels(west);
        float bottleLevel = Closest(southLevels, FloorTop + 1.2f);

        // Emplacements pour les 5 flacons du protocole : tablette à ~1,2 m de l'étagère sud
        foreach (Vector3 p in ShelfRow(south, bottleLevel, 5))
            shelfSlots.Add((p, Vector3.forward));

        // Flacons de décor sur les autres tablettes
        Color[] colors = { new Color(0.9f, 0.9f, 0.9f), new Color(0.4f, 0.25f, 0.12f), new Color(0.2f, 0.4f, 0.75f), new Color(0.85f, 0.85f, 0.4f) };
        string[] names = { "Eau distillée", "Acétone", "Sulfate de cuivre", "Glycérol", "Chlorure de sodium", "Acide citrique" };
        int k = 0;
        foreach (float level in southLevels)
        {
            if (Mathf.Abs(level - bottleLevel) < 0.01f || level > FloorTop + 1.9f) continue;
            foreach (Vector3 p in ShelfRow(south, level, 4))
            { Decoy(room.transform, p, Vector3.forward, colors[k % colors.Length], names[k % names.Length]); k++; }
        }
        foreach (float level in westLevels)
        {
            if (level > FloorTop + 1.9f) continue;
            foreach (Vector3 p in ShelfRow(west, level, 4))
            { Decoy(room.transform, p, Vector3.right, colors[(k + 1) % colors.Length], names[(k + 2) % names.Length]); k++; }
        }
        report.Add("Réserve : tablettes sud " + southLevels.Count + ", ouest " + westLevels.Count);

        // Armoire de sécurité pour les inflammables
        GameObject cabinet = Kit.Group(room.transform, "Armoire inflammables", new Vector3(0.0f, FloorTop, -5.0f), 270f);
        Kit.Box(cabinet, "Caisson", new Vector3(0f, 0.9f, 0f), new Vector3(0.9f, 1.8f, 0.6f), signYellow, true);
        Kit.Box(cabinet, "Séparation", new Vector3(0f, 0.9f, 0.302f), new Vector3(0.01f, 1.7f, 0.005f), dark, false);
        Kit.Label(cabinet.transform, "INFLAMMABLE\nTenir à l'écart de toute flamme", new Vector3(0f, 1.3f, 0.306f), new Vector2(0.8f, 0.3f), new Color(0.6f, 0.05f, 0.05f), 0.07f);

        Kit.Sign(room.transform, "Règle", new Vector3(-2.0f, 2.45f, -7.87f), Vector3.forward, new Vector2(2.2f, 0.35f),
            "LISEZ L'ÉTIQUETTE AVANT DE PRENDRE UN PRODUIT", signRed, Color.white, 0.1f);
    }

    // Hauteurs des tablettes : on « sonde » le modèle de haut en bas au centre
    private static List<float> ShelfLevels(GameObject shelf)
    {
        var levels = new List<float>();
        Bounds b = Kit.Bounds(shelf);
        float y = b.max.y + 0.1f;
        for (int i = 0; i < 10; i++)
        {
            if (!Physics.Raycast(new Vector3(b.center.x, y, b.center.z), Vector3.down, out RaycastHit hit, y - b.min.y + 0.05f, ~0, QueryTriggerInteraction.Ignore)) break;
            if (!hit.collider.transform.IsChildOf(shelf.transform)) break;
            levels.Insert(0, hit.point.y);
            y = hit.point.y - 0.08f;
        }
        return levels;
    }

    private static float Closest(List<float> values, float target)
    {
        float best = target, dist = float.MaxValue;
        foreach (float v in values) if (Mathf.Abs(v - target) < dist) { dist = Mathf.Abs(v - target); best = v; }
        return best;
    }

    // Points alignés sur une tablette, le long du grand côté du meuble
    private static List<Vector3> ShelfRow(GameObject shelf, float level, int count)
    {
        var points = new List<Vector3>();
        Bounds b = Kit.Bounds(shelf);
        bool alongX = b.size.x >= b.size.z;
        float min = (alongX ? b.min.x : b.min.z) + 0.12f, max = (alongX ? b.max.x : b.max.z) - 0.12f;
        for (int i = 0; i < count; i++)
        {
            float a = Mathf.Lerp(min, max, (i + 0.5f) / count);
            Vector3 p = alongX ? new Vector3(a, level, b.center.z) : new Vector3(b.center.x, level, a);
            points.Add(OnSurface(p, 0.15f));
        }
        return points;
    }

    private static GameObject ShelfUnit(Transform parent, Vector3 position, float yaw)
    {
        GameObject model = Model("Metal_Shelve_Base", parent, position, yaw + ShelfYaw, 2.0f);
        if (model != null)
        {
            EnsureColliders(model);
            Physics.SyncTransforms();
            return model;
        }
        GameObject unit = Kit.Group(parent, "Étagère métallique", position, yaw);
        float w = 2.0f, d = 0.45f;
        foreach (float sx in new[] { -w / 2f, w / 2f })
            foreach (float sz in new[] { -d / 2f, d / 2f })
                Kit.Box(unit, "Montant", new Vector3(sx, 1.0f, sz), new Vector3(0.04f, 2.0f, 0.04f), metalGrey, false);
        foreach (float y in new[] { 0.3f, 0.8f, 1.3f, 1.8f })
            Kit.Box(unit, "Tablette", new Vector3(0f, y, 0f), new Vector3(w, 0.025f, d), metalGrey, true);
        return unit;
    }

    private static void Decoy(Transform parent, Vector3 shelfPos, Vector3 facing, Color color, string label)
    {
        GameObject bottle = Kit.Group(parent, "Flacon " + label, shelfPos, Quaternion.LookRotation(facing).eulerAngles.y);
        Kit.Prim(bottle, "Corps", PrimitiveType.Cylinder, new Vector3(0f, 0.11f, 0f), new Vector3(0.1f, 0.11f, 0.1f), Kit.Mat("Flacon_" + ColorUtility.ToHtmlStringRGB(color), color, 0.7f), false);
        Kit.Prim(bottle, "Bouchon", PrimitiveType.Cylinder, new Vector3(0f, 0.235f, 0f), new Vector3(0.05f, 0.02f, 0.05f), dark, false);
        Kit.Prim(bottle, "Étiquette", PrimitiveType.Cylinder, new Vector3(0f, 0.1f, 0f), new Vector3(0.102f, 0.045f, 0.102f), white, false);
        Kit.Label(bottle.transform, label, new Vector3(0f, 0.1f, 0.053f), new Vector2(0.09f, 0.04f), Color.black, 0.02f);
    }

    private static void BuildTechnicalRoom(Transform parent)
    {
        GameObject room = Kit.Group(parent, "Local technique", Vector3.zero).gameObject;

        // Centrale de ventilation avec son ventilateur visible
        GameObject unit = Kit.Group(room.transform, "Centrale de ventilation", new Vector3(-7.4f, FloorTop, -7.35f));
        Kit.Box(unit, "Caisson", new Vector3(0f, 0.8f, 0f), new Vector3(2.0f, 1.6f, 1.0f), metalGrey, true);
        Kit.Prim(unit, "Gaine", PrimitiveType.Cylinder, new Vector3(0.6f, 2.9f, 0f), new Vector3(0.45f, 1.3f, 0.45f), metalGrey, false);
        Kit.Label(unit.transform, "CENTRALE DE TRAITEMENT D'AIR", new Vector3(0f, 1.45f, 0.505f), new Vector2(1.6f, 0.15f), Color.black, 0.08f);
        GameObject fan = Kit.Group(unit.transform, "Ventilateur", unit.transform.position + new Vector3(-0.35f, 0.75f, 0.52f), 0f);
        fan.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        FanVisual(fan, 0.9f);

        // Tuyaux le long du mur
        Kit.Prim(room, "Tuyau", PrimitiveType.Cylinder, new Vector3(-8f, 3.6f, -7.75f), new Vector3(0.12f, 2.9f, 0.12f), metalGrey, false)
            .transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        Kit.Prim(room, "Tuyau 2", PrimitiveType.Cylinder, new Vector3(-8f, 3.35f, -7.75f), new Vector3(0.08f, 2.9f, 0.08f), signRed, false)
            .transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

        Kit.Sign(room.transform, "Danger", new Vector3(-10.86f, 2.55f, -5.5f), Vector3.right, new Vector2(1.3f, 0.3f),
            "DANGER ÉLECTRIQUE\nPersonnel autorisé", signYellow, Color.black, 0.1f);
    }

    // Pales de ventilateur (le Transform "Pales" tourne avec CeilingFan)
    private static Transform FanVisual(GameObject root, float diameter)
    {
        Kit.Prim(root, "Carter", PrimitiveType.Cylinder, Vector3.zero, new Vector3(diameter, 0.03f, diameter), white, false);
        Kit.Prim(root, "Moteur", PrimitiveType.Cylinder, new Vector3(0f, -0.06f, 0f), new Vector3(diameter * 0.22f, 0.06f, diameter * 0.22f), metalGrey, false);
        var blades = new GameObject("Pales");
        blades.transform.SetParent(root.transform, false);
        blades.transform.localPosition = new Vector3(0f, -0.1f, 0f);
        for (int i = 0; i < 4; i++)
        {
            var arm = new GameObject("Pale");
            arm.transform.SetParent(blades.transform, false);
            arm.transform.localRotation = Quaternion.Euler(0f, i * 90f, 0f);
            GameObject blade = Kit.Box(arm, "Lame", new Vector3(diameter * 0.24f, 0f, 0f), new Vector3(diameter * 0.4f, 0.012f, diameter * 0.12f), metalGrey, false);
            blade.transform.localRotation = Quaternion.Euler(15f, 0f, 0f);
        }
        var cf = root.AddComponent<CeilingFan>();
        Kit.Set(cf, "blades", blades.transform);
        return blades.transform;
    }

    private static void Bench(Transform parent, Vector3 position, float yaw)
    {
        GameObject bench = Kit.Group(parent, "Banc", position, yaw);
        Kit.Box(bench, "Assise", new Vector3(0f, 0.45f, 0f), new Vector3(2.0f, 0.05f, 0.4f), wood, true);
        Kit.Box(bench, "Pied G", new Vector3(-0.85f, 0.22f, 0f), new Vector3(0.06f, 0.44f, 0.35f), metalGrey, false);
        Kit.Box(bench, "Pied D", new Vector3(0.85f, 0.22f, 0f), new Vector3(0.06f, 0.44f, 0.35f), metalGrey, false);
    }

    private static void Plant(Transform parent, Vector3 position)
    {
        GameObject pot = Kit.Group(parent, "Plante", position);
        Kit.Prim(pot, "Pot", PrimitiveType.Cylinder, new Vector3(0f, 0.22f, 0f), new Vector3(0.4f, 0.22f, 0.4f), Kit.Mat("Pot_Terre", new Color(0.72f, 0.42f, 0.28f), 0.3f), true);
        Kit.Prim(pot, "Feuillage", PrimitiveType.Sphere, new Vector3(0f, 0.8f, 0f), new Vector3(0.7f, 0.9f, 0.7f), plant, false);
        Kit.Prim(pot, "Feuillage 2", PrimitiveType.Sphere, new Vector3(0.12f, 1.15f, 0.05f), new Vector3(0.45f, 0.55f, 0.45f), plant, false);
    }
}
