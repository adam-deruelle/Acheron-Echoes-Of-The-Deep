using System.Collections;
using System.Collections.Generic;
using Acheron.Commun;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace Acheron.SalleFinale
{
    /// <summary>
    /// Pavé numérique de la porte de la salle finale.
    ///   - touches 0 à 9, "C" (correction : efface le dernier chiffre), "V" (validation) ;
    ///   - petit écran en police DSEG7 : les chiffres tapés, des tirets pour les places libres ;
    ///   - bon code : voyant vert, son, la porte s'ouvre et le pavé ne réagit plus ;
    ///   - mauvais code : buzzer, voyant rouge, saisie effacée.
    /// Le code attendu est lu dans l'asset CodeFinal (jamais écrit ici).
    ///
    /// Dans l'éditeur, en mode Play, on peut taper au clavier du PC (chiffres, Retour arrière,
    /// Entrée) quand la caméra est proche du pavé OU quand le pavé est sélectionné dans la
    /// hiérarchie (pour ne pas taper en même temps dans le clavier du labo).
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class PaveNumerique : MonoBehaviour
    {
        [Header("Code")]
        [SerializeField] private CodeFinal codeFinal;

        [Header("Éléments")]
        [SerializeField] private TouchePoke[] touches = new TouchePoke[0];
        [SerializeField] private TMP_Text ecran;
        [SerializeField] private Renderer voyantVert;
        [SerializeField] private Renderer voyantRouge;
        [SerializeField] private PorteCoulissante porte;

        [Header("Tests")]
        [Tooltip("Porte déjà ouverte au lancement (pour tester la suite sans taper le code)")]
        [SerializeField] private bool deverrouilleAuDemarrage = false;

        [Tooltip("Éditeur uniquement : saisie au clavier du PC en mode Play")]
        [SerializeField] private bool clavierPCDansEditeur = true;

        [Tooltip("Distance (m) caméra-pavé en dessous de laquelle le clavier du PC est écouté")]
        [SerializeField] private float distanceEcouteClavier = 4f;

        [Header("Événements")]
        public UnityEvent OnCodeBon = new UnityEvent();
        public UnityEvent OnCodeFaux = new UnityEvent();

        /// <summary>Vrai une fois le bon code saisi (ou si déverrouillé au démarrage).</summary>
        public bool EstDeverrouille { get; private set; }

        private string CodeAttendu => codeFinal != null ? codeFinal.Code : "0000";

        private static readonly Color CouleurEcran = new Color(0.45f, 1f, 0.55f);
        private static readonly Color CouleurErreur = new Color(1f, 0.25f, 0.18f);
        private static readonly Color EmissionVerte = new Color(0.15f, 1f, 0.3f) * 3f;
        private static readonly Color EmissionRouge = new Color(1f, 0.08f, 0.05f) * 3f;
        private static readonly int IdEmission = Shader.PropertyToID("_EmissionColor");

        private static readonly Key[] ChiffresHaut =
            { Key.Digit0, Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9 };
        private static readonly Key[] ChiffresPave =
            { Key.Numpad0, Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4, Key.Numpad5, Key.Numpad6, Key.Numpad7, Key.Numpad8, Key.Numpad9 };

        private readonly Dictionary<string, TouchePoke> touchesParValeur = new Dictionary<string, TouchePoke>();
        private string saisie = "";
        private bool blocage;
        private AudioSource source;
        private Material matVert, matRouge;

        private void Awake()
        {
            source = GetComponent<AudioSource>();
            source.playOnAwake = false;

            if (voyantVert != null) { matVert = voyantVert.material; matVert.EnableKeyword("_EMISSION"); }
            if (voyantRouge != null) { matRouge = voyantRouge.material; matRouge.EnableKeyword("_EMISSION"); }

            foreach (TouchePoke t in touches)
            {
                if (t != null) touchesParValeur[t.Valeur.ToUpperInvariant()] = t;
            }

            if (codeFinal == null) Debug.LogWarning("[Salle finale] Pavé sans asset CodeFinal : code de secours \"0000\".", this);
        }

        private void OnEnable()
        {
            foreach (TouchePoke t in touches) if (t != null) t.OnAppui.AddListener(RecevoirTouche);
        }

        private void OnDisable()
        {
            foreach (TouchePoke t in touches) if (t != null) t.OnAppui.RemoveListener(RecevoirTouche);
        }

        private void Start()
        {
            Voyants(false, false);
            if (deverrouilleAuDemarrage)
            {
                EstDeverrouille = true;
                Afficher(CodeAttendu, CouleurEcran);
                Voyants(true, false);
                if (porte != null) porte.Ouvrir();
            }
            else
            {
                Afficher("", CouleurEcran);
            }
        }

        private void Update()
        {
            if (!Application.isEditor || !clavierPCDansEditeur || EstDeverrouille) return;
            Keyboard clavier = Keyboard.current;
            if (clavier == null || !ClavierEcoute()) return;

            for (int i = 0; i < 10; i++)
            {
                if (clavier[ChiffresHaut[i]].wasPressedThisFrame || clavier[ChiffresPave[i]].wasPressedThisFrame) Simuler(i.ToString());
            }
            if (clavier.backspaceKey.wasPressedThisFrame || clavier.deleteKey.wasPressedThisFrame) Simuler("C");
            if (clavier.enterKey.wasPressedThisFrame || clavier.numpadEnterKey.wasPressedThisFrame) Simuler("V");
        }

        /// <summary>Le clavier du PC n'est écouté que près du pavé, ou si le pavé est sélectionné dans l'éditeur.</summary>
        private bool ClavierEcoute()
        {
#if UNITY_EDITOR
            GameObject selection = UnityEditor.Selection.activeGameObject;
            if (selection != null && selection.transform.IsChildOf(transform)) return true;
#endif
            Camera cam = Camera.main;
            return cam != null && Vector3.Distance(cam.transform.position, transform.position) <= distanceEcouteClavier;
        }

        private void Simuler(string valeur)
        {
            if (touchesParValeur.TryGetValue(valeur, out TouchePoke t) && t != null) t.AppuyerBrievement();
            else RecevoirTouche(valeur);
        }

        /// <summary>Reçoit une touche : chiffre, "C" ou "V".</summary>
        public void RecevoirTouche(string valeur)
        {
            if (EstDeverrouille || blocage || string.IsNullOrEmpty(valeur)) return;
            source.PlayOneShot(GenerateurSonFinale.Bip());

            switch (valeur.ToUpperInvariant())
            {
                case "C":
                    if (saisie.Length > 0) saisie = saisie.Substring(0, saisie.Length - 1);
                    break;
                case "V":
                    Valider();
                    return;
                default:
                    if (saisie.Length < CodeAttendu.Length) saisie += valeur;
                    break;
            }
            Afficher(saisie, CouleurEcran);
        }

        /// <summary>Compare la saisie au code attendu.</summary>
        public void Valider()
        {
            if (EstDeverrouille || blocage) return;

            if (saisie == CodeAttendu)
            {
                EstDeverrouille = true;
                Afficher(saisie, CouleurEcran);
                Voyants(true, false);
                source.PlayOneShot(GenerateurSonFinale.CodeBon());
                if (porte != null) porte.Ouvrir();
                Debug.Log("[Salle finale] Code bon : la porte s'ouvre.", this);
                OnCodeBon.Invoke();
            }
            else
            {
                StartCoroutine(Erreur());
            }
        }

        private IEnumerator Erreur()
        {
            blocage = true;
            source.PlayOneShot(GenerateurSonFinale.Buzzer());
            Voyants(false, true);
            Afficher(saisie, CouleurErreur);
            Debug.Log("[Salle finale] Code faux (\"" + saisie + "\").", this);
            OnCodeFaux.Invoke();

            yield return new WaitForSeconds(1f);

            saisie = "";
            Voyants(false, false);
            Afficher(saisie, CouleurEcran);
            blocage = false;
        }

        /// <summary>Écrit la saisie, complétée par des tirets ("12--").</summary>
        private void Afficher(string texte, Color couleur)
        {
            if (ecran == null) return;
            ecran.text = texte.PadRight(CodeAttendu.Length, '-');
            ecran.color = couleur;
        }

        private void Voyants(bool vert, bool rouge)
        {
            if (matVert != null) matVert.SetColor(IdEmission, vert ? EmissionVerte : Color.black);
            if (matRouge != null) matRouge.SetColor(IdEmission, rouge ? EmissionRouge : Color.black);
        }

        [ContextMenu("Test : saisir le bon code")]
        private void TestBonCode()
        {
            if (!Application.isPlaying) return;
            saisie = CodeAttendu;
            Valider();
        }

        [ContextMenu("Test : saisir un faux code")]
        private void TestFauxCode()
        {
            if (!Application.isPlaying) return;
            saisie = CodeAttendu == "9999" ? "0000" : "9999";
            Valider();
        }
    }
}
