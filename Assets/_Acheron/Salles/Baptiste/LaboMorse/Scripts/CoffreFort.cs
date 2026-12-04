using System.Collections;
using UnityEngine;
using UnityEngine.Events;

namespace Acheron.Enigmes.Labo
{
    /// <summary>
    /// Le coffre du labo : sa porte blindée pivote sur ses gonds quand le bon code
    /// est tapé, et libère la carte électronique posée à l'intérieur.
    ///
    /// Organisation attendue :
    ///   Coffre
    ///     ├─ Caisson            ← la boîte (statique)
    ///     ├─ Pivot_Porte        ← vide, placé sur l'axe des gonds
    ///     │    └─ Porte         ← le battant
    ///     └─ Carte              ← CarteElectronique (désactivée tant que c'est fermé)
    /// </summary>
    public class CoffreFort : MonoBehaviour
    {
        [Header("Porte")]
        [Tooltip("Le pivot placé sur l'axe des gonds (c'est lui qui tourne, pas le battant)")]
        [SerializeField] private Transform pivotPorte;

        [Tooltip("Angle d'ouverture en degrés (autour de l'axe Y du pivot)")]
        [SerializeField] private float angleOuverture = 115f;

        [Tooltip("Durée de l'ouverture en secondes")]
        [SerializeField] private float dureeOuverture = 2.2f;

        [Header("Contenu")]
        [Tooltip("La carte électronique rangée dans le coffre (attrapable une fois ouvert)")]
        [SerializeField] private CarteElectronique carte;

        [Tooltip("Lumière intérieure qui s'allume à l'ouverture (optionnelle)")]
        [SerializeField] private Light lumiereInterieure;

        [Header("Son")]
        [Tooltip("Son d'ouverture (laisser vide : son généré par code)")]
        [SerializeField] private AudioClip sonOuverture;

        [SerializeField] private AudioSource source;

        [Header("Événement")]
        [Tooltip("Déclenché quand la porte a fini de s'ouvrir")]
        public UnityEvent OnCoffreOuvert = new UnityEvent();

        /// <summary>Vrai si le coffre est ouvert ou en train de s'ouvrir.</summary>
        public bool EstOuvert { get; private set; }

        private void Awake()
        {
            if (lumiereInterieure != null) lumiereInterieure.enabled = false;
            if (carte != null) carte.Verrouiller();
        }

        /// <summary>Ouvre le coffre (sans effet s'il est déjà ouvert).</summary>
        public void Ouvrir()
        {
            if (EstOuvert) return;
            EstOuvert = true;

            if (source != null)
            {
                source.PlayOneShot(sonOuverture != null ? sonOuverture : GenerateurSonLabo.Verrou());
            }

            StartCoroutine(RoutineOuverture());
        }

        private IEnumerator RoutineOuverture()
        {
            if (lumiereInterieure != null) lumiereInterieure.enabled = true;

            if (pivotPorte != null)
            {
                Quaternion depart = pivotPorte.localRotation;
                Quaternion arrivee = depart * Quaternion.Euler(0f, angleOuverture, 0f);
                float temps = 0f;

                while (temps < dureeOuverture)
                {
                    temps += Time.deltaTime;
                    float progression = Mathf.SmoothStep(0f, 1f, temps / dureeOuverture);
                    pivotPorte.localRotation = Quaternion.Slerp(depart, arrivee, progression);
                    yield return null;
                }

                pivotPorte.localRotation = arrivee;
            }

            if (carte != null) carte.Deverrouiller();
            OnCoffreOuvert.Invoke();
        }

        [ContextMenu("Test : ouvrir le coffre")]
        private void TestOuvrir()
        {
            if (Application.isPlaying) Ouvrir();
            else Debug.LogWarning("Lance le mode Play pour tester le coffre.");
        }
    }
}
