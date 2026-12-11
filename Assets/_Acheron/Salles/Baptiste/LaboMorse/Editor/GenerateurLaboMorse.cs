using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Object = UnityEngine.Object;

namespace Acheron.Enigmes.Labo.Editeur
{
    /// <summary>
    /// Monte l'énigme du labo dans la scène DÉJÀ OUVERTE (SandBox_Baptiste).
    ///
    /// Important : ce générateur n'écrit jamais dans la géométrie existante.
    /// Il ne touche ni aux murs, ni au sol, ni aux modèles déjà placés : il ne fait
    /// qu'ajouter des objets sous trois racines, supprimables d'un seul coup :
    ///
    ///   Enigme_Labo_Morse   (les 8 lampes, le coffre, le clavier, la carte)
    ///   Ambiance_Labo       (néons qui grésillent, arcs électriques, fond sonore)
    ///   Decor_Labo          (paillasses, verrerie, bocaux de spécimens)
    ///
    /// Les positions sont calculées à partir des murs existants : si tu déplaces un mur,
    /// relance le menu correspondant et tout se repositionne.
    ///
    /// Menus : Acheron > Labo Baptiste > ...
    /// </summary>
    public static class GenerateurLaboMorse
    {
        // ====================================================================
        // Réglages
        // ====================================================================

        internal const string NomSalle = "Labo";
        private const string NomMurCoffre = "Wall1 (3)";   // mur où est scellé le coffre
        internal const float HauteurSol = 0f;               // le sol de la salle, en Y monde

        private const string RacineEnigme = "Enigme_Labo_Morse";
        private const string RacineAmbiance = "Ambiance_Labo";
        internal const string RacineDecor = "Decor_Labo";

        internal const string DossierLabo = "Assets/_Acheron/Salles/Baptiste/LaboMorse";
        internal const string DossierMateriaux = DossierLabo + "/Materiaux";
        internal const string DossierModeles = "Assets/_Acheron/Commun/Models";

        // Le message transmis par les lampes. GEII = --. / . / .. / .. = 8 symboles = 8 lampes.
        private const string MotSecret = "GEII";

        // Panneau de lampes
        // Lampes morse : suspensions au plafond
        private const float HauteurPlafond = 4.25f;      // hauteur du plafond au-dessus du sol
        private const float LongueurSuspension = 0.75f;  // longueur du câble de chaque suspension
        private const float PasLampe = 1.0f;             // écart entre deux lampes d'une même lettre
        private const float EcartEntreLettres = 2.2f;    // écart entre deux lettres
        private const float DecalageRangee = 0.9f;       // décalage de la rangée par rapport au centre (évite la lampe opératoire)

        private static Material matMetal, matLampeEteinte, matCoffre,
                                matNeon, matArc, matCarte, matLed,
                                matAbatJour, matCableLampe,
                                matPeinture, matAcier, matAcierBrosse, matAcierFonce, matFeutre, matLaiton, matJaune,
                                matBoitierClavier, matLCD, matToucheCaoutchouc, matToucheEffacer, matToucheValider,
                                matVoyantRouge, matVoyantVert, matLedBlanc, matClasseurBleu, matClasseurRouge;

        // ====================================================================
        // Menus
        // ====================================================================

        [MenuItem("Acheron/Labo Baptiste/1 - Générer l'énigme morse (lampes + coffre + carte)", priority = 200)]
        private static void GenererEnigme()
        {
            Transform salle = TrouverSalle();
            if (salle == null) return;

            CreerMateriaux();
            Remplacer(RacineEnigme);

            GameObject racine = new GameObject(RacineEnigme);
            Undo.RegisterCreatedObjectUndo(racine, "Générer énigme labo");

            Transform murCoffre = TrouverMur(salle, NomMurCoffre);
            Vector3 centre = CentreSalle(salle);

            LampeMorse[] lampes = ConstruireLampesPlafond(racine.transform, centre);
            GestionnaireEnigmeMorse gestionnaire = racine.AddComponent<GestionnaireEnigmeMorse>();
            DefinirTableau(gestionnaire, "lampes", lampes);

            AppliquerRythmeMorse(gestionnaire);

            CoffreFort coffre = ConstruireCoffre(racine.transform, murCoffre, centre, gestionnaire);

            // Quand le coffre s'ouvre, les lampes s'arrêtent
            BrancherEvenement(coffre, "OnCoffreOuvert", gestionnaire, "QuandEnigmeResolue");

            MarquerScene();
            Selection.activeGameObject = racine;

            Debug.Log("[Labo] Énigme générée : " + OutilsMorse.Resume(MotSecret) +
                      "\nLe joueur doit taper " + OutilsMorse.CodeAscii(MotSecret) + " sur le clavier du coffre." +
                      "\nTu peux déplacer tout le bloc en bougeant l'objet \"" + RacineEnigme + "\".", racine);
        }

        [MenuItem("Acheron/Labo Baptiste/1b - Remplacer seulement les lampes morse (plafond)", priority = 200)]
        private static void RemplacerLampesSeulement()
        {
            Transform salle = TrouverSalle();
            if (salle == null) return;

            GameObject racine = GameObject.Find(RacineEnigme);
            GestionnaireEnigmeMorse gestionnaire = racine != null ? racine.GetComponent<GestionnaireEnigmeMorse>() : null;
            if (gestionnaire == null)
            {
                EditorUtility.DisplayDialog("Énigme introuvable",
                    "Aucun objet \"" + RacineEnigme + "\" avec son gestionnaire dans la scène.\n\n" +
                    "Lance d'abord \"1 - Générer l'énigme morse\".", "OK");
                return;
            }

            CreerMateriaux();

            // On retire les anciennes lampes (panneau mural, ou suspensions déjà générées).
            // Le coffre, le clavier et le reste de la scène ne sont pas touchés.
            foreach (string ancien in new[] { "Panneau_Lampes", "Lampes_Plafond" })
            {
                Transform t = racine.transform.Find(ancien);
                while (t != null)
                {
                    Undo.DestroyObjectImmediate(t.gameObject);
                    t = racine.transform.Find(ancien);
                }
            }

            LampeMorse[] lampes = ConstruireLampesPlafond(racine.transform, CentreSalle(salle));
            DefinirTableau(gestionnaire, "lampes", lampes);
            AppliquerRythmeMorse(gestionnaire);

            MarquerScene();
            Transform rangee = racine.transform.Find("Lampes_Plafond");
            if (rangee != null) Selection.activeGameObject = rangee.gameObject;

            Debug.Log("[Labo] " + lampes.Length + " suspensions morse installées au plafond : " +
                      OutilsMorse.Resume(MotSecret) + "\nLe coffre attend toujours " +
                      OutilsMorse.CodeAscii(MotSecret) + ".", rangee);
        }

        [MenuItem("Acheron/Labo Baptiste/1c - Refaire le coffre-fort et son clavier", priority = 200)]
        private static void RefaireCoffre()
        {
            Transform salle = TrouverSalle();
            if (salle == null) return;

            GameObject racine = GameObject.Find(RacineEnigme);
            GestionnaireEnigmeMorse gestionnaire = racine != null ? racine.GetComponent<GestionnaireEnigmeMorse>() : null;
            if (gestionnaire == null)
            {
                EditorUtility.DisplayDialog("Énigme introuvable",
                    "Aucun objet \"" + RacineEnigme + "\" avec son gestionnaire dans la scène.\n\n" +
                    "Lance d'abord \"1 - Générer l'énigme morse\".", "OK");
                return;
            }

            CreerMateriaux();

            // Ancien coffre et ancien clavier mural : supprimés. Les lampes ne sont pas touchées.
            foreach (string ancien in new[] { "Coffre_Fort", "Clavier_Coffre" })
            {
                Transform t = racine.transform.Find(ancien);
                while (t != null)
                {
                    Undo.DestroyObjectImmediate(t.gameObject);
                    t = racine.transform.Find(ancien);
                }
            }

            CoffreFort coffre = ConstruireCoffre(racine.transform, TrouverMur(salle, NomMurCoffre), CentreSalle(salle), gestionnaire);
            Undo.RegisterCreatedObjectUndo(coffre.gameObject, "Refaire le coffre-fort");
            BrancherEvenement(coffre, "OnCoffreOuvert", gestionnaire, "QuandEnigmeResolue");

            MarquerScene();
            Selection.activeGameObject = coffre.gameObject;
            Debug.Log("[Labo] Coffre-fort refait (clavier intégré à la porte). Code attendu : " +
                      OutilsMorse.CodeAscii(MotSecret) + ".", coffre);
        }

