using System.Collections;
using Acheron.Enigmes.Labo;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Acheron.SalleFinale
{
    /// <summary>
    /// Lecteur de carte de l'ascenseur : un emplacement (XR Socket) qui n'accepte QUE la carte
    /// électronique du labo (un objet portant le composant CarteElectronique de Baptiste).
    ///
    /// Carte insérée : elle se cale dans la fente, voyant vert, son, OnCarteAcceptee
    /// (branché sur Ascenseur.Debloquer). La carte est ensuite bloquée définitivement :
    /// on appelle CarteElectronique.Verrouiller() (méthode publique existante : plus attrapable,
    /// cinématique) et on la fixe au lecteur.
    ///
    /// Tout autre objet est ignoré par l'emplacement ; la ZoneRefusLecteur (enfant) le signale
    /// par un buzzer et un voyant rouge.
    /// </summary>
    public class LecteurCarte : XRSocketInteractor
    {
        [Header("Lecteur de carte")]
        [SerializeField] private Renderer voyant;
        [SerializeField] private AudioSource sourceLecteur;
        [SerializeField] private SecuriteCarte securite;

        public UnityEvent OnCarteAcceptee = new UnityEvent();
        public UnityEvent OnObjetRefuse = new UnityEvent();

        /// <summary>Vrai une fois la carte insérée et bloquée.</summary>
        public bool CarteInseree { get; private set; }

        private CarteElectronique carte;
        private Rigidbody corpsCarte;
        private Vector3 positionLocaleCarte;
        private Quaternion rotationLocaleCarte;
        private Material matVoyant;
        private float dernierRefus = -10f;

        private static readonly int IdEmission = Shader.PropertyToID("_EmissionColor");
        private static readonly Color Attente = new Color(1f, 0.55f, 0.1f) * 1.2f;
        private static readonly Color Vert = new Color(0.15f, 1f, 0.3f) * 3f;
        private static readonly Color Rouge = new Color(1f, 0.08f, 0.05f) * 3f;

        protected override void Awake()
        {
            base.Awake();
            if (voyant != null) { matVoyant = voyant.material; matVoyant.EnableKeyword("_EMISSION"); }
            Voyant(Attente);
        }

        /// <summary>Seule la carte électronique peut être survolée / insérée.</summary>
        public override bool CanHover(IXRHoverInteractable interactable)
        {
            return base.CanHover(interactable) && EstLaCarte(interactable);
        }

        public override bool CanSelect(IXRSelectInteractable interactable)
        {
            return base.CanSelect(interactable) && EstLaCarte(interactable);
        }

        private bool EstLaCarte(IXRInteractable interactable)
        {
            return !CarteInseree && interactable != null && interactable.transform.GetComponent<CarteElectronique>() != null;
        }

        protected override void OnSelectEntered(SelectEnterEventArgs args)
        {
            base.OnSelectEntered(args);
            if (CarteInseree) return;

            CarteElectronique c = args.interactableObject.transform.GetComponent<CarteElectronique>();
            if (c != null) StartCoroutine(BloquerCarte(c));
        }

        private IEnumerator BloquerCarte(CarteElectronique c)
        {
            CarteInseree = true;
            carte = c;
            corpsCarte = c.GetComponent<Rigidbody>();

            // On laisse l'emplacement caler la carte, puis on retient sa pose (dans le repère du lecteur)
            yield return new WaitForSeconds(0.15f);
            positionLocaleCarte = transform.InverseTransformPoint(c.transform.position);
            rotationLocaleCarte = Quaternion.Inverse(transform.rotation) * c.transform.rotation;

            if (securite != null) securite.Desactiver();
            c.Verrouiller();             // plus attrapable : l'emplacement la relâche
            socketActive = false;        // plus rien ne peut entrer

            yield return null;
            yield return new WaitForFixedUpdate();
            Fixer();
            c.transform.SetParent(transform, true);

            Voyant(Vert);
            if (sourceLecteur != null) sourceLecteur.PlayOneShot(GenerateurSonFinale.Insertion());
            Debug.Log("[Salle finale] Carte électronique insérée : ascenseur débloqué.", this);
            OnCarteAcceptee.Invoke();
        }

        /// <summary>Remet la carte à sa place, immobile (au cas où le relâchement l'aurait bougée).</summary>
        private void Fixer()
        {
            if (carte == null) return;
            if (corpsCarte != null)
            {
                corpsCarte.isKinematic = true;
                corpsCarte.useGravity = false;
            }
            carte.transform.SetPositionAndRotation(transform.TransformPoint(positionLocaleCarte), transform.rotation * rotationLocaleCarte);
        }

        private void LateUpdate()
        {
            // Filet de sécurité : la carte reste bloquée dans le lecteur quoi qu'il arrive
            if (CarteInseree && carte != null && carte.transform.parent == transform && corpsCarte != null && !corpsCarte.isKinematic)
                Fixer();
        }

        /// <summary>Appelé par la zone de refus quand un autre objet est présenté au lecteur.</summary>
        public void SignalerRefus(GameObject objet)
        {
            if (CarteInseree || Time.time - dernierRefus < 1.2f) return;
            dernierRefus = Time.time;
            if (sourceLecteur != null) sourceLecteur.PlayOneShot(GenerateurSonFinale.Buzzer());
            StartCoroutine(ClignoterRouge());
            Debug.Log("[Salle finale] Lecteur : \"" + objet.name + "\" refusé (ce n'est pas la carte électronique).", this);
            OnObjetRefuse.Invoke();
        }

        private IEnumerator ClignoterRouge()
        {
            Voyant(Rouge);
            yield return new WaitForSeconds(0.8f);
            if (!CarteInseree) Voyant(Attente);
        }

        private void Voyant(Color c)
        {
            if (matVoyant != null) matVoyant.SetColor(IdEmission, c);
        }
    }
}
