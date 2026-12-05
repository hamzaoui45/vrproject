using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Équipement de protection (lunettes, gants, blouse) : on le prend pour l'enfiler.
// Clavier : E. VR : Grip. L'objet glisse vers le joueur puis disparaît (il est « porté »).
public class EquipmentItem : MonoBehaviour, IInteractable
{
    [SerializeField] private string equipmentId = "lunettes";
    [SerializeField] private string displayName = "safety goggles";
    [SerializeField] private float animDuration = 0.35f;

    private bool collected;

    public string Prompt => "E: take " + displayName;

    public void Interact()
    {
        if (collected) return;

        // Le scénario vérifie d'abord : bon équipement au bon moment ?
        if (ScenarioManager.Instance != null && !ScenarioManager.Instance.TryCompleteStep(equipmentId))
            return;

        collected = true;
        StartCoroutine(PickupAnimation());
    }

    private IEnumerator PickupAnimation()
    {
        // La manette lâche l'objet tout de suite (sinon elle garde une référence vers un objet qui disparaît)
        XRBaseInteractable xr = GetComponent<XRBaseInteractable>();
        if (xr != null) xr.enabled = false;
        if (TryGetComponent(out Rigidbody rb)) rb.isKinematic = true;
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;

        AudioSource sound = SoundFactory.Source3D(gameObject, SoundFactory.Noise("Tissu", 0.3f, 0.2f, 0.85f), false, 4f);
        sound.Play();

        Transform cam = Camera.main.transform;
        Vector3 startPos = transform.position;
        Vector3 startScale = transform.localScale;

        // L'objet glisse en douceur vers la poitrine du joueur en rétrécissant
        for (float t = 0f; t < animDuration; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / animDuration);
            Vector3 chest = cam.position + cam.forward * 0.25f - Vector3.up * 0.35f;
            transform.position = Vector3.Lerp(startPos, chest, k);
            transform.localScale = Vector3.Lerp(startScale, startScale * 0.05f, k);
            yield return null;
        }

        // On cache l'objet au lieu de le détruire : plus propre pour XR
        foreach (Renderer r in GetComponentsInChildren<Renderer>()) r.enabled = false;
        yield return new WaitForSeconds(0.4f);   // laisse le son finir
        gameObject.SetActive(false);
    }
}