        /// <summary>
        /// Rythme du morse : un long dure 4 fois un court, et les pauses entre lettres sont
        /// nettement plus longues que celles entre symboles, pour que la différence saute aux yeux.
        /// </summary>
        private static void AppliquerRythmeMorse(GestionnaireEnigmeMorse gestionnaire)
        {
            DefinirFloat(gestionnaire, "dureeCourt", 0.5f);
            DefinirFloat(gestionnaire, "dureeLong", 2.0f);
            DefinirFloat(gestionnaire, "pauseEntreSymboles", 0.7f);
            DefinirFloat(gestionnaire, "pauseEntreLettres", 2.2f);
            DefinirFloat(gestionnaire, "pauseAvantRepetition", 5f);
        }

        [MenuItem("Acheron/Labo Baptiste/2 - Ajouter l'ambiance angoissante (néons, arcs, sons)", priority = 201)]
        private static void GenererAmbiance()
        {
            Transform salle = TrouverSalle();
            if (salle == null) return;

            CreerMateriaux();
            Remplacer(RacineAmbiance);

            GameObject racine = new GameObject(RacineAmbiance);
            Undo.RegisterCreatedObjectUndo(racine, "Ambiance labo");

            Vector3 centre = CentreSalle(salle);
            List<Transform> murs = ListerMurs(salle);

            ConstruireEclairageAmbiant(racine.transform, murs, centre);
            ConstruireArcs(racine.transform, murs, centre);
            ConstruireFondSonore(racine.transform, centre);
            BrancherCuves(racine.transform, salle);

            MarquerScene();
            Selection.activeGameObject = racine;
            Debug.Log("[Labo] Ambiance ajoutée : néons fatigués, arcs électriques, fond sonore et cuves vivantes.", racine);
        }

        [MenuItem("Acheron/Labo Baptiste/Tout supprimer", priority = 220)]
        private static void ToutSupprimer()
        {
            Remplacer(RacineEnigme);
            Remplacer(RacineAmbiance);
            Remplacer(RacineDecor);
            GenerateurDecorLabo.RestaurerOriginaux();
            MarquerScene();
            Debug.Log("[Labo] Objets générés supprimés et décor d'origine restauré.");
        }

        // ====================================================================
        // Les 8 lampes morse : suspensions au plafond
        // ====================================================================

        /// <summary>
        /// Une rangée de suspensions industrielles au plafond, une par symbole morse, groupées
        /// par lettre : GEII = [3 lampes] [1] [2] [2]. L'écart plus grand entre deux groupes
        /// montre où une lettre se termine ; l'allumage l'une après l'autre donne l'ordre.
        ///
        /// La rangée traverse la salle dans l'axe Z, un peu décalée du centre pour ne pas passer
        /// dans la lampe opératoire. Vue depuis l'entrée, elle se lit de gauche à droite.
        /// </summary>
        private static LampeMorse[] ConstruireLampesPlafond(Transform parent, Vector3 centre)
        {
            List<List<SymboleMorse>> lettres = OutilsMorse.Lettres(MotSecret);

            float longueur = 0f;
            for (int l = 0; l < lettres.Count; l++)
            {
                longueur += (lettres[l].Count - 1) * PasLampe;
                if (l < lettres.Count - 1) longueur += EcartEntreLettres;
            }

            GameObject rangee = new GameObject("Lampes_Plafond");
            rangee.transform.SetParent(parent, false);
            rangee.transform.position = new Vector3(centre.x + DecalageRangee, HauteurSol + HauteurPlafond, centre.z);
            rangee.transform.rotation = Quaternion.identity;
            Undo.RegisterCreatedObjectUndo(rangee, "Lampes morse au plafond");

            List<LampeMorse> lampes = new List<LampeMorse>();
            float z = -longueur * 0.5f;
            int numero = 1;

            for (int l = 0; l < lettres.Count; l++)
            {
                for (int s = 0; s < lettres[l].Count; s++)
                {
                    lampes.Add(CreerSuspension(rangee.transform, "Lampe_" + numero, new Vector3(0f, 0f, z), numero));
                    numero++;
                    if (s < lettres[l].Count - 1) z += PasLampe;
                }
                if (l < lettres.Count - 1) z += EcartEntreLettres;
            }

            return lampes.ToArray();
        }

        /// <summary>
        /// Une suspension d'éclairage ordinaire, accrochée au plafond :
        ///   Lampe_n              ← LampeMorse + AudioSource (point d'accroche au plafond)
        ///     ├─ Rosace          ← plaque de fixation
        ///     └─ Pendule         ← légèrement de travers (lampe abîmée)
        ///          ├─ Cable, Douille, Abat-jour (2 étages)
        ///          ├─ Ampoule    ← dépasse sous l'abat-jour, visible du sol
        ///          └─ Lumiere    ← spot dirigé vers le sol
        /// </summary>
        private static LampeMorse CreerSuspension(Transform parent, string nom, Vector3 position, int index)
        {
            GameObject lampe = Vide(nom, parent, position);
            Transform t = lampe.transform;

            Primitive(PrimitiveType.Cylinder, "Rosace", t, new Vector3(0f, -0.012f, 0f), new Vector3(0.16f, 0.012f, 0.16f),
                      Quaternion.identity, matMetal, true, false);

            // Chaque suspension penche un peu, jamais de la même façon (entre -4° et +4°)
            float penteX = ((index * 37) % 9 - 4) * 1.0f;
            float penteZ = ((index * 53) % 7 - 3) * 1.3f;
            GameObject pendule = Vide("Pendule", t, Vector3.zero);
            pendule.transform.localRotation = Quaternion.Euler(penteX, 0f, penteZ);
            Transform p = pendule.transform;

            float bas = -LongueurSuspension;

            Primitive(PrimitiveType.Cylinder, "Cable", p, new Vector3(0f, bas * 0.5f, 0f),
                      new Vector3(0.012f, LongueurSuspension * 0.5f, 0.012f), Quaternion.identity, matCableLampe, false, false);
            Primitive(PrimitiveType.Cylinder, "Douille", p, new Vector3(0f, bas - 0.04f, 0f),
                      new Vector3(0.07f, 0.04f, 0.07f), Quaternion.identity, matMetal, false, false);
            Primitive(PrimitiveType.Cylinder, "AbatJour_Haut", p, new Vector3(0f, bas - 0.1f, 0f),
                      new Vector3(0.22f, 0.03f, 0.22f), Quaternion.identity, matAbatJour, false, false);
            Primitive(PrimitiveType.Cylinder, "AbatJour_Bas", p, new Vector3(0f, bas - 0.15f, 0f),
                      new Vector3(0.46f, 0.03f, 0.46f), Quaternion.identity, matAbatJour, false, false);

            GameObject ampoule = Primitive(PrimitiveType.Sphere, "Ampoule", p, new Vector3(0f, bas - 0.21f, 0f),
                                           Vector3.one * 0.13f, Quaternion.identity, matLampeEteinte, false, false);

            Light spot = Vide("Lumiere", p, new Vector3(0f, bas - 0.2f, 0f)).AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.spotAngle = 115f;
            spot.innerSpotAngle = 55f;
            spot.range = 9f;
            spot.intensity = 5f;
            spot.color = new Color(1f, 0.8f, 0.52f);
            spot.shadows = LightShadows.None;
            spot.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);   // vers le sol
            spot.enabled = false;

            LampeMorse script = lampe.AddComponent<LampeMorse>();
            DefinirReference(script, "ampoule", ampoule.GetComponent<Renderer>());
            DefinirReference(script, "lumiere", spot);
            DefinirFloat(script, "intensiteLumiere", 5f);

            AudioSource source = lampe.GetComponent<AudioSource>();
            if (source != null)
            {
                source.playOnAwake = false;
                source.spatialBlend = 1f;
            }

            return script;
        }

        // ====================================================================
        // Coffre-fort : armoire forte réaliste, clavier électronique intégré, carte
        // ====================================================================

        // Dimensions extérieures de l'armoire forte, en mètres
        private const float LargeurCoffre = 0.95f;
        private const float HauteurCaisse = 1.75f;     // hors plinthe
        private const float ProfondeurCoffre = 0.7f;
        private const float HauteurPlinthe = 0.1f;
        private const float EpaisseurParoi = 0.06f;
        private const float EpaisseurPorte = 0.1f;

