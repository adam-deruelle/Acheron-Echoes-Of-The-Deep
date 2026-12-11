using UnityEngine;

/// <summary>
/// Fond sonore de la salle : une boucle continue + des familles de sons ponctuels
/// (craquements de la coque, gouttes, sonar, chants lointains...) joues au hasard,
/// chacun depuis un de ses emetteurs. Un petit lot de sources 3D est reutilise : pas d'allocation.
/// </summary>
public class AmbianceSonore : MonoBehaviour
{
    [System.Serializable]
    public class FamilleSons
    {
        public string nom = "Famille";
        public AudioClip[] clips;
        [Tooltip("Attente aleatoire entre deux sons (secondes).")]
        public Vector2 intervalle = new Vector2(15f, 35f);
        public Vector2 volume = new Vector2(0.4f, 0.7f);
        public Vector2 hauteur = new Vector2(0.9f, 1.1f);
        [Tooltip("Positions possibles du son. Vide : autour de cet objet.")]
        public Transform[] emetteurs;
        [Tooltip("Distance a laquelle le son reste au volume maximum.")]
        public float distanceMin = 2f;
        public float distanceMax = 25f;
        [HideInInspector] public float prochain;
    }

    [Tooltip("Boucle de fond (grondement de l'eau, ventilation).")]
    public AudioSource fond;
    public FamilleSons[] familles;
    [Range(1, 8)] public int nombreSources = 4;

    AudioSource[] lot;
    int suivant;

    void Start()
    {
        lot = new AudioSource[nombreSources];
        for (int i = 0; i < nombreSources; i++)
        {
            var g = new GameObject("Source_Ponctuelle_" + i);
            g.transform.SetParent(transform, false);
            var s = g.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 1f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.dopplerLevel = 0f;
            lot[i] = s;
        }
        if (familles != null)
            foreach (var f in familles)
                f.prochain = Time.time + Random.Range(f.intervalle.x, f.intervalle.y) * 0.5f;
        if (fond != null && !fond.isPlaying) fond.Play();
    }

    void Update()
    {
        if (familles == null) return;
        float t = Time.time;
        foreach (var f in familles)
        {
            if (t < f.prochain) continue;
            Jouer(f);
            f.prochain = t + Random.Range(f.intervalle.x, f.intervalle.y);
        }
    }

    /// <summary>Joue tout de suite un son d'une famille (ex. au passage de la creature).</summary>
    public void JouerFamille(string nom)
    {
        if (familles == null) return;
        foreach (var f in familles) if (f.nom == nom) { Jouer(f); return; }
    }

    void Jouer(FamilleSons f)
    {
        if (f.clips == null || f.clips.Length == 0 || lot == null) return;
        var clip = f.clips[Random.Range(0, f.clips.Length)];
        if (clip == null) return;

        Vector3 pos;
        if (f.emetteurs != null && f.emetteurs.Length > 0 && f.emetteurs[0] != null)
            pos = f.emetteurs[Random.Range(0, f.emetteurs.Length)].position;
        else
        {
            var r = Random.insideUnitCircle * 8f;
            pos = transform.position + new Vector3(r.x, 4f, r.y);
        }

        var s = lot[suivant];
        suivant = (suivant + 1) % lot.Length;
        s.transform.position = pos;
        s.clip = clip;
        s.volume = Random.Range(f.volume.x, f.volume.y);
        s.pitch = Random.Range(f.hauteur.x, f.hauteur.y);
        s.minDistance = f.distanceMin;
        s.maxDistance = f.distanceMax;
        s.Play();
    }
}
