using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace Acheron.Enigmes.Labo
{
    /// <summary>
    /// Le clavier électronique intégré à la porte du coffre : le joueur tape le code ASCII
    /// lu sur les lampes (GEII -> 71 69 73 73 -> "71697373") puis valide.
    ///
    /// Retours visuels et sonores, comme un vrai clavier de coffre :
    ///   - écran LCD rétroéclairé qui affiche la saisie,
    ///   - voyant rouge allumé tant que c'est verrouillé (il clignote en cas d'erreur),
    ///   - voyant vert qui s'allume quand le code est bon,
    ///   - bip à chaque touche, buzzer si le code est faux.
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

        [Header("Voyants")]
        [Tooltip("Voyant rouge : allumé tant que le coffre est verrouillé")]
        [SerializeField] private Renderer voyantRouge;

        [Tooltip("Voyant vert : s'allume quand le code est bon")]
        [SerializeField] private Renderer voyantVert;

        [Header("Réglages")]
        [Tooltip("Valider automatiquement dès que la saisie atteint la longueur du code")]
        [SerializeField] private bool validationAutomatique = true;

        [Tooltip("Durée d'affichage du message d'erreur avant remise à zéro")]
        [SerializeField] private float dureeMessageErreur = 1.2f;

        [Header("Tests sur PC")]
        [Tooltip("Dans l'éditeur uniquement : taper le code au clavier du PC pendant le mode Play " +
                 "(chiffres du haut ou pavé numérique, Retour arrière = C, Entrée = OK). " +
                 "Sans effet dans le jeu compilé.")]
        [SerializeField] private bool clavierPCDansEditeur = true;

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
        private Material matRouge, matVert;
        private readonly Dictionary<string, ToucheClavier> touchesParValeur = new Dictionary<string, ToucheClavier>();
        private Keyboard clavierEcoute;

        private static readonly Key[] ChiffresHaut =
            { Key.Digit0, Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9 };
        private static readonly Key[] ChiffresPave =
            { Key.Numpad0, Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4, Key.Numpad5, Key.Numpad6, Key.Numpad7, Key.Numpad8, Key.Numpad9 };

        private static readonly int IdCouleurEmission = Shader.PropertyToID("_EmissionColor");
        private static readonly Color CouleurNormale = new Color(0.55f, 1f, 0.65f);
        private static readonly Color CouleurErreur = new Color(1f, 0.28f, 0.2f);
        private static readonly Color CouleurReussite = new Color(0.6f, 1f, 0.5f);
        private static readonly Color LumiereRouge = new Color(1f, 0.1f, 0.06f) * 3f;
        private static readonly Color LumiereVerte = new Color(0.15f, 1f, 0.3f) * 3f;

        private void Awake()
        {
            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.minDistance = 1f;
            source.maxDistance = 15f;

            if (voyantRouge != null) { matRouge = voyantRouge.material; matRouge.EnableKeyword("_EMISSION"); }
            if (voyantVert != null) { matVert = voyantVert.material; matVert.EnableKeyword("_EMISSION"); }

            foreach (ToucheClavier touche in touches)
            {
                if (touche != null) touchesParValeur[touche.Valeur.ToUpperInvariant()] = touche;
            }
        }

        private void Update()
        {
            if (!clavierPCDansEditeur || !Application.isEditor) return;

            Keyboard clavierPC = Keyboard.current;
            if (clavierPC == null) return;

            // Écoute aussi les caractères tapés (utile en AZERTY avec Maj, ou pour une saisie simulée)
            if (clavierEcoute != clavierPC)
            {
                if (clavierEcoute != null) clavierEcoute.onTextInput -= QuandCaractere;
                clavierEcoute = clavierPC;
                clavierEcoute.onTextInput += QuandCaractere;
            }

            for (int i = 0; i < 10; i++)
            {
                if (clavierPC[ChiffresHaut[i]].wasPressedThisFrame || clavierPC[ChiffresPave[i]].wasPressedThisFrame)
                {
                    Simuler(i.ToString());
                }
            }

            if (clavierPC.backspaceKey.wasPressedThisFrame || clavierPC.deleteKey.wasPressedThisFrame) Simuler("C");
            if (clavierPC.enterKey.wasPressedThisFrame || clavierPC.numpadEnterKey.wasPressedThisFrame) Simuler("V");
        }

        private void QuandCaractere(char caractere)
        {
            if (caractere >= '0' && caractere <= '9') Simuler(caractere.ToString());
        }

        private void OnDestroy()
        {
            if (clavierEcoute != null) clavierEcoute.onTextInput -= QuandCaractere;
        }

        /// <summary>Appuie sur la touche correspondante du clavier du coffre (animation + bip compris).</summary>
        private void Simuler(string valeur)
        {
            if (touchesParValeur.TryGetValue(valeur, out ToucheClavier touche) && touche != null)
            {
                touche.AppuyerBrievement();   // passe par l'événement de la touche -> RecevoirTouche
            }
            else
            {
                RecevoirTouche(valeur);
            }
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
            AllumerVoyants(true, false);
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
                AllumerVoyants(false, true);

                if (ecran != null)
                {
                    ecran.text = "OUVERT";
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

            // L'écran et le voyant rouge clignotent ensemble
            float fin = Time.time + dureeMessageErreur;
            bool visible = true;
            while (Time.time < fin)
            {
                if (ecran != null) ecran.enabled = visible;
                AllumerVoyants(visible, false);
                visible = !visible;
                yield return new WaitForSeconds(0.15f);
            }

            if (ecran != null) ecran.enabled = true;
            AllumerVoyants(true, false);
            saisie.Clear();
            RafraichirEcran(CouleurNormale);
            blocage = false;
        }

        private void AllumerVoyants(bool rouge, bool vert)
        {
            if (matRouge != null) matRouge.SetColor(IdCouleurEmission, rouge ? LumiereRouge : Color.black);
            if (matVert != null) matVert.SetColor(IdCouleurEmission, vert ? LumiereVerte : Color.black);
        }

        /// <summary>Affiche la saisie : chiffres tapés puis tirets bas pour les cases restantes.</summary>
        private void RafraichirEcran(Color couleur)
        {
            if (ecran == null) return;

            int longueur = Mathf.Max(1, CodeAttendu.Length);
            StringBuilder affichage = new StringBuilder();
            for (int i = 0; i < longueur; i++)
            {
                affichage.Append(i < saisie.Length ? saisie[i] : '_');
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

        [ContextMenu("Test : saisir un faux code")]
        private void TestFauxCode()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("Lance le mode Play pour tester le clavier.");
                return;
            }

            saisie.Clear();
            saisie.Append("12345678");
            Valider();
        }
    }
}