        /// <summary>
        /// Une armoire forte de laboratoire, creuse et détaillée, contre le mur du coffre :
        ///
        ///   Coffre_Fort                       ← CoffreFort + AudioSource
        ///     ├─ Caisse                       ← parois, garnitures, plinthe, boulons d'ancrage
        ///     ├─ Interieur                    ← doublure feutre, étagères, bandeau LED, classeurs, mallette
        ///     ├─ Lumiere_Interieure
        ///     ├─ Pivot_Porte                  ← tourne sur l'axe des gonds
        ///     │    ├─ Porte, panneau, gonds, plaque constructeur, étiquette, serrure de secours
        ///     │    ├─ Volant                  ← volant à 3 branches (tourne au déverrouillage)
        ///     │    ├─ Mecanisme + Pene_1..3   ← au dos de la porte (rentrent au déverrouillage)
        ///     │    └─ Clavier                 ← ClavierCoffre : écran LCD, 12 touches, voyants
        ///     └─ Carte_Electronique           ← sur l'étagère du haut
        ///
        /// Repère local : X le long du mur, Y vers le haut, +Z vers le mur (le joueur est côté -Z).
        /// </summary>
        private static CoffreFort ConstruireCoffre(Transform parent, Transform mur, Vector3 centre,
                                                   GestionnaireEnigmeMorse enigme)
        {
            GameObject coffre = PlacerContreMur("Coffre_Fort", parent, mur, centre, 0f, 0f, 0.5f);
            Transform c = coffre.transform;

            float demiLargeur = LargeurCoffre * 0.5f;
            float yBas = HauteurPlinthe;
            float yHaut = HauteurPlinthe + HauteurCaisse;
            float yMilieu = (yBas + yHaut) * 0.5f;
            float zAvant = -ProfondeurCoffre * 0.5f;
            float zArriere = ProfondeurCoffre * 0.5f;

            // Ouverture intérieure
            float xInt = demiLargeur - EpaisseurParoi;
            float yIntBas = yBas + EpaisseurParoi;
            float yIntHaut = yHaut - EpaisseurParoi;
            float hauteurInt = yIntHaut - yIntBas;
            float zIntArriere = zArriere - EpaisseurParoi;

            // ---------------- Caisse ----------------
            GameObject caisse = Vide("Caisse", c, Vector3.zero);
            Transform k = caisse.transform;

            Cube("Plinthe", k, new Vector3(0f, HauteurPlinthe * 0.5f, 0.01f),
                 new Vector3(LargeurCoffre + 0.03f, HauteurPlinthe, ProfondeurCoffre + 0.02f), matAcierFonce, true, true);
            for (int i = 0; i < 4; i++)
            {
                float x = (i % 2 == 0 ? -1f : 1f) * (demiLargeur - 0.05f);
                float z = (i < 2 ? -1f : 1f) * (ProfondeurCoffre * 0.5f - 0.07f);
                Primitive(PrimitiveType.Cylinder, "Boulon_Ancrage_" + (i + 1), k, new Vector3(x, HauteurPlinthe + 0.008f, z),
                          new Vector3(0.035f, 0.008f, 0.035f), Quaternion.identity, matAcierBrosse, true, false);
            }

            Cube("Paroi_Gauche", k, new Vector3(-demiLargeur + EpaisseurParoi * 0.5f, yMilieu, 0f),
                 new Vector3(EpaisseurParoi, HauteurCaisse, ProfondeurCoffre), matPeinture, true, true);
            Cube("Paroi_Droite", k, new Vector3(demiLargeur - EpaisseurParoi * 0.5f, yMilieu, 0f),
                 new Vector3(EpaisseurParoi, HauteurCaisse, ProfondeurCoffre), matPeinture, true, true);
            Cube("Dessus", k, new Vector3(0f, yHaut - EpaisseurParoi * 0.5f, 0f),
                 new Vector3(LargeurCoffre, EpaisseurParoi, ProfondeurCoffre), matPeinture, true, true);
            Cube("Dessous", k, new Vector3(0f, yBas + EpaisseurParoi * 0.5f, 0f),
                 new Vector3(LargeurCoffre, EpaisseurParoi, ProfondeurCoffre), matPeinture, true, true);
            Cube("Fond", k, new Vector3(0f, yMilieu, zArriere - EpaisseurParoi * 0.5f),
                 new Vector3(LargeurCoffre, HauteurCaisse, EpaisseurParoi), matPeinture, true, true);

            // Cadre avant en acier, qui habille les chants des parois
            float zCadre = zAvant - 0.006f;
            Cube("Cadre_Haut", k, new Vector3(0f, yHaut - EpaisseurParoi * 0.5f, zCadre), new Vector3(LargeurCoffre, EpaisseurParoi, 0.012f), matAcier);
            Cube("Cadre_Bas", k, new Vector3(0f, yBas + EpaisseurParoi * 0.5f, zCadre), new Vector3(LargeurCoffre, EpaisseurParoi, 0.012f), matAcier);
            Cube("Cadre_Gauche", k, new Vector3(-demiLargeur + EpaisseurParoi * 0.5f, yMilieu, zCadre), new Vector3(EpaisseurParoi, HauteurCaisse, 0.012f), matAcier);
            Cube("Cadre_Droit", k, new Vector3(demiLargeur - EpaisseurParoi * 0.5f, yMilieu, zCadre), new Vector3(EpaisseurParoi, HauteurCaisse, 0.012f), matAcier);

            // Arêtes verticales arrondies (simples cylindres) : la caisse ne fait plus "bloc carré"
            for (int i = 0; i < 2; i++)
            {
                float x = (i == 0 ? -1f : 1f) * demiLargeur;
                Primitive(PrimitiveType.Cylinder, "Arete_" + (i + 1), k, new Vector3(x, yMilieu, zAvant),
                          new Vector3(0.022f, HauteurCaisse * 0.5f, 0.022f), Quaternion.identity, matAcier, true, false);
            }

            // ---------------- Intérieur ----------------
            GameObject interieur = Vide("Interieur", c, Vector3.zero);
            Transform n = interieur.transform;
            float profondeurUtile = zIntArriere - (zAvant + EpaisseurPorte * 0.5f) - 0.01f;
            float zUtile = zIntArriere - profondeurUtile * 0.5f;

            Cube("Feutre_Fond", n, new Vector3(0f, yMilieu, zIntArriere - 0.006f),
                 new Vector3(xInt * 2f - 0.01f, hauteurInt, 0.012f), matFeutre);
            Cube("Feutre_Gauche", n, new Vector3(-xInt + 0.006f, yMilieu, zUtile),
                 new Vector3(0.012f, hauteurInt, profondeurUtile), matFeutre);
            Cube("Feutre_Droit", n, new Vector3(xInt - 0.006f, yMilieu, zUtile),
                 new Vector3(0.012f, hauteurInt, profondeurUtile), matFeutre);
            Cube("Feutre_Sol", n, new Vector3(0f, yIntBas + 0.006f, zUtile),
                 new Vector3(xInt * 2f, 0.012f, profondeurUtile), matFeutre, true, true);

            float[] hauteursEtageres = { 0.62f, 1.15f };
            for (int i = 0; i < hauteursEtageres.Length; i++)
            {
                float y = hauteursEtageres[i];
                Cube("Etagere_" + (i + 1), n, new Vector3(0f, y, zUtile),
                     new Vector3(xInt * 2f - 0.025f, 0.025f, profondeurUtile), matAcier, true, true);
                Cube("Rebord_" + (i + 1), n, new Vector3(0f, y + 0.02f, zUtile - profondeurUtile * 0.5f + 0.006f),
                     new Vector3(xInt * 2f - 0.025f, 0.018f, 0.012f), matAcierBrosse, true, true);
            }

            Cube("Bandeau_LED", n, new Vector3(0f, yIntHaut - 0.012f, zUtile - profondeurUtile * 0.35f),
                 new Vector3(xInt * 2f - 0.12f, 0.012f, 0.018f), matLedBlanc, false, false);

            // Un peu de contenu : classeurs et mallette
            Cube("Classeur_1", n, new Vector3(-0.31f, 0.62f + 0.0125f + 0.15f, zUtile + 0.03f), new Vector3(0.055f, 0.3f, 0.23f), matClasseurBleu);
            Cube("Classeur_2", n, new Vector3(-0.245f, 0.62f + 0.0125f + 0.15f, zUtile + 0.03f), new Vector3(0.055f, 0.3f, 0.23f), matClasseurRouge);
            GameObject classeur3 = Cube("Classeur_3", n, new Vector3(-0.17f, 0.62f + 0.0125f + 0.145f, zUtile + 0.03f), new Vector3(0.055f, 0.29f, 0.23f), matClasseurBleu);
            classeur3.transform.localRotation = Quaternion.Euler(0f, 0f, -14f);
            Cube("Mallette", n, new Vector3(0.12f, yIntBas + 0.012f + 0.065f, zUtile), new Vector3(0.38f, 0.13f, 0.27f), matAcierBrosse, true, true);
            Cube("Poignee_Mallette", n, new Vector3(0.12f, yIntBas + 0.012f + 0.065f, zUtile - 0.145f), new Vector3(0.1f, 0.025f, 0.02f), matAcierFonce);

            Light interieure = Vide("Lumiere_Interieure", c, new Vector3(0f, yIntHaut - 0.08f, zUtile - 0.1f)).AddComponent<Light>();
            interieure.type = LightType.Point;
            interieure.range = 1.7f;
            interieure.intensity = 1.8f;
            interieure.color = new Color(0.85f, 0.93f, 1f);
            interieure.shadows = LightShadows.None;
            interieure.enabled = false;

            // La carte, sur l'étagère du haut, près du bord : bien éclairée et à portée de main
            CarteElectronique carte = ConstruireCarte(c, new Vector3(0.04f, hauteursEtageres[1] + 0.0125f + 0.005f, zUtile - 0.17f));

            // ---------------- Porte ----------------
            // Le pivot est sur l'arête avant gauche (vue du joueur) : la porte s'ouvre vers lui
            GameObject pivot = Vide("Pivot_Porte", c, new Vector3(-xInt, yMilieu, zAvant - EpaisseurPorte * 0.5f));
            Transform p = pivot.transform;
            float largeurPorte = xInt * 2f;
            float demiHauteurPorte = hauteurInt * 0.5f;

            Cube("Porte", p, new Vector3(largeurPorte * 0.5f, 0f, EpaisseurPorte * 0.5f),
                 new Vector3(largeurPorte, hauteurInt, EpaisseurPorte), matPeinture, false, true);
            Cube("Panneau_Avant", p, new Vector3(largeurPorte * 0.5f, 0f, -0.003f),
                 new Vector3(largeurPorte - 0.12f, hauteurInt - 0.13f, 0.006f), matAcier, false, false);

            // Gonds
            float[] hauteursGonds = { demiHauteurPorte - 0.2f, 0f, -demiHauteurPorte + 0.2f };
            for (int i = 0; i < hauteursGonds.Length; i++)
            {
                Primitive(PrimitiveType.Cylinder, "Gond_" + (i + 1), p, new Vector3(-0.012f, hauteursGonds[i], 0.012f),
                          new Vector3(0.045f, 0.09f, 0.045f), Quaternion.identity, matAcierBrosse, false, false);
                Primitive(PrimitiveType.Cylinder, "Gond_Bague_" + (i + 1), p, new Vector3(-0.012f, hauteursGonds[i] + 0.095f, 0.012f),
                          new Vector3(0.05f, 0.006f, 0.05f), Quaternion.identity, matAcierFonce, false, false);
            }

            float xCentrePorte = largeurPorte * 0.5f;

            // Plaque constructeur en laiton
            Cube("Plaque_Constructeur", p, new Vector3(xCentrePorte, demiHauteurPorte - 0.13f, -0.008f),
                 new Vector3(0.34f, 0.06f, 0.004f), matLaiton, false, false);
            CreerTexte("Texte_Plaque", p, new Vector3(xCentrePorte, demiHauteurPorte - 0.13f, -0.0105f),
                       new Vector2(0.32f, 0.05f), 0.024f, "ACHERON SÉCURITÉ  ·  AS-7", new Color(0.12f, 0.08f, 0.03f));

            // Clavier électronique
            ClavierCoffre clavier = ConstruireClavierPorte(p, new Vector3(xCentrePorte, 0.33f, -0.006f), enigme);

            // Volant de manœuvre à 3 branches
            Transform volant = ConstruireVolant(p, new Vector3(xCentrePorte, -0.17f, -0.006f));

            // Serrure de secours et étiquette d'avertissement
            Primitive(PrimitiveType.Cylinder, "Serrure_Secours", p, new Vector3(xCentrePorte, -0.4f, -0.01f),
                      new Vector3(0.036f, 0.008f, 0.036f), Quaternion.Euler(90f, 0f, 0f), matLaiton, false, false);
            Cube("Trou_Serrure", p, new Vector3(xCentrePorte, -0.4f, -0.019f), new Vector3(0.004f, 0.014f, 0.003f), matBoitierClavier, false, false);

            Cube("Etiquette_Danger", p, new Vector3(xCentrePorte, -0.6f, -0.004f), new Vector3(0.3f, 0.13f, 0.004f), matJaune, false, false);
            Cube("Bordure_Etiquette", p, new Vector3(xCentrePorte, -0.6f, -0.0025f), new Vector3(0.316f, 0.146f, 0.002f), matBoitierClavier, false, false);
            CreerTexte("Texte_Danger", p, new Vector3(xCentrePorte, -0.6f, -0.0065f), new Vector2(0.28f, 0.11f), 0.028f,
                       "ACCÈS RESTREINT\nPERSONNEL AUTORISÉ", new Color(0.05f, 0.04f, 0.02f));

            // Mécanisme au dos de la porte + pênes
            float zDos = EpaisseurPorte + 0.006f;
            Cube("Mecanisme", p, new Vector3(xCentrePorte, 0f, zDos), new Vector3(largeurPorte - 0.14f, hauteurInt - 0.18f, 0.012f), matAcierFonce, false, false);
            Cube("Tringle", p, new Vector3(largeurPorte - 0.1f, 0f, zDos + 0.012f), new Vector3(0.02f, hauteurInt - 0.3f, 0.015f), matAcierBrosse, false, false);

            float[] hauteursPenes = { demiHauteurPorte - 0.25f, 0f, -demiHauteurPorte + 0.25f };
            List<Transform> penes = new List<Transform>();
            for (int i = 0; i < hauteursPenes.Length; i++)
            {
                // Cylindre couché le long de X : il dépasse du chant de la porte quand c'est verrouillé
                GameObject pene = Primitive(PrimitiveType.Cylinder, "Pene_" + (i + 1), p,
                    new Vector3(largeurPorte - 0.03f, hauteursPenes[i], EpaisseurPorte * 0.5f),
                    new Vector3(0.035f, 0.06f, 0.035f), Quaternion.Euler(0f, 0f, 90f), matAcierBrosse, false, false);
                penes.Add(pene.transform);
            }

            // ---------------- Script ----------------
            AudioSource source = coffre.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.minDistance = 1f;
            source.maxDistance = 20f;

            CoffreFort script = coffre.AddComponent<CoffreFort>();
            DefinirReference(script, "pivotPorte", p);
            DefinirReference(script, "volant", volant);
            DefinirTableau(script, "penes", penes.ToArray());
            DefinirReference(script, "carte", carte);
            DefinirReference(script, "lumiereInterieure", interieure);
            DefinirReference(script, "source", source);

            DefinirReference(clavier, "coffre", script);
            return script;
        }

