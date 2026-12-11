using UnityEngine;

/// <summary>
/// Gyrophare d'alerte de la salle centrale : il tourne et pulse en rouge tant que
/// la pression du reseau n'est pas bonne, puis passe au vert (arrete) une fois l'enigme reussie.
/// </summary>
public class AlerteStation : MonoBehaviour
{
    public ControlePressionPortes controle;

    [Header("Gyrophare")]
    public Transform tete;
    public float vitesseRotation = 200f;
    public Renderer[] ampoules;
    public Material materiauAlerte;
    public Material materiauNormal;
    [Tooltip("Faisceaux du gyrophare, caches quand tout va bien.")]
    public GameObject[] faisceaux;

    [Header("Lumiere (optionnelle)")]
    public Light lumiere;
    public Color couleurAlerte = new Color(1f, 0.12f, 0.06f);
    public Color couleurNormale = new Color(0.25f, 1f, 0.45f);
    public float pulsation = 1.6f;
    [Tooltip("Faux eclairage au sol qui suit la pulsation.")]
    public Renderer halo;

    float intensiteBase;
    int etat = -1; // -1 inconnu, 0 alerte, 1 normal
    MaterialPropertyBlock bloc;
    Color couleurHalo;

    void Start()
    {
        if (controle == null) controle = FindFirstObjectByType<ControlePressionPortes>();
        if (lumiere != null) intensiteBase = lumiere.intensity;
        if (halo != null)
        {
            bloc = new MaterialPropertyBlock();
            couleurHalo = halo.sharedMaterial.HasProperty("_BaseColor") ? halo.sharedMaterial.GetColor("_BaseColor") : Color.white;
        }
    }

    void Update()
    {
        bool ok = controle != null && controle.PressionAtteinte;
        int nouvelEtat = ok ? 1 : 0;
        if (nouvelEtat != etat)
        {
            etat = nouvelEtat;
            if (ampoules != null) foreach (var r in ampoules) if (r != null) r.sharedMaterial = ok ? materiauNormal : materiauAlerte;
            if (faisceaux != null) foreach (var f in faisceaux) if (f != null) f.SetActive(!ok);
            if (lumiere != null) { lumiere.color = ok ? couleurNormale : couleurAlerte; lumiere.intensity = intensiteBase * (ok ? 0.35f : 1f); }
            if (halo != null) { bloc.SetColor("_BaseColor", ok ? couleurHalo * 0.25f : couleurHalo); halo.SetPropertyBlock(bloc); }
        }
        if (ok) return;

        if (tete != null) tete.Rotate(0f, vitesseRotation * Time.deltaTime, 0f, Space.Self);
        float p = 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(Time.time * pulsation * Mathf.PI));
        if (lumiere != null) lumiere.intensity = intensiteBase * p;
        if (halo != null) { bloc.SetColor("_BaseColor", couleurHalo * p); halo.SetPropertyBlock(bloc); }
    }
}
