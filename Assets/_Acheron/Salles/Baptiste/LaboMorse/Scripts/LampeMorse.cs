using System.Collections;
using UnityEngine;

namespace Acheron.Enigmes.Labo
{
    /// <summary>
    /// Une des 8 lampes de l'énigme : une suspension d'éclairage ordinaire, mais abîmée.
    /// Elle ne connaît pas le code : le gestionnaire lui demande seulement de s'allumer
    /// pendant une durée (court = 0,5 s, long = 2 s), et elle le fait "à la manière
    /// d'une lampe endommagée" :
    ///   - à l'allumage, le filament hésite (une ou deux micro-coupures très brèves),
    ///   - une fois allumée, son intensité tremble légèrement et elle bourdonne,
    ///   - éteinte, le filament garde une très faible lueur rougeâtre.
    ///
    /// Les micro-coupures sont volontairement très courtes (quelques centièmes de seconde) :
    /// on les perçoit comme un défaut électrique, jamais comme un symbole morse en plus.
    /// La durée totale de l'éclat reste exactement celle demandée.
    ///
    /// Organisation attendue :
    ///   Lampe_1                 ← ce script + AudioSource
    ///     ├─ Ampoule            ← Renderer (matériau URP/Lit, émission)
    ///     └─ Lumiere            ← Light (spot vers le bas, visible sur PC)
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class LampeMorse : MonoBehaviour
    {
        [Header("Visuel")]
        [Tooltip("L'ampoule (son matériau doit être URP/Lit)")]
        [SerializeField] private Renderer ampoule;

        [Tooltip("La lumière émise par la lampe (spot ou point)")]
        [SerializeField] private Light lumiere;

        [Tooltip("Couleur de la lampe allumée")]
        [SerializeField] private Color couleurAllumee = new Color(1f, 0.8f, 0.52f);

        [Tooltip("Couleur du verre de l'ampoule éteinte")]
        [SerializeField] private Color couleurEteinte = new Color(0.06f, 0.05f, 0.04f);

        [Tooltip("Force de l'émission quand la lampe est allumée")]
        [SerializeField] private float intensiteEmission = 6f;

        [Tooltip("Intensité de la Light quand la lampe est allumée")]
        [SerializeField] private float intensiteLumiere = 3.5f;

        [Header("Lampe endommagée")]
        [Tooltip("Lueur du filament quand la lampe est éteinte (0 = noir total). " +
                 "Aide le joueur à repérer les lampes dans le noir.")]
        [Range(0f, 0.2f)]
        [SerializeField] private float lueurResiduelle = 0.035f;

        [Tooltip("Nombre de micro-coupures au moment de l'allumage")]
        [Range(0, 3)]
        [SerializeField] private int microCoupures = 1;

        [Tooltip("Durée d'une micro-coupure, en secondes (doit rester très courte)")]
        [Range(0.01f, 0.06f)]
        [SerializeField] private float dureeMicroCoupure = 0.03f;

        [Tooltip("Amplitude du tremblement de l'intensité pendant l'éclairage (0,06 = ±6 %)")]
        [Range(0f, 0.4f)]
        [SerializeField] private float tremblement = 0.06f;

        [Header("Son")]
        [Tooltip("Claquement à l'allumage (laisser vide : son généré par code)")]
        [SerializeField] private AudioClip sonAllumage;

        [Tooltip("Bourdonnement tant que la lampe est allumée (laisser vide : son généré par code)")]
        [SerializeField] private AudioClip sonBourdonnement;

        [Tooltip("Volume du bourdonnement")]
        [Range(0f, 1f)]
        [SerializeField] private float volumeBourdonnement = 0.35f;

        /// <summary>Vrai si la lampe est allumée en ce moment.</summary>
        public bool EstAllumee { get; private set; }

        private Material materiau;
        private AudioSource source;
        private AudioSource sourceBourdonnement;
        private Coroutine eclatEnCours;
        private float graine;

        private static readonly int IdCouleurEmission = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            if (ampoule != null)
            {
                materiau = ampoule.material;          // copie propre à cette lampe
                materiau.EnableKeyword("_EMISSION");
            }

            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.minDistance = 1f;
            source.maxDistance = 18f;
            if (sonAllumage == null) sonAllumage = GenerateurSonLabo.ClicRelais();

            // Seconde source, dédiée au bourdonnement en boucle
            sourceBourdonnement = gameObject.AddComponent<AudioSource>();
            sourceBourdonnement.playOnAwake = false;
            sourceBourdonnement.loop = true;
            sourceBourdonnement.spatialBlend = 1f;
            sourceBourdonnement.minDistance = 0.8f;
            sourceBourdonnement.maxDistance = 12f;
            sourceBourdonnement.volume = volumeBourdonnement;
            sourceBourdonnement.clip = sonBourdonnement != null ? sonBourdonnement : GenerateurSonLabo.Gresillement();

            graine = Random.Range(0f, 100f);   // chaque lampe tremble à sa façon
            Eteindre();
        }