        /// <summary>Volant de manœuvre : moyeu, embase et trois branches terminées par des boules noires.</summary>
        private static Transform ConstruireVolant(Transform porte, Vector3 position)
        {
            GameObject volant = Vide("Volant", porte, position);
            Transform v = volant.transform;
            Quaternion axeZ = Quaternion.Euler(90f, 0f, 0f);   // un cylindre Unity est vertical : on l'aligne sur Z

            Primitive(PrimitiveType.Cylinder, "Embase", v, new Vector3(0f, 0f, -0.004f), new Vector3(0.17f, 0.005f, 0.17f), axeZ, matAcier, false, false);
            Primitive(PrimitiveType.Cylinder, "Moyeu", v, new Vector3(0f, 0f, -0.035f), new Vector3(0.085f, 0.03f, 0.085f), axeZ, matAcierBrosse, false, false);
            Primitive(PrimitiveType.Cylinder, "Cache_Moyeu", v, new Vector3(0f, 0f, -0.066f), new Vector3(0.05f, 0.004f, 0.05f), axeZ, matLaiton, false, false);

            for (int i = 0; i < 3; i++)
            {
                GameObject branche = Vide("Branche_" + (i + 1), v, Vector3.zero);
                branche.transform.localRotation = Quaternion.Euler(0f, 0f, i * 120f);
                Cube("Bras", branche.transform, new Vector3(0f, 0.09f, -0.045f), new Vector3(0.022f, 0.15f, 0.022f), matAcierBrosse, false, false);
                Primitive(PrimitiveType.Sphere, "Boule", branche.transform, new Vector3(0f, 0.17f, -0.045f),
                          Vector3.one * 0.042f, Quaternion.identity, matBoitierClavier, false, false);
            }

            return v;
        }

