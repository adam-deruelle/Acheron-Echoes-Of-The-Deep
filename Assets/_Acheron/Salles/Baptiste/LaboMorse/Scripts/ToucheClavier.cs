using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Acheron.Enigmes.Labo
{
    /// <summary>
    /// Une touche du clavier du coffre. Elle s'appuie de trois façons, toutes actives en même temps :
    ///
    ///   1. AU DOIGT (méthode principale) : la touche surveille elle-même la position de la
    ///      pointe des doigts / des manettes (les "Poke Point" du XR Origin). Dès qu'une pointe
    ///      entre dans la touche par l'avant, elle est enfoncée. Cette détection ne dépend
    ///      d'aucun réglage du XR Interaction Toolkit : elle marche avec les mains comme
    ///      avec les manettes.
    ///   2. AU RAYON : viser la touche avec le rayon de la manette et appuyer sur la gâchette.
    ///   3. AU CLAVIER DU PC (éditeur uniquement, géré par ClavierCoffre) : pour tester sans casque.
    ///
    /// Un anti-rebond empêche qu'un même appui soit compté deux fois.
    ///
    /// Organisation attendue :
    ///   Touche_7              ← ce script + XRSimpleInteractable + XRPokeFilter + BoxCollider + AudioSource
    ///     └─ Visuel           ← la touche qui s'enfonce (sans collider)
    ///          └─ Etiquette   ← le chiffre rétroéclairé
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
        [SerializeField] private float profondeurEnfoncement = 0.006f;

        [Tooltip("Direction dans laquelle la touche s'enfonce (repère local). +Z = vers l'intérieur de la porte.")]
        [SerializeField] private Vector3 directionEnfoncement = Vector3.forward;

        [Tooltip("Vitesse de l'animation d'enfoncement / de remontée")]
        [SerializeField] private float vitesseAnimation = 25f;

        [Header("Détection du doigt")]
        [Tooltip("La touche détecte elle-même la pointe des doigts / manettes (recommandé)")]
        [SerializeField] private bool detectionDoigt = true;

        [Tooltip("Taille de la touche (largeur, hauteur, épaisseur) en mètres, dans son repère local")]
        [SerializeField] private Vector3 tailleZone = new Vector3(0.048f, 0.04f, 0.014f);

        [Tooltip("Marge autour de la touche pour la détection, en mètres (tolérance du doigt)")]
        [SerializeField] private float marge = 0.004f;

        [Tooltip("De combien le doigt doit entrer dans la touche (depuis sa face avant) pour valider l'appui")]
        [SerializeField] private float enfoncementDeclenchement = 0.003f;

        [Header("Interaction XR Toolkit")]
        [Tooltip("Si coché, seul un appui au doigt passe par l'XR Toolkit (le rayon des manettes est ignoré). " +
                 "Décoché : on peut aussi viser la touche au rayon et appuyer sur la gâchette.")]
        [SerializeField] private bool pokeUniquement = false;

        [Header("Événement")]
        [Tooltip("Déclenché à chaque appui, avec la valeur de la touche")]
        public UnityEvent<string> OnToucheAppuyee = new UnityEvent<string>();

        /// <summary>La valeur envoyée par cette touche.</summary>
        public string Valeur => valeur;

        // Pointes de doigts / manettes de la scène, partagées par toutes les touches
        private static readonly List<Transform> pointes = new List<Transform>();
        private static float prochaineRecherche = -1f;

        private const float AntiRebond = 0.25f;

        private XRSimpleInteractable interactable;
        private AudioSource source;
        private Vector3 positionRepos;
        private bool estEnfoncee;
        private bool doigtDedans;
        private float dernierAppui = -10f;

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
            prochaineRecherche = -1f;   // force une recherche des doigts
        }

        private void OnDisable()
        {
            interactable.selectEntered.RemoveListener(QuandSelectionDebut);
            interactable.selectExited.RemoveListener(QuandSelectionFin);
            estEnfoncee = false;
            doigtDedans = false;
        }

        private void Update()
        {
            if (detectionDoigt) DetecterDoigt();

            if (visuel == null) return;
            Vector3 cible = estEnfoncee
                ? positionRepos + directionEnfoncement.normalized * profondeurEnfoncement
                : positionRepos;
            visuel.localPosition = Vector3.Lerp(visuel.localPosition, cible, vitesseAnimation * Time.deltaTime);
        }

        // --------------------------------------------------------------------
        // 1. Détection directe du doigt
        // --------------------------------------------------------------------

        /// <summary>
        /// Liste les "Poke Point" de la scène (bout de l'index en hand tracking, pointe de la
        /// manette sinon). Rafraîchie une fois par seconde : les mains et manettes peuvent
        /// apparaître ou disparaître en cours de partie.
        /// </summary>
        private static void RafraichirPointes()
        {
            if (Time.unscaledTime < prochaineRecherche) return;
            prochaineRecherche = Time.unscaledTime + 1f;

            pointes.Clear();
            foreach (XRPokeInteractor poke in FindObjectsByType<XRPokeInteractor>(FindObjectsSortMode.None))
            {
                if (poke == null || !poke.isActiveAndEnabled) continue;
                pointes.Add(poke.attachTransform != null ? poke.attachTransform : poke.transform);
            }
        }

        private void DetecterDoigt()
        {
            RafraichirPointes();

            Vector3 demi = tailleZone * 0.5f;
            float faceAvant = -demi.z;          // la face avant de la touche, côté joueur
            bool dedans = false;

            for (int i = 0; i < pointes.Count; i++)
            {
                Transform pointe = pointes[i];
                if (pointe == null) continue;

                Vector3 local = transform.InverseTransformPoint(pointe.position);
                bool surLaTouche = Mathf.Abs(local.x) <= demi.x + marge && Mathf.Abs(local.y) <= demi.y + marge;
                bool enfonce = local.z > faceAvant + enfoncementDeclenchement && local.z < demi.z + 0.04f;

                if (surLaTouche && enfonce)
                {
                    dedans = true;
                    break;
                }
            }

            if (dedans && !doigtDedans) Appuyer();          // le doigt vient d'entrer : appui
            if (!dedans && doigtDedans) estEnfoncee = false; // le doigt est ressorti : la touche remonte
            doigtDedans = dedans;
        }

        // --------------------------------------------------------------------
        // 2. Interaction XR Toolkit (poke filtré, ou rayon + gâchette)
        // --------------------------------------------------------------------

        private void QuandSelectionDebut(SelectEnterEventArgs args)
        {
            if (pokeUniquement && !(args.interactorObject is XRPokeInteractor)) return;
            Appuyer();
        }

        private void QuandSelectionFin(SelectExitEventArgs args)
        {
            if (!interactable.isSelected && !doigtDedans) estEnfoncee = false;
        }

        // --------------------------------------------------------------------
        // Appui
        // --------------------------------------------------------------------

        /// <summary>Appuie sur la touche : animation + bip + événement (avec anti-rebond).</summary>
        public void Appuyer()
        {
            if (Time.time - dernierAppui < AntiRebond) return;
            dernierAppui = Time.time;

            estEnfoncee = true;
            if (source != null && source.clip != null) source.PlayOneShot(source.clip);
            OnToucheAppuyee.Invoke(valeur);
        }

        /// <summary>Appui bref : la touche s'enfonce puis remonte toute seule (clavier PC, tests).</summary>
        public void AppuyerBrievement()
        {
            Appuyer();
            CancelInvoke(nameof(Relacher));
            Invoke(nameof(Relacher), 0.15f);
        }

        /// <summary>Relâche la touche.</summary>
        public void Relacher()
        {
            if (!doigtDedans) estEnfoncee = false;
        }

        [ContextMenu("Test : appuyer")]
        private void TestAppuyer()
        {
            if (Application.isPlaying) AppuyerBrievement();
            else Debug.LogWarning("Lance le mode Play pour tester la touche.");
        }
    }
}
