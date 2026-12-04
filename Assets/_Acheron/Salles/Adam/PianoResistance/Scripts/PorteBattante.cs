using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Acheron.Enigmes.Piano
{
    /// <summary>
    /// Porte battante (dans les deux sens), qu'on ouvre de deux façons :
    ///   1. en attrapant une poignée (grip / pincement) : la porte tourne autour de la charnière en suivant la main ;
    ///   2. en avançant dedans avec le corps, comme une porte de saloon : elle s'écarte devant le joueur,
    ///      du côté opposé à lui, au fur et à mesure qu'il avance.
    /// Si une main tient une poignée, c'est la main qui commande (le corps ne pousse plus la porte,
    /// mais la main ne peut pas non plus rabattre la porte À TRAVERS le joueur).
    /// Lâchée, la porte reste où elle est.
    ///
    /// Organisation attendue :
    ///   Porte                      ← ce script
    ///     ├─ Cadre ...             ← encadrement fixe (des deux côtés du mur)
    ///     └─ Charniere             ← pivot, placé SUR l'axe de la charnière
    ///          └─ Battant          ← PoigneesPorte (colliders = ceux des poignées uniquement)
    ///               ├─ Panneau     ← la porte visible + collider qui bloque le passage
    ///               ├─ Poignee_Salle   ← BoxCollider (on l'attrape côté salle)
    ///               └─ Poignee_Couloir ← BoxCollider (on l'attrape côté couloir)
    ///
    /// Repère utilisé dans les calculs : la charnière, porte FERMÉE, vue de dessus.
    /// Angle 0 = fermée, angle positif = rotation +Y de la charnière (vers le couloir), négatif = vers la salle.
    /// </summary>
    public class PorteBattante : MonoBehaviour
    {
        [Header("Porte")]
        [Tooltip("Pivot de la porte (objet vide placé sur l'axe de la charnière)")]
        [SerializeField] private Transform charniere;

        [Tooltip("L'interactable des poignées (sur le battant, avec les colliders des deux poignées)")]
        [SerializeField] private XRSimpleInteractable poignees;

        [Tooltip("Angle minimal en degrés (négatif = la porte s'ouvre aussi de l'autre côté)")]
        [SerializeField] private float angleMin = -90f;

        [Tooltip("Angle maximal en degrés (sens positif = rotation +Y de la charnière)")]
        [SerializeField] private float angleMax = 90f;

        [Tooltip("Largeur du battant (m) : distance entre la charnière et le bord libre de la porte")]
        [SerializeField] private float largeurBattant = 1.18f;

        [Tooltip("Demi-épaisseur du panneau (m)")]
        [SerializeField] private float demiEpaisseur = 0.03f;

        [Header("Ouverture à la main")]
        [Tooltip("Vitesse à laquelle la porte rejoint la main (plus grand = plus réactif)")]
        [SerializeField] private float vitesseSuivi = 12f;

        [Tooltip("Vitesse de rotation maximale (degrés / s) quand la main tient la porte : évite les sauts")]
        [SerializeField] private float vitesseMaxMain = 300f;

        [Tooltip("Si la main passe plus près que ça (m) de l'axe de la charnière, la porte ne bouge plus (l'angle n'y est pas fiable)")]
        [SerializeField] private float rayonMinMain = 0.15f;

        [Header("Ouverture en poussant avec le corps")]
        [Tooltip("Le joueur peut ouvrir la porte en avançant dedans")]
        [SerializeField] private bool pousseeActive = true;

        [Tooltip("Vitesse maximale (degrés / s) de la porte quand le corps la pousse")]
        [SerializeField] private float vitessePoussee = 160f;

        [Tooltip("Sensibilité : distance (m) entre le corps et la porte à laquelle elle commence à s'écarter. Plus grand = s'ouvre plus tôt")]
        [SerializeField] private float distanceAnticipation = 0.12f;

        [Tooltip("Rayon du corps si le joueur n'a pas de CharacterController (m)")]
        [SerializeField] private float rayonCorpsParDefaut = 0.2f;

        [Header("Verrou")]
        [Tooltip("Verrouillée = ni les poignées ni la poussée ne fonctionnent")]
        [SerializeField] private bool verrouilleeAuDemarrage = false;

        [Header("Événements")]
        [Tooltip("La porte vient de quitter la position fermée (une seule fois)")]
        public UnityEvent OnPremiereOuverture = new UnityEvent();

        /// <summary>Angle actuel de la porte, en degrés (0 = fermée).</summary>
        public float AngleActuel { get; private set; }

        /// <summary>Vrai si la porte est bloquée (poignées et poussée).</summary>
        public bool EstVerrouillee { get; private set; }

        private Quaternion rotationFermee;   // rotation locale de la charnière porte fermée
        private Transform mainQuiTient;      // point d'attache de la main/manette qui tient la poignée
        private float angleMainPrecedent;    // angle de la main à l'image précédente
        private bool referenceMainValide;    // faux tant qu'on n'a pas d'angle fiable pour la main
        private float angleCible;
        private bool dejaOuverte;

        private XROrigin joueur;             // trouvé automatiquement
        private CharacterController corpsJoueur;

        private void Awake()
        {
            if (charniere != null) rotationFermee = charniere.localRotation;
        }

        private void OnEnable()
        {
            if (poignees == null) return;
            poignees.selectEntered.AddListener(QuandPoigneeAttrapee);
            poignees.selectExited.AddListener(QuandPoigneeLachee);
        }

        private void OnDisable()
        {
            if (poignees == null) return;
            poignees.selectEntered.RemoveListener(QuandPoigneeAttrapee);
            poignees.selectExited.RemoveListener(QuandPoigneeLachee);
        }

        private void Start()
        {
            Verrouiller(verrouilleeAuDemarrage);
        }

        private void Update()
        {
            if (charniere == null) return;
            float dt = Time.deltaTime;
            bool mainSurLaPorte = mainQuiTient != null;

            // 1. La main commande, si elle tient une poignée
            if (mainSurLaPorte) SuivreLaMain();

            // 2. Le corps du joueur : pousse la porte (sans main) ou l'empêche de passer à travers lui (avec main)
            if (!EstVerrouillee) TenirCompteDuCorps(mainSurLaPorte);

            // 3. La porte rejoint la cible
            if (mainSurLaPorte)
            {
                // en douceur, mais sans dépasser une vitesse max (pas de saut d'angle)
                float lisse = Mathf.Lerp(AngleActuel, angleCible, 1f - Mathf.Exp(-vitesseSuivi * dt));
                AngleActuel = Mathf.MoveTowards(AngleActuel, lisse, vitesseMaxMain * dt);
            }
            else
            {
                // à vitesse limitée : la porte s'écarte progressivement devant le joueur
                AngleActuel = Mathf.MoveTowards(AngleActuel, angleCible, vitessePoussee * dt);
            }
            charniere.localRotation = rotationFermee * Quaternion.Euler(0f, AngleActuel, 0f);

            if (!dejaOuverte && Mathf.Abs(AngleActuel) > 5f)
            {
                dejaOuverte = true;
                OnPremiereOuverture.Invoke();
            }
        }

        // ───────────────────────────── Main ─────────────────────────────

        /// <summary>
        /// La porte tourne d'autant que la main a tourné autour de la charnière depuis l'image précédente.
        /// (Calcul image par image : pas de problème de passage à ±180°, et une porte bloquée en butée
        /// repart dès que la main revient.)
        /// </summary>
        private void SuivreLaMain()
        {
            Vector3 v = DansRepereFerme(mainQuiTient.position);

            // Trop près de l'axe : l'angle de la main n'a plus de sens, on ne bouge pas
            if (new Vector2(v.x, v.z).magnitude < rayonMinMain)
            {
                referenceMainValide = false;
                return;
            }

            float angleMain = AngleAutourDeLaCharniere(v);
            if (!referenceMainValide)
            {
                // On (re)prend la référence ici : aucun saut quand la main revient d'une zone non fiable
                angleMainPrecedent = angleMain;
                referenceMainValide = true;
                return;
            }

            angleCible = Mathf.Clamp(angleCible + Mathf.DeltaAngle(angleMainPrecedent, angleMain), angleMin, angleMax);
            angleMainPrecedent = angleMain;
        }

        private void QuandPoigneeAttrapee(SelectEnterEventArgs args)
        {
            CommencerASuivre(args.interactorObject.GetAttachTransform(poignees));
        }

        private void QuandPoigneeLachee(SelectExitEventArgs args)
        {
            // Si une autre main tient encore une poignée, on continue avec elle
            if (poignees.isSelected)
            {
                CommencerASuivre(poignees.interactorsSelecting[0].GetAttachTransform(poignees));
                return;
            }

            mainQuiTient = null;
            angleCible = AngleActuel; // la porte reste là où on l'a lâchée
        }

        private void CommencerASuivre(Transform main)
        {
            mainQuiTient = main;
            referenceMainValide = false; // la référence sera prise à la prochaine image
            angleCible = AngleActuel;
        }

        // ───────────────────────────── Corps ─────────────────────────────

        /// <summary>
        /// Le battant est un segment qui part de la charnière. Le corps du joueur est un cercle (vu de dessus).
        /// On calcule l'angle à partir duquel la porte touche le corps, et :
        ///   - sans main : si la porte est dans le corps, on l'écarte jusqu'à cette limite, du côté opposé au joueur ;
        ///   - avec main : on empêche seulement la main de rabattre la porte dans le corps.
        /// L'ouverture suit donc l'avancée du joueur, proportionnellement.
        /// </summary>
        private void TenirCompteDuCorps(bool mainSurLaPorte)
        {
            if (!mainSurLaPorte && !pousseeActive) return;
            if (!TrouverCorps(out Vector3 positionCorps, out float rayonCorps, out float piedsY)) return;

            // Le joueur doit être à hauteur de la porte (pas à un autre étage)
            float solPorte = charniere.position.y;
            if (piedsY < solPorte - 0.5f || piedsY > solPorte + 1f) return;

            Vector3 v = DansRepereFerme(positionCorps);
            float distance = new Vector2(v.x, v.z).magnitude;

            // Marge : avec la main, juste de quoi ne pas toucher ; sans main, on anticipe (sensibilité)
            float marge = rayonCorps + demiEpaisseur + (mainSurLaPorte ? 0.02f : distanceAnticipation);
            if (distance > largeurBattant + marge) return; // hors de portée du battant

            // Demi-angle "occupé" par le corps, vu depuis la charnière
            float demiAngleCorps = distance <= marge ? 90f : Mathf.Asin(marge / distance) * Mathf.Rad2Deg;

            // Position angulaire du joueur, exprimée près de l'angle actuel de la porte
            float ecart = Mathf.DeltaAngle(AngleActuel, AngleAutourDeLaCharniere(v));
            if (Mathf.Abs(ecart) > 90f) return; // le joueur est derrière la charnière (dans le mur) : rien à faire
            float angleJoueur = AngleActuel + ecart;

            if (ecart < 0f)
            {
                // Joueur du côté "angles plus petits" : la porte doit rester au-dessus de cette limite
                float limite = angleJoueur + demiAngleCorps;
                if (angleCible < limite)
                    angleCible = mainSurLaPorte
                        ? Mathf.Max(angleCible, Mathf.Min(limite, AngleActuel)) // la main ne rabat pas la porte dans le joueur
                        : Mathf.Min(limite, angleMax);                          // le corps pousse la porte
            }
            else
            {
                // Joueur du côté "angles plus grands" : la porte doit rester en dessous
                float limite = angleJoueur - demiAngleCorps;
                if (angleCible > limite)
                    angleCible = mainSurLaPorte
                        ? Mathf.Min(angleCible, Mathf.Max(limite, AngleActuel))
                        : Mathf.Max(limite, angleMin);
            }
        }

        /// <summary>Position (centre du corps), rayon et hauteur des pieds du joueur.</summary>
        private bool TrouverCorps(out Vector3 position, out float rayon, out float piedsY)
        {
            position = Vector3.zero;
            rayon = rayonCorpsParDefaut;
            piedsY = 0f;

            if (joueur == null)
            {
                joueur = FindFirstObjectByType<XROrigin>();
                if (joueur == null) return false;
                corpsJoueur = joueur.GetComponent<CharacterController>();
            }

            if (corpsJoueur != null && corpsJoueur.enabled)
            {
                // Le CharacterController suit la tête (il est recentré sous la caméra par le rig)
                position = corpsJoueur.transform.TransformPoint(corpsJoueur.center);
                rayon = corpsJoueur.radius * corpsJoueur.transform.lossyScale.x + corpsJoueur.skinWidth;
                piedsY = corpsJoueur.bounds.min.y;
                return true;
            }

            // Pas de CharacterController : on prend la tête (caméra), à la verticale du sol du rig
            if (joueur.Camera == null) return false;
            position = joueur.Camera.transform.position;
            piedsY = joueur.transform.position.y;
            return true;
        }

        // ───────────────────────────── Outils ─────────────────────────────

        /// <summary>Position dans le repère de la charnière quand la porte est fermée.</summary>
        private Vector3 DansRepereFerme(Vector3 positionMonde)
        {
            Transform parent = charniere.parent;
            Vector3 local = parent.InverseTransformPoint(positionMonde) - charniere.localPosition;
            return Quaternion.Inverse(rotationFermee) * local;
        }

        /// <summary>
        /// Angle (degrés) d'un point autour de l'axe de la charnière, avec la même convention que la porte :
        /// un point situé sur le battant ouvert à "a" degrés a un angle de "a".
        /// (Porte fermée, le battant part de la charnière vers -X.)
        /// </summary>
        private static float AngleAutourDeLaCharniere(Vector3 v)
        {
            return Mathf.Atan2(v.z, -v.x) * Mathf.Rad2Deg;
        }

        /// <summary>Verrouille (true) ou libère (false) la porte : poignées ET poussée.</summary>
        public void Verrouiller(bool verrouillee)
        {
            EstVerrouillee = verrouillee;
            if (poignees != null) poignees.enabled = !verrouillee;
            if (verrouillee) mainQuiTient = null;
        }

        /// <summary>Raccourci pratique à brancher sur un UnityEvent.</summary>
        public void Deverrouiller()
        {
            Verrouiller(false);
        }

        // Test sans casque : en Play, clic droit sur le composant
        [ContextMenu("Test : ouvrir la porte")]
        private void TestOuvrir()
        {
            if (Application.isPlaying) angleCible = angleMax;
            else Debug.LogWarning("Lance le mode Play pour tester la porte.");
        }

        [ContextMenu("Test : fermer la porte")]
        private void TestFermer()
        {
            if (Application.isPlaying) angleCible = 0f;
            else Debug.LogWarning("Lance le mode Play pour tester la porte.");
        }
    }
}
