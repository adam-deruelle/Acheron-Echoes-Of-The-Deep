using System.Collections;
using UnityEngine;

namespace Acheron.Enigmes.Labo
{
    /// <summary>
    /// Donne vie à une cuve/capsule contenant une créature : bulles en continu,
    /// lumière verdâtre qui respire, et de temps en temps un soubresaut de la
    /// créature avec un râle (elle cogne contre la paroi).
    ///
    /// À poser sur un objet vide placé au centre de la cuve ; le champ "creature"
    /// reçoit le modèle 3D déjà présent dans la scène.
    /// </summary>
    public class CuveCreature : MonoBehaviour
    {
        [Header("Éléments")]
        [Tooltip("Le modèle de la créature (celui qui sursaute)")]
        [SerializeField] private Transform creature;

        [Tooltip("Lumière de la cuve (optionnelle)")]
        [SerializeField] private Light lumiereCuve;

        [Header("Lumière")]
        [Tooltip("Couleur du liquide éclairé")]
        [SerializeField] private Color couleur = new Color(0.25f, 0.95f, 0.6f);

        [Tooltip("Intensité moyenne de la lumière")]
        [SerializeField] private float intensite = 1.4f;

        [Tooltip("Vitesse de respiration de la lumière")]
        [SerializeField] private float vitesseRespiration = 0.6f;

        [Header("Soubresauts")]
        [Tooltip("Temps entre deux soubresauts, en secondes")]
        [SerializeField] private Vector2 intervalle = new Vector2(9f, 26f);

        [Tooltip("Amplitude du mouvement, en mètres")]
        [SerializeField] private float amplitude = 0.05f;

        [Tooltip("Durée d'un soubresaut, en secondes")]
        [SerializeField] private float duree = 0.7f;

        [Header("Son")]
        [Tooltip("Source des bulles (boucle) et des râles")]
        [SerializeField] private AudioSource source;

        [Tooltip("Volume des bulles")]
        [Range(0f, 1f)]
        [SerializeField] private float volumeBulles = 0.25f;

        private Vector3 positionRepos;

        private void Start()
        {
            if (creature != null) positionRepos = creature.localPosition;

            if (source != null)
            {
                if (source.clip == null) source.clip = GenerateurSonLabo.Bulles();
                source.loop = true;
                source.spatialBlend = 1f;
                source.volume = volumeBulles;
                source.minDistance = 1.5f;
                source.maxDistance = 20f;
                source.Play();
            }

            StartCoroutine(RoutineSoubresauts());
        }

        private void Update()
        {
            if (lumiereCuve == null) return;

            // Respiration lente + scintillement du liquide
            float respiration = 0.75f + 0.25f * Mathf.Sin(Time.time * vitesseRespiration);
            float scintillement = 0.95f + 0.05f * Mathf.PerlinNoise(Time.time * 3f, 0.5f);
            lumiereCuve.color = couleur;
            lumiereCuve.intensity = intensite * respiration * scintillement;
        }

        private IEnumerator RoutineSoubresauts()
        {
            while (true)
            {
                yield return new WaitForSeconds(Random.Range(intervalle.x, intervalle.y));

                if (source != null) source.PlayOneShot(GenerateurSonLabo.Rugissement(), 0.55f);

                if (creature == null) continue;

                float temps = 0f;
                Vector3 direction = Random.insideUnitSphere;

                while (temps < duree)
                {
                    temps += Time.deltaTime;
                    // Secousse qui s'amortit
                    float force = Mathf.Exp(-temps * 5f) * Mathf.Sin(temps * 38f);
                    creature.localPosition = positionRepos + direction * force * amplitude;
                    yield return null;
                }

                creature.localPosition = positionRepos;
            }
        }
    }
}
