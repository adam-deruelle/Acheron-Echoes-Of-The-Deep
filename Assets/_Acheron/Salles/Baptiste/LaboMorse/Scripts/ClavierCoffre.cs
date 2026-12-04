using System.Collections;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

namespace Acheron.Enigmes.Labo
{
    /// <summary>
    /// Le pavé numérique du coffre : le joueur tape le code ASCII lu sur les lampes
    /// (GEII -> 71 69 73 73 -> "71697373") puis valide.
    ///
    /// Le code attendu n'est pas écrit en dur : il est demandé au GestionnaireEnigmeMorse,
    /// donc changer le mot secret change le code du coffre sans toucher à ce script.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class ClavierCoffre : MonoBehaviour
    {
        [Header("Énigme")]
        [Tooltip("Le gestionnaire des lampes : c'est lui qui donne le code attendu")]
        [SerializeField] private GestionnaireEnigmeMorse enigme;

        [Tooltip("Code attendu si aucun gestionnaire n'est assigné (secours)")]
        [SerializeField] private string codeDeSecours = "71697373";

        [Header("Éléments")]
        [Tooltip("Les touches du clavier (0-9, C = effacer, V = valider)")]
        [SerializeField] private ToucheClavier[] touches = new ToucheClavier[0];

        [Tooltip("L'écran qui affiche la saisie")]
        [SerializeField] private TextMeshPro ecran;

        [Tooltip("Le coffre à ouvrir quand le code est bon")]
        [SerializeField] private CoffreFort coffre;

        [Header("Réglages")]
        [Tooltip("Valider automatiquement dès que la saisie atteint la longueur du code")]
        [SerializeField] private bool validationAutomatique = true;

        [Tooltip("Durée d'affichage du message d'erreur avant remise à zéro")]
        [SerializeField] private float dureeMessageErreur = 1.2f;

        [Header("Événements")]
        [Tooltip("Code juste : le coffre s'ouvre")]
        public UnityEvent OnCodeBon = new UnityEvent();

        [Tooltip("Code faux")]
        public UnityEvent OnCodeFaux = new UnityEvent();

        /// <summary>Le code que le joueur doit taper.</summary>
        public string CodeAttendu => enigme != null ? enigme.CodeAttendu : codeDeSecours;

        /// <summary>Vrai une fois le bon code saisi.</summary>
        public bool EstDeverrouille { get; private set; }

        private readonly StringBuilder saisie = new StringBuilder();
        private AudioSource source;
        private bool blocage;

        private static readonly Color CouleurNormale = new Color(0.45f, 1f, 0.6f);
        private static readonly Color CouleurErreur = new Color(1f, 0.25f, 0.2f);
        private static readonly Color CouleurReussite = new Color(0.55f, 1f, 0.45f);

        private void Awake()
        {
            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.minDistance = 1f;
            source.maxDistance = 15f;
        }

        private void OnEnable()
        {
            foreach (ToucheClavier touche in touches)
            {
                if (touche != null) touche.OnToucheAppuyee.AddListener(RecevoirTouche);
            }
        }

        private void OnDisable()
        {
            foreach (ToucheClavier touche in touches)
            {
                if (touche != null) touche.OnToucheAppuyee.RemoveListener(RecevoirTouche);
            }
        }

        private void Start()
        {
            RafraichirEcran(CouleurNormale);
            if (enigme == null)
            {
                Debug.LogWarning("[Labo] Clavier sans gestionnaire d'énigme : code de secours \"" + codeDeSecours + "\".", this);
            }
        }

        /// <summary>Reçoit l'appui d'une touche : un chiffre, "C" (effacer) ou "V" (valider).</summary>
        public void RecevoirTouche(string valeur)
        {
            if (EstDeverrouille || blocage || string.IsNullOrEmpty(valeur)) return;

            switch (valeur.ToUpperInvariant())
            {
                case "C":
                    saisie.Clear();
                    RafraichirEcran(CouleurNormale);
                    break;

                case "V":
                    Valider();
                    break;

                default:
                    if (saisie.Length >= CodeAttendu.Length) saisie.Clear();   // on repart de zéro si c'est plein
                    saisie.Append(valeur);
                    RafraichirEcran(CouleurNormale);

                    if (validationAutomatique && saisie.Length >= CodeAttendu.Length) Valider();
                    break;
            }
        }

        /// <summary>Compare la saisie au code attendu.</summary>
        public void Valider()
        {
            if (EstDeverrouille || blocage) return;

            if (saisie.ToString() == CodeAttendu)
            {
                EstDeverrouille = true;
                if (ecran != null)
                {
                    ecran.text = "- OUVERT -";
                    ecran.color = CouleurReussite;
                }

                if (source != null) source.PlayOneShot(GenerateurSonLabo.Valide());
                if (coffre != null) coffre.Ouvrir();
                OnCodeBon.Invoke();
            }
            else
            {
                if (source != null) source.PlayOneShot(GenerateurSonLabo.Erreur());
                OnCodeFaux.Invoke();
                StartCoroutine(RoutineErreur());
            }
        }

        private IEnumerator RoutineErreur()
        {
            blocage = true;

            if (ecran != null)
            {
                ecran.text = "ERREUR";
                ecran.color = CouleurErreur;
            }

            // Petit clignotement rouge
            float fin = Time.time + dureeMessageErreur;
            bool visible = true;
            while (Time.time < fin)
            {
                if (ecran != null) ecran.enabled = visible;
                visible = !visible;
                yield return new WaitForSeconds(0.15f);
            }

            if (ecran != null) ecran.enabled = true;
            saisie.Clear();
            RafraichirEcran(CouleurNormale);
            blocage = false;
        }

        private void RafraichirEcran(Color couleur)
        {
            if (ecran == null) return;

            int longueur = Mathf.Max(1, CodeAttendu.Length);
            StringBuilder affichage = new StringBuilder();

            for (int i = 0; i < longueur; i++)
            {
                affichage.Append(i < saisie.Length ? saisie[i] : '_');
                if (i < longueur - 1) affichage.Append(' ');
            }

            ecran.text = affichage.ToString();
            ecran.color = couleur;
        }

        [ContextMenu("Test : saisir le bon code")]
        private void TestBonCode()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("Lance le mode Play pour tester le clavier.");
                return;
            }

            saisie.Clear();
            saisie.Append(CodeAttendu);
            Valider();
        }
    }
}
