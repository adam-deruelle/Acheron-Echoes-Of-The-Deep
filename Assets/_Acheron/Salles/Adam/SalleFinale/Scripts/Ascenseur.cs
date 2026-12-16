using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace Acheron.SalleFinale
{
    /// <summary>
    /// L'ascenseur de la fin du jeu.
    ///
    ///   Bloqué ──Debloquer()──► portes ouvertes ──bouton dans la cabine──► fermeture
    ///   ──► montée (simulée) ──► arrivée : sonnerie, portes ouvertes, OnArrivee (passage en AR)
    ///
    /// La montée est SIMULÉE (aucun déplacement réel du joueur, pour éviter le mal des transports) :
    /// moteur et câbles, très légères vibrations de l'habillage de la cabine, lumière qui vacille,
    /// afficheur de profondeur qui descend jusqu'à 0 m.
    /// Pendant la montée : téléportation coupée et portes fermées (murs à colliders) : on ne sort pas.
    /// </summary>
    public class Ascenseur : MonoBehaviour
    {
        public enum Etat
        {
            Bloque,
            PortesOuvertes,
            Fermeture,
            Montee,
            Arrivee,
            Termine
        }

        [Header("Réglages")]
        [Tooltip("Ascenseur débloqué au lancement (tests sans la carte)")]
        [SerializeField] private bool debloqueAuDemarrage = false;

        [Tooltip("Durée de la montée (s)")]
        [SerializeField] private float dureeMontee = 20f;

        [Tooltip("Profondeur de la base (m), affichée au départ")]
        [SerializeField] private float profondeurDepart = 312f;

        [Tooltip("Délai entre la sonnerie d'arrivée et l'ouverture des portes (s)")]
        [SerializeField] private float delaiOuvertureArrivee = 1.2f;

        [Header("Éléments")]
        [SerializeField] private PorteCoulissante portes;
        [SerializeField] private TouchePoke boutonCabine;
        [SerializeField] private AfficheurProfondeur afficheur;
        [Tooltip("Partie visuelle de la cabine qui vibre (sans le joueur)")]
        [SerializeField] private Transform habillageCabine;
        [SerializeField] private Light lumiereCabine;
        [Tooltip("Zone de téléportation du sol de la cabine (coupée pendant la montée)")]
        [SerializeField] private Behaviour zoneTeleportCabine;
        [Tooltip("Volume intérieur de la cabine, dans le repère de cet objet : le joueur doit y être pour partir")]
        [SerializeField] private Bounds interieurCabine = new Bounds(new Vector3(0f, 1.2f, 1.2f), new Vector3(1.8f, 2.4f, 2f));

        [Header("Sons")]
        [SerializeField] private AudioSource sourceMoteur;
        [SerializeField] private AudioSource sourceCables;
        [SerializeField] private AudioSource sourcePonctuelle;

        [Header("Vibrations et lumière")]
        [SerializeField] private float amplitudeVibration = 0.0015f;
        [SerializeField] private float frequenceVibration = 9f;
        [Range(0f, 1f)] [SerializeField] private float vacillement = 0.35f;

        [Header("Événements")]
        public UnityEvent OnDebloque = new UnityEvent();
        public UnityEvent OnDepart = new UnityEvent();
        public UnityEvent OnArrivee = new UnityEvent();

        public Etat EtatActuel { get; private set; } = Etat.Bloque;

        private Vector3 reposHabillage;
        private float intensiteLumiere;
        private TeleportationProvider teleportation;

        private void Awake()
        {
            if (habillageCabine != null) reposHabillage = habillageCabine.localPosition;
            if (lumiereCabine != null) intensiteLumiere = lumiereCabine.intensity;
            if (sourceMoteur != null) { sourceMoteur.clip = GenerateurSonFinale.Moteur(); sourceMoteur.loop = true; sourceMoteur.volume = 0f; }
            if (sourceCables != null) { sourceCables.clip = GenerateurSonFinale.Cables(); sourceCables.loop = true; sourceCables.volume = 0f; }
        }

        private void OnEnable()
        {
            if (boutonCabine != null) boutonCabine.OnAppui.AddListener(QuandBouton);
        }

        private void OnDisable()
        {
            if (boutonCabine != null) boutonCabine.OnAppui.RemoveListener(QuandBouton);
        }

        private void Start()
        {
            teleportation = FindFirstObjectByType<TeleportationProvider>();
            if (afficheur != null) afficheur.Afficher(profondeurDepart);
            if (debloqueAuDemarrage) Debloquer();
        }

        /// <summary>Débloque l'ascenseur (carte insérée) : les portes s'ouvrent.</summary>
        [ContextMenu("Débloquer")]
        public void Debloquer()
        {
            if (EtatActuel != Etat.Bloque) return;
            EtatActuel = Etat.PortesOuvertes;
            if (portes != null) portes.Ouvrir();
            Debug.Log("[Salle finale] Ascenseur débloqué.", this);
            OnDebloque.Invoke();
        }

        private void QuandBouton(string _)
        {
            if (EtatActuel != Etat.PortesOuvertes) return;
            if (!JoueurDansCabine())
            {
                if (sourcePonctuelle != null) sourcePonctuelle.PlayOneShot(GenerateurSonFinale.Buzzer(), 0.5f);
                Debug.Log("[Salle finale] Bouton de la cabine : le joueur n'est pas dans la cabine.", this);
                return;
            }
            StartCoroutine(Monter());
        }

        /// <summary>Lance la montée sans vérifier la position du joueur (tests).</summary>
        [ContextMenu("Test : lancer la montée")]
        public void LancerMontee()
        {
            if (EtatActuel == Etat.Bloque) Debloquer();
            if (EtatActuel == Etat.PortesOuvertes) StartCoroutine(Monter());
        }

        /// <summary>Vrai si la tête du joueur est dans la cabine.</summary>
        public bool JoueurDansCabine()
        {
            Camera cam = Camera.main;
            if (cam == null) return false;
            return interieurCabine.Contains(transform.InverseTransformPoint(cam.transform.position));
        }

        private IEnumerator Monter()
        {
            // 1. Fermeture des portes, on bloque la sortie
            EtatActuel = Etat.Fermeture;
            if (teleportation != null) teleportation.enabled = false;
            if (zoneTeleportCabine != null) zoneTeleportCabine.enabled = false;
            if (portes != null)
            {
                portes.Fermer();
                while (portes.EnMouvement) yield return null;
            }
            yield return new WaitForSeconds(0.5f);

            // 2. Montée simulée
            EtatActuel = Etat.Montee;
            OnDepart.Invoke();
            if (sourceMoteur != null) sourceMoteur.Play();
            if (sourceCables != null) sourceCables.Play();

            float t = 0f;
            while (t < dureeMontee)
            {
                t += Time.deltaTime;
                float avancement = Mathf.Clamp01(t / dureeMontee);

                // Démarrage et arrêt en douceur (pour le son, les vibrations et la profondeur)
                float rampe = Mathf.Clamp01(t / 2f) * Mathf.Clamp01((dureeMontee - t) / 2f);

                if (afficheur != null) afficheur.Afficher(Mathf.Lerp(profondeurDepart, 0f, Mathf.SmoothStep(0f, 1f, avancement)));
                if (sourceMoteur != null) sourceMoteur.volume = 0.7f * rampe;
                if (sourceCables != null) sourceCables.volume = 0.5f * rampe;

                if (habillageCabine != null)
                {
                    float x = Mathf.PerlinNoise(t * frequenceVibration, 0.3f) - 0.5f;
                    float y = Mathf.PerlinNoise(0.7f, t * frequenceVibration) - 0.5f;
                    habillageCabine.localPosition = reposHabillage + new Vector3(x, y, 0f) * (2f * amplitudeVibration * rampe);
                }

                if (lumiereCabine != null)
                {
                    // Petits creux brefs et irréguliers
                    float bruit = Mathf.PerlinNoise(t * 3.1f, 4.2f);
                    float creux = bruit > 0.72f ? (bruit - 0.72f) / 0.28f : 0f;
                    lumiereCabine.intensity = intensiteLumiere * (1f - vacillement * creux);
                }
                yield return null;
            }

            if (habillageCabine != null) habillageCabine.localPosition = reposHabillage;
            if (lumiereCabine != null) lumiereCabine.intensity = intensiteLumiere;
            if (afficheur != null) afficheur.Afficher(0f);
            if (sourceMoteur != null) sourceMoteur.Stop();
            if (sourceCables != null) sourceCables.Stop();

            // 3. Arrivée
            EtatActuel = Etat.Arrivee;
            if (sourcePonctuelle != null) sourcePonctuelle.PlayOneShot(GenerateurSonFinale.Sonnerie());
            yield return new WaitForSeconds(delaiOuvertureArrivee);
            if (portes != null) portes.Ouvrir();
            Debug.Log("[Salle finale] Arrivée à la surface.", this);
            OnArrivee.Invoke();
            EtatActuel = Etat.Termine;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.4f);
            Gizmos.DrawWireCube(interieurCabine.center, interieurCabine.size);
        }
    }
}
