using System.Collections;
using UnityEngine;

namespace Acheron.Enigmes.Labo
{
    /// <summary>
    /// Un néon fatigué : il clignote par à-coups, grésille, s'éteint parfois
    /// plusieurs secondes puis repart en sursaut.
    ///
    /// La Light et l'émission du tube sont pilotées ensemble pour que l'effet
    /// reste visible sur Quest (où les lumières additionnelles peuvent être coupées).
    /// </summary>
    public class NeonGresillant : MonoBehaviour
    {
        [Header("Éléments")]
        [Tooltip("Le tube lumineux (matériau URP/Lit avec émission)")]
        [SerializeField] private Renderer tube;

        [Tooltip("La lumière du néon")]
        [SerializeField] private Light lumiere;

        [Header("Lumière")]
        [Tooltip("Couleur du néon")]
        [SerializeField] private Color couleur = new Color(0.75f, 0.92f, 1f);

        [Tooltip("Intensité quand le néon est allumé normalement")]
        [SerializeField] private float intensiteMax = 2.2f;

        [Tooltip("Intensité résiduelle quand il est 'éteint' (jamais totalement noir)")]
        [SerializeField] private float intensiteMin = 0.05f;

        [Header("Rythme")]
        [Tooltip("Temps calme (allumé stable) entre deux crises, en secondes")]
        [SerializeField] private Vector2 dureeCalme = new Vector2(3f, 11f);

        [Tooltip("Durée d'une crise de clignotement, en secondes")]
        [SerializeField] private Vector2 dureeCrise = new Vector2(0.4f, 1.8f);

        [Tooltip("Durée d'une panne complète (néon mort), en secondes")]
        [SerializeField] private Vector2 dureePanne = new Vector2(0.6f, 3.5f);

        [Tooltip("Chance qu'une crise se termine par une panne complète (0 à 1)")]
        [Range(0f, 1f)]
        [SerializeField] private float chanceDePanne = 0.35f;

        [Header("Son")]
        [Tooltip("Source du grésillement (en boucle). Laisser vide : son généré par code")]
        [SerializeField] private AudioSource sourceGresillement;

        [Tooltip("Volume du grésillement quand le néon est stable")]
        [SerializeField] private float volumeCalme = 0.12f;

        [Tooltip("Volume du grésillement pendant une crise")]
        [SerializeField] private float volumeCrise = 0.5f;

        private Material materiau;
        private static readonly int IdCouleurEmission = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            if (tube != null)
            {
                materiau = tube.material;
                materiau.EnableKeyword("_EMISSION");
            }

            if (sourceGresillement != null)
            {
                if (sourceGresillement.clip == null) sourceGresillement.clip = GenerateurSonLabo.Gresillement();
                sourceGresillement.loop = true;
                sourceGresillement.spatialBlend = 1f;
                sourceGresillement.volume = volumeCalme;
                sourceGresillement.Play();
            }
        }

        private void OnEnable()
        {
            StartCoroutine(RoutineVie());
        }

        private IEnumerator RoutineVie()
        {
            // Décalage de départ : les néons de la salle ne sont pas synchronisés
            yield return new WaitForSeconds(Random.Range(0f, 3f));

            while (true)
            {
                // --- Période calme ---
                Appliquer(1f);
                if (sourceGresillement != null) sourceGresillement.volume = volumeCalme;
                yield return new WaitForSeconds(Random.Range(dureeCalme.x, dureeCalme.y));

                // --- Crise de clignotement ---
                if (sourceGresillement != null) sourceGresillement.volume = volumeCrise;
                float fin = Time.time + Random.Range(dureeCrise.x, dureeCrise.y);
                while (Time.time < fin)
                {
                    Appliquer(Random.value < 0.5f ? Random.Range(0f, 0.25f) : Random.Range(0.6f, 1.2f));
                    yield return new WaitForSeconds(Random.Range(0.03f, 0.12f));
                }

                // --- Panne complète de temps en temps ---
                if (Random.value < chanceDePanne)
                {
                    Appliquer(0f);
                    if (sourceGresillement != null) sourceGresillement.volume = 0.02f;
                    yield return new WaitForSeconds(Random.Range(dureePanne.x, dureePanne.y));

                    // Sursaut de redémarrage
                    for (int i = 0; i < Random.Range(2, 5); i++)
                    {
                        Appliquer(Random.Range(0.8f, 1.4f));
                        yield return new WaitForSeconds(0.04f);
                        Appliquer(0f);
                        yield return new WaitForSeconds(Random.Range(0.05f, 0.2f));
                    }
                }
            }
        }

        /// <summary>Applique un niveau de 0 (éteint) à ~1,4 (sursaut) au tube et à la lumière.</summary>
        private void Appliquer(float niveau)
        {
            float intensite = Mathf.Lerp(intensiteMin, intensiteMax, niveau);

            if (lumiere != null)
            {
                lumiere.color = couleur;
                lumiere.intensity = intensite;
            }

            if (materiau != null)
            {
                materiau.SetColor(IdCouleurEmission, couleur * Mathf.Max(0.02f, niveau * 3.5f));
            }
        }
    }
}
