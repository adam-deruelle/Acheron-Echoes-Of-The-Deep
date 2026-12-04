using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// XRSimpleInteractable pour les poignees d'une porte (PorteBattante).
///
/// Par defaut, le point d'accroche d'un XRSimpleInteractable est son propre transform : pour une
/// porte, c'est le Battant, place sur la charniere (au sol, dans le coin de la porte). Le rayon / la
/// main allait donc s'accrocher dans le coin, ce qui rendait l'ouverture bizarre.
///
/// Ici, le point d'accroche est la poignee (collider de "colliders") la plus proche de la main.
/// </summary>
public class PoigneesPorte : XRSimpleInteractable
{
    public override Transform GetAttachTransform(IXRInteractor interactor)
    {
        if (colliders == null || colliders.Count == 0)
            return base.GetAttachTransform(interactor);

        Vector3 main = transform.position;
        if (interactor != null)
        {
            // Position "brute" de la main / manette (pas son point d'attache, qui peut deja suivre la poignee)
            main = interactor.transform.position;
        }

        Transform meilleure = null;
        float meilleureDistance = float.MaxValue;
        foreach (var col in colliders)
        {
            if (col == null) continue;
            float d = (col.bounds.center - main).sqrMagnitude;
            if (d < meilleureDistance)
            {
                meilleureDistance = d;
                meilleure = col.transform;
            }
        }
        return meilleure != null ? meilleure : base.GetAttachTransform(interactor);
    }
}
