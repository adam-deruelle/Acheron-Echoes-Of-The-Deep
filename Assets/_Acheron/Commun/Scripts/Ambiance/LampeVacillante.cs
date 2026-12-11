using System.Collections;
using UnityEngine;

/// <summary>
/// Lampe fatiguee : de temps en temps elle gresille quelques instants.
/// Coupe l'ampoule (materiau), la lumiere si elle en a une et la flaque de lumiere au sol.
/// </summary>
public class LampeVacillante : MonoBehaviour
{
    public Light lumiere;
    public Renderer[] ampoules;
    public Material allume;
    public Material eteint;
    [Tooltip("Faux eclairage au sol, coupe en meme temps.")]
    public Renderer[] halos;
    public Vector2 attente = new Vector2(5f, 14f);
    public Vector2Int nombreCoupures = new Vector2Int(2, 6);
    public AudioSource gresillement;

    float intensiteBase;

    void Awake() { if (lumiere != null) intensiteBase = lumiere.intensity; }

    void OnEnable() { StartCoroutine(Vaciller()); }

    IEnumerator Vaciller()
    {
        while (true)
        {
            yield return new WaitForSeconds(Random.Range(attente.x, attente.y));
            if (gresillement != null) gresillement.Play();
            int n = Random.Range(nombreCoupures.x, nombreCoupures.y + 1);
            for (int i = 0; i < n; i++)
            {
                Etat(false, Random.Range(0f, 0.35f));
                yield return new WaitForSeconds(Random.Range(0.03f, 0.12f));
                Etat(true, Random.Range(0.6f, 1f));
                yield return new WaitForSeconds(Random.Range(0.04f, 0.2f));
            }
            Etat(true, 1f);
        }
    }

    void Etat(bool allumee, float facteur)
    {
        if (lumiere != null) lumiere.intensity = intensiteBase * facteur;
        if (ampoules != null) foreach (var r in ampoules) if (r != null) r.sharedMaterial = allumee ? allume : eteint;
        if (halos != null) foreach (var h in halos) if (h != null) h.enabled = allumee;
    }
}
