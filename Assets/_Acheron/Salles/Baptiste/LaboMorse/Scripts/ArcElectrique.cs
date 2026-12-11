using System.Collections;
using UnityEngine;

namespace Acheron.Enigmes.Labo
{
    /// <summary>
    /// Petit arc électrique entre deux points (câble arraché, boîtier ouvert...).
    /// Le trait est dessiné par un LineRenderer dont les points sont tremblotés
    /// à chaque image pendant la décharge, avec un flash de lumière et un claquement.
    ///
    /// Le LineRenderer doit utiliser un matériau "Unlit" avec une couleur vive
    /// (le générateur s'en occupe).
    /// </summary>
    [RequireComponent(typeof(LineRenderer))]
    public class ArcElectrique : MonoBehaviour
    {
        [Header("Trajet")]
        [Tooltip("Point de départ de l'arc (si vide : cet objet)")]
        [SerializeField] private Transform depart;

        [Tooltip("Point d'arrivée de l'arc")]
        [SerializeField] private Transform arrivee;

        [Tooltip("Nombre de segments du zigzag")]
        [Range(3, 40)]
        [SerializeField] private int segments = 12;

        [Tooltip("Amplitude du zigzag, en mètres")]
        [SerializeField] private float desordre = 0.06f;

        [Header("Rythme")]
        [Tooltip("Temps entre deux décharges, en secondes")]
        [SerializeField] private Vector2 pauseEntreDecharges = new Vector2(1.5f, 7f);

        [Tooltip("Durée d'une décharge, en secondes")]
        [SerializeField] private Vector2 dureeDecharge = new Vector2(0.08f, 0.35f);

        [Header("Lumière et son")]
        [Tooltip("Flash lumineux pendant la décharge (optionnel)")]
        [SerializeField] private Light flash;

        [Tooltip("Intensité du flash")]
        [SerializeField] private float intensiteFlash = 4f;

        [Tooltip("Source du claquement. Laisser vide : son généré par code")]
        [SerializeField] private AudioSource source;

        private LineRenderer trait;

        private void Awake()
        {
            trait = GetComponent<LineRenderer>();
            trait.positionCount = segments;
            trait.enabled = false;

            if (flash != null) flash.enabled = false;

            if (source != null)
            {
                source.playOnAwake = false;
                source.spatialBlend = 1f;
                if (source.clip == null) source.clip = GenerateurSonLabo.ArcElectrique();
            }
        }

        private void OnEnable()
        {
            StartCoroutine(RoutineDecharges());
        }

        private IEnumerator RoutineDecharges()
        {
            yield return new WaitForSeconds(Random.Range(0f, 4f));

            while (true)
            {
                yield return new WaitForSeconds(Random.Range(pauseEntreDecharges.x, pauseEntreDecharges.y));
                yield return RoutineUneDecharge(Random.Range(dureeDecharge.x, dureeDecharge.y));
            }
        }

        private IEnumerator RoutineUneDecharge(float duree)
        {
            trait.enabled = true;
            if (flash != null) flash.enabled = true;
            if (source != null && source.clip != null) source.PlayOneShot(source.clip, Random.Range(0.5f, 1f));

            float fin = Time.time + duree;
            while (Time.time < fin)
            {
                DessinerZigzag();
                if (flash != null) flash.intensity = intensiteFlash * Random.Range(0.4f, 1.3f);
                yield return null;
            }

            trait.enabled = false;
            if (flash != null) flash.enabled = false;
        }

        /// <summary>Recalcule les points du trait avec un décalage aléatoire perpendiculaire.</summary>
        private void DessinerZigzag()
        {
            Vector3 a = depart != null ? depart.position : transform.position;
            Vector3 b = arrivee != null ? arrivee.position : transform.position + transform.forward * 0.5f;

            for (int i = 0; i < segments; i++)
            {
                float k = (float)i / (segments - 1);
                Vector3 point = Vector3.Lerp(a, b, k);

                // Les extrémités restent accrochées, le milieu tremble
                float force = Mathf.Sin(k * Mathf.PI) * desordre;
                point += Random.insideUnitSphere * force;

                trait.SetPosition(i, point);
            }
        }

        [ContextMenu("Test : une décharge")]
        private void TestDecharge()
        {
            if (Application.isPlaying) StartCoroutine(RoutineUneDecharge(0.3f));
            else Debug.LogWarning("Lance le mode Play pour tester l'arc.");
        }
    }
}
