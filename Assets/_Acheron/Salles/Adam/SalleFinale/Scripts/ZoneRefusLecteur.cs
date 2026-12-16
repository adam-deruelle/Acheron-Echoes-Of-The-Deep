using Acheron.Enigmes.Labo;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Acheron.SalleFinale
{
    /// <summary>
    /// Petite zone (trigger) devant la fente du lecteur : si on y présente un objet attrapable
    /// qui n'est PAS la carte électronique, le lecteur le refuse (buzzer + voyant rouge).
    /// Séparée du lecteur pour ne pas interférer avec la détection de l'XR Socket.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class ZoneRefusLecteur : MonoBehaviour
    {
        [SerializeField] private LecteurCarte lecteur;

        private void OnTriggerEnter(Collider autre)
        {
            if (lecteur == null) return;
            Rigidbody corps = autre.attachedRigidbody;
            if (corps == null) return;
            if (corps.GetComponent<XRGrabInteractable>() == null) return;   // mains, joueur, décor : ignorés
            if (corps.GetComponent<CarteElectronique>() != null) return;    // la bonne carte : gérée par l'emplacement
            lecteur.SignalerRefus(corps.gameObject);
        }
    }
}
