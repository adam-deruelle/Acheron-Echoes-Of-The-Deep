using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Acheron.Enigmes.Labo
{
    /// <summary>
    /// La carte électronique cachée dans le coffre : attrapable à la main en VR
    /// (XRGrabInteractable), mais seulement une fois le coffre ouvert.
    ///
    /// Tant que c'est verrouillé : pas de gravité, pas d'interaction possible.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(XRGrabInteractable))]
    public class CarteElectronique : MonoBehaviour
    {
        [Header("Repère lumineux")]
        [Tooltip("Petite LED de la carte qui clignote doucement (optionnelle)")]
        [SerializeField] private Renderer led;

        [Tooltip("Couleur de la LED")]
        [SerializeField] private Color couleurLed = new Color(0.3f, 1f, 0.5f);

        [Tooltip("Vitesse de pulsation de la LED")]
        [SerializeField] private float vitessePulsation = 2f;

        [Header("Événement")]
        [Tooltip("Déclenché la première fois que le joueur prend la carte en main")]
        public UnityEvent OnCartePrise = new UnityEvent();

        /// <summary>Vrai une fois que le joueur a pris la carte au moins une fois.</summary>
        public bool AEtePrise { get; private set; }

        private XRGrabInteractable grab;
        private Rigidbody corps;
        private Material materiauLed;

        private static readonly int IdCouleurEmission = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            grab = GetComponent<XRGrabInteractable>();
            corps = GetComponent<Rigidbody>();

            if (led != null)
            {
                materiauLed = led.material;
                materiauLed.EnableKeyword("_EMISSION");
            }
        }

        private void OnEnable()
        {
            grab.selectEntered.AddListener(QuandPrise);
        }

        private void OnDisable()
        {
            grab.selectEntered.RemoveListener(QuandPrise);
        }

        private void Update()
        {
            if (materiauLed == null) return;

            // Pulsation lente : la carte "respire" dans le noir du coffre
            float pulsation = 0.4f + 0.6f * (0.5f + 0.5f * Mathf.Sin(Time.time * vitessePulsation));
            materiauLed.SetColor(IdCouleurEmission, couleurLed * pulsation * 3f);
        }

        /// <summary>Carte intouchable et figée (coffre fermé).</summary>
        public void Verrouiller()
        {
            if (grab != null) grab.enabled = false;
            if (corps != null)
            {
                corps.useGravity = false;
                corps.isKinematic = true;
            }
        }

        /// <summary>Carte attrapable (coffre ouvert).</summary>
        public void Deverrouiller()
        {
            if (grab != null) grab.enabled = true;
            if (corps != null)
            {
                corps.isKinematic = false;
                corps.useGravity = true;
            }
        }

        private void QuandPrise(SelectEnterEventArgs args)
        {
            if (AEtePrise) return;
            AEtePrise = true;
            OnCartePrise.Invoke();
        }
    }
}
