using System.Collections;
using UnityEngine;

/// <summary>
/// Une immense silhouette qui passe de temps en temps au-dessus du toit en verre.
/// Elle traverse lentement le ciel de la salle puis disparait dans le noir (brouillard).
/// Sa queue ondule grace a une chaine de segments.
/// </summary>
public class SilhouetteAbyssale : MonoBehaviour
{
    [Tooltip("Racine visuelle de la creature (enfant de cet objet).")]
    public Transform corps;
    [Tooltip("Segments de la queue, de la base vers le bout.")]
    public Transform[] segments;

    [Header("Trajet")]
    public float rayon = 45f;
    public float hauteur = 26f;
    public float duree = 32f;
    [Tooltip("Attente aleatoire entre deux passages (secondes).")]
    public Vector2 attente = new Vector2(70f, 140f);
    public float premierPassage = 25f;

    [Header("Nage")]
    public float amplitude = 14f;
    public float frequence = 0.45f;

    [Header("Son")]
    public AmbianceSonore sons;
    public string familleSon = "Chant";

    Quaternion[] rotationsInitiales;

    void Awake()
    {
        if (segments != null)
        {
            rotationsInitiales = new Quaternion[segments.Length];
            for (int i = 0; i < segments.Length; i++)
                if (segments[i] != null) rotationsInitiales[i] = segments[i].localRotation;
        }
        if (corps != null) corps.gameObject.SetActive(false);
    }

    void OnEnable() { StartCoroutine(Cycle()); }

    IEnumerator Cycle()
    {
        yield return new WaitForSeconds(premierPassage);
        while (true)
        {
            yield return Passage();
            yield return new WaitForSeconds(Random.Range(attente.x, attente.y));
        }
    }

    IEnumerator Passage()
    {
        if (corps == null) yield break;
        float angle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
        float ecart = Random.Range(-35f, 35f) * Mathf.Deg2Rad;
        Vector3 c = transform.position;
        Vector3 depart = c + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * rayon + Vector3.up * (hauteur + Random.Range(-3f, 3f));
        Vector3 arrivee = c - new Vector3(Mathf.Cos(angle + ecart), 0f, Mathf.Sin(angle + ecart)) * rayon + Vector3.up * (hauteur + Random.Range(-3f, 3f));
        Vector3 direction = (arrivee - depart).normalized;

        corps.gameObject.SetActive(true);
        bool sonJoue = false;
        float t = 0f;
        while (t < duree)
        {
            t += Time.deltaTime;
            float k = t / duree;
            // legere courbe : la creature "plonge" un peu au milieu du trajet
            corps.position = Vector3.Lerp(depart, arrivee, k) + Vector3.down * Mathf.Sin(k * Mathf.PI) * 3f;
            corps.rotation = Quaternion.LookRotation(direction, Vector3.up);
            Onduler(t);
            if (!sonJoue && k > 0.3f)
            {
                sonJoue = true;
                if (sons != null) sons.JouerFamille(familleSon);
            }
            yield return null;
        }
        corps.gameObject.SetActive(false);
    }

    void Onduler(float t)
    {
        if (segments == null) return;
        for (int i = 0; i < segments.Length; i++)
        {
            if (segments[i] == null) continue;
            float a = Mathf.Sin(t * frequence * Mathf.PI * 2f - i * 0.7f) * amplitude * (0.4f + 0.6f * i / Mathf.Max(1, segments.Length - 1));
            segments[i].localRotation = rotationsInitiales[i] * Quaternion.Euler(0f, a, 0f);
        }
    }
}
