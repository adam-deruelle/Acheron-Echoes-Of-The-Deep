using System.Collections;
using Acheron.Commun;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Acheron.SalleFinale
{
    /// <summary>
    /// Fin du jeu, une fois en réalité augmentée :
    ///   1. un message flottant ("Vous avez rejoint la surface") devant le joueur ;
    ///   2. les crédits (dont le crédit OBLIGATOIRE du modèle "Elevator", licence CC-BY 4.0) ;
    ///   3. un bouton "Rejouer" à portée de main (poke ou rayon) : coupe le passthrough et
    ///      recharge la scène depuis le début. Dans l'éditeur : touche R.
    /// Le groupe se place devant le joueur au moment où il apparaît.
    /// </summary>
    public class CreditsFin : MonoBehaviour
    {
        [SerializeField] private TMP_Text message;
        [SerializeField] private float dureeMessage = 4f;
        [SerializeField] private GameObject panneauCredits;
        [SerializeField] private TMP_Text texteCredits;
        [SerializeField] private GameObject groupeBouton;
        [SerializeField] private TouchePoke boutonRejouer;

        [TextArea(12, 40)]
        [SerializeField] private string credits =
            "<size=150%><b>ACHERON</b></size>\n<i>Echoes of the deep</i>\n\n" +
            "Un escape game VR de l'équipe Acheron\nAdam · Baptiste · Ewen · Lucas\n\n" +
            "<b>Modèles 3D</b>\n" +
            "« Elevator » par sam_designs (Sketchfab), licence CC-BY 4.0\n" +
            "« Modular Pipes » par DJMaesen (Sketchfab), licence CC-BY 4.0\n" +
            "« NeonStick » par Akabuki (Sketchfab), licence CC-BY 4.0\n" +
            "« Ventilation grille » par nls (Sketchfab), licence CC-BY 4.0\n\n" +
            "<b>Police</b>\nDSEG7 par keshikan, SIL Open Font License\n\n" +
            "Merci d'avoir joué !";

        private bool affiche;

        private void Awake()
        {
            if (texteCredits != null) texteCredits.text = credits;
            if (message != null) message.gameObject.SetActive(false);
            if (panneauCredits != null) panneauCredits.SetActive(false);
            if (groupeBouton != null) groupeBouton.SetActive(false);
        }

        private void OnEnable()
        {
            if (boutonRejouer != null) boutonRejouer.OnAppui.AddListener(QuandRejouer);
        }

        private void OnDisable()
        {
            if (boutonRejouer != null) boutonRejouer.OnAppui.RemoveListener(QuandRejouer);
        }

        private void Update()
        {
            if (affiche && Application.isEditor && Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame) Rejouer();
        }

        /// <summary>Affiche le message puis les crédits, devant le joueur.</summary>
        [ContextMenu("Test : afficher")]
        public void Afficher()
        {
            if (affiche || !Application.isPlaying) return;
            affiche = true;
            StartCoroutine(Sequence());
        }

        private IEnumerator Sequence()
        {
            PlacerDevantJoueur();

            if (message != null)
            {
                message.gameObject.SetActive(true);
                yield return Fondu(message, 0f, 1f, 0.8f);
                yield return new WaitForSeconds(dureeMessage);
                yield return Fondu(message, 1f, 0f, 0.8f);
                message.gameObject.SetActive(false);
            }

            if (panneauCredits != null) panneauCredits.SetActive(true);
            if (texteCredits != null) yield return Fondu(texteCredits, 0f, 1f, 1f);
            if (groupeBouton != null) groupeBouton.SetActive(true);
        }

        private static IEnumerator Fondu(TMP_Text texte, float de, float a, float d)
        {
            for (float t = 0f; t < d; t += Time.deltaTime)
            {
                texte.alpha = Mathf.Lerp(de, a, t / d);
                yield return null;
            }
            texte.alpha = a;
        }

        /// <summary>Place le groupe à hauteur des yeux, tourné dans la direction du regard (à l'horizontale).</summary>
        private void PlacerDevantJoueur()
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            Vector3 regard = cam.transform.forward;
            regard.y = 0f;
            if (regard.sqrMagnitude < 0.01f) regard = Vector3.forward;
            transform.SetPositionAndRotation(cam.transform.position, Quaternion.LookRotation(regard.normalized, Vector3.up));
        }

        private void QuandRejouer(string _) => Rejouer();

        /// <summary>Coupe le passthrough et recharge la scène depuis le début.</summary>
        public void Rejouer()
        {
            if (GestionnairePassthrough.Instance != null) GestionnairePassthrough.Instance.Desactiver();
            Debug.Log("[Salle finale] Rejouer : rechargement de la scène.", this);
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
    }
}
