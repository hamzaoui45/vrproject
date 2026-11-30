using UnityEngine;

// Petits sons générés par code (pas besoin de fichiers audio) : sifflement, bip, crépitement, eau.
public static class SoundFactory
{
    private const int Rate = 44100;

    // Bruit blanc filtré : gaz qui s'échappe ou eau qui coule
    public static AudioClip Noise(string name, float seconds, float volume, float smoothing)
    {
        int samples = Mathf.RoundToInt(Rate * seconds);
        float[] data = new float[samples];
        float last = 0f;
        for (int i = 0; i < samples; i++)
        {
            float white = Random.Range(-1f, 1f);
            last = Mathf.Lerp(white, last, smoothing);   // filtre passe-bas simple
            data[i] = last * volume;
        }
        return Make(name, data);
    }

    // Bip de téléphone
    public static AudioClip Beep(string name, float frequency, float seconds, float volume)
    {
        int samples = Mathf.RoundToInt(Rate * seconds);
        float[] data = new float[samples];
        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / Rate;
            float envelope = Mathf.Clamp01(Mathf.Min(t * 50f, (seconds - t) * 50f));
            data[i] = Mathf.Sin(2f * Mathf.PI * frequency * t) * volume * envelope;
        }
        return Make(name, data);
    }

    // Crépitement électrique : petits claquements aléatoires
    public static AudioClip Crackle(string name, float seconds, float volume)
    {
        int samples = Mathf.RoundToInt(Rate * seconds);
        float[] data = new float[samples];
        for (int i = 0; i < samples; i++)
        {
            if (Random.value < 0.0015f)
            {
                int length = Random.Range(200, 1200);
                for (int k = 0; k < length && i + k < samples; k++)
                    data[i + k] += Random.Range(-1f, 1f) * volume * (1f - (float)k / length);
            }
        }
        return Make(name, data);
    }

    private static AudioClip Make(string name, float[] data)
    {
        AudioClip clip = AudioClip.Create(name, data.Length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // Source audio 3D (le son vient de l'objet)
    public static AudioSource Source3D(GameObject owner, AudioClip clip, bool loop, float maxDistance = 15f)
    {
        AudioSource source = owner.AddComponent<AudioSource>();
        source.clip = clip;
        source.loop = loop;
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.minDistance = 1f;
        source.maxDistance = maxDistance;
        source.rolloffMode = AudioRolloffMode.Linear;
        return source;
    }
}
