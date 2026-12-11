using System.Collections;
using UnityEngine;

namespace Acheron.Enigmes.Labo
{
    /// <summary>
    /// Le fond sonore de la salle : un bourdonnement continu, et par-dessus des
    /// bruits isolés qui tombent au hasard (gouttes, grincements, râles des créatures).
    ///
    /// Rien à importer : tous les sons sont fabriqués par GenerateurSonLabo.
    /// Pour remplacer par de vrais enregistrements, il suffit de glisser des
    /// AudioClip dans les listes ci-dessous.
    /// </summary>
    public class AmbianceLabo : MonoBehaviour
    {
        [Header("Fond continu")]
        [Tooltip("Source du bourdonnement (en boucle, non spatialisé)")]
        [SerializeField] private AudioSource sourceFond;

        [Tooltip("Volume du bourdonnement")]
        [Range(0f, 1f)]
        [SerializeField] private float volumeFond = 0.35f;

        [Header("Bruits isolés")]
        [Tooltip("Source qui joue les bruits ponctuels")]
        [SerializeField] private AudioSource sourcePonctuelle;

        [Tooltip("Temps entre deux bruits isolés, en secondes")]
        [SerializeField] private Vector2 intervalle = new Vector2(6f, 18f);

        [Tooltip("Sons ponctuels personnalisés (si vide : gouttes, grincements et râles générés par code)")]
        [SerializeField] private AudioClip[] sonsPersonnalises = new AudioClip[0];

        [Header("Atmosphère")]
        [Tooltip("Activer le brouillard au lancement (donne de la profondeur au noir)")]
        [SerializeField] private bool activerBrouillard = true;

        [Tooltip("Couleur du brouillard")]
        [SerializeField] private Color couleurBrouillard = new Color(0.03f, 0.05f, 0.06f);

        [Tooltip("Densité du brouillard (mode exponentiel)")]
        [SerializeField] private float densiteBrouillard = 0.035f;

        private AudioClip[] sonsParDefaut;

        private void Start()
        {
            sonsParDefaut = new[]
            {
                GenerateurSonLabo.Goutte(),
                GenerateurSonLabo.Grincement(),
                GenerateurSonLabo.Rugissement()
            };

            if (sourceFond != null)
            {
                if (sourceFond.clip == null) sourceFond.clip = GenerateurSonLabo.Bourdonnement();
                sourceFond.loop = true;
                sourceFond.volume = volumeFond;
                sourceFond.spatialBlend = 0f;     // partout dans la salle
                sourceFond.Play();
            }

            if (activerBrouillard)
            {
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = couleurBrouillard;
                RenderSettings.fogDensity = densiteBrouillard;
            }

            StartCoroutine(RoutineBruits());
        }

        private IEnumerator RoutineBruits()
        {
            while (true)
            {
                yield return new WaitForSeconds(Random.Range(intervalle.x, intervalle.y));

                if (sourcePonctuelle == null) continue;

                AudioClip[] source = (sonsPersonnalises != null && sonsPersonnalises.Length > 0)
                    ? sonsPersonnalises
                    : sonsParDefaut;

                AudioClip clip = source[Random.Range(0, source.Length)];
                if (clip == null) continue;

                // Hauteur variable : le même son ne s'entend jamais tout à fait pareil
                sourcePonctuelle.pitch = Random.Range(0.82f, 1.15f);
                sourcePonctuelle.PlayOneShot(clip, Random.Range(0.45f, 0.9f));
            }
        }
    }
}
