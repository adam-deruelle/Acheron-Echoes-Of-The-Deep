using UnityEngine;

/// <summary>
/// Fait clignoter au hasard une liste de petits voyants (baies serveurs, consoles...)
/// en echangeant leur materiau. Un seul composant pour tout un groupe : un seul Update.
/// </summary>
public class VoyantsClignotants : MonoBehaviour
{
    public Renderer[] voyants;
    public Material allume;
    public Material eteint;
    [Tooltip("Duree aleatoire d'un etat (secondes).")]
    public Vector2 periode = new Vector2(0.15f, 2.2f);
    [Range(0f, 1f)] public float probabiliteAllume = 0.6f;

    float[] prochains;

    void Start()
    {
        if (voyants == null) return;
        prochains = new float[voyants.Length];
        for (int i = 0; i < voyants.Length; i++) prochains[i] = Time.time + Random.Range(0f, periode.y);
    }

    void Update()
    {
        if (prochains == null) return;
        float t = Time.time;
        for (int i = 0; i < voyants.Length; i++)
        {
            if (t < prochains[i] || voyants[i] == null) continue;
            voyants[i].sharedMaterial = Random.value < probabiliteAllume ? allume : eteint;
            prochains[i] = t + Random.Range(periode.x, periode.y);
        }
    }
}
