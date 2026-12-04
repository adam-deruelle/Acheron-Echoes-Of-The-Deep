using System.Collections;
using UnityEngine;

namespace Acheron.Enigmes.Labo
{
    /// <summary>
    /// Une des 8 lampes de l'énigme. Elle ne connaît pas le code : elle sait seulement
    /// s'allumer pendant une durée donnée (court ou long), et le gestionnaire pilote tout.
    ///
    /// Organisation attendue :
    ///   Lampe_1                 ← ce script + AudioSource
    ///     ├─ Ampoule            ← Renderer (matériau URP/Lit, émission)
    ///     └─ Lumiere            ← Light (halo, PC uniquement)
    ///
    /// La couleur passe par l'émission du matériau : c'est visible même sur Quest,
    /// où le profil URP "Performance" coupe les lumières additionnelles.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class LampeMorse : MonoBehaviour
    {
        [Header("Visuel")]
        [Tooltip("La partie lumineuse de la lampe (son matériau doit être URP/Lit)")]
        [SerializeField] private Renderer ampoule;

        [Tooltip("Lumière optionnelle (halo autour de la lampe, visible sur PC uniquement)")]
        [SerializeField] private Light lumiere;

        [Tooltip("Couleur de la lampe allumée")]
        [SerializeField] private Color couleurAllumee = new Color(1f, 0.82f, 0.45f);

        [Tooltip("Couleur de la lampe éteinte (verre sombre)")]
        [SerializeField] private Color couleurEteinte = new Color(0.06f, 0.05f, 0.04f);

        [Tooltip("Force de l'émission quand la lampe est allumée")]
        [SerializeField] private float intensiteEmission = 6f;

        [Tooltip("Intensité de la Light quand la lampe est allumée")]
        [SerializeField] private float intensiteLumiere = 3.5f;

        [Header("Son")]
        [Tooltip("Claquement de relais à l'allumage (laisser vide : son généré par code)")]
        [SerializeField] private AudioClip sonAllumage;

        [Tooltip("Jouer le claquement de relais à chaque allumage")]
        [SerializeField] private bool jouerLeRelais = true;

        /// <summary>Vrai si la lampe est allumée en ce moment.</summary>
        public bool EstAllumee { get; private set; }

        private Material materiau;
        private AudioSource source;
        private Coroutine eclatEnCours;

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

            Eteindre();
        }

        /// <summary>Allume la lampe pendant "duree" secondes, puis l'éteint.</summary>
        public void Eclat(float duree)
        {
            if (eclatEnCours != null) StopCoroutine(eclatEnCours);
            eclatEnCours = StartCoroutine(RoutineEclat(duree));
        }

        private IEnumerator RoutineEclat(float duree)
        {
            Allumer();
            yield return new WaitForSeconds(duree);
            Eteindre();
            eclatEnCours = null;
        }

        /// <summary>Allume la lampe jusqu'à nouvel ordre.</summary>
        public void Allumer()
        {
            EstAllumee = true;
            Appliquer(true);

            if (jouerLeRelais && source != null && sonAllumage != null)
            {
                source.PlayOneShot(sonAllumage, 0.5f);
            }
        }

        /// <summary>Éteint la lampe.</summary>
        public void Eteindre()
        {
            EstAllumee = false;
            Appliquer(false);
        }

        private void Appliquer(bool allumee)
        {
            if (materiau != null)
            {
                materiau.color = allumee ? couleurAllumee : couleurEteinte;
                materiau.SetColor(IdCouleurEmission, allumee ? couleurAllumee * intensiteEmission : Color.black);
            }

            if (lumiere != null)
            {
                lumiere.color = couleurAllumee;
                lumiere.intensity = intensiteLumiere;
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
