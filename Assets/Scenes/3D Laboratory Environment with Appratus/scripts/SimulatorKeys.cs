using UnityEngine;
using UnityEngine.InputSystem;
using Unity.XR.CoreUtils;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

// Tests au clavier avec le simulateur XR : raccourcis qui utilisent EXACTEMENT les mêmes systèmes
// que les manettes du casque (Teleportation Provider, rotation par pas de 45°).
//   U maintenu : viser une zone de téléportation (cercle cyan), relâcher = téléportation  (= stick droit vers l'avant)
//   ,  /  .    : tourner de 45° à gauche / à droite                                       (= stick droit gauche / droite)
//   F1         : afficher / masquer la liste des touches
// Actif seulement quand le simulateur XR est dans la scène (pas avec un vrai casque).
public class SimulatorKeys : MonoBehaviour
{
    [SerializeField] private float maxDistance = 15f;

    private XROrigin origin;
    private TeleportationProvider provider;
    private GameObject marker;
    private bool showHelp = false;   // liste cachée par défaut (F1 pour l'afficher en test)
    private bool aiming, valid;
    private TeleportRequest request;
    private GUIStyle box, label;

    private void Start()
    {
        origin = FindAnyObjectByType<XROrigin>();
        provider = FindAnyObjectByType<TeleportationProvider>();
        marker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        marker.name = "Visée téléportation (clavier)";
        Destroy(marker.GetComponent<Collider>());
        var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        mat.SetColor("_BaseColor", new Color(0.3f, 0.95f, 1f));
        marker.GetComponent<MeshRenderer>().sharedMaterial = mat;
        marker.transform.localScale = new Vector3(0.6f, 0.01f, 0.6f);
        marker.SetActive(false);
    }

    private void Update()
    {
        var kb = Keyboard.current;
        if (kb == null || origin == null) return;

        if (kb.f1Key.wasPressedThisFrame) showHelp = !showHelp;
        if (kb.commaKey.wasPressedThisFrame) Turn(-45f);
        if (kb.periodKey.wasPressedThisFrame) Turn(45f);

        if (kb.uKey.isPressed) Aim();
        else if (aiming)
        {
            aiming = false;
            marker.SetActive(false);
            if (valid && provider != null) { provider.QueueTeleportRequest(request); Debug.Log("Téléportation clavier vers " + request.destinationPosition); }
        }
    }

    private void Turn(float angle)
    {
        origin.RotateAroundCameraUsingOriginUp(angle);
    }

    // Visée en arc (comme le rayon de téléportation des manettes) depuis la tête, dans la direction du regard
    private void Aim()
    {
        aiming = true;
        valid = false;
        Camera cam = origin.Camera;
        if (cam == null) return;
        Vector3 dir = cam.transform.forward;
        Vector3 p = cam.transform.position;
        Vector3 v = dir * 5f + Vector3.up * 0.5f;
        int mask = ~LayerMask.GetMask("Ignore Raycast", "UI");
        for (int i = 0; i < 60; i++)
        {
            Vector3 next = p + v * 0.05f;
            v += Physics.gravity * 0.05f;
            if (Physics.Linecast(p, next, out RaycastHit hit, mask, QueryTriggerInteraction.Collide))
            {
                var target = FindTarget(hit);
                lastHit = hit.collider.name + " -> " + (target != null ? target.name : "aucune zone");
                if (target != null && target.isActiveAndEnabled)
                {
                    Vector3 pos = hit.point;
                    Quaternion rot = origin.transform.rotation;
                    MatchOrientation match = MatchOrientation.WorldSpaceUp;
                    if (target is TeleportationAnchor anchor && anchor.teleportAnchorTransform != null)
                    {
                        pos = anchor.teleportAnchorTransform.position;
                        rot = anchor.teleportAnchorTransform.rotation;
                        match = MatchOrientation.TargetUpAndForward;
                    }
                    request = new TeleportRequest { destinationPosition = pos, destinationRotation = rot, matchOrientation = match };
                    valid = true;
                    marker.transform.position = pos + Vector3.up * 0.02f;
                }
                break;   // un mur ou un meuble arrête l'arc
            }
            p = next;
        }
        marker.SetActive(valid);
    }

    private string lastHit = "";
    public string LastHit => lastHit;
    public bool Valid => valid;

    // Le sol a son propre collider sous la zone de téléportation : on accepte un point de sol
    // situé dans une zone (comme le rayon de téléportation des manettes), ou près d'un point d'ancrage.
    private BaseTeleportationInteractable FindTarget(RaycastHit hit)
    {
        var direct = hit.collider.GetComponentInParent<BaseTeleportationInteractable>();
        if (direct != null) return direct;
        if (hit.normal.y < 0.7f) return null;   // un mur n'est pas un sol
        BaseTeleportationInteractable best = null;
        float bestDist = 1.2f;
        foreach (var t in FindObjectsByType<BaseTeleportationInteractable>(FindObjectsSortMode.None))
        {
            if (t is TeleportationAnchor a)
            {
                Vector3 d = a.transform.position - hit.point; d.y = 0f;
                if (d.magnitude < bestDist) { bestDist = d.magnitude; best = a; }
                continue;
            }
            foreach (Collider c in t.colliders)
            {
                if (c == null || !c.enabled) continue;
                Bounds b = c.bounds; b.Expand(new Vector3(0.05f, 0.3f, 0.05f));
                if (b.Contains(hit.point) && best == null) best = t;
            }
        }
        return best;
    }

    private void OnGUI()
    {
        if (!showHelp) return;
        if (box == null)
        {
            box = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 13, richText = true, wordWrap = false };
            box.normal.textColor = Color.white;
            label = new GUIStyle(GUI.skin.label) { fontSize = 13, richText = true };
            label.normal.textColor = Color.white;
        }
        string[,] rows = {
            { "W A S D  (+ right mouse: look)", "walk  (left stick)" },
            { "Hold U, look, release", "teleport  (right stick up)" },
            { ",  and  .", "turn 45°  (right stick left/right)" },
            { "[  and  ]", "choose left / right hand" },
            { "G", "grip: grab / take" },
            { "T", "trigger: press button, spray" },
            { "Hold 1  or  Backspace", "A / X: skip task" },
            { "M", "Menu: controls on the hand" },
            { "F1", "show / hide this list" } };
        float x = Screen.width - 470, y = 10, h = 20;
        GUI.Box(new Rect(x, y, 460, 34 + rows.GetLength(0) * h), "", box);
        GUI.Label(new Rect(x + 10, y + 6, 440, h), "<b>KEYBOARD  =  QUEST CONTROLLER</b>", label);
        for (int i = 0; i < rows.GetLength(0); i++)
        {
            GUI.Label(new Rect(x + 10, y + 28 + i * h, 200, h), "<b>" + rows[i, 0] + "</b>", label);
            GUI.Label(new Rect(x + 215, y + 28 + i * h, 240, h), rows[i, 1], label);
        }
    }
}
