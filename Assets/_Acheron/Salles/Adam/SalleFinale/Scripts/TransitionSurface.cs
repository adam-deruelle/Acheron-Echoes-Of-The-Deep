using System.Collections;
using System.Collections.Generic;
using Acheron.Commun;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.Events;

namespace Acheron.SalleFinale
{
    /// <summary>
    /// Passage à la réalité augmentée à l'arrivée de l'ascenseur (environ 3 s, réglable) :
    ///   1. passthrough total (GestionnairePassthrough.ActiverTotal) : fond transparent, ni brouillard ni skybox ;
    ///   2. le monde virtuel (salles, décor, fond marin) disparaît en vague, du plus loin au plus proche,
    ///      et les sons d'ambiance s'éteignent en fondu ;
    ///   3. la cabine s'efface en dernier, par un vrai fondu de transparence (ses matériaux ont une
    ///      copie transparente "_Fondu", préparée dans l'éditeur pour être incluse dans le build) ;
    ///   4. les crédits s'affichent.
    /// Les colliders restent en place : le joueur garde un sol sous les pieds.
    /// Rien n'est rétabli ici : "Rejouer" recharge la scène.
    /// </summary>
    public class TransitionSurface : MonoBehaviour
    {
        [Tooltip("Durée totale de la transition (s)")]
        [SerializeField] private float duree = 3f;

        [Tooltip("Part de la durée consacrée au monde (le reste : fondu de la cabine)")]
        [Range(0.2f, 0.9f)] [SerializeField] private float partMonde = 0.65f;

        [Tooltip("Tout ce qui s'efface en dernier (cabine, boutons, afficheur)")]
        [SerializeField] private Transform cabine;

        [Tooltip("Objets jamais cachés (message de fin, crédits)")]
        [SerializeField] private Transform[] aGarder = new Transform[0];

        [Tooltip("Matériaux opaques de la cabine...")]
        [SerializeField] private Material[] materiauxOpaques = new Material[0];

        [Tooltip("... et leur copie transparente, dans le même ordre")]
        [SerializeField] private Material[] materiauxFondu = new Material[0];

        [SerializeField] private CreditsFin credits;

        public UnityEvent OnTerminee = new UnityEvent();

        private bool lancee;
        private static readonly int IdCouleur = Shader.PropertyToID("_BaseColor");

        [ContextMenu("Test : lancer la transition")]
        public void Lancer()
        {
            if (lancee || !Application.isPlaying) return;
            lancee = true;
            StartCoroutine(Transition());
        }

        private IEnumerator Transition()
        {
            GestionnairePassthrough.Obtenir().ActiverTotal();

            // --- Ce qui doit disparaître : tout sauf la cabine, le joueur et la fin ---
            XROrigin joueur = FindFirstObjectByType<XROrigin>();
            Vector3 centre = cabine != null ? cabine.position : transform.position;

            var monde = new List<Renderer>();
            foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || EstProtege(r.transform, joueur)) continue;
                monde.Add(r);
            }
            monde.Sort((a, b) => (b.bounds.center - centre).sqrMagnitude.CompareTo((a.bounds.center - centre).sqrMagnitude));

            var sons = new List<AudioSource>();
            var volumes = new List<float>();
            foreach (AudioSource s in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
            {
                if (!s.enabled || EstProtege(s.transform, joueur)) continue;
                sons.Add(s);
                volumes.Add(s.volume);
            }

            // --- 1. Le monde disparaît en vague ---
            float dureeMonde = duree * partMonde;
            int caches = 0;
            for (float t = 0f; t < dureeMonde; t += Time.deltaTime)
            {
                float k = t / dureeMonde;
                int objectif = Mathf.FloorToInt(monde.Count * k);
                for (; caches < objectif; caches++) if (monde[caches] != null) monde[caches].enabled = false;
                for (int i = 0; i < sons.Count; i++) if (sons[i] != null) sons[i].volume = volumes[i] * (1f - k);
                yield return null;
            }
            for (; caches < monde.Count; caches++) if (monde[caches] != null) monde[caches].enabled = false;
            foreach (AudioSource s in sons) if (s != null) s.Stop();

            // --- 2. La cabine s'efface ---
            if (cabine != null) yield return FonduCabine(Mathf.Max(0.5f, duree - dureeMonde));

            Debug.Log("[Salle finale] Transition terminée : réalité augmentée.", this);
            if (credits != null) credits.Afficher();
            OnTerminee.Invoke();
        }

        private IEnumerator FonduCabine(float dureeFondu)
        {
            var materiaux = new List<Material>();
            Renderer[] rendus = cabine.GetComponentsInChildren<Renderer>();
            foreach (Renderer r in rendus)
            {
                if (r is ParticleSystemRenderer || r.GetComponent<TMP_Text>() != null) continue;
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    int index = System.Array.IndexOf(materiauxOpaques, mats[i]);
                    if (index < 0 || index >= materiauxFondu.Length || materiauxFondu[index] == null) continue;
                    mats[i] = new Material(materiauxFondu[index]);
                    materiaux.Add(mats[i]);
                }
                r.sharedMaterials = mats;
            }
            TMP_Text[] textes = cabine.GetComponentsInChildren<TMP_Text>();
            Light[] lumieres = cabine.GetComponentsInChildren<Light>();
            var intensites = new float[lumieres.Length];
            for (int i = 0; i < lumieres.Length; i++) intensites[i] = lumieres[i].intensity;
            var alphas = new float[materiaux.Count];
            for (int i = 0; i < materiaux.Count; i++) alphas[i] = materiaux[i].GetColor(IdCouleur).a;

            for (float t = 0f; t < dureeFondu; t += Time.deltaTime)
            {
                float a = 1f - Mathf.SmoothStep(0f, 1f, t / dureeFondu);
                for (int i = 0; i < materiaux.Count; i++)
                {
                    Color c = materiaux[i].GetColor(IdCouleur);
                    c.a = alphas[i] * a;
                    materiaux[i].SetColor(IdCouleur, c);
                }
                foreach (TMP_Text texte in textes) texte.alpha = a;
                for (int i = 0; i < lumieres.Length; i++) lumieres[i].intensity = intensites[i] * a;
                yield return null;
            }

            foreach (Renderer r in rendus) r.enabled = false;
            foreach (Light l in lumieres) l.enabled = false;
        }

        /// <summary>Vrai pour ce qui ne doit pas disparaître avec le monde.</summary>
        private bool EstProtege(Transform t, XROrigin joueur)
        {
            if (cabine != null && t.IsChildOf(cabine)) return true;
            if (joueur != null && t.IsChildOf(joueur.transform)) return true;
            if (credits != null && t.IsChildOf(credits.transform)) return true;
            foreach (Transform g in aGarder) if (g != null && t.IsChildOf(g)) return true;
            return false;
        }
    }
}
