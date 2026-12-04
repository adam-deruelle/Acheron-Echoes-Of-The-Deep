using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Acheron.Enigmes.Piano
{
    /// <summary>
    /// Sécurité (JPO) pour un objet attrapable : s'il passe sous le sol, n'importe où dans le niveau
    /// (salle, couloir, autre salle), il réapparaît à un endroit sûr.
    ///
    /// Comment on sait qu'il est "sous le sol", sans hauteur liée à une salle :
    ///   - il n'y a plus AUCUN sol en dessous de lui (il tombe dans le vide), ou
    ///   - il est coincé À L'INTÉRIEUR d'un collider fixe (sol, mur) au lieu d'être posé dessus.
    /// Si ça dure plus de "délai avant retour", on le remet à sa dernière position posée valide
    /// (ou à sa position de départ, au choix).
    ///
    /// Tant qu'une main tient l'objet, on ne fait rien : c'est le joueur qui le contrôle.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class RetourZoneSure : MonoBehaviour
    {
        public enum EndroitDeRetour
        {
            PositionDeDepart,
            DernierePositionValide
        }

        [Header("Détection du sol (partout dans le niveau)")]
        [Tooltip("Calques considérés comme du sol / du décor fixe")]
        [SerializeField] private LayerMask calquesSol = ~0;

        [Tooltip("Distance (m) sous l'objet dans laquelle on cherche un sol. Aucun sol dans cette distance = il tombe dans le vide.")]
        [SerializeField] private float distanceMaxSol = 50f;

        [Tooltip("Rayon (m) du test 'coincé dans un collider fixe', autour du centre de l'objet")]
        [SerializeField] private float rayonTestInterieur = 0.005f;

        [Header("Sortie de salle (optionnel)")]
        [Tooltip("Faire aussi revenir l'objet s'il s'éloigne trop d'un point (désactivé : l'objet peut quitter la salle)")]
        [SerializeField] private bool verifierSortieDeSalle = false;

        [Tooltip("Point de référence pour la sortie de salle")]
        [SerializeField] private Transform centreSalle;

        [Tooltip("Distance horizontale max (m) au point de référence")]
        [SerializeField] private float rayonMax = 9.5f;

        [Header("Retour")]
        [Tooltip("Où l'objet réapparaît")]
        [SerializeField] private EndroitDeRetour endroitDeRetour = EndroitDeRetour.DernierePositionValide;

        [Tooltip("Temps (s) en mauvaise position avant le retour (laisse la physique corriger un petit enfoncement)")]
        [SerializeField] private float delaiAvantRetour = 0.3f;

        [Tooltip("Vitesse (m/s) en dessous de laquelle on considère que l'objet est posé (pour mémoriser une position valide)")]
        [SerializeField] private float vitesseAuRepos = 0.05f;

        private Rigidbody corps;
        private XRBaseInteractable interactable;

        private Vector3 positionDepart;
        private Quaternion rotationDepart;
        private Vector3 dernierePosition;
        private Quaternion derniereRotation;
        private float tempsHorsZone;

        // Tampon réutilisé pour le test "coincé dans un collider" (évite d'allouer à chaque image)
        private readonly Collider[] tampon = new Collider[8];

        private void Awake()
        {
            corps = GetComponent<Rigidbody>();
            interactable = GetComponent<XRBaseInteractable>();

            positionDepart = transform.position;
            rotationDepart = transform.rotation;
            dernierePosition = positionDepart;
            derniereRotation = rotationDepart;
        }

        private void FixedUpdate()
        {
            // Tenu en main, ou immobilisé par un script (ex. verrouillé dans le coffre) : rien à vérifier
            if ((interactable != null && interactable.isSelected) || corps.isKinematic)
            {
                tempsHorsZone = 0f;
                return;
            }

            Vector3 position = corps.position;

            if (PositionCorrecte(position))
            {
                tempsHorsZone = 0f;

                // Posé, immobile et avec un sol juste en dessous : bonne position de secours
                if (corps.linearVelocity.sqrMagnitude < vitesseAuRepos * vitesseAuRepos
                    && SolEnDessous(position, 0.5f))
                {
                    dernierePosition = position;
                    derniereRotation = corps.rotation;
                }
                return;
            }

            tempsHorsZone += Time.fixedDeltaTime;
            if (tempsHorsZone >= delaiAvantRetour)
                Revenir();
        }

        /// <summary>Faux si l'objet est sous le sol (vide en dessous ou coincé dedans), ou sorti de la salle si on le vérifie.</summary>
        private bool PositionCorrecte(Vector3 position)
        {
            if (!SolEnDessous(position, distanceMaxSol)) return false;
            if (CoinceDansUnColliderFixe(position)) return false;

            if (verifierSortieDeSalle && centreSalle != null)
            {
                Vector3 centre = centreSalle.position;
                Vector2 ecart = new Vector2(position.x - centre.x, position.z - centre.z);
                if (ecart.sqrMagnitude > rayonMax * rayonMax) return false;
            }
            return true;
        }

        /// <summary>Vrai s'il y a un collider (sol) sous la position, dans la distance donnée.</summary>
        private bool SolEnDessous(Vector3 position, float distance)
        {
            // Un rayon qui part de l'intérieur d'un collider ne le touche pas : si l'objet est
            // passé dans l'épaisseur du sol, ou dessous, ce rayon ne trouve rien.
            return Physics.Raycast(position, Vector3.down, distance, calquesSol, QueryTriggerInteraction.Ignore);
        }

        /// <summary>Vrai si le centre de l'objet est à l'intérieur d'un collider fixe (sol, mur…).</summary>
        private bool CoinceDansUnColliderFixe(Vector3 position)
        {
            int nb = Physics.OverlapSphereNonAlloc(position, rayonTestInterieur, tampon, calquesSol, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < nb; i++)
            {
                Collider c = tampon[i];
                // On ignore : l'objet lui-même et tout ce qui bouge (Rigidbody), et le joueur (CharacterController)
                if (c.attachedRigidbody != null || c is CharacterController) continue;
                return true;
            }
            return false;
        }

        /// <summary>Remet l'objet à l'endroit sûr choisi, sans vitesse.</summary>
        [ContextMenu("Test : faire revenir l'objet")]
        public void Revenir()
        {
            bool depart = endroitDeRetour == EndroitDeRetour.PositionDeDepart;
            Vector3 position = depart ? positionDepart : dernierePosition;
            Quaternion rotation = depart ? rotationDepart : derniereRotation;

            if (!corps.isKinematic)
            {
                corps.linearVelocity = Vector3.zero;
                corps.angularVelocity = Vector3.zero;
            }
            corps.position = position;
            corps.rotation = rotation;
            transform.SetPositionAndRotation(position, rotation);
            tempsHorsZone = 0f;

            Debug.Log($"[RetourZoneSure] {name} est passé sous le sol : retour à {(depart ? "sa position de départ" : "sa dernière position valide")}.", this);
        }
    }
}
