using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace Acheron.Commun
{
    /// <summary>
    /// Allume et éteint le passthrough du Meta Quest (la vraie pièce filmée par les caméras du casque).
    ///
    ///   - ActiverLocal() : passthrough allumé, mais le monde virtuel reste affiché. On ne voit la
    ///     vraie pièce que là où rien n'est dessiné, ou à travers un matériau qui écrit une
    ///     transparence nulle (ex. le hublot AR de la salle centrale).
    ///   - ActiverTotal() : passthrough allumé, fond de caméra transparent, plus de brouillard
    ///     ni de skybox. À utiliser quand on cache aussi le monde virtuel (fin du jeu).
    ///   - Desactiver()   : tout revient exactement comme avant l'activation.
    ///
    /// Rien n'est ajouté à la scène à l'avance : l'ARSession et l'ARCameraManager sont créés
    /// à la première activation, puis seulement désactivés. En dehors de ces moments, le jeu
    /// s'affiche comme sans ce script.
    ///
    /// Dans l'éditeur (pas de passthrough via Link), on SIMULE : le fond devient une couleur
    /// neutre opaque, pour voir la transition.
    ///
    /// Réglages de projet nécessaires (Android) : OpenXR > "Meta Quest: Session" et
    /// "Meta Quest: Camera (Passthrough)" activés, HDR désactivé dans l'asset URP utilisé sur Quest.
    /// </summary>
    public class GestionnairePassthrough : MonoBehaviour
    {
        public enum Mode
        {
            Desactive,
            Local,
            Total
        }

        [Tooltip("Caméra du joueur. Vide = Camera.main")]
        [SerializeField] private Camera cameraJoueur;

        [Tooltip("Dans l'éditeur, simuler le passthrough par une couleur de fond (le passthrough ne passe pas par Link)")]
        [SerializeField] private bool simulerDansEditeur = true;

        [Tooltip("Couleur de fond utilisée pour la simulation")]
        [SerializeField] private Color couleurSimulation = new Color(0.42f, 0.45f, 0.47f, 1f);

        /// <summary>Le gestionnaire de la scène (créé au besoin par Obtenir()).</summary>
        public static GestionnairePassthrough Instance { get; private set; }

        /// <summary>Mode en cours.</summary>
        public Mode ModeActuel { get; private set; } = Mode.Desactive;

        /// <summary>Vrai si le passthrough est simulé (éditeur, ou pas de casque actif).</summary>
        public bool EstSimule { get; private set; }

        // Ce qu'on remet en place à la désactivation
        private bool sauvegardeFaite;
        private Camera cameraModifiee;
        private CameraClearFlags clearFlagsAvant;
        private Color fondAvant;
        private bool brouillardAvant;
        private Material skyboxAvant;

        private ARSession session;
        private ARCameraManager gestionnaireCamera;

        /// <summary>Renvoie le gestionnaire de la scène, en le créant s'il n'existe pas.</summary>
        public static GestionnairePassthrough Obtenir()
        {
            if (Instance != null) return Instance;

            GestionnairePassthrough existant = FindFirstObjectByType<GestionnairePassthrough>();
            if (existant != null) return existant;

            return new GameObject("GestionnairePassthrough").AddComponent<GestionnairePassthrough>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[Passthrough] Un deuxième gestionnaire a été trouvé : il est ignoré.", this);
                enabled = false;
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            Desactiver();
            Instance = null;
        }

        /// <summary>Passthrough allumé, monde virtuel toujours affiché (hublot AR).</summary>
        public void ActiverLocal()
        {
            Activer(Mode.Local);
        }

        /// <summary>Passthrough allumé, fond transparent, ni brouillard ni skybox (fin du jeu).</summary>
        public void ActiverTotal()
        {
            Activer(Mode.Total);
        }

        /// <summary>Éteint le passthrough et remet la caméra, le brouillard et la skybox comme avant.</summary>
        public void Desactiver()
        {
            if (gestionnaireCamera != null) gestionnaireCamera.enabled = false;
            if (session != null) session.enabled = false;

            if (sauvegardeFaite)
            {
                if (cameraModifiee != null)
                {
                    cameraModifiee.clearFlags = clearFlagsAvant;
                    cameraModifiee.backgroundColor = fondAvant;
                }
                RenderSettings.fog = brouillardAvant;
                RenderSettings.skybox = skyboxAvant;
                sauvegardeFaite = false;
            }

            ModeActuel = Mode.Desactive;
        }

        private void Activer(Mode mode)
        {
            Camera cam = cameraJoueur != null ? cameraJoueur : Camera.main;
            if (cam == null)
            {
                Debug.LogWarning("[Passthrough] Aucune caméra trouvée : activation impossible.", this);
                return;
            }

            // On mémorise l'état d'origine une seule fois (passer de Local à Total ne l'écrase pas)
            if (!sauvegardeFaite)
            {
                cameraModifiee = cam;
                clearFlagsAvant = cam.clearFlags;
                fondAvant = cam.backgroundColor;
                brouillardAvant = RenderSettings.fog;
                skyboxAvant = RenderSettings.skybox;
                sauvegardeFaite = true;
            }

            EstSimule = (Application.isEditor && simulerDansEditeur) || !UnityEngine.XR.XRSettings.isDeviceActive;
            if (!EstSimule) DemarrerAR(cam);

            // Fond transparent : c'est là que le casque affiche la vraie pièce
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = EstSimule ? couleurSimulation : new Color(0f, 0f, 0f, 0f);

            if (mode == Mode.Total)
            {
                RenderSettings.fog = false;
                RenderSettings.skybox = null;
            }

            ModeActuel = mode;
            Debug.Log("[Passthrough] Mode " + mode + (EstSimule ? " (simulé)" : "") + ".", this);
        }

        /// <summary>Crée (une seule fois) puis active l'ARSession et l'ARCameraManager.</summary>
        private void DemarrerAR(Camera cam)
        {
            if (session == null)
            {
                var objetSession = new GameObject("AR Session (passthrough)");
                objetSession.transform.SetParent(transform, false);
                session = objetSession.AddComponent<ARSession>();
            }
            session.enabled = true;

            if (gestionnaireCamera == null || gestionnaireCamera.gameObject != cam.gameObject)
            {
                gestionnaireCamera = cam.GetComponent<ARCameraManager>();
                if (gestionnaireCamera == null) gestionnaireCamera = cam.gameObject.AddComponent<ARCameraManager>();
            }
            gestionnaireCamera.enabled = true;
        }
    }
}
