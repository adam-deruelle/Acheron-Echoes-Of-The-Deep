using Acheron.Enigmes.Labo;
using Acheron.Enigmes.Piano;
using UnityEngine;

namespace Acheron.SalleFinale
{
    /// <summary>
    /// Empêche de perdre la carte électronique entre le labo et l'ascenseur, SANS modifier le prefab
    /// du labo : au démarrage, on retrouve la carte et on lui ajoute (en mémoire seulement) :
    ///   - RetourZoneSure (script de la demi-plaque du piano) : si elle passe sous un sol ou tombe
    ///     dans le vide (ex. une fente entre deux salles), elle revient à sa dernière position posée ;
    ///   - des collisions continues : une carte fine (8 mm) lancée vite ne traverse plus le sol.
    /// Le lecteur appelle Desactiver() une fois la carte insérée.
    /// </summary>
    public class SecuriteCarte : MonoBehaviour
    {
        [SerializeField] private bool ajouterRetourZoneSure = true;
        [SerializeField] private bool collisionsContinues = true;

        /// <summary>La carte trouvée dans la scène (null si absente).</summary>
        public CarteElectronique Carte { get; private set; }

        private RetourZoneSure retour;

        private void Start()
        {
            Carte = FindFirstObjectByType<CarteElectronique>(FindObjectsInactive.Include);
            if (Carte == null)
            {
                Debug.LogWarning("[Salle finale] Aucune carte électronique dans la scène : sécurité inactive.", this);
                return;
            }

            Rigidbody corps = Carte.GetComponent<Rigidbody>();
            if (collisionsContinues && corps != null)
            {
                corps.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                corps.interpolation = RigidbodyInterpolation.Interpolate;
            }

            if (ajouterRetourZoneSure)
            {
                retour = Carte.GetComponent<RetourZoneSure>();
                if (retour == null) retour = Carte.gameObject.AddComponent<RetourZoneSure>();
            }
        }

        /// <summary>Coupe la sécurité (carte bloquée dans le lecteur).</summary>
        public void Desactiver()
        {
            if (retour != null) retour.enabled = false;
        }
    }
}
