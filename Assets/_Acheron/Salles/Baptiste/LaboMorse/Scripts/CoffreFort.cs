using System.Collections;
using UnityEngine;
using UnityEngine.Events;

namespace Acheron.Enigmes.Labo
{
    /// <summary>
    /// L'armoire forte du labo. Quand le bon code est tapé, elle s'ouvre comme une vraie :
    ///   1. le volant de manœuvre tourne d'un quart de tour,
    ///   2. en même temps, les pênes (barres de verrouillage) rentrent dans la porte,
    ///   3. la porte blindée pivote lentement sur ses gonds,
    ///   4. la lumière intérieure s'allume et la carte électronique devient attrapable.
    ///
    /// Organisation attendue :
    ///   Coffre_Fort
    ///     ├─ Caisse (parois, doublure, étagères...)
    ///     ├─ Pivot_Porte          ← vide, placé sur l'axe des gonds (c'est lui qui tourne)
    ///     │    ├─ Porte ...
    ///     │    ├─ Volant          ← tourne autour de son axe Z local
    ///     │    ├─ Pene_1..3       ← glissent dans la porte
    ///     │    └─ Clavier         ← ClavierCoffre
    ///     └─ Carte_Electronique   ← CarteElectronique (bloquée tant que c'est fermé)
    /// </summary>
    public class CoffreFort : MonoBehaviour
    {
        [Header("Porte")]
        [Tooltip("Le pivot placé sur l'axe des gonds (c'est lui qui tourne, pas le battant)")]
        [SerializeField] private Transform pivotPorte;

        [Tooltip("Angle d'ouverture en degrés (autour de l'axe Y du pivot)")]
        [SerializeField] private float angleOuverture = 110f;

        [Tooltip("Durée de la rotation de la porte, en secondes")]
        [SerializeField] private float dureeOuverture = 2.6f;

        [Header("Mécanisme")]
        [Tooltip("Le volant de manœuvre (tourne autour de son axe Z local avant l'ouverture)")]
        [SerializeField] private Transform volant;

        [Tooltip("Rotation du volant, en degrés")]
        [SerializeField] private float angleVolant = 90f;

        [Tooltip("Les pênes de verrouillage, qui rentrent dans la porte avant qu'elle pivote")]
        [SerializeField] private Transform[] penes = new Transform[0];

        [Tooltip("Déplacement des pênes au déverrouillage (repère local de la porte)")]
        [SerializeField] private Vector3 retraitPenes = new Vector3(-0.07f, 0f, 0f);

        [Tooltip("Durée du déverrouillage (volant + pênes), en secondes")]
        [SerializeField] private float dureeDeverrouillage = 0.9f;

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
            // --- 1 et 2 : le volant tourne, les pênes rentrent
            Quaternion volantDepart = volant != null ? volant.localRotation : Quaternion.identity;
            Quaternion volantArrivee = volantDepart * Quaternion.Euler(0f, 0f, angleVolant);

            Vector3[] penesDepart = new Vector3[penes.Length];
            for (int i = 0; i < penes.Length; i++)
            {
                if (penes[i] != null) penesDepart[i] = penes[i].localPosition;
            }

            float temps = 0f;
            while (temps < dureeDeverrouillage)
            {
                temps += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, temps / dureeDeverrouillage);

                if (volant != null) volant.localRotation = Quaternion.Slerp(volantDepart, volantArrivee, k);
                for (int i = 0; i < penes.Length; i++)
                {
                    if (penes[i] != null) penes[i].localPosition = penesDepart[i] + retraitPenes * k;
                }
                yield return null;
            }

            // --- 3 : la porte pivote
            if (lumiereInterieure != null) lumiereInterieure.enabled = true;

            if (pivotPorte != null)
            {
                Quaternion depart = pivotPorte.localRotation;
                Quaternion arrivee = depart * Quaternion.Euler(0f, angleOuverture, 0f);
                temps = 0f;

                while (temps < dureeOuverture)
                {
                    temps += Time.deltaTime;
                    // Démarrage lent (porte lourde), puis elle continue sur son élan
                    float progression = Mathf.SmoothStep(0f, 1f, temps / dureeOuverture);
                    pivotPorte.localRotation = Quaternion.Slerp(depart, arrivee, progression);
                    yield return null;
                }

                pivotPorte.localRotation = arrivee;
            }

            // --- 4 : la carte est libre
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
