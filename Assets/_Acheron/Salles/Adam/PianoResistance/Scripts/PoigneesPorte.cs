using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Acheron.Enigmes.Piano
{
    /// <summary>
    /// Les poignées d'une porte battante (à mettre sur le battant, à la place d'un XRSimpleInteractable).
    ///
    /// Pourquoi ce script : un XRSimpleInteractable n'a pas de point d'attache à lui, il renvoie la position
    /// de son propre objet. Ici, c'est le battant, dont l'origine est sur la charnière, AU SOL : le rayon et
    /// le point de prise "sautaient" donc dans le coin bas de la porte, à l'opposé des poignées.
    /// Ce script place le point d'attache exactement là où la main a saisi la poignée.
    ///
    /// Il permet aussi d'interdire la saisie à distance (au rayon) : pour une porte, c'est plus naturel
    /// et plus stable d'avoir la main sur la poignée.
    /// </summary>
    public class PoigneesPorte : XRSimpleInteractable
    {
        [Header("Prise de la poignée")]
        [Tooltip("Autoriser la saisie au rayon (à distance). Désactivé = il faut avoir la main sur la poignée.")]
        [SerializeField] private bool autoriserSaisieADistance = false;

        [Tooltip("Distance max (m) entre la main et une poignée pour pouvoir la saisir sans rayon")]
        [SerializeField] private float distanceSaisieDirecte = 0.15f;

        // Point d'attache créé au démarrage, déplacé à l'endroit exact de la prise.
        // Enfant du battant : il tourne avec la porte.
        private Transform pointDePrise;

        protected override void Awake()
        {
            base.Awake();
            pointDePrise = new GameObject("PointDePrise (auto)").transform;
            pointDePrise.SetParent(transform, false);
        }

        /// <summary>Le point d'attache est l'endroit de la poignée où la main a saisi (et non l'origine du battant).</summary>
        public override Transform GetAttachTransform(IXRInteractor interactor)
        {
            return pointDePrise != null ? pointDePrise : base.GetAttachTransform(interactor);
        }

        public override bool IsHoverableBy(IXRHoverInteractor interactor)
        {
            return base.IsHoverableBy(interactor) && SaisieAutorisee(interactor);
        }

        public override bool IsSelectableBy(IXRSelectInteractor interactor)
        {
            // Une main qui tient déjà la poignée garde le droit de la tenir
            if (IsSelected(interactor)) return base.IsSelectableBy(interactor);
            return base.IsSelectableBy(interactor) && SaisieAutorisee(interactor);
        }

        protected override void OnSelectEntering(SelectEnterEventArgs args)
        {
            // À ce moment, l'interacteur a déjà placé son propre point d'attache (main, ou point touché par le rayon) :
            // on met le point de prise de la porte sur la poignée, au plus près de ce point.
            Transform attacheMain = args.interactorObject.GetAttachTransform(this);
            if (pointDePrise != null && attacheMain != null)
                pointDePrise.position = PointLePlusProcheDesPoignees(attacheMain.position);

            base.OnSelectEntering(args);
        }

        /// <summary>Faux si la saisie à distance est interdite et que la main est trop loin des poignées.</summary>
        private bool SaisieAutorisee(IXRInteractor interactor)
        {
            if (autoriserSaisieADistance) return true;

            Transform attacheMain = interactor.GetAttachTransform(this);
            if (attacheMain == null) return false;

            Vector3 main = attacheMain.position;
            return (PointLePlusProcheDesPoignees(main) - main).sqrMagnitude <= distanceSaisieDirecte * distanceSaisieDirecte;
        }

        /// <summary>Point des colliders des poignées le plus proche de "position".</summary>
        private Vector3 PointLePlusProcheDesPoignees(Vector3 position)
        {
            Vector3 meilleur = transform.position;
            float meilleureDistance = float.MaxValue;
            foreach (Collider c in colliders)
            {
                if (c == null || !c.enabled) continue;
                Vector3 p = c.ClosestPoint(position);
                float d = (p - position).sqrMagnitude;
                if (d < meilleureDistance)
                {
                    meilleureDistance = d;
                    meilleur = p;
                }
            }
            return meilleur;
        }
    }
}
