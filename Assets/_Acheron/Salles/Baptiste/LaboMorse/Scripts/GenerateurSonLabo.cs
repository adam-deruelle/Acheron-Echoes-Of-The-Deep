using UnityEngine;

namespace Acheron.Enigmes.Labo
{
    /// <summary>
    /// Fabrique tous les sons du labo par code (aucun fichier audio à importer).
    /// Même principe que GenerateurSon de la salle piano : les clips sont calculés
    /// une seule fois puis gardés en mémoire.
    ///
    /// À remplacer plus tard par de vrais enregistrements si besoin : il suffit
    /// d'assigner un AudioClip dans l'Inspector, les scripts utilisent le clip
    /// assigné en priorité.
    /// </summary>
    public static class GenerateurSonLabo
    {
        private const int Frequence = 44100;

        private static AudioClip cacheBourdonnement, cacheGresillement, cacheArc, cacheGoutte,
                                 cacheRugissement, cacheBip, cacheErreur, cacheValide,
                                 cacheVerrou, cacheGrincement, cacheRelais, cacheBulles;

        private static System.Random alea = new System.Random(20251204);

        // ====================================================================
        // Ambiance
        // ====================================================================

        /// <summary>Bourdonnement sourd et continu (ventilation + machines), fait pour être bouclé.</summary>
        public static AudioClip Bourdonnement()
        {
            if (cacheBourdonnement != null) return cacheBourdonnement;

            const float duree = 4f;   // boucle de 4 s
            int n = Mathf.RoundToInt(duree * Frequence);
            float[] d = new float[n];
            float precedent = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Frequence;

                // Deux basses très proches : le battement donne une sensation d'instabilité
                float basse = Mathf.Sin(2f * Mathf.PI * 47f * t) * 0.6f
                            + Mathf.Sin(2f * Mathf.PI * 51.5f * t) * 0.4f;

                // Souffle : bruit blanc fortement lissé (= bruit grave)
                float bruit = (float)(alea.NextDouble() * 2.0 - 1.0);
                precedent = Mathf.Lerp(precedent, bruit, 0.01f);

                // Respiration lente du volume
                float respiration = 0.8f + 0.2f * Mathf.Sin(2f * Mathf.PI * 0.13f * t);

                d[i] = (basse * 0.5f + precedent * 2.2f) * respiration;
            }

            d = BoucleSansClic(d);
            Normaliser(d, 0.45f);
            cacheBourdonnement = Creer("Ambiance_Bourdonnement", d);
            return cacheBourdonnement;
        }

        /// <summary>Néon qui grésille : petites décharges irrégulières, fait pour être bouclé.</summary>
        public static AudioClip Gresillement()
        {
            if (cacheGresillement != null) return cacheGresillement;

            const float duree = 2.5f;
            int n = Mathf.RoundToInt(duree * Frequence);
            float[] d = new float[n];

            // Ronflement 50 Hz du ballast
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Frequence;
                d[i] = Mathf.Sin(2f * Mathf.PI * 100f * t) * 0.12f
                     + Mathf.Sin(2f * Mathf.PI * 50f * t) * 0.08f;
            }

            // Crépitements : salves courtes de bruit aigu
            int nbSalves = 70;
            for (int s = 0; s < nbSalves; s++)
            {
                int debut = alea.Next(0, n - 600);
                int longueur = alea.Next(40, 500);
                float force = 0.25f + (float)alea.NextDouble() * 0.75f;

                for (int i = 0; i < longueur && debut + i < n; i++)
                {
                    float enveloppe = 1f - (float)i / longueur;
                    d[debut + i] += (float)(alea.NextDouble() * 2.0 - 1.0) * enveloppe * force;
                }
            }

