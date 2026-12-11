using System.Collections;
using UnityEngine;

namespace Acheron.Enigmes.Labo
{
    /// <summary>
    /// Deux yeux luisants au fond d'une bouche d'aération : la créature échappée de la cuve
    /// brisée observe le joueur. Ils clignent de temps en temps, disparaissent parfois
    /// plusieurs secondes (la chose a bougé), et un râle sourd sort du conduit.
    /// </summary>
    public class YeuxVentilation : MonoBehaviour
    {
        [Header("Yeux")]
        [Tooltip("Les deux yeux (matériau avec émission)")]
        [SerializeField] private Renderer[] yeux = new Renderer[0];

        [Tooltip("Couleur des yeux")]
        [SerializeField] private Color couleur = new Color(0.85f, 1f, 0.35f);

        [Tooltip("Intensité de la lueur")]
        [SerializeField] private float intensite = 4f;

        [Header("Comportement")]
        [Tooltip("Temps entre deux clignements, en secondes")]
        [SerializeField] private Vector2 intervalleClignement = new Vector2(2f, 6f);

        [Tooltip("Chance qu'après un clignement, les yeux disparaissent un moment (0 à 1)")]
        [Range(0f, 1f)]
        [SerializeField] private float chanceDisparition = 0.3f;

        [Tooltip("Durée d'une disparition, en secondes")]
        [SerializeField] private Vector2 dureeDisparition = new Vector2(4f, 12f);

        [Header("Son")]
        [Tooltip("Source du râle (spatialisée)")]
        [SerializeField] private AudioSource source;

        [Tooltip("Temps entre deux râles, en secondes")]
        [SerializeField] private Vector2 intervalleRale = new Vector2(12f, 30f);

        private Material[] materiaux;
        private static readonly int IdEmission = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            materiaux = new Material[yeux.Length];
            for (int i = 0; i < yeux.Length; i++)
            {
                if (yeux[i] == null) continue;
                materiaux[i] = yeux[i].material;
                materiaux[i].EnableKeyword("_EMISSION");
            }
            Ouvrir(1f);
        }

        private void OnEnable()
        {
            StartCoroutine(RoutineYeux());
            if (source != null) StartCoroutine(RoutineRale());
        }

        private IEnumerator RoutineYeux()
        {
            while (true)
            {
                yield return new WaitForSeconds(Random.Range(intervalleClignement.x, intervalleClignement.y));

                // Clignement : fermeture rapide puis réouverture
                Ouvrir(0f);
                yield return new WaitForSeconds(Random.Range(0.08f, 0.16f));

                if (Random.value < chanceDisparition)
                {
                    yield return new WaitForSeconds(Random.Range(dureeDisparition.x, dureeDisparition.y));
                    // Réapparition lente : les yeux s'allument depuis le noir
                    for (float t = 0f; t < 1f; t += Time.deltaTime / 1.2f)
                    {
                        Ouvrir(t);
                        yield return null;
                    }
                }

                Ouvrir(1f);
            }
        }

        private IEnumerator RoutineRale()
        {
            if (source.clip == null) source.clip = GenerateurSonLabo.Rugissement();
            source.playOnAwake = false;
            source.spatialBlend = 1f;

            while (true)
            {
                yield return new WaitForSeconds(Random.Range(intervalleRale.x, intervalleRale.y));
                source.pitch = Random.Range(0.6f, 0.8f);   // plus grave : la chose est grosse
                source.PlayOneShot(source.clip, 0.7f);
            }
        }

        private void Ouvrir(float niveau)
        {
            foreach (Material m in materiaux)
            {
                if (m == null) continue;
                m.SetColor(IdEmission, couleur * intensite * niveau);
                m.color = Color.Lerp(Color.black, couleur * 0.3f, niveau);
            }
        }
    }
}
