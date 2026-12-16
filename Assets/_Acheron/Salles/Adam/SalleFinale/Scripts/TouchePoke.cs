using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Acheron.SalleFinale
{
    /// <summary>
    /// Un bouton qu'on enfonce du doigt (pavé numérique, bouton de la cabine, "Rejouer").
    /// Trois façons de l'appuyer, toutes actives :
    ///   1. poke XRI (XRPokeFilter, direction +Z : on pousse la face avant vers l'arrière) ;
    ///   2. détection directe des pointes de doigts / manettes (XRPokeInteractor de la scène),
    ///      pour que ça marche même si le poke XRI est capricieux ;
    ///   3. rayon de la manette + gâchette.
    /// Un anti-rebond évite de compter deux fois le même appui.
    ///
    /// Organisation : Touche (ce script + BoxCollider + XRSimpleInteractable + XRPokeFilter)
    ///                  └─ Visuel (la partie qui s'enfonce, sans collider)
    /// La face avant de la touche est côté -Z local.
    /// </summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    [RequireComponent(typeof(XRPokeFilter))]
    public class TouchePoke : MonoBehaviour
    {
        [Tooltip("Valeur envoyée : \"0\" à \"9\", \"C\" (correction), \"V\" (validation) ou un nom libre")]
        [SerializeField] private string valeur = "0";

        [Tooltip("Partie visible qui s'enfonce")]
        [SerializeField] private Transform visuel;

        [Tooltip("Enfoncement de la touche (m)")]
        [SerializeField] private float profondeur = 0.006f;

        [Tooltip("Taille de la zone de détection du doigt (largeur, hauteur, épaisseur) en m, repère local")]
        [SerializeField] private Vector3 tailleZone = new Vector3(0.05f, 0.05f, 0.02f);

        [Tooltip("De combien le doigt doit dépasser la face avant pour valider l'appui (m)")]
        [SerializeField] private float seuil = 0.004f;

        [Header("Événement")]
        public UnityEvent<string> OnAppui = new UnityEvent<string>();

        /// <summary>La valeur de cette touche.</summary>
        public string Valeur => valeur;

        /// <summary>Touche active (une touche inactive ne réagit plus).</summary>
        public bool Active { get; set; } = true;

        private static readonly List<Transform> pointes = new List<Transform>();
        private static float prochaineRecherche = -1f;
        private const float AntiRebond = 0.25f;

        private XRSimpleInteractable interactable;
        private Vector3 reposVisuel;
        private bool enfoncee, doigtDedans;
        private float dernierAppui = -10f;

        private void Awake()
        {
            interactable = GetComponent<XRSimpleInteractable>();
            if (visuel != null) reposVisuel = visuel.localPosition;
        }

        private void OnEnable()
        {
            interactable.selectEntered.AddListener(QuandSelection);
            interactable.selectExited.AddListener(QuandFinSelection);
            prochaineRecherche = -1f;
        }

        private void OnDisable()
        {
            interactable.selectEntered.RemoveListener(QuandSelection);
            interactable.selectExited.RemoveListener(QuandFinSelection);
            enfoncee = doigtDedans = false;
        }

        private void Update()
        {
            DetecterDoigt();

            if (visuel != null)
            {
                Vector3 cible = enfoncee ? reposVisuel + Vector3.forward * profondeur : reposVisuel;
                visuel.localPosition = Vector3.Lerp(visuel.localPosition, cible, 25f * Time.deltaTime);
            }
        }

        private void DetecterDoigt()
        {
            if (Time.unscaledTime >= prochaineRecherche)
            {
                prochaineRecherche = Time.unscaledTime + 1f;
                pointes.Clear();
                foreach (XRPokeInteractor poke in FindObjectsByType<XRPokeInteractor>(FindObjectsSortMode.None))
                {
                    if (poke != null && poke.isActiveAndEnabled)
                        pointes.Add(poke.attachTransform != null ? poke.attachTransform : poke.transform);
                }
            }

            Vector3 demi = tailleZone * 0.5f;
            bool dedans = false;
            foreach (Transform pointe in pointes)
            {
                if (pointe == null) continue;
                Vector3 local = transform.InverseTransformPoint(pointe.position);
                bool surLaTouche = Mathf.Abs(local.x) <= demi.x && Mathf.Abs(local.y) <= demi.y;
                bool enfonce = local.z > -demi.z + seuil && local.z < demi.z + 0.04f;
                if (surLaTouche && enfonce) { dedans = true; break; }
            }

            if (dedans && !doigtDedans) Appuyer();
            if (!dedans && doigtDedans) enfoncee = false;
            doigtDedans = dedans;
        }

        private void QuandSelection(SelectEnterEventArgs args) => Appuyer();

        private void QuandFinSelection(SelectExitEventArgs args)
        {
            if (!doigtDedans) enfoncee = false;
        }

        /// <summary>Appuie sur la touche (animation + événement).</summary>
        public void Appuyer()
        {
            if (!Active || Time.time - dernierAppui < AntiRebond) return;
            dernierAppui = Time.time;
            enfoncee = true;
            OnAppui.Invoke(valeur);
        }

        /// <summary>Appui bref qui remonte tout seul (clavier du PC, tests).</summary>
        public void AppuyerBrievement()
        {
            Appuyer();
            CancelInvoke(nameof(Relacher));
            Invoke(nameof(Relacher), 0.15f);
        }

        private void Relacher()
        {
            if (!doigtDedans) enfoncee = false;
        }

        [ContextMenu("Test : appuyer")]
        private void TestAppuyer()
        {
            if (Application.isPlaying) AppuyerBrievement();
        }
    }
}