        /// <summary>
        /// Clavier électronique encastré dans la porte :
        ///   Clavier (ClavierCoffre + AudioSource)
        ///     ├─ Cadre (acier), Boitier (plastique noir)
        ///     ├─ Voyant_Rouge / Voyant_Vert + texte "ACCÈS CODÉ"
        ///     ├─ Ecran LCD rétroéclairé + texte de saisie
        ///     ├─ Touche_1 ... Touche_9, Touche_C, Touche_0, Touche_V
        ///     └─ Haut-parleur (fentes)
        /// </summary>
        private static ClavierCoffre ConstruireClavierPorte(Transform porte, Vector3 position, GestionnaireEnigmeMorse enigme)
        {
            GameObject clavier = Vide("Clavier", porte, position);
            Transform k = clavier.transform;

            Cube("Cadre", k, new Vector3(0f, 0f, -0.006f), new Vector3(0.25f, 0.38f, 0.012f), matAcierBrosse, false, false);
            Cube("Boitier", k, new Vector3(0f, 0f, -0.014f), new Vector3(0.23f, 0.36f, 0.02f), matBoitierClavier, false, false);
            float zFace = -0.024f;   // face avant du boîtier

            // Voyants d'état
            GameObject rouge = Primitive(PrimitiveType.Sphere, "Voyant_Rouge", k, new Vector3(-0.085f, 0.155f, zFace),
                                         Vector3.one * 0.014f, Quaternion.identity, matVoyantRouge, false, false);
            GameObject vert = Primitive(PrimitiveType.Sphere, "Voyant_Vert", k, new Vector3(-0.06f, 0.155f, zFace),
                                        Vector3.one * 0.014f, Quaternion.identity, matVoyantVert, false, false);
            CreerTexte("Texte_Acces", k, new Vector3(0.035f, 0.155f, zFace - 0.001f), new Vector2(0.13f, 0.018f), 0.012f,
                       "ACCÈS CODÉ", new Color(0.62f, 0.66f, 0.64f));

            // Écran LCD
            Cube("Cadre_Ecran", k, new Vector3(0f, 0.105f, zFace + 0.001f), new Vector3(0.19f, 0.062f, 0.004f), matAcierFonce, false, false);
            Cube("Fond_Ecran", k, new Vector3(0f, 0.105f, zFace - 0.001f), new Vector3(0.176f, 0.048f, 0.003f), matLCD, false, false);
            TextMeshPro ecran = CreerTexte("Ecran", k, new Vector3(0f, 0.105f, zFace - 0.003f), new Vector2(0.166f, 0.04f), 0.032f,
                                           "________", new Color(0.55f, 1f, 0.65f));

            // 12 touches : 1-9, puis C, 0, OK
            string[] valeurs = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "C", "0", "V" };
            List<ToucheClavier> touches = new List<ToucheClavier>();
            const float pasX = 0.06f;
            const float pasY = 0.05f;

            for (int i = 0; i < valeurs.Length; i++)
            {
                int colonne = i % 3;
                int ligne = i / 3;
                Vector3 pos = new Vector3((colonne - 1) * pasX, 0.045f - ligne * pasY, zFace - 0.007f);

                string etiquette = valeurs[i] == "V" ? "OK" : valeurs[i];
                Material materiau = valeurs[i] == "C" ? matToucheEffacer : valeurs[i] == "V" ? matToucheValider : matToucheCaoutchouc;
                touches.Add(CreerTouche(k, valeurs[i], etiquette, pos, materiau));
            }

            // Haut-parleur
            for (int i = 0; i < 4; i++)
            {
                Cube("Fente_HP_" + (i + 1), k, new Vector3(0f, -0.152f - i * 0.007f, zFace - 0.0005f),
                     new Vector3(0.07f, 0.0025f, 0.002f), matAcierFonce, false, false);
            }

            AudioSource source = clavier.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;

