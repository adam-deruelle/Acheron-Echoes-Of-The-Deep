using UnityEngine;

namespace Acheron.SalleFinale
{
    /// <summary>
    /// Sons de la salle finale fabriqués par code (même principe que GenerateurSon de la salle piano) :
    /// aucun fichier audio, donc aucune licence à gérer. Chaque clip n'est calculé qu'une fois.
    /// Les sons en boucle (moteur, câbles) n'utilisent que des fréquences qui font un nombre
    /// entier de cycles sur la durée du clip : la boucle ne "claque" pas.
    /// </summary>
    public static class GenerateurSonFinale
    {
        private const int Frequence = 44100;

        private static AudioClip bip, buzzer, codeBon, ouverture, insertion, moteur, cables, sonnerie;

        /// <summary>Bip court d'une touche.</summary>
        public static AudioClip Bip()
        {
            if (bip != null) return bip;
            const float duree = 0.08f;
            float[] d = Tableau(duree);
            for (int i = 0; i < d.Length; i++)
            {
                float t = T(i);
                d[i] = Mathf.Sin(2f * Mathf.PI * 1250f * t) * Enveloppe(t, duree, 0.003f, 0.03f);
            }
            return bip = Creer("Final_Bip", d, 0.5f);
        }

        /// <summary>Buzzer de code faux / objet refusé.</summary>
        public static AudioClip Buzzer()
        {
            if (buzzer != null) return buzzer;
            const float duree = 0.7f;
            float[] d = Tableau(duree);
            for (int i = 0; i < d.Length; i++)
            {
                float t = T(i);
                float a = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 98f * t));
                float b = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 104f * t));
                d[i] = (a + b) * 0.5f * Enveloppe(t, duree, 0.01f, 0.1f);
            }
            return buzzer = Creer("Final_Buzzer", d, 0.45f);
        }

        /// <summary>Deux notes montantes : code bon / carte acceptée.</summary>
        public static AudioClip CodeBon()
        {
            if (codeBon != null) return codeBon;
            const float duree = 0.55f;
            float[] d = Tableau(duree);
            for (int i = 0; i < d.Length; i++)
            {
                float t = T(i);
                float f = t < 0.18f ? 784f : 1175f;
                float tNote = t < 0.18f ? t : t - 0.18f;
                d[i] = (Mathf.Sin(2f * Mathf.PI * f * t) + 0.3f * Mathf.Sin(4f * Mathf.PI * f * t)) * Mathf.Exp(-tNote * 7f) * Enveloppe(t, duree, 0.004f, 0.05f);
            }
            return codeBon = Creer("Final_CodeBon", d, 0.6f);
        }

        /// <summary>Souffle pneumatique d'une porte qui coulisse.</summary>
        public static AudioClip Ouverture()
        {
            if (ouverture != null) return ouverture;
            const float duree = 1.4f;
            float[] d = Tableau(duree);
            var alea = new System.Random(7);
            float filtre = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = T(i);
                float bruit = (float)alea.NextDouble() * 2f - 1f;
                filtre = Mathf.Lerp(filtre, bruit, 0.18f);                        // bruit adouci (souffle)
                float choc = Mathf.Sin(2f * Mathf.PI * 55f * t) * Mathf.Exp(-t * 18f); // "clac" grave au départ
                d[i] = (filtre * 0.8f + choc) * Enveloppe(t, duree, 0.01f, 0.6f);
            }
            return ouverture = Creer("Final_Ouverture", d, 0.5f);
        }

        /// <summary>Clic de la carte qui se cale + petit gazouillis électronique.</summary>
        public static AudioClip Insertion()
        {
            if (insertion != null) return insertion;
            const float duree = 0.45f;
            float[] d = Tableau(duree);
            var alea = new System.Random(3);
            for (int i = 0; i < d.Length; i++)
            {
                float t = T(i);
                float clic = t < 0.015f ? ((float)alea.NextDouble() * 2f - 1f) * (1f - t / 0.015f) : 0f;
                float f = Mathf.Lerp(900f, 2200f, Mathf.Clamp01((t - 0.12f) / 0.25f));
                float chant = t > 0.12f ? Mathf.Sin(2f * Mathf.PI * f * t) * 0.35f : 0f;
                d[i] = (clic + chant) * Enveloppe(t, duree, 0.001f, 0.08f);
            }
            return insertion = Creer("Final_Insertion", d, 0.6f);
        }

        /// <summary>Ronronnement du moteur d'ascenseur (boucle de 4 s).</summary>
        public static AudioClip Moteur()
        {
            if (moteur != null) return moteur;
            const float duree = 4f;
            float[] d = Tableau(duree);
            var alea = new System.Random(11);
            // "Bruit" de fond fait de sinus à nombre entier de cycles : il boucle parfaitement
            const int nbBruit = 24;
            var fBruit = new float[nbBruit];
            var phase = new float[nbBruit];
            for (int k = 0; k < nbBruit; k++)
            {
                fBruit[k] = Mathf.Round((70f + (float)alea.NextDouble() * 330f) * duree) / duree;
                phase[k] = (float)alea.NextDouble() * 6.28f;
            }
            for (int i = 0; i < d.Length; i++)
            {
                float t = T(i);
                float ondulation = 1f + 0.08f * Mathf.Sin(2f * Mathf.PI * 0.5f * t);   // 2 cycles en 4 s
                float s = Mathf.Sin(2f * Mathf.PI * 48f * t) + 0.55f * Mathf.Sin(2f * Mathf.PI * 96f * t) + 0.25f * Mathf.Sin(2f * Mathf.PI * 144f * t);
                float b = 0f;
                for (int k = 0; k < nbBruit; k++) b += Mathf.Sin(2f * Mathf.PI * fBruit[k] * t + phase[k]);
                d[i] = (s * ondulation + b * 0.06f);
            }
            return moteur = Creer("Final_Moteur", d, 0.55f);
        }

        /// <summary>Câbles et poulies : grincements et petits chocs réguliers (boucle de 4 s).</summary>
        public static AudioClip Cables()
        {
            if (cables != null) return cables;
            const float duree = 4f;
            float[] d = Tableau(duree);
            var alea = new System.Random(5);
            float[] chocs = { 0.35f, 1.3f, 2.05f, 3.2f };
            for (int i = 0; i < d.Length; i++)
            {
                float t = T(i);
                // Grincement : fréquence qui oscille (cycles entiers sur 4 s)
                float f = 610f + 40f * Mathf.Sin(2f * Mathf.PI * 0.75f * t);
                float grince = Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(2f * Mathf.PI * 0.5f * t)), 6f) * 0.25f;
                float choc = 0f;
                foreach (float c in chocs)
                {
                    float dt = t - c;
                    if (dt > 0f && dt < 0.12f) choc += ((float)alea.NextDouble() * 2f - 1f) * Mathf.Exp(-dt * 45f);
                }
                d[i] = grince + choc * 0.7f;
            }
            return cables = Creer("Final_Cables", d, 0.4f);
        }

        /// <summary>Sonnerie d'arrivée "ding-dong".</summary>
        public static AudioClip Sonnerie()
        {
            if (sonnerie != null) return sonnerie;
            const float duree = 2.4f;
            float[] d = Tableau(duree);
            for (int i = 0; i < d.Length; i++)
            {
                float t = T(i);
                float s = Cloche(t, 1318.5f) + (t > 0.55f ? Cloche(t - 0.55f, 1046.5f) : 0f);
                d[i] = s * Enveloppe(t, duree, 0.002f, 0.3f);
            }
            return sonnerie = Creer("Final_Sonnerie", d, 0.6f);
        }

        // --------------------------------------------------------------------

        private static float Cloche(float t, float f)
        {
            return (Mathf.Sin(2f * Mathf.PI * f * t) + 0.4f * Mathf.Sin(2f * Mathf.PI * f * 2.76f * t) * Mathf.Exp(-t * 6f)) * Mathf.Exp(-t * 2.2f);
        }

        private static float[] Tableau(float duree) => new float[Mathf.RoundToInt(duree * Frequence)];

        private static float T(int i) => (float)i / Frequence;

        /// <summary>Montée en "attaque" secondes, descente sur les "relache" dernières secondes.</summary>
        private static float Enveloppe(float t, float duree, float attaque, float relache)
        {
            float a = attaque > 0f ? Mathf.Clamp01(t / attaque) : 1f;
            float r = relache > 0f ? Mathf.Clamp01((duree - t) / relache) : 1f;
            return a * r;
        }

        private static AudioClip Creer(string nom, float[] donnees, float volumeMax)
        {
            float max = 0f;
            foreach (float v in donnees) max = Mathf.Max(max, Mathf.Abs(v));
            if (max > 0f)
            {
                for (int i = 0; i < donnees.Length; i++) donnees[i] = donnees[i] / max * volumeMax;
            }
            AudioClip clip = AudioClip.Create(nom, donnees.Length, 1, Frequence, false);
            clip.SetData(donnees, 0);
            return clip;
        }
    }
}
