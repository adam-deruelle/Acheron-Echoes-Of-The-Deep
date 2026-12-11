using UnityEngine;

namespace Acheron.Enigmes.Labo
{
    /// <summary>
    /// Sons de l'arme générés par calcul (aucun fichier audio) : détonation, douille qui tinte,
    /// culasse, chargeur, clic à vide, impact. Chaque son est créé une seule fois puis réutilisé.
    /// </summary>
    public static class SonsArme
    {
        private const int Frequence = 44100;
        private static AudioClip tir, douille, culasseArriere, culasseAvant, insertion, ejection, clicVide, impact;

        /// <summary>Détonation : claquement sec, corps grave, puis queue de réverbération dans la pièce.</summary>
        public static AudioClip Tir()
        {
            if (tir != null) return tir;
            System.Random r = new System.Random(9);
            float[] d = new float[(int)(Frequence * 1.1f)];
            float bp = 0f, queue = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Frequence;
                float n = (float)(r.NextDouble() * 2.0 - 1.0);
                bp += (n - bp) * 0.25f;          // bruit filtré (corps)
                queue += (n - queue) * 0.04f;    // bruit très filtré (réverbération)
                float claquement = n * Mathf.Exp(-t / 0.004f);
                float corps = bp * 1.6f * Mathf.Exp(-t / 0.055f);
                float f = Mathf.Lerp(95f, 48f, Mathf.Clamp01(t / 0.12f));
                float sourd = Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-t / 0.085f);
                float reverb = queue * 2.2f * Mathf.Exp(-t / 0.32f) * Mathf.Clamp01(t / 0.02f);
                d[i] = Tanh(claquement * 1.2f + corps + sourd * 0.9f + reverb * 0.6f);
            }
            return tir = Creer("Arme_Tir", d, 0.95f);
        }

        /// <summary>Douille en laiton qui rebondit au sol : tintement métallique aigu.</summary>
        public static AudioClip Douille()
        {
            if (douille != null) return douille;
            float[] freq = { 3150f, 5230f, 7480f, 9870f, 4410f };
            float[] dec = { 0.11f, 0.08f, 0.06f, 0.045f, 0.09f };
            float[] d = new float[(int)(Frequence * 0.3f)];
            System.Random r = new System.Random(4);
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Frequence;
                float s = 0f;
                for (int k = 0; k < freq.Length; k++) s += Mathf.Sin(2f * Mathf.PI * freq[k] * t) * Mathf.Exp(-t / dec[k]) / (k + 1);
                s += (float)(r.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t / 0.002f) * 0.6f;
                d[i] = s;
            }
            return douille = Creer("Arme_Douille", d, 0.7f);
        }

        public static AudioClip CulasseArriere()
        {
            if (culasseArriere != null) return culasseArriere;
            float[] d = new float[(int)(Frequence * 0.18f)];
            System.Random r = new System.Random(5);
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Frequence;
                float n = (float)(r.NextDouble() * 2.0 - 1.0);
                float glisse = n * 0.18f * Mathf.Clamp01(t / 0.01f) * Mathf.Exp(-t / 0.05f);
                float clic1 = n * Mathf.Exp(-t / 0.003f);
                float t2 = t - 0.055f;
                float clic2 = t2 > 0f ? (n * 0.9f + Mathf.Sin(2f * Mathf.PI * 1450f * t2) * 0.6f) * Mathf.Exp(-t2 / 0.012f) : 0f;
                d[i] = clic1 + glisse + clic2;
            }
            return culasseArriere = Creer("Arme_Culasse_Arriere", d, 0.8f);
        }

        public static AudioClip CulasseAvant()
        {
            if (culasseAvant != null) return culasseAvant;
            float[] d = new float[(int)(Frequence * 0.16f)];
            System.Random r = new System.Random(6);
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Frequence;
                float n = (float)(r.NextDouble() * 2.0 - 1.0);
                d[i] = n * Mathf.Exp(-t / 0.006f)
                     + (Mathf.Sin(2f * Mathf.PI * 920f * t) * 0.7f + Mathf.Sin(2f * Mathf.PI * 2310f * t) * 0.4f) * Mathf.Exp(-t / 0.028f);
            }
            return culasseAvant = Creer("Arme_Culasse_Avant", d, 0.9f);
        }

        public static AudioClip InsertionChargeur()
        {
            if (insertion != null) return insertion;
            float[] d = new float[(int)(Frequence * 0.14f)];
            System.Random r = new System.Random(7);
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Frequence;
                float n = (float)(r.NextDouble() * 2.0 - 1.0);
                float frottement = n * 0.25f * Mathf.Exp(-t / 0.02f);
                float t2 = t - 0.035f;
                float verrou = t2 > 0f ? (n + Mathf.Sin(2f * Mathf.PI * 1800f * t2) * 0.8f) * Mathf.Exp(-t2 / 0.008f) : 0f;
                d[i] = frottement + verrou;
            }
            return insertion = Creer("Arme_Chargeur_Insertion", d, 0.85f);
        }

        public static AudioClip EjectionChargeur()
        {
            if (ejection != null) return ejection;
            float[] d = new float[(int)(Frequence * 0.2f)];
            System.Random r = new System.Random(8);
            float lp = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Frequence;
                float n = (float)(r.NextDouble() * 2.0 - 1.0);
                lp += (n - lp) * 0.3f;
                d[i] = (n + Mathf.Sin(2f * Mathf.PI * 1300f * t) * 0.5f) * Mathf.Exp(-t / 0.005f)
                     + lp * 0.5f * Mathf.Clamp01(t / 0.01f) * Mathf.Exp(-t / 0.06f);
            }
            return ejection = Creer("Arme_Chargeur_Ejection", d, 0.75f);
        }

        public static AudioClip ClicVide()
        {
            if (clicVide != null) return clicVide;
            float[] d = new float[(int)(Frequence * 0.06f)];
            System.Random r = new System.Random(10);
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Frequence;
                d[i] = ((float)(r.NextDouble() * 2.0 - 1.0) * 0.6f + Mathf.Sin(2f * Mathf.PI * 2600f * t)) * Mathf.Exp(-t / 0.004f);
            }
            return clicVide = Creer("Arme_Clic_Vide", d, 0.6f);
        }

        /// <summary>Balle qui frappe une surface : craquement court et choc sourd.</summary>
        public static AudioClip Impact()
        {
            if (impact != null) return impact;
            float[] d = new float[(int)(Frequence * 0.3f)];
            System.Random r = new System.Random(11);
            float lp = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Frequence;
                float n = (float)(r.NextDouble() * 2.0 - 1.0);
                lp += (n - lp) * 0.35f;
                d[i] = n * Mathf.Exp(-t / 0.003f) + lp * 1.2f * Mathf.Exp(-t / 0.03f)
                     + Mathf.Sin(2f * Mathf.PI * 170f * t) * 0.6f * Mathf.Exp(-t / 0.05f);
            }
            return impact = Creer("Arme_Impact", d, 0.8f);
        }

        /// <summary>Joue un son 3D à une position (objet temporaire, pitch légèrement varié).</summary>
        public static void JouerA(AudioClip clip, Vector3 position, float volume, float variationPitch = 0.06f)
        {
            if (clip == null) return;
            GameObject go = new GameObject("Son_" + clip.name);
            go.transform.position = position;
            AudioSource s = go.AddComponent<AudioSource>();
            s.clip = clip;
            s.volume = volume;
            s.pitch = 1f + Random.Range(-variationPitch, variationPitch);
            s.spatialBlend = 1f;
            s.minDistance = 0.6f;
            s.maxDistance = 25f;
            s.rolloffMode = AudioRolloffMode.Logarithmic;
            s.dopplerLevel = 0f;
            s.Play();
            Object.Destroy(go, clip.length / Mathf.Max(0.5f, s.pitch) + 0.1f);
        }

        private static float Tanh(float x)
        {
            float e = Mathf.Exp(2f * x);
            return (e - 1f) / (e + 1f);
        }

        private static AudioClip Creer(string nom, float[] d, float volume)
        {
            float max = 0f;
            foreach (float v in d) max = Mathf.Max(max, Mathf.Abs(v));
            if (max > 0f) for (int i = 0; i < d.Length; i++) d[i] *= volume / max;
            // petit fondu de sortie pour éviter tout clic
            int fondu = Mathf.Min(256, d.Length / 4);
            for (int i = 0; i < fondu; i++) d[d.Length - 1 - i] *= (float)i / fondu;

            AudioClip clip = AudioClip.Create(nom, d.Length, 1, Frequence, false);
            clip.SetData(d, 0);
            return clip;
        }
    }
}