        /// <summary>Allume la lampe pendant exactement "duree" secondes, puis l'éteint.</summary>
        public void Eclat(float duree)
        {
            if (eclatEnCours != null) StopCoroutine(eclatEnCours);
            eclatEnCours = StartCoroutine(RoutineEclat(duree));
        }

        private IEnumerator RoutineEclat(float duree)
        {
            float debut = Time.time;
            Allumer();

            // Le filament hésite à l'allumage : micro-coupures (comprises dans la durée de l'éclat)
            float budget = duree * 0.3f;   // jamais plus de 30 % de l'éclat
            for (int i = 0; i < microCoupures && (i + 1) * dureeMicroCoupure * 2f <= budget; i++)
            {
                yield return new WaitForSeconds(dureeMicroCoupure * (i == 0 ? 1.4f : 1f));
                Appliquer(0f);
                yield return new WaitForSeconds(dureeMicroCoupure);
                Appliquer(1f);
            }

            // Allumée : l'intensité tremble légèrement, comme un mauvais contact
            while (Time.time - debut < duree)
            {
                float bruit = Mathf.PerlinNoise(graine, Time.time * 14f) * 2f - 1f;   // entre -1 et 1
                Appliquer(1f + bruit * tremblement);
                yield return null;
            }

            Eteindre();
            eclatEnCours = null;
        }

        /// <summary>Allume la lampe jusqu'à nouvel ordre.</summary>
        public void Allumer()
        {
            EstAllumee = true;
            Appliquer(1f);

            if (source != null && sonAllumage != null) source.PlayOneShot(sonAllumage, 0.45f);
            if (sourceBourdonnement != null && sourceBourdonnement.clip != null)
            {
                sourceBourdonnement.pitch = Random.Range(0.92f, 1.08f);
                sourceBourdonnement.Play();
            }
        }

        /// <summary>Éteint la lampe (il reste la lueur résiduelle du filament).</summary>
        public void Eteindre()
        {
            EstAllumee = false;
            Appliquer(0f);
            if (sourceBourdonnement != null) sourceBourdonnement.Stop();
        }

        /// <summary>
        /// Applique un niveau d'éclairage : 0 = éteinte (lueur résiduelle), 1 = allumée normalement.
        /// </summary>
        private void Appliquer(float niveau)
        {
            bool allumee = niveau > 0.001f;

            if (materiau != null)
            {
                if (allumee)
                {
                    materiau.color = couleurAllumee;
                    materiau.SetColor(IdCouleurEmission, couleurAllumee * intensiteEmission * niveau);
                }
                else
                {
                    // Filament qui rougeoie à peine
                    Color braise = new Color(1f, 0.35f, 0.12f);
                    materiau.color = couleurEteinte;
                    materiau.SetColor(IdCouleurEmission, braise * intensiteEmission * lueurResiduelle);
                }
            }

            if (lumiere != null)
            {
                lumiere.color = couleurAllumee;
                lumiere.intensity = intensiteLumiere * Mathf.Max(0f, niveau);
                lumiere.enabled = allumee;
            }
        }

        [ContextMenu("Test : éclat court")]
        private void TestCourt()
        {
            if (Application.isPlaying) Eclat(0.5f);
            else Debug.LogWarning("Lance le mode Play pour tester la lampe.");
        }

        [ContextMenu("Test : éclat long")]
        private void TestLong()
        {
            if (Application.isPlaying) Eclat(1.5f);
            else Debug.LogWarning("Lance le mode Play pour tester la lampe.");
        }
    }
}
