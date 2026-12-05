using System.Collections.Generic;
using UnityEngine;

// Répliques parlées d'un personnage (clips audio dans Assets/Audio/Voix).
// Les scripts des PNJ appellent Say("panique") ; la réplique est jouée en son 3D, sans se chevaucher.
public class NPCVoice : MonoBehaviour
{
    [System.Serializable]
    public class Line
    {
        public string key;
        public AudioClip[] clips;
    }

    [SerializeField] private List<Line> lines = new List<Line>();
    [SerializeField] private float minGap = 2.5f;      // pas deux répliques collées
    [SerializeField] private float headHeight = 1.6f;

    private AudioSource source;
    private float nextAllowed;

    private void Awake()
    {
        var mouth = new GameObject("Voix");
        mouth.transform.SetParent(transform, false);
        mouth.transform.localPosition = Vector3.up * headHeight;
        source = mouth.AddComponent<AudioSource>();
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 1.5f;
        source.maxDistance = 20f;
        source.playOnAwake = false;
        source.volume = 1f;
    }

    public bool Has(string key) => Find(key) != null;

    // force : coupe la réplique en cours (ex. un cri de douleur)
    public void Say(string key, bool force = false)
    {
        Line line = Find(key);
        if (line == null || line.clips == null || line.clips.Length == 0 || source == null) return;
        if (!force && (source.isPlaying || Time.time < nextAllowed)) return;
        AudioClip clip = line.clips[Random.Range(0, line.clips.Length)];
        if (clip == null) return;
        source.Stop();
        source.clip = clip;
        source.Play();
        nextAllowed = Time.time + clip.length + minGap;
    }

    private Line Find(string key)
    {
        foreach (Line l in lines) if (l.key == key) return l;
        return null;
    }
}
