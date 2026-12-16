using UnityEngine;

namespace Acheron.SalleFinale
{
    /// <summary>
    /// Porte à deux battants qui coulissent sur le côté (porte de la salle finale, portes de l'ascenseur).
    /// Le battant gauche part vers -X local, le droit vers +X local. Les colliders des battants
    /// bougent avec eux : porte fermée, on ne passe pas.
    /// </summary>
    public class PorteCoulissante : MonoBehaviour
    {
        [SerializeField] private Transform battantGauche;
        [SerializeField] private Transform battantDroit;

        [Tooltip("Distance parcourue par chaque battant à l'ouverture (m, repère du parent des battants)")]
        [SerializeField] private float course = 0.62f;

        [Tooltip("Durée d'ouverture / de fermeture (s)")]
        [SerializeField] private float duree = 1.4f;

        [Tooltip("Ouverte au démarrage")]
        [SerializeField] private bool ouverteAuDemarrage = false;

        [Tooltip("Source du souffle pneumatique (optionnelle)")]
        [SerializeField] private AudioSource source;

        /// <summary>Vrai si la porte est ouverte ou en train de s'ouvrir.</summary>
        public bool EstOuverte { get; private set; }

        /// <summary>Vrai tant que les battants bougent.</summary>
        public bool EnMouvement => !Mathf.Approximately(avancement, EstOuverte ? 1f : 0f);

        private Vector3 reposGauche, reposDroit;
        private float avancement;   // 0 = fermée, 1 = ouverte

        private void Awake()
        {
            if (battantGauche != null) reposGauche = battantGauche.localPosition;
            if (battantDroit != null) reposDroit = battantDroit.localPosition;
            if (source != null && source.clip == null) source.clip = GenerateurSonFinale.Ouverture();

            EstOuverte = ouverteAuDemarrage;
            avancement = EstOuverte ? 1f : 0f;
            Placer();
        }

        private void Update()
        {
            float cible = EstOuverte ? 1f : 0f;
            if (Mathf.Approximately(avancement, cible)) return;
            avancement = Mathf.MoveTowards(avancement, cible, Time.deltaTime / Mathf.Max(0.01f, duree));
            Placer();
        }

        private void Placer()
        {
            float e = Mathf.SmoothStep(0f, 1f, avancement);
            if (battantGauche != null) battantGauche.localPosition = reposGauche + Vector3.left * (course * e);
            if (battantDroit != null) battantDroit.localPosition = reposDroit + Vector3.right * (course * e);
        }

        [ContextMenu("Ouvrir")]
        public void Ouvrir() => Changer(true);

        [ContextMenu("Fermer")]
        public void Fermer() => Changer(false);

        private void Changer(bool ouvrir)
        {
            if (EstOuverte == ouvrir) return;
            EstOuverte = ouvrir;
            if (source != null && source.clip != null && Application.isPlaying) source.Play();
        }
    }
}
