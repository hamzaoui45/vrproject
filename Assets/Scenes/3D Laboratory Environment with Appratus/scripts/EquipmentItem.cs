using System.Collections;
using UnityEngine;

public class EquipmentItem : MonoBehaviour, IInteractable
{
    [SerializeField] private string equipmentId = "lunettes";
    [SerializeField] private string displayName = "Lunettes";
    [SerializeField] private float animDuration = 0.4f;

    bool collected;

    public string Prompt => "E : prendre " + displayName;

    public void Interact()
    {
        Debug.Log("Interact: '" + equipmentId + "' | manager trouvé: " + (ScenarioManager.Instance != null));

        if (collected) return;

        // ask the scenario first: right item at the right time?
        if (ScenarioManager.Instance != null &&
            !ScenarioManager.Instance.TryCompleteStep(equipmentId))
            return;

        collected = true;
        StartCoroutine(PickupAnimation());
    }

    IEnumerator PickupAnimation()
    {
        if (TryGetComponent(out Rigidbody rb)) rb.isKinematic = true;
        foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;

        Transform cam = Camera.main.transform;
        Vector3 startPos = transform.position;
        Vector3 startScale = transform.localScale;
        float t = 0;

        while (t < animDuration)
        {
            t += Time.deltaTime;
            float k = t / animDuration;
            transform.position = Vector3.Lerp(startPos, cam.position + cam.forward * 0.3f, k);
            transform.localScale = Vector3.Lerp(startScale, startScale * 0.1f, k);
            transform.Rotate(0, 720 * Time.deltaTime, 0);
            yield return null;
        }

        Destroy(gameObject);
    }
}