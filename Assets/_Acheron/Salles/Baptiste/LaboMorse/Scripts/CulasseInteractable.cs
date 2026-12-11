using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Acheron.Enigmes.Labo
{
    /// <summary>
    /// La culasse du pistolet : on ne peut l'attraper qu'avec la DEUXIÈME main, pendant que
    /// l'autre tient l'arme. En tirant vers l'arrière, on arme (voir Pistolet).
    /// </summary>
    public class CulasseInteractable : XRSimpleInteractable
    {
        public Pistolet pistolet;

        public override bool IsSelectableBy(IXRSelectInteractor interactor)
        {
            if (pistolet == null || !pistolet.EstTenu || pistolet.EstTenuPar(interactor)) return false;
            return base.IsSelectableBy(interactor);
        }

        public override bool IsHoverableBy(IXRHoverInteractor interactor)
        {
            if (pistolet == null || !pistolet.EstTenu) return false;
            if (interactor is IXRSelectInteractor s && pistolet.EstTenuPar(s)) return false;
            return base.IsHoverableBy(interactor);
        }
    }
}
