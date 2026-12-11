using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Acheron.Enigmes.Labo
{
    /// <summary>
    /// Pistolet semi-automatique 9 mm pour la VR.
    ///
    ///   - Prise en main par la crosse ; la gâchette (bouton "Activate" de la manette) tire
    ///     UNE balle par appui.
    ///   - Il faut une cartouche chambrée : on insère un chargeur dans la crosse, puis on tire la
    ///     culasse vers l'arrière avec l'autre main et on la relâche.
    ///   - Chaque tir : vraie balle (projectile), flamme de bouche, fumée, recul, vibration,
    ///     douille éjectée à droite. La culasse fait un aller-retour et rechambre seule.
    ///   - Dernière balle tirée : la culasse reste bloquée en arrière (chargeur vide).
    ///   - Bouton A / X de la main qui tient l'arme : éjection du chargeur.
    ///   - Armer avec une balle déjà chambrée l'éjecte (cartouche pleine au sol).
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Pistolet : MonoBehaviour
    {
        [Header("Pièces")]
        [SerializeField] private Transform visuel;
        [SerializeField] private Transform culasse;
        [SerializeField] private Transform detente;
        [SerializeField] private Transform bouche;
        [SerializeField] private Transform fenetreEjection;
        [SerializeField] private Transform logementChargeur;
        [SerializeField] private Transform entreePuits;
        [SerializeField] private Collider[] collidersArme;

        [Header("Effets")]
        [SerializeField] private GameObject flamme;
        [SerializeField] private Light lumiereFlamme;
        [SerializeField] private ParticleSystem fumee;
        [SerializeField] private AudioSource source;
        [SerializeField] private Material matTrou, matEtincelle, matFumee, matTrainee, matLaiton, matOgive;

        [Header("Réglages")]
        [SerializeField] private Chargeur chargeurDepart;
        [SerializeField] private bool cartoucheChambree;
        [SerializeField] private float courseCulasse = 0.032f;
        [SerializeField] private float vitesseBalle = 360f;
        [Tooltip("Dispersion en degrés.")]
        [SerializeField] private float dispersion = 0.12f;
        [SerializeField] private float angleRecul = 9f;
        [SerializeField] private float distanceInsertion = 0.045f;

        [Header("Événements")]
        public UnityEvent OnTir;

        private XRGrabInteractable prise;
        private Rigidbody corps;
        private Chargeur chargeur;
        private Vector3 positionCulasseRepos;
        private Quaternion rotationDetenteRepos;
        private float decalageCulasse;          // 0 = fermée, courseCulasse = ouverte
        private bool culasseBloquee;            // bloquée en arrière (chargeur vide)
        private bool cycleEnCours;
        private float dernierTir = -1f;
        private float recul;                    // 0..1
        private Vector3 positionPrecedente, vitesseSuivie;

        // Culasse tenue par la deuxième main
        private IXRSelectInteractor mainCulasse;
        private float zMainDepart, decalageDepart;
        private bool tireeAFond, etaitBloquee;

        private InputAction ejectionGauche, ejectionDroite, ejectionClavier;

        public bool EstTenu => prise != null && prise.isSelected;
        public bool EstTenuPar(IXRSelectInteractor i) => prise != null && prise.isSelected && prise.interactorsSelecting.Contains(i);
        public int MunitionsRestantes => (chargeur != null ? chargeur.Munitions : 0) + (cartoucheChambree ? 1 : 0);

        // ====================================================================
        // Cycle de vie
        // ====================================================================

        private void Awake()
        {
            prise = GetComponent<XRGrabInteractable>();
            corps = GetComponent<Rigidbody>();
            if (culasse != null) positionCulasseRepos = culasse.localPosition;
            if (detente != null) rotationDetenteRepos = detente.localRotation;
            if (flamme != null) flamme.SetActive(false);
            if (lumiereFlamme != null) lumiereFlamme.enabled = false;

            CulasseInteractable ci = culasse != null ? culasse.GetComponent<CulasseInteractable>() : null;
            if (ci != null)
            {
                ci.pistolet = this;
                ci.selectEntered.AddListener(a => DebutCulasse(a.interactorObject));
                ci.selectExited.AddListener(a => FinCulasse());
            }
        }

        private void Start()
        {
            if (chargeurDepart != null) InsererChargeur(chargeurDepart, false);
            positionPrecedente = transform.position;
        }

        private void OnEnable()
        {
            if (prise != null)
            {
                prise.activated.AddListener(QuandGachettePressee);
                prise.deactivated.AddListener(QuandGachetteRelachee);
            }
            ejectionGauche = new InputAction("EjectionChargeurGauche", InputActionType.Button, "<XRController>{LeftHand}/primaryButton");
            ejectionDroite = new InputAction("EjectionChargeurDroite", InputActionType.Button, "<XRController>{RightHand}/primaryButton");
            ejectionClavier = new InputAction("EjectionChargeurClavier", InputActionType.Button, "<Keyboard>/m");
            ejectionGauche.Enable(); ejectionDroite.Enable(); ejectionClavier.Enable();
        }

        private void OnDisable()
        {
            if (prise != null)
            {
                prise.activated.RemoveListener(QuandGachettePressee);
                prise.deactivated.RemoveListener(QuandGachetteRelachee);
            }
            ejectionGauche?.Dispose(); ejectionDroite?.Dispose(); ejectionClavier?.Dispose();
        }

        private void Update()
        {
            VerifierInsertionChargeur();
            VerifierBoutonEjection();
            SuivreMainSurCulasse();

            if (culasse != null) culasse.localPosition = positionCulasseRepos + Vector3.back * decalageCulasse;

            // Recul : l'arme se cabre puis revient
            recul = Mathf.MoveTowards(recul, 0f, Time.deltaTime * 7f);
            if (visuel != null)
            {
                float k = recul * recul;
                visuel.localRotation = Quaternion.Euler(-angleRecul * k, 0f, 0f);
                visuel.localPosition = Vector3.back * 0.012f * k;
            }
        }

        private void LateUpdate()
        {
            if (Time.deltaTime > 0f) vitesseSuivie = (transform.position - positionPrecedente) / Time.deltaTime;
            positionPrecedente = transform.position;
        }

        // ====================================================================
        // Gâchette et tir
        // ====================================================================

        private void QuandGachettePressee(ActivateEventArgs args)
        {
            if (detente != null) detente.localRotation = rotationDetenteRepos * Quaternion.Euler(14f, 0f, 0f);
            Tirer();
        }

        private void QuandGachetteRelachee(DeactivateEventArgs args)
        {
            if (detente != null) detente.localRotation = rotationDetenteRepos;
        }

        /// <summary>Un appui = une tentative de tir (coup par coup).</summary>
        public void Tirer()
        {
            if (cycleEnCours || mainCulasse != null || Time.time - dernierTir < 0.08f) return;

            if (!cartoucheChambree || culasseBloquee)
            {
                Jouer(SonsArme.ClicVide(), 0.7f);
                return;
            }

            dernierTir = Time.time;
            cartoucheChambree = false;

            Vector3 dir = Quaternion.Euler(Random.Range(-dispersion, dispersion), Random.Range(-dispersion, dispersion), 0f) * Vector3.forward;
            dir = bouche.TransformDirection(dir);
            Balle.Tirer(bouche.position, dir, vitesseBalle, transform, matTrou, matEtincelle, matFumee, matTrainee);

            Jouer(SonsArme.Tir(), 1f, 0.04f);
            StartCoroutine(Flamme());
            if (fumee != null) fumee.Emit(Random.Range(4, 7));
            recul = 1f;
            Vibrer(0.9f, 0.08f);

            EjecterDouille(false);

            // La culasse recule et rechambre seule s'il reste des cartouches
            bool rechambre = chargeur != null && chargeur.PrendreCartouche();
            bool bloque = !rechambre && chargeur != null;   // chargeur vide inséré → culasse bloquée ouverte
            StartCoroutine(CycleCulasse(rechambre, bloque));

            OnTir?.Invoke();
        }

        private IEnumerator CycleCulasse(bool rechambre, bool bloquerOuverte)
        {
            cycleEnCours = true;
            const float aller = 0.025f, retour = 0.04f;
            for (float t = 0f; t < aller; t += Time.deltaTime)
            {
                decalageCulasse = Mathf.Lerp(0f, courseCulasse, t / aller);
                yield return null;
            }
            decalageCulasse = courseCulasse;

            if (bloquerOuverte)
            {
                culasseBloquee = true;
                cycleEnCours = false;
                yield break;
            }

            for (float t = 0f; t < retour; t += Time.deltaTime)
            {
                decalageCulasse = Mathf.Lerp(courseCulasse, 0f, t / retour);
                yield return null;
            }
            decalageCulasse = 0f;
            cartoucheChambree = rechambre;
            cycleEnCours = false;
        }

        private IEnumerator Flamme()
        {
            if (flamme != null)
            {
                flamme.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
                flamme.transform.localScale = Vector3.one * Random.Range(0.8f, 1.25f);
                flamme.SetActive(true);
            }
            if (lumiereFlamme != null) { lumiereFlamme.enabled = true; lumiereFlamme.intensity = Random.Range(5f, 8f); }
            yield return null;
            yield return new WaitForSeconds(0.025f);
            if (flamme != null) flamme.SetActive(false);
            yield return new WaitForSeconds(0.02f);
            if (lumiereFlamme != null) lumiereFlamme.enabled = false;
        }

        private void EjecterDouille(bool pleine)
        {
            if (fenetreEjection == null) return;
            Vector3 v = vitesseSuivie
                      + transform.right * Random.Range(1.8f, 2.6f)
                      + transform.up * Random.Range(1.2f, 1.8f)
                      + transform.forward * Random.Range(-0.4f, 0.1f);
            Vector3 w = new Vector3(Random.Range(-25f, 25f), Random.Range(-40f, 40f), Random.Range(-25f, 25f));
            Douille.Creer(pleine, fenetreEjection.position, transform.rotation * Quaternion.Euler(0f, 90f, 0f), v, w, matLaiton, matOgive);
        }

        // ====================================================================
        // Culasse tirée à la main
        // ====================================================================

        private void DebutCulasse(IXRSelectInteractor main)
        {
            mainCulasse = main;
            zMainDepart = transform.InverseTransformPoint(PositionMain(main)).z;
            decalageDepart = decalageCulasse;
            etaitBloquee = culasseBloquee;
            tireeAFond = false;
            StopAllCoroutines();
            cycleEnCours = false;
            if (flamme != null) flamme.SetActive(false);
            if (lumiereFlamme != null) lumiereFlamme.enabled = false;
            Vibrer(0.25f, 0.04f, main);
        }

        private void SuivreMainSurCulasse()
        {
            if (mainCulasse == null) return;
            float z = transform.InverseTransformPoint(PositionMain(mainCulasse)).z;
            decalageCulasse = Mathf.Clamp(decalageDepart + (zMainDepart - z), 0f, courseCulasse);

            if (!tireeAFond && decalageCulasse >= courseCulasse * 0.92f)
            {
                tireeAFond = true;
                culasseBloquee = false;
                Jouer(SonsArme.CulasseArriere(), 0.9f);
                Vibrer(0.35f, 0.05f, mainCulasse);
                if (cartoucheChambree)
                {
                    cartoucheChambree = false;
                    EjecterDouille(true);   // la cartouche non tirée saute de la fenêtre
                }
            }
        }

        private void FinCulasse()
        {
            mainCulasse = null;
            StartCoroutine(RetourCulasse());
        }

        private IEnumerator RetourCulasse()
        {
            bool armee = tireeAFond || etaitBloquee;   // culasse tirée à fond, ou relâchée depuis la position bloquée

            // Chargeur vide toujours en place : la culasse se rebloque ouverte
            if (tireeAFond && chargeur != null && chargeur.EstVide)
            {
                decalageCulasse = courseCulasse;
                culasseBloquee = true;
                yield break;
            }

            float depart = decalageCulasse;
            const float duree = 0.045f;
            for (float t = 0f; t < duree; t += Time.deltaTime)
            {
                decalageCulasse = Mathf.Lerp(depart, 0f, t / duree);
                yield return null;
            }
            decalageCulasse = 0f;
            culasseBloquee = false;

            if (armee && depart > courseCulasse * 0.3f)
            {
                if (!cartoucheChambree && chargeur != null && chargeur.PrendreCartouche()) cartoucheChambree = true;
                Jouer(SonsArme.CulasseAvant(), 1f);
                Vibrer(0.4f, 0.05f);
            }
        }

        private static Vector3 PositionMain(IXRSelectInteractor main)
        {
            return main.transform.position;
        }

        // ====================================================================
        // Chargeur
        // ====================================================================

        private void VerifierInsertionChargeur()
        {
            if (chargeur != null || entreePuits == null || logementChargeur == null) return;
            Vector3 axe = logementChargeur.up;
            foreach (Chargeur c in Chargeur.Tous)
            {
                if (c == null || c.EstInsere || !c.EstTenuEnMain) continue;
                if (Vector3.Distance(c.PointHaut.position, entreePuits.position) > distanceInsertion) continue;
                if (Vector3.Dot(c.transform.up, axe) < 0.7f) continue;
                InsererChargeur(c, true);
                break;
            }
        }

        private void InsererChargeur(Chargeur c, bool avecSon)
        {
            chargeur = c;
            c.Inserer(logementChargeur);
            if (avecSon)
            {
                Jouer(SonsArme.InsertionChargeur(), 0.9f);
                Vibrer(0.35f, 0.05f);
            }
        }

        private void VerifierBoutonEjection()
        {
            if (chargeur == null) return;
            bool demande = false;
            if (EstTenu)
            {
                foreach (IXRSelectInteractor i in prise.interactorsSelecting)
                {
                    InteractorHandedness main = i.handedness;
                    if ((main != InteractorHandedness.Right && ejectionGauche.WasPressedThisFrame()) ||
                        (main != InteractorHandedness.Left && ejectionDroite.WasPressedThisFrame()))
                        demande = true;
                }
            }
            if (Application.isEditor && ejectionClavier.WasPressedThisFrame()) demande = true;
            if (demande) EjecterChargeur();
        }

        public void EjecterChargeur()
        {
            if (chargeur == null) return;
            Chargeur c = chargeur;
            chargeur = null;
            c.Liberer(vitesseSuivie - logementChargeur.up * 1.1f, collidersArme);
            Jouer(SonsArme.EjectionChargeur(), 0.85f);
        }

        // ====================================================================
        // Utilitaires
        // ====================================================================

        private void Jouer(AudioClip clip, float volume, float variation = 0.03f)
        {
            if (source == null || clip == null) return;
            source.pitch = 1f + Random.Range(-variation, variation);
            source.PlayOneShot(clip, volume);
        }

        private void Vibrer(float amplitude, float duree, IXRSelectInteractor seulement = null)
        {
            if (seulement != null)
            {
                if (seulement is XRBaseInputInteractor m) m.SendHapticImpulse(amplitude, duree);
                return;
            }
            if (!EstTenu) return;
            foreach (IXRSelectInteractor i in prise.interactorsSelecting)
                if (i is XRBaseInputInteractor m) m.SendHapticImpulse(amplitude, duree);
        }

        // ====================================================================
        // Tests depuis l'inspecteur (clic droit sur le composant, en mode Play)
        // ====================================================================

        [ContextMenu("Test : tirer")] private void TestTirer() { Tirer(); }
        [ContextMenu("Test : armer (tirer la culasse)")]
        private void TestArmer()
        {
            tireeAFond = true; etaitBloquee = culasseBloquee; decalageCulasse = courseCulasse;
            if (cartoucheChambree) { cartoucheChambree = false; EjecterDouille(true); }
            Jouer(SonsArme.CulasseArriere(), 0.9f);
            StartCoroutine(RetourCulasse());
        }
        [ContextMenu("Test : éjecter le chargeur")] private void TestEjecter() { EjecterChargeur(); }
        [ContextMenu("Test : insérer le chargeur le plus proche")]
        private void TestInserer()
        {
            if (chargeur != null) return;
            Chargeur meilleur = null; float min = float.MaxValue;
            foreach (Chargeur c in Chargeur.Tous)
            {
                if (c.EstInsere) continue;
                float d = Vector3.Distance(c.transform.position, transform.position);
                if (d < min) { min = d; meilleur = c; }
            }
            if (meilleur != null) InsererChargeur(meilleur, true);
        }
    }
}
