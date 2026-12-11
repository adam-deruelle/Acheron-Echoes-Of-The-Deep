using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Borne du tableau electrique (L1, L2 ou L3) d'une pompe : un XRSocketInteractor qui n'accepte
/// que les fiches de cable (FicheCable) de SA pompe. La pompe lit la fiche branchee pour savoir
/// si le cablage est correct.
/// </summary>
public class BorneCable : XRSocketInteractor
{
    [Header("Borne")]
    [Tooltip("Pompe alimentee par cette borne.")]
    public Pompe pompe;

    [Tooltip("Nom affiche de la borne (L1, L2, L3).")]
    public string nomBorne = "L1";

    /// <summary>Fiche actuellement branchee dans la borne (null si vide).</summary>
    public FicheCable FicheBranchee
    {
        get
        {
            if (!hasSelection) return null;
            var interactable = interactablesSelected[0];
            return interactable != null ? interactable.transform.GetComponent<FicheCable>() : null;
        }
    }

    public override bool CanHover(IXRHoverInteractable interactable)
    {
        return base.CanHover(interactable) && Accepte(interactable.transform);
    }

    public override bool CanSelect(IXRSelectInteractable interactable)
    {
        return base.CanSelect(interactable) && Accepte(interactable.transform);
    }

    bool Accepte(Transform t)
    {
        var fiche = t != null ? t.GetComponent<FicheCable>() : null;
        return fiche != null && fiche.pompe == pompe;
    }
}