            ClavierCoffre script = clavier.AddComponent<ClavierCoffre>();
            DefinirReference(script, "enigme", enigme);
            DefinirReference(script, "ecran", ecran);
            DefinirReference(script, "voyantRouge", rouge.GetComponent<Renderer>());
            DefinirReference(script, "voyantVert", vert.GetComponent<Renderer>());
            DefinirTableau(script, "touches", touches.ToArray());
            DefinirString(script, "codeDeSecours", OutilsMorse.CodeAscii(MotSecret));
            return script;
        }

        /// <summary>
        /// Une touche appuyable au doigt :
        ///   Touche_7 (BoxCollider + XRSimpleInteractable + XRPokeFilter + AudioSource + ToucheClavier)
        ///     └─ Visuel (vide, c'est lui qui s'enfonce)
        ///          ├─ Capuchon (la touche en caoutchouc)
        ///          └─ Etiquette (le chiffre, rétroéclairé)
        /// </summary>
        private static ToucheClavier CreerTouche(Transform parent, string valeur, string etiquette, Vector3 position, Material materiau)
        {
            GameObject touche = Vide("Touche_" + valeur, parent, position);
            Vector3 taille = new Vector3(0.048f, 0.04f, 0.014f);

            // Collider immobile ; le doigt pousse vers la porte (+Z local)
            BoxCollider collider = touche.AddComponent<BoxCollider>();
            collider.size = new Vector3(taille.x, taille.y, 0.012f);

            GameObject visuel = Vide("Visuel", touche.transform, Vector3.zero);
            Cube("Capuchon", visuel.transform, Vector3.zero, taille, materiau, false, false);
            CreerTexte("Etiquette", visuel.transform, new Vector3(0f, 0f, -taille.z * 0.5f - 0.0008f), new Vector2(0.044f, 0.034f),
                       etiquette.Length > 1 ? 0.018f : 0.024f, etiquette, new Color(0.82f, 0.97f, 0.86f));

            ToucheClavier script = touche.AddComponent<ToucheClavier>();
            DefinirString(script, "valeur", valeur);
            DefinirReference(script, "visuel", visuel.transform);

            AudioSource source = touche.GetComponent<AudioSource>();
            if (source != null)
            {
                source.playOnAwake = false;
                source.spatialBlend = 1f;
                source.minDistance = 0.5f;
                source.maxDistance = 8f;
            }

            // Filtre poke : appui vers l'intérieur de la porte (+Z local)
            XRSimpleInteractable interactable = touche.GetComponent<XRSimpleInteractable>();
            XRPokeFilter filtre = touche.GetComponent<XRPokeFilter>();
            SerializedObject so = new SerializedObject(filtre);
            so.FindProperty("m_Interactable").objectReferenceValue = interactable;
            so.FindProperty("m_PokeCollider").objectReferenceValue = collider;
            so.FindProperty("m_PokeConfiguration.m_UseConstant").boolValue = true;

            // Selon la version du XR Interaction Toolkit, l'axe +Z s'appelle "Z" ou "PositiveZ"
            SerializedProperty direction = so.FindProperty("m_PokeConfiguration.m_ConstantValue.m_PokeDirection");
            int indexZ = Array.IndexOf(direction.enumNames, "Z");
            if (indexZ < 0) indexZ = Array.IndexOf(direction.enumNames, "PositiveZ");
            if (indexZ >= 0) direction.enumValueIndex = indexZ;
            else Debug.LogWarning("[Labo] Axe +Z introuvable dans XRPokeFilter (valeurs : " +
                                  string.Join(", ", direction.enumNames) + ") : règle Poke Direction à la main.");

            so.FindProperty("m_PokeConfiguration.m_ConstantValue.m_EnablePokeAngleThreshold").boolValue = true;
            so.FindProperty("m_PokeConfiguration.m_ConstantValue.m_PokeAngleThreshold").floatValue = 50f;
            so.ApplyModifiedPropertiesWithoutUndo();

            return script;
        }

        /// <summary>La carte électronique : un petit circuit imprimé attrapable à la main.</summary>
        private static CarteElectronique ConstruireCarte(Transform parent, Vector3 position)
        {
            GameObject carte = Cube("Carte_Electronique", parent, position, new Vector3(0.14f, 0.008f, 0.09f), matCarte, false, true);

            // Composants : quelques bosses pour que ça ne fasse pas "boîte plate"
            Cube("Puce", carte.transform, new Vector3(0.015f, 0.6f, 0f), new Vector3(0.25f, 1.2f, 0.3f), matBoitierClavier, false, false);
            Cube("Puce_2", carte.transform, new Vector3(0.25f, 0.6f, -0.25f), new Vector3(0.14f, 1f, 0.18f), matBoitierClavier, false, false);
            Cube("Contacts_Dores", carte.transform, new Vector3(-0.44f, 0.15f, 0f), new Vector3(0.1f, 0.3f, 0.8f), matLaiton, false, false);
            Cube("Connecteur", carte.transform, new Vector3(-0.3f, 0.6f, 0f), new Vector3(0.1f, 1.2f, 0.6f), matAcierBrosse, false, false);
            GameObject led = Cube("Led", carte.transform, new Vector3(0.33f, 0.9f, 0.3f), new Vector3(0.1f, 1.5f, 0.15f), matLed, false, false);

            CarteElectronique script = carte.AddComponent<CarteElectronique>();
            DefinirReference(script, "led", led.GetComponent<Renderer>());

            // XRGrabInteractable et Rigidbody sont ajoutés automatiquement ([RequireComponent])
            Rigidbody corps = carte.GetComponent<Rigidbody>();
            if (corps != null)
            {
                corps.mass = 0.1f;
                corps.isKinematic = true;
                corps.useGravity = false;
            }

            XRGrabInteractable grab = carte.GetComponent<XRGrabInteractable>();
            if (grab != null)
            {
                grab.useDynamicAttach = true;
                grab.enabled = false;   // déverrouillée à l'ouverture du coffre
            }

            return script;
        }

        // ====================================================================
        // Ambiance
        // ====================================================================

        private static void ConstruireEclairageAmbiant(Transform parent, List<Transform> murs, Vector3 centre)
        {
            GameObject groupe = Vide("Neons", parent, Vector3.zero);

            for (int i = 0; i < murs.Count; i++)
            {
                Transform mur = murs[i];
                Vector3 normale = NormaleInterieure(mur, centre);

                // Néon suspendu un peu en avant du mur, assez haut
                Vector3 position = PointSurMur(mur, centre, 0f, 3.4f, 1.6f);
                GameObject neon = Vide("Neon_" + (i + 1), groupe.transform, position);
                neon.transform.rotation = Quaternion.LookRotation(-normale, Vector3.up);

                Cube("Armature", neon.transform, new Vector3(0f, 0.06f, 0f), new Vector3(1.9f, 0.08f, 0.16f), matMetal);
                GameObject tube = Cube("Tube", neon.transform, Vector3.zero, new Vector3(1.75f, 0.07f, 0.07f), matNeon, false, false);

                // Tiges de suspension
                Cube("Tige_G", neon.transform, new Vector3(-0.7f, 0.5f, 0f), new Vector3(0.03f, 0.9f, 0.03f), matMetal);
                Cube("Tige_D", neon.transform, new Vector3(0.7f, 0.5f, 0f), new Vector3(0.03f, 0.9f, 0.03f), matMetal);

                Light lumiere = Vide("Lumiere", neon.transform, new Vector3(0f, -0.15f, 0f)).AddComponent<Light>();
                lumiere.type = LightType.Point;
                lumiere.range = 9f;
                lumiere.intensity = 2.2f;
                lumiere.color = new Color(0.75f, 0.92f, 1f);
                lumiere.shadows = LightShadows.None;

                AudioSource gresillement = neon.AddComponent<AudioSource>();
                gresillement.playOnAwake = false;
                gresillement.loop = true;
                gresillement.spatialBlend = 1f;
                gresillement.minDistance = 1.5f;
                gresillement.maxDistance = 14f;

                NeonGresillant script = neon.AddComponent<NeonGresillant>();
                DefinirReference(script, "tube", tube.GetComponent<Renderer>());
                DefinirReference(script, "lumiere", lumiere);
                DefinirReference(script, "sourceGresillement", gresillement);
            }
        }

        private static void ConstruireArcs(Transform parent, List<Transform> murs, Vector3 centre)
        {
            GameObject groupe = Vide("Arcs_Electriques", parent, Vector3.zero);
            int nombre = Mathf.Min(3, murs.Count);

            for (int i = 0; i < nombre; i++)
            {
                Transform mur = murs[(i * 2) % murs.Count];
                Vector3 normale = NormaleInterieure(mur, centre);
                float decalage = (i - 1) * 2.2f;

                Vector3 position = PointSurMur(mur, centre, decalage, 2.5f, 0.3f);
                GameObject arc = Vide("Arc_" + (i + 1), groupe.transform, position);
                arc.transform.rotation = Quaternion.LookRotation(-normale, Vector3.up);

                // Boîtier éventré d'où part l'arc
                Cube("Boitier", arc.transform, new Vector3(0f, 0f, 0.06f), new Vector3(0.3f, 0.4f, 0.12f), matCoffre);
                Cube("Capot_Arrache", arc.transform, new Vector3(0.2f, -0.12f, -0.02f), new Vector3(0.28f, 0.3f, 0.02f), matMetal);

                GameObject borneA = Vide("Borne_A", arc.transform, new Vector3(-0.07f, 0.1f, -0.03f));
                GameObject borneB = Vide("Borne_B", arc.transform, new Vector3(0.07f, -0.08f, -0.03f));
                Cube("Plot_A", borneA.transform, Vector3.zero, new Vector3(0.03f, 0.03f, 0.03f), matMetal, true, false);
                Cube("Plot_B", borneB.transform, Vector3.zero, new Vector3(0.03f, 0.03f, 0.03f), matMetal, true, false);

                LineRenderer trait = arc.AddComponent<LineRenderer>();
                trait.sharedMaterial = matArc;
                trait.widthMultiplier = 0.012f;
                trait.useWorldSpace = true;
                trait.numCapVertices = 2;
                trait.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                trait.receiveShadows = false;

                Light flash = Vide("Flash", arc.transform, new Vector3(0f, 0f, -0.1f)).AddComponent<Light>();
                flash.type = LightType.Point;
                flash.range = 5f;
                flash.intensity = 4f;
                flash.color = new Color(0.7f, 0.85f, 1f);
                flash.shadows = LightShadows.None;
                flash.enabled = false;

                AudioSource source = arc.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 1f;
                source.minDistance = 1f;
                source.maxDistance = 20f;

                ArcElectrique script = arc.AddComponent<ArcElectrique>();
                DefinirReference(script, "depart", borneA.transform);
                DefinirReference(script, "arrivee", borneB.transform);
                DefinirReference(script, "flash", flash);
                DefinirReference(script, "source", source);
            }
        }

        private static void ConstruireFondSonore(Transform parent, Vector3 centre)
        {
            GameObject ambiance = Vide("Fond_Sonore", parent, centre + Vector3.up * 1.6f);

            AudioSource fond = ambiance.AddComponent<AudioSource>();
            fond.playOnAwake = false;
            fond.loop = true;
            fond.spatialBlend = 0f;

            GameObject ponctuel = Vide("Bruits_Isoles", ambiance.transform, Vector3.zero);
            AudioSource source = ponctuel.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0.6f;
            source.minDistance = 3f;
            source.maxDistance = 30f;

            AmbianceLabo script = ambiance.AddComponent<AmbianceLabo>();
            DefinirReference(script, "sourceFond", fond);
            DefinirReference(script, "sourcePonctuelle", source);
        }

        /// <summary>
        /// Repère les cuves/capsules déjà posées dans la scène (sci-fi_lab_cell, capsule, monster...)
        /// et leur ajoute bulles, lumière verdâtre et soubresauts.
        /// </summary>
        private static void BrancherCuves(Transform parent, Transform salle)
        {
            GameObject groupe = Vide("Cuves", parent, Vector3.zero);
            int trouvees = 0;

            foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (t == null || t.IsChildOf(groupe.transform)) continue;
                if (!EstUneCuve(t.name)) continue;

                // On ne garde que la racine du modèle, pas chacun de ses sous-maillages
                if (AncetreEstUneCuve(t)) continue;
                if (t.GetComponentInParent<CuveCreature>() != null) continue;

                GameObject cuve = Vide("Cuve_" + t.name, groupe.transform, t.position + Vector3.up * 1f);

                Light lumiere = Vide("Lumiere_Cuve", cuve.transform, Vector3.zero).AddComponent<Light>();
                lumiere.type = LightType.Point;
                lumiere.range = 6f;
                lumiere.intensity = 1.4f;
                lumiere.color = new Color(0.25f, 0.95f, 0.6f);
                lumiere.shadows = LightShadows.None;

                AudioSource source = cuve.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = true;
                source.spatialBlend = 1f;

                CuveCreature script = cuve.AddComponent<CuveCreature>();
                DefinirReference(script, "creature", t);
                DefinirReference(script, "lumiereCuve", lumiere);
                DefinirReference(script, "source", source);

                trouvees++;
                if (trouvees >= 4) break;
            }

            if (trouvees == 0)
            {
                Debug.LogWarning("[Labo] Aucune cuve reconnue dans la scène : ajoute le composant CuveCreature à la main sur tes capsules.");
            }
        }

        /// <summary>Vrai si un des parents de cet objet est déjà reconnu comme une cuve.</summary>
        private static bool AncetreEstUneCuve(Transform t)
        {
            Transform parent = t.parent;
            while (parent != null)
            {
                if (EstUneCuve(parent.name)) return true;
                parent = parent.parent;
            }
            return false;
        }

        /// <summary>Vrai si le nom ressemble à celui d'une cuve, d'une capsule ou d'une créature.</summary>
        private static bool EstUneCuve(string nom)
        {
            string n = nom.ToLowerInvariant();
            string[] motsCles = { "cell", "capsule", "monster", "aquatomech", "alien" };
            foreach (string mot in motsCles)
            {
                if (n.Contains(mot)) return true;
            }
            return false;
        }

        // ====================================================================
        // Repérage de la salle et placement sur les murs
        // ====================================================================

        internal static Transform TrouverSalle()
        {
            GameObject salle = GameObject.Find(NomSalle);
            if (salle == null)
            {
                EditorUtility.DisplayDialog("Salle introuvable",
                    "Aucun objet nommé \"" + NomSalle + "\" dans la scène ouverte.\n\n" +
                    "Ouvre la scène SandBox_Baptiste puis relance le menu.", "OK");
                return null;
            }
            return salle.transform;
        }

        internal static List<Transform> ListerMurs(Transform salle)
        {
            List<Transform> murs = new List<Transform>();
            foreach (Transform enfant in salle)
            {
                if (enfant.name.ToLowerInvariant().Contains("wall")) murs.Add(enfant);
            }

            if (murs.Count == 0) Debug.LogWarning("[Labo] Aucun mur (\"Wall...\") trouvé sous " + salle.name + ".");
            return murs;
        }

        internal static Transform TrouverMur(Transform salle, string nom)
        {
            Transform mur = salle.Find(nom);
            if (mur != null) return mur;

            List<Transform> murs = ListerMurs(salle);
            if (murs.Count > 0)
            {
                Debug.LogWarning("[Labo] Mur \"" + nom + "\" introuvable : j'utilise \"" + murs[0].name + "\" à la place.");
                return murs[0];
            }
            return null;
        }

        /// <summary>Centre approximatif de la salle (moyenne des murs), ramené au sol.</summary>
        internal static Vector3 CentreSalle(Transform salle)
        {
            List<Transform> murs = ListerMurs(salle);
            if (murs.Count == 0) return new Vector3(salle.position.x, HauteurSol, salle.position.z);

            Vector3 somme = Vector3.zero;
            foreach (Transform mur in murs) somme += mur.position;
            Vector3 centre = somme / murs.Count;
            return new Vector3(centre.x, HauteurSol, centre.z);
        }

        /// <summary>
        /// Direction qui part du mur vers l'intérieur de la salle.
        /// Un mur est un cube étiré : son axe X local traverse l'épaisseur.
        /// </summary>
        internal static Vector3 NormaleInterieure(Transform mur, Vector3 centre)
        {
            if (mur == null) return Vector3.forward;

            Vector3 versCentre = centre - mur.position;
            versCentre.y = 0f;

            Vector3 normale = mur.right;
            normale.y = 0f;
            normale.Normalize();

            return Vector3.Dot(normale, versCentre) >= 0f ? normale : -normale;
        }

        /// <summary>
        /// Un point devant un mur : "decalage" le long du mur, "hauteur" au-dessus du sol,
        /// "recul" vers l'intérieur de la salle à partir de la face du mur.
        /// </summary>
        internal static Vector3 PointSurMur(Transform mur, Vector3 centre, float decalage, float hauteur, float recul)
        {
            if (mur == null) return centre + Vector3.up * hauteur;

            Vector3 normale = NormaleInterieure(mur, centre);
            Vector3 leLongDuMur = Vector3.Cross(Vector3.up, normale).normalized;
            float demiEpaisseur = mur.lossyScale.x * 0.5f;

            Vector3 surface = mur.position + normale * demiEpaisseur;
            return new Vector3(surface.x, HauteurSol + hauteur, surface.z)
                 + leLongDuMur * decalage
                 + normale * recul;
        }

        /// <summary>Crée un objet vide placé devant un mur et tourné face à l'intérieur de la salle.</summary>
        internal static GameObject PlacerContreMur(string nom, Transform parent, Transform mur, Vector3 centre,
                                                  float decalage, float hauteur, float recul)
        {
            GameObject go = new GameObject(nom);
            go.transform.SetParent(parent, false);

            if (mur == null)
            {
                go.transform.position = centre + Vector3.up * hauteur;
                return go;
            }

            Vector3 normale = NormaleInterieure(mur, centre);
            go.transform.position = PointSurMur(mur, centre, decalage, hauteur, recul);
            // -Z local pointe vers le mur, donc +Z local vers le joueur
            go.transform.rotation = Quaternion.LookRotation(-normale, Vector3.up);
            return go;
        }

        internal static GameObject ChargerModele(string nom)
        {
            string chemin = DossierModeles + "/" + nom + ".glb";
            GameObject modele = AssetDatabase.LoadAssetAtPath<GameObject>(chemin);
            if (modele == null) Debug.LogWarning("[Labo] Modèle introuvable : " + chemin);
            return modele;
        }

        internal static void PoserModele(GameObject modele, Transform parent, Vector3 position, float echelle, string nom)
        {
            if (modele == null) return;

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(modele, parent);
            instance.name = nom;
            instance.transform.localPosition = position;
            instance.transform.localScale = Vector3.one * echelle;
            instance.transform.localRotation = Quaternion.Euler(0f, UnityEngine.Random.Range(-180f, 180f), 0f);
        }

        // ====================================================================
        // Matériaux
        // ====================================================================

        private static void CreerMateriaux()
        {
            CreerDossier(DossierLabo);
            CreerDossier(DossierMateriaux);
            matMetal        = Materiau("M_Labo_Metal", new Color(0.33f, 0.35f, 0.37f), 0.55f, 0.85f);
            matLampeEteinte = Materiau("M_Labo_Lampe", new Color(0.06f, 0.05f, 0.04f), 0.8f, 0f, Color.black);
            matAbatJour     = Materiau("M_Labo_AbatJour", new Color(0.15f, 0.19f, 0.16f), 0.55f, 0.35f);
            matCableLampe   = Materiau("M_Labo_CableLampe", new Color(0.03f, 0.03f, 0.03f), 0.3f, 0f);

            // Coffre-fort
            matPeinture         = Materiau("M_Coffre_Peinture", new Color(0.13f, 0.17f, 0.15f), 0.45f, 0.35f);
            matAcier            = Materiau("M_Coffre_Acier", new Color(0.2f, 0.21f, 0.22f), 0.55f, 0.85f);
            matAcierBrosse      = Materiau("M_Coffre_AcierBrosse", new Color(0.5f, 0.51f, 0.53f), 0.72f, 0.95f);
            matAcierFonce       = Materiau("M_Coffre_AcierFonce", new Color(0.07f, 0.075f, 0.08f), 0.4f, 0.7f);
            matFeutre           = Materiau("M_Coffre_Feutre", new Color(0.1f, 0.085f, 0.08f), 0.05f, 0f);
            matLaiton           = Materiau("M_Coffre_Laiton", new Color(0.62f, 0.46f, 0.2f), 0.65f, 0.9f);
            matJaune            = Materiau("M_Coffre_Jaune", new Color(0.78f, 0.62f, 0.06f), 0.3f, 0f);
            matBoitierClavier   = Materiau("M_Coffre_Boitier", new Color(0.025f, 0.025f, 0.028f), 0.45f, 0.1f);
            matLCD              = Materiau("M_Coffre_LCD", new Color(0.03f, 0.09f, 0.05f), 0.9f, 0f, new Color(0.04f, 0.22f, 0.09f));
            matToucheCaoutchouc = Materiau("M_Coffre_Touche", new Color(0.09f, 0.09f, 0.095f), 0.25f, 0f);
            matToucheEffacer    = Materiau("M_Coffre_ToucheC", new Color(0.42f, 0.07f, 0.05f), 0.3f, 0f);
            matToucheValider    = Materiau("M_Coffre_ToucheOK", new Color(0.07f, 0.32f, 0.11f), 0.3f, 0f);
            matVoyantRouge      = Materiau("M_Coffre_VoyantRouge", new Color(0.35f, 0.03f, 0.02f), 0.9f, 0f, new Color(1f, 0.1f, 0.06f) * 3f);
            matVoyantVert       = Materiau("M_Coffre_VoyantVert", new Color(0.03f, 0.25f, 0.06f), 0.9f, 0f, Color.black);
            matLedBlanc         = Materiau("M_Coffre_LedBlanc", new Color(0.8f, 0.85f, 0.9f), 0.8f, 0f, new Color(0.8f, 0.9f, 1f) * 1.6f);
            matClasseurBleu     = Materiau("M_Coffre_ClasseurBleu", new Color(0.06f, 0.1f, 0.22f), 0.3f, 0f);
            matClasseurRouge    = Materiau("M_Coffre_ClasseurRouge", new Color(0.3f, 0.05f, 0.05f), 0.3f, 0f);
            matCoffre       = Materiau("M_Labo_Coffre", new Color(0.16f, 0.17f, 0.18f), 0.4f, 0.7f);
            matNeon         = Materiau("M_Labo_Neon", new Color(0.85f, 0.95f, 1f), 0.7f, 0f, new Color(0.75f, 0.92f, 1f) * 2f);
            matArc          = MateriauNonEclaire("M_Labo_Arc", new Color(0.75f, 0.88f, 1f) * 3f);
            matCarte        = Materiau("M_Labo_CarteCircuit", new Color(0.08f, 0.42f, 0.18f), 0.6f, 0.1f);
            matLed          = Materiau("M_Labo_Led", new Color(0.3f, 1f, 0.5f), 0.8f, 0f, new Color(0.3f, 1f, 0.5f) * 3f);
        }

        internal static Material Materiau(string nom, Color couleur, float lissage, float metallique, Color? emission = null)
        {
            string chemin = DossierMateriaux + "/" + nom + ".mat";
            Material existant = AssetDatabase.LoadAssetAtPath<Material>(chemin);
            if (existant != null) return existant;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");

            Material mat = new Material(shader) { color = couleur };
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", lissage);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallique);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", couleur);

            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }

            AssetDatabase.CreateAsset(mat, chemin);
            return mat;
        }

        internal static Material MateriauNonEclaire(string nom, Color couleur)
        {
            string chemin = DossierMateriaux + "/" + nom + ".mat";
            Material existant = AssetDatabase.LoadAssetAtPath<Material>(chemin);
            if (existant != null) return existant;

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Color");

            Material mat = new Material(shader) { color = couleur };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", couleur);

            AssetDatabase.CreateAsset(mat, chemin);
            return mat;
        }

        internal static void CreerDossier(string chemin)
        {
            if (AssetDatabase.IsValidFolder(chemin)) return;

            string parent = Path.GetDirectoryName(chemin).Replace('\\', '/');
            CreerDossier(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(chemin));
        }

        // ====================================================================
        // Outils de construction
        // ====================================================================

        internal static void Remplacer(string nomRacine)
        {
            GameObject ancien = GameObject.Find(nomRacine);
            while (ancien != null)
            {
                Undo.DestroyObjectImmediate(ancien);
                ancien = GameObject.Find(nomRacine);
            }
        }

        internal static void MarquerScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
        }

        internal static GameObject Vide(string nom, Transform parent, Vector3 position)
        {
            GameObject go = new GameObject(nom);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            return go;
        }

        internal static GameObject Cube(string nom, Transform parent, Vector3 positionLocale, Vector3 taille, Material materiau,
                                       bool statique = true, bool avecCollider = false)
        {
            return Primitive(PrimitiveType.Cube, nom, parent, positionLocale, taille, Quaternion.identity, materiau, statique, avecCollider);
        }

        internal static GameObject Primitive(PrimitiveType type, string nom, Transform parent, Vector3 positionLocale,
                                            Vector3 echelle, Quaternion rotationLocale, Material materiau,
                                            bool statique, bool avecCollider)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = nom;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = positionLocale;
            go.transform.localRotation = rotationLocale;
            go.transform.localScale = echelle;
            if (materiau != null) go.GetComponent<Renderer>().sharedMaterial = materiau;

            if (!avecCollider)
            {
                Collider collider = go.GetComponent<Collider>();
                if (collider != null) Object.DestroyImmediate(collider);
            }

            if (statique)
            {
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic);
            }

            return go;
        }

        /// <summary>
        /// Texte 3D (TextMeshPro) lisible depuis le côté -Z du parent, c'est-à-dire côté joueur.
        /// "hauteurLettres" est la hauteur visée des caractères en mètres ; la taille est réduite
        /// automatiquement si le texte ne tient pas dans le cadre.
        /// </summary>
        internal static TextMeshPro CreerTexte(string nom, Transform parent, Vector3 positionLocale, Vector2 taille,
                                              float hauteurLettres, string contenu = "", Color? couleur = null)
        {
            GameObject go = new GameObject(nom);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = positionLocale;
            go.transform.localRotation = Quaternion.identity;   // un TextMeshPro se lit depuis son côté -Z

            TextMeshPro texte = go.AddComponent<TextMeshPro>();
            texte.text = contenu;
            texte.rectTransform.sizeDelta = taille;
            texte.alignment = TextAlignmentOptions.Center;
            texte.color = couleur ?? new Color(0.55f, 1f, 0.65f);

            // En TextMeshPro 3D, une taille de police de 10 donne des lettres d'environ 1 m
            texte.enableAutoSizing = true;
            texte.fontSizeMax = hauteurLettres * 10f;
            texte.fontSizeMin = hauteurLettres * 2f;
            texte.fontSize = texte.fontSizeMax;
            texte.margin = Vector4.zero;
            return texte;
        }

        // --- Remplissage des champs [SerializeField] privés ---

        internal static void DefinirReference(Object cible, string champ, Object valeur)
        {
            SerializedObject so = new SerializedObject(cible);
            SerializedProperty prop = TrouverPropriete(so, champ);
            if (prop == null) return;
            prop.objectReferenceValue = valeur;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void DefinirTableau(Object cible, string champ, Object[] valeurs)
        {
            SerializedObject so = new SerializedObject(cible);
            SerializedProperty prop = TrouverPropriete(so, champ);
            if (prop == null) return;
            prop.arraySize = valeurs.Length;
            for (int i = 0; i < valeurs.Length; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = valeurs[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void DefinirFloat(Object cible, string champ, float valeur)
        {
            SerializedObject so = new SerializedObject(cible);
            SerializedProperty prop = TrouverPropriete(so, champ);
            if (prop == null) return;
            prop.floatValue = valeur;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void DefinirString(Object cible, string champ, string valeur)
        {
            SerializedObject so = new SerializedObject(cible);
            SerializedProperty prop = TrouverPropriete(so, champ);
            if (prop == null) return;
            prop.stringValue = valeur;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static SerializedProperty TrouverPropriete(SerializedObject so, string champ)
        {
            SerializedProperty prop = so.FindProperty(champ);
            if (prop == null) Debug.LogError("[Labo] Champ '" + champ + "' introuvable sur " + so.targetObject.GetType().Name);
            return prop;
        }

        /// <summary>Branche un UnityEvent d'un composant sur une méthode publique d'un autre (persistant, visible dans l'Inspector).</summary>
        internal static void BrancherEvenement(Component source, string nomEvenement, Component cible, string methode)
        {
            if (source == null || cible == null) return;

            SerializedObject so = new SerializedObject(source);
            SerializedProperty evenement = so.FindProperty(nomEvenement);
            if (evenement == null)
            {
                Debug.LogWarning("[Labo] Événement '" + nomEvenement + "' introuvable sur " + source.GetType().Name);
                return;
            }

            SerializedProperty appels = evenement.FindPropertyRelative("m_PersistentCalls.m_Calls");
            appels.arraySize += 1;
            SerializedProperty appel = appels.GetArrayElementAtIndex(appels.arraySize - 1);
            appel.FindPropertyRelative("m_Target").objectReferenceValue = cible;
            appel.FindPropertyRelative("m_TargetAssemblyTypeName").stringValue = cible.GetType().AssemblyQualifiedName;
            appel.FindPropertyRelative("m_MethodName").stringValue = methode;
            appel.FindPropertyRelative("m_Mode").enumValueIndex = 1;      // Void
            appel.FindPropertyRelative("m_CallState").enumValueIndex = 2; // RuntimeOnly
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
