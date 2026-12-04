using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Acheron.Enigmes.Labo
{
    /// <summary>
    /// Une touche du clavier du coffre, appuyable au doigt (poke) avec la main
    /// ou la manette. Même principe que les touches du piano d'Adam.
    ///
    /// Organisation attendue :
    ///   Touche_7              ← ce script + XRSimpleInteractable + XRPokeFilter + BoxCollider + AudioSource
    ///     ├─ Visuel           ← le cube qui s'enfonce (sans collider)
    ///     └─ Etiquette        ← le texte "7"
    ///
    /// Le collider ne bouge jamais (sinon le calcul du poke se dérègle) : seul "Visuel" s'enfonce.
    /// </summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    [RequireComponent(typeof(XRPokeFilter))]
    [RequireComponent(typeof(AudioSource))]
    public class ToucheClavier : MonoBehaviour
    {
        [Header("Touche")]
        [Tooltip("Ce que la touche envoie au clavier : \"0\" à \"9\", \"C\" (effacer) ou \"V\" (valider)")]
        [SerializeField] private string valeur = "0";

        [Header("Animation")]
        [Tooltip("Partie visible qui s'enfonce (enfant sans collider)")]
        [SerializeField] private Transform visuel;

        [Tooltip("De combien la touche s'enfonce, en mètres")]
        [SerializeField] private float profondeurEnfoncement = 0.008f;

        [Tooltip("Vitesse de l'animation d'enfoncement / de remontée")]
        [SerializeField] private float vitesseAnimation = 25f;

        [Header("Interaction")]
        [Tooltip("Si coché, seul un appui au doigt compte (pas le rayon des manettes à distance)")]
        [SerializeField] private bool pokeUniquement = true;

        [Header("Événement")]
        [Tooltip("Déclenché à chaque appui, avec la valeur de la touche")]
        public UnityEvent<string> OnToucheAppuyee = new UnityEvent<string>();

        /// <summary>La valeur envoyée par cette touche.</summary>
        public string Valeur => valeur;

        private XRSimpleInteractable interactable;
        private AudioSource source;
        private Vector3 positionRepos;
        private bool estEnfoncee;

        private void Awake()
        {
            interactable = GetComponent<XRSimpleInteractable>();
            source = GetComponent<AudioSource>();

            if (visuel != null) positionRepos = visuel.localPosition;

            source.playOnAwake = false;
            if (source.clip == null) source.clip = GenerateurSonLabo.Bip();
        }

        private void OnEnable()
        {
            interactable.selectEntered.AddListener(QuandSelectionDebut);
            interactable.selectExited.AddListener(QuandSelectionFin);
        }

        private void OnDisable()
        {
            interactable.selectEntered.RemoveListener(QuandSelectionDebut);
            interactable.selectExited.RemoveListener(QuandSelectionFin);
            estEnfoncee = false;
        }

        private void Update()
        {
            if (visuel == null) return;

            Vector3 cible = estEnfoncee
                ? positionRepos + Vector3.down * profondeurEnfoncement
                : positionRepos;

            visuel.localPosition = Vector3.Lerp(visuel.localPosition, cible, vitesseAnimation * Time.deltaTime);
        }

        private void QuandSelectionDebut(SelectEnterEventArgs args)
        {
            if (pokeUniquement && !(args.interactorObject is XRPokeInteractor)) return;
            Appuyer();
        }

        private void QuandSelectionFin(SelectExitEventArgs args)
        {
            if (!interactable.isSelected) estEnfoncee = false;
        }

        /// <summary>Appuie sur la touche : animation + bip + événement.</summary>
        public void Appuyer()
        {
            estEnfoncee = true;
            if (source != null && source.clip != null) source.PlayOneShot(source.clip);
            OnToucheAppuyee.Invoke(valeur);
        }

        /// <summary>Relâche la touche (utile pour les tests sans casque).</summary>
        public void Relacher()
        {
            estEnfoncee = false;
        }

        [ContextMenu("Test : appuyer")]
        private void TestAppuyer()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("Lance le mode Play pour tester la touche.");
                return;
            }
            Appuyer();
            Invoke(nameof(Relacher), 0.2f);
        }
    }
}