            d = BoucleSansClic(d);
            Normaliser(d, 0.5f);
            cacheGresillement = Creer("Ambiance_Gresillement", d);
            return cacheGresillement;
        }

        /// <summary>Claquement d'arc électrique : craquement sec suivi d'une traînée.</summary>
        public static AudioClip ArcElectrique()
        {
            if (cacheArc != null) return cacheArc;

            const float duree = 0.45f;
            int n = Mathf.RoundToInt(duree * Frequence);
            float[] d = new float[n];
            float precedent = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Frequence;
                float bruit = (float)(alea.NextDouble() * 2.0 - 1.0);

                // Un peu de lissage : l'arc n'est pas du bruit blanc pur
                precedent = Mathf.Lerp(precedent, bruit, 0.6f);

                // Claquement initial très fort qui retombe vite, puis crépitement résiduel
                float claquement = Mathf.Exp(-t * 60f);
                float residu = Mathf.Exp(-t * 9f) * (0.3f + 0.7f * Mathf.PerlinNoise(t * 90f, 0f));

                d[i] = precedent * (claquement + residu * 0.6f)
                     + Mathf.Sin(2f * Mathf.PI * 1800f * t) * claquement * 0.25f;
            }

            Normaliser(d, 0.85f);
            cacheArc = Creer("Arc_Electrique", d);
            return cacheArc;
        }

        /// <summary>Goutte d'eau qui tombe dans une flaque.</summary>
        public static AudioClip Goutte()
        {
            if (cacheGoutte != null) return cacheGoutte;

            const float duree = 0.35f;
            int n = Mathf.RoundToInt(duree * Frequence);
            float[] d = new float[n];
            float phase = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Frequence;
                // La hauteur monte très vite : c'est ce qui fait le "plic"
                float frequence = 420f + 1500f * (1f - Mathf.Exp(-t * 28f));
                phase += 2f * Mathf.PI * frequence / Frequence;
                d[i] = Mathf.Sin(phase) * Mathf.Exp(-t * 16f);
            }

            Normaliser(d, 0.55f);
            cacheGoutte = Creer("Goutte", d);
            return cacheGoutte;
        }

        /// <summary>Râle grave et mouillé : la créature bouge dans sa cuve.</summary>
        public static AudioClip Rugissement()
        {
            if (cacheRugissement != null) return cacheRugissement;

            const float duree = 2.2f;
            int n = Mathf.RoundToInt(duree * Frequence);
            float[] d = new float[n];
            float phase = 0f;
            float precedent = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Frequence;

                // Fondamentale très grave qui ondule (vibrato lent et irrégulier)
                float vibrato = 1f + 0.18f * Mathf.Sin(2f * Mathf.PI * 5.5f * t)
                                   + 0.10f * Mathf.Sin(2f * Mathf.PI * 1.7f * t);
                float frequence = 62f * vibrato;
                phase += 2f * Mathf.PI * frequence / Frequence;

                // Onde "sale" : fondamentale + harmoniques impaires
                float corps = Mathf.Sin(phase) + 0.5f * Mathf.Sin(phase * 3f) + 0.25f * Mathf.Sin(phase * 5f);

                // Souffle humide par-dessus
                float bruit = (float)(alea.NextDouble() * 2.0 - 1.0);
                precedent = Mathf.Lerp(precedent, bruit, 0.05f);

                float enveloppe = Mathf.Min(1f, t * 2.2f) * Mathf.Exp(-Mathf.Max(0f, t - 1.1f) * 2.4f);
                d[i] = (corps * 0.6f + precedent * 1.4f) * enveloppe;
            }

            Normaliser(d, 0.7f);
            cacheRugissement = Creer("Rugissement", d);
            return cacheRugissement;
        }

        /// <summary>Remous / bulles dans une cuve, fait pour être bouclé.</summary>
        public static AudioClip Bulles()
        {
            if (cacheBulles != null) return cacheBulles;

            const float duree = 3f;
            int n = Mathf.RoundToInt(duree * Frequence);
            float[] d = new float[n];

            for (int b = 0; b < 90; b++)
            {
                int debut = alea.Next(0, n - 4000);
                float f0 = 180f + (float)alea.NextDouble() * 500f;
                float dureeBulle = 0.04f + (float)alea.NextDouble() * 0.09f;
                int longueur = Mathf.RoundToInt(dureeBulle * Frequence);
                float phase = 0f;

                for (int i = 0; i < longueur && debut + i < n; i++)
                {
                    float t = (float)i / Frequence;
                    float f = f0 * (1f + 5f * t);            // la bulle monte en hauteur en éclatant
                    phase += 2f * Mathf.PI * f / Frequence;
                    d[debut + i] += Mathf.Sin(phase) * Mathf.Exp(-t * 35f) * 0.6f;
                }
            }

            d = BoucleSansClic(d);
            Normaliser(d, 0.4f);
            cacheBulles = Creer("Bulles_Cuve", d);
            return cacheBulles;
        }

        /// <summary>Grincement métallique lointain (la structure qui travaille).</summary>
        public static AudioClip Grincement()
        {
            if (cacheGrincement != null) return cacheGrincement;

            const float duree = 1.8f;
            int n = Mathf.RoundToInt(duree * Frequence);
            float[] d = new float[n];
            float phase = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Frequence;
                // Hauteur qui dérive lentement + frottement irrégulier
                float frottement = Mathf.PerlinNoise(t * 7f, 3.3f);
                float frequence = 220f + 160f * frottement + 40f * Mathf.Sin(2f * Mathf.PI * 0.8f * t);
                phase += 2f * Mathf.PI * frequence / Frequence;

                float dents = Mathf.Sin(phase) * 0.6f + Mathf.Sign(Mathf.Sin(phase * 2f)) * 0.25f * frottement;
                float enveloppe = Mathf.Min(1f, t * 3f) * Mathf.Exp(-Mathf.Max(0f, t - 0.9f) * 3f);
                d[i] = dents * enveloppe * (0.5f + 0.5f * frottement);
            }

            Normaliser(d, 0.5f);
            cacheGrincement = Creer("Grincement", d);
            return cacheGrincement;
        }

        // ====================================================================
        // Énigme (lampes, clavier, coffre)
        // ====================================================================

        /// <summary>Petit claquement de relais quand une lampe s'allume.</summary>
        public static AudioClip ClicRelais()
        {
            if (cacheRelais != null) return cacheRelais;

            const float duree = 0.09f;
            int n = Mathf.RoundToInt(duree * Frequence);
            float[] d = new float[n];

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Frequence;
                float bruit = (float)(alea.NextDouble() * 2.0 - 1.0);
                d[i] = (bruit * 0.8f + Mathf.Sin(2f * Mathf.PI * 900f * t) * 0.4f) * Mathf.Exp(-t * 90f);
            }

            Normaliser(d, 0.5f);
            cacheRelais = Creer("Clic_Relais", d);
            return cacheRelais;
        }

        /// <summary>Bip court d'une touche du clavier.</summary>
        public static AudioClip Bip()
        {
            if (cacheBip != null) return cacheBip;

            const float duree = 0.1f;
            int n = Mathf.RoundToInt(duree * Frequence);
            float[] d = new float[n];

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Frequence;
                d[i] = Mathf.Sin(2f * Mathf.PI * 1320f * t) * Enveloppe(t, duree, 0.004f, 0.03f);
            }

            Normaliser(d, 0.45f);
            cacheBip = Creer("Bip_Touche", d);
            return cacheBip;
        }

        /// <summary>Buzzer d'erreur : code refusé.</summary>
        public static AudioClip Erreur()
        {
            if (cacheErreur != null) return cacheErreur;

            const float duree = 0.75f;
            int n = Mathf.RoundToInt(duree * Frequence);
            float[] d = new float[n];

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Frequence;
                float carre1 = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 98f * t));
                float carre2 = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 104f * t));
                d[i] = (carre1 + carre2) * 0.5f * Enveloppe(t, duree, 0.01f, 0.1f);
            }

            Normaliser(d, 0.5f);
            cacheErreur = Creer("Erreur", d);
            return cacheErreur;
        }

        /// <summary>Confirmation : code accepté (deux bips qui montent).</summary>
        public static AudioClip Valide()
        {
            if (cacheValide != null) return cacheValide;

            float[] frequences = { 740f, 1174f };
            const float dureeNote = 0.22f;
            const float ecart = 0.16f;
            float dureeTotale = ecart * (frequences.Length - 1) + dureeNote;
            int n = Mathf.RoundToInt(dureeTotale * Frequence);
            float[] d = new float[n];

            for (int k = 0; k < frequences.Length; k++)
            {
                int debut = Mathf.RoundToInt(k * ecart * Frequence);
                for (int i = debut; i < n; i++)
                {
                    float t = (float)(i - debut) / Frequence;
                    if (t > dureeNote) break;
                    d[i] += Mathf.Sin(2f * Mathf.PI * frequences[k] * t) * Enveloppe(t, dureeNote, 0.005f, 0.06f);
                }
            }

            Normaliser(d, 0.6f);
            cacheValide = Creer("Code_Valide", d);
            return cacheValide;
        }

        /// <summary>Verrou lourd qui se débloque puis porte blindée qui pivote.</summary>
        public static AudioClip Verrou()
        {
            if (cacheVerrou != null) return cacheVerrou;

            const float duree = 2.4f;
            int n = Mathf.RoundToInt(duree * Frequence);
            float[] d = new float[n];
            float precedent = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Frequence;

                // 0 - 0.25 s : les pênes claquent
                float claquement = 0f;
                if (t < 0.25f)
                {
                    float bruit = (float)(alea.NextDouble() * 2.0 - 1.0);
                    claquement = bruit * Mathf.Exp(-t * 26f)
                               + Mathf.Sin(2f * Mathf.PI * 150f * t) * Mathf.Exp(-t * 14f) * 0.6f;
                }

                // Ensuite : grondement grave du battant qui s'ouvre
                float bruitLent = (float)(alea.NextDouble() * 2.0 - 1.0);
                precedent = Mathf.Lerp(precedent, bruitLent, 0.015f);
                float grondement = precedent * 2.5f * Mathf.Min(1f, Mathf.Max(0f, t - 0.2f) * 3f) * Mathf.Exp(-Mathf.Max(0f, t - 1.2f) * 2f);
                float frottement = Mathf.Sin(2f * Mathf.PI * 70f * t) * 0.15f * Mathf.Exp(-Mathf.Max(0f, t - 0.3f) * 1.5f);

                d[i] = claquement + grondement + frottement;
            }

            Normaliser(d, 0.8f);
            cacheVerrou = Creer("Verrou_Coffre", d);
            return cacheVerrou;
        }

        // ====================================================================
        // Outils internes
        // ====================================================================

        private static float Enveloppe(float t, float duree, float attaque, float fin)
        {
            if (t < attaque) return t / attaque;
            if (t > duree - fin) return Mathf.Max(0f, (duree - t) / fin);
            return 1f;
        }

        private static void Normaliser(float[] d, float volumeMax)
        {
            float max = 0f;
            foreach (float v in d) max = Mathf.Max(max, Mathf.Abs(v));
            if (max <= 0f) return;

            float facteur = volumeMax / max;
            for (int i = 0; i < d.Length; i++) d[i] *= facteur;
        }

        /// <summary>
        /// Prépare un son destiné à tourner en boucle : la fin est fondue dans le début
        /// (fondu enchaîné), puis la zone de recouvrement est retirée. Résultat : plus de
        /// "clac" au moment où la boucle repart.
        /// </summary>
        private static float[] BoucleSansClic(float[] d)
        {
            int fondu = Mathf.Min(Frequence / 10, d.Length / 4);   // 0,1 s
            if (fondu <= 0) return d;

            int longueur = d.Length - fondu;
            float[] resultat = new float[longueur];
            System.Array.Copy(d, resultat, longueur);

            for (int i = 0; i < fondu; i++)
            {
                float k = (float)i / fondu;                 // 0 au début du fondu, 1 à la fin
                resultat[i] = d[i] * k + d[longueur + i] * (1f - k);
            }
            return resultat;
        }

        private static AudioClip Creer(string nom, float[] donnees)
        {
            AudioClip clip = AudioClip.Create(nom, donnees.Length, 1, Frequence, false);
            clip.SetData(donnees, 0);
            return clip;
        }
    }
}
