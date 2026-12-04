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
        private const string NomMurLampes = "Wall1 (1)";   // mur où s'affiche le message morse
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
        private const float PasLampe = 0.26f;          // espacement entre deux lampes d'une même lettre
        private const float EcartEntreLettres = 0.62f; // espacement entre deux groupes de lettres
        private const float HauteurLampes = 2.0f;      // hauteur des lampes au-dessus du sol

        private static Material matPanneau, matMetal, matLampeEteinte, matEcran, matCoffre,
                                matPorteCoffre, matTouche, matNeon, matArc, matCarte, matLed;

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

            Transform murLampes = TrouverMur(salle, NomMurLampes);
            Transform murCoffre = TrouverMur(salle, NomMurCoffre);
            Vector3 centre = CentreSalle(salle);

            LampeMorse[] lampes = ConstruirePanneauLampes(racine.transform, murLampes, centre);
            GestionnaireEnigmeMorse gestionnaire = racine.AddComponent<GestionnaireEnigmeMorse>();
            DefinirTableau(gestionnaire, "lampes", lampes);

            CoffreFort coffre = ConstruireCoffre(racine.transform, murCoffre, centre, out CarteElectronique carte);
            ClavierCoffre clavier = ConstruireClavier(racine.transform, murCoffre, centre, gestionnaire, coffre);

            // Quand le coffre s'ouvre, les lampes s'arrêtent
            BrancherEvenement(coffre, "OnCoffreOuvert", gestionnaire, "QuandEnigmeResolue");

            MarquerScene();
            Selection.activeGameObject = racine;

            Debug.Log("[Labo] Énigme générée : " + OutilsMorse.Resume(MotSecret) +
                      "\nLe joueur doit taper " + OutilsMorse.CodeAscii(MotSecret) + " sur le clavier du coffre." +
                      "\nTu peux déplacer tout le bloc en bougeant l'objet \"" + RacineEnigme + "\".", racine);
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
        // Panneau des 8 lampes
        // ====================================================================

        /// <summary>
        /// Construit le panneau mural : une lampe par symbole morse, groupées par lettre.
        /// GEII donne 4 groupes : [3 lampes] [1 lampe] [2 lampes] [2 lampes].
        /// Les espaces entre groupes montrent au joueur où une lettre se termine.
        /// </summary>
        private static LampeMorse[] ConstruirePanneauLampes(Transform parent, Transform mur, Vector3 centre)
        {
            List<List<SymboleMorse>> lettres = OutilsMorse.Lettres(MotSecret);

            // Largeur totale du panneau
            float largeur = 0f;
            for (int l = 0; l < lettres.Count; l++)
            {
                largeur += (lettres[l].Count - 1) * PasLampe;
                if (l < lettres.Count - 1) largeur += EcartEntreLettres;
            }

            GameObject panneau = PlacerContreMur("Panneau_Lampes", parent, mur, centre, 0f, HauteurLampes, 0.28f);
            Transform p = panneau.transform;

            // Plaque de fond
            Cube("Plaque", p, new Vector3(0f, 0f, 0f), new Vector3(largeur + 0.55f, 0.55f, 0.06f), matPanneau);
            Cube("Rail_Haut", p, new Vector3(0f, 0.3f, -0.01f), new Vector3(largeur + 0.6f, 0.05f, 0.09f), matMetal);
            Cube("Rail_Bas", p, new Vector3(0f, -0.3f, -0.01f), new Vector3(largeur + 0.6f, 0.05f, 0.09f), matMetal);

            List<LampeMorse> lampes = new List<LampeMorse>();
            float x = -largeur * 0.5f;
            int numero = 1;

            for (int l = 0; l < lettres.Count; l++)
            {
                GameObject groupe = Vide("Lettre_" + (l + 1), p, new Vector3(0f, 0f, 0f));

                for (int s = 0; s < lettres[l].Count; s++)
                {
                    lampes.Add(CreerLampe(groupe.transform, "Lampe_" + numero, new Vector3(x, 0f, -0.08f)));
                    numero++;
                    if (s < lettres[l].Count - 1) x += PasLampe;
                }

                // Petit séparateur vertical entre deux lettres
                if (l < lettres.Count - 1)
                {
                    Cube("Separateur_" + (l + 1), p, new Vector3(x + EcartEntreLettres * 0.5f, 0f, -0.04f),
                         new Vector3(0.02f, 0.42f, 0.06f), matMetal);
                    x += EcartEntreLettres;
                }
            }

            return lampes.ToArray();
        }

        /// <summary>Une lampe : culot métallique + ampoule émissive + halo + son de relais.</summary>
        private static LampeMorse CreerLampe(Transform parent, string nom, Vector3 position)
        {
            GameObject lampe = Vide(nom, parent, position);
            Transform t = lampe.transform;

            // Culot et grille de protection
            Primitive(PrimitiveType.Cylinder, "Culot", t, new Vector3(0f, 0f, 0.05f), new Vector3(0.13f, 0.03f, 0.13f),
                      Quaternion.Euler(90f, 0f, 0f), matMetal, true, false);

            GameObject ampoule = Primitive(PrimitiveType.Sphere, "Ampoule", t, Vector3.zero, Vector3.one * 0.11f,
                                           Quaternion.identity, matLampeEteinte, false, false);

            Light halo = Vide("Lumiere", t, new Vector3(0f, 0f, -0.1f)).AddComponent<Light>();
            halo.type = LightType.Point;
            halo.range = 3.5f;
            halo.intensity = 3.5f;
            halo.shadows = LightShadows.None;
            halo.enabled = false;

            LampeMorse script = lampe.AddComponent<LampeMorse>();
            DefinirReference(script, "ampoule", ampoule.GetComponent<Renderer>());
            DefinirReference(script, "lumiere", halo);

            AudioSource source = lampe.GetComponent<AudioSource>();
            if (source != null)
            {
                source.playOnAwake = false;
                source.spatialBlend = 1f;
            }

            return script;
        }

        // ====================================================================
        // Coffre + carte
        // ====================================================================

        private static CoffreFort ConstruireCoffre(Transform parent, Transform mur, Vector3 centre, out CarteElectronique carte)
        {
            GameObject coffre = PlacerContreMur("Coffre_Fort", parent, mur, centre, -0.75f, 0f, 0.35f);
            Transform c = coffre.transform;

            // Socle et caisson
            Cube("Socle", c, new Vector3(0f, 0.08f, 0f), new Vector3(1.05f, 0.16f, 0.72f), matMetal);
            Cube("Caisson", c, new Vector3(0f, 0.72f, 0.06f), new Vector3(1f, 1.12f, 0.62f), matCoffre);

            // Cavité : un simple fond sombre en retrait
            Cube("Fond_Interieur", c, new Vector3(0f, 0.72f, 0.3f), new Vector3(0.86f, 0.98f, 0.04f), matPanneau);
            Cube("Etagere", c, new Vector3(0f, 0.62f, 0.12f), new Vector3(0.84f, 0.03f, 0.45f), matMetal);

            // Porte sur gonds : le pivot est sur le bord gauche
            GameObject pivot = Vide("Pivot_Porte", c, new Vector3(-0.5f, 0.72f, -0.24f));
            Cube("Porte", pivot.transform, new Vector3(0.5f, 0f, 0f), new Vector3(1f, 1.12f, 0.1f), matPorteCoffre);
            Primitive(PrimitiveType.Cylinder, "Volant", pivot.transform, new Vector3(0.72f, 0f, -0.1f),
                      new Vector3(0.3f, 0.03f, 0.3f), Quaternion.Euler(90f, 0f, 0f), matMetal, true, false);
            Cube("Gond_Haut", pivot.transform, new Vector3(0.02f, 0.42f, 0f), new Vector3(0.08f, 0.12f, 0.14f), matMetal);
            Cube("Gond_Bas", pivot.transform, new Vector3(0.02f, -0.42f, 0f), new Vector3(0.08f, 0.12f, 0.14f), matMetal);

            // Lumière intérieure (s'allume à l'ouverture)
            Light interieure = Vide("Lumiere_Interieure", c, new Vector3(0f, 0.95f, 0.1f)).AddComponent<Light>();
            interieure.type = LightType.Point;
            interieure.range = 1.6f;
            interieure.intensity = 1.8f;
            interieure.color = new Color(0.7f, 0.9f, 1f);
            interieure.shadows = LightShadows.None;
            interieure.enabled = false;

            carte = ConstruireCarte(c, new Vector3(0f, 0.66f, 0.1f));

            AudioSource source = coffre.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.minDistance = 1f;
            source.maxDistance = 20f;

            CoffreFort script = coffre.AddComponent<CoffreFort>();
            DefinirReference(script, "pivotPorte", pivot.transform);
            DefinirReference(script, "carte", carte);
            DefinirReference(script, "lumiereInterieure", interieure);
            DefinirReference(script, "source", source);

            return script;
        }

        /// <summary>La carte électronique : un petit circuit imprimé attrapable à la main.</summary>
        private static CarteElectronique ConstruireCarte(Transform parent, Vector3 position)
        {
            GameObject carte = Cube("Carte_Electronique", parent, position, new Vector3(0.14f, 0.008f, 0.09f), matCarte, false, true);

            // Composants : quelques bosses pour que ça ne fasse pas "boîte plate"
            Cube("Puce", carte.transform, new Vector3(0.015f, 0.6f, 0f), new Vector3(0.25f, 1.2f, 0.3f), matMetal, false, false);
            Cube("Connecteur", carte.transform, new Vector3(-0.38f, 0.5f, 0f), new Vector3(0.12f, 1f, 0.75f), matMetal, false, false);
            GameObject led = Cube("Led", carte.transform, new Vector3(0.33f, 0.7f, 0.28f), new Vector3(0.08f, 0.8f, 0.12f), matLed, false, false);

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
        // Clavier du coffre
        // ====================================================================

        private static ClavierCoffre ConstruireClavier(Transform parent, Transform mur, Vector3 centre,
                                                       GestionnaireEnigmeMorse enigme, CoffreFort coffre)
        {
            GameObject clavier = PlacerContreMur("Clavier_Coffre", parent, mur, centre, 0.75f, 1.25f, 0.3f);
            Transform k = clavier.transform;

            // Boîtier incliné vers le joueur
            k.localRotation = k.localRotation * Quaternion.Euler(20f, 0f, 0f);

            Cube("Boitier", k, Vector3.zero, new Vector3(0.34f, 0.46f, 0.07f), matCoffre);
            Cube("Cadre", k, new Vector3(0f, 0f, 0.01f), new Vector3(0.37f, 0.49f, 0.04f), matMetal);

            // Écran de saisie
            Cube("Fond_Ecran", k, new Vector3(0f, 0.16f, -0.04f), new Vector3(0.28f, 0.08f, 0.01f), matEcran);
            TextMeshPro ecran = CreerTexte("Ecran", k, new Vector3(0f, 0.16f, -0.05f), new Vector2(0.28f, 0.08f), 0.055f);

            // 12 touches : 1-9, puis C, 0, V
            string[] valeurs = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "C", "0", "V" };
            List<ToucheClavier> touches = new List<ToucheClavier>();

            const float pasX = 0.085f;
            const float pasY = 0.072f;

            for (int i = 0; i < valeurs.Length; i++)
            {
                int colonne = i % 3;
                int ligne = i / 3;
                Vector3 position = new Vector3((colonne - 1) * pasX, 0.05f - ligne * pasY, -0.045f);
                touches.Add(CreerTouche(k, valeurs[i], position));
            }

            AudioSource source = clavier.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;

            ClavierCoffre script = clavier.AddComponent<ClavierCoffre>();
            DefinirReference(script, "enigme", enigme);
            DefinirReference(script, "ecran", ecran);
            DefinirReference(script, "coffre", coffre);
            DefinirTableau(script, "touches", touches.ToArray());
            DefinirString(script, "codeDeSecours", OutilsMorse.CodeAscii(MotSecret));

            return script;
        }

        /// <summary>
        /// Une touche appuyable au doigt :
        ///   Touche_7 (BoxCollider + XRSimpleInteractable + XRPokeFilter + AudioSource + ToucheClavier)
        ///     ├─ Visuel (cube sans collider, c'est lui qui s'enfonce)
        ///     └─ Etiquette (le chiffre)
        /// </summary>
        private static ToucheClavier CreerTouche(Transform parent, string valeur, Vector3 position)
        {
            GameObject touche = Vide("Touche_" + valeur, parent, position);
            Vector3 taille = new Vector3(0.07f, 0.058f, 0.018f);

            // Collider immobile, orienté vers le joueur (le doigt pousse sur -Y local de la touche)
            BoxCollider collider = touche.AddComponent<BoxCollider>();
            collider.size = new Vector3(taille.x, taille.y, 0.012f);

            GameObject visuel = Cube("Visuel", touche.transform, Vector3.zero, taille,
                                     valeur == "V" ? matLed : matTouche, false, false);

            CreerTexte("Etiquette", touche.transform, new Vector3(0f, 0f, -0.012f), new Vector2(0.07f, 0.058f), 0.03f, valeur);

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

            // Filtre poke : l'appui se fait dans l'axe -Z local (le joueur pousse vers le mur)
            XRSimpleInteractable interactable = touche.GetComponent<XRSimpleInteractable>();
            XRPokeFilter filtre = touche.GetComponent<XRPokeFilter>();
            SerializedObject so = new SerializedObject(filtre);
            so.FindProperty("m_Interactable").objectReferenceValue = interactable;
            so.FindProperty("m_PokeCollider").objectReferenceValue = collider;
            so.FindProperty("m_PokeConfiguration.m_UseConstant").boolValue = true;

            // L'axe d'appui : le doigt pousse vers le mur, c'est-à-dire le +Z local de la touche.
            // Selon la version du XR Interaction Toolkit, cette valeur s'appelle "Z" ou "PositiveZ".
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

            matPanneau      = Materiau("M_Labo_Panneau", new Color(0.09f, 0.10f, 0.11f), 0.25f, 0.1f);
            matMetal        = Materiau("M_Labo_Metal", new Color(0.33f, 0.35f, 0.37f), 0.55f, 0.85f);
            matLampeEteinte = Materiau("M_Labo_Lampe", new Color(0.06f, 0.05f, 0.04f), 0.8f, 0f, Color.black);
            matEcran        = Materiau("M_Labo_Ecran", new Color(0.02f, 0.05f, 0.03f), 0.9f, 0f, new Color(0.03f, 0.2f, 0.08f));
            matCoffre       = Materiau("M_Labo_Coffre", new Color(0.16f, 0.17f, 0.18f), 0.4f, 0.7f);
            matPorteCoffre  = Materiau("M_Labo_PorteCoffre", new Color(0.21f, 0.22f, 0.24f), 0.5f, 0.8f);
            matTouche       = Materiau("M_Labo_Touche", new Color(0.55f, 0.56f, 0.58f), 0.35f, 0.2f);
            matNeon         = Materiau("M_Labo_Neon", new Color(0.85f, 0.95f, 1f), 0.7f, 0f, new Color(0.75f, 0.92f, 1f) * 2f);
            matArc          = MateriauNonEclaire("M_Labo_Arc", new Color(0.75f, 0.88f, 1f) * 3f);
            matCarte        = Materiau("M_Labo_Carte", new Color(0.05f, 0.25f, 0.12f), 0.5f, 0.2f);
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

        internal static TextMeshPro CreerTexte(string nom, Transform parent, Vector3 positionLocale, Vector2 taille,
                                              float tailleTexte, string contenu = "")
        {
            GameObject go = new GameObject(nom);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = positionLocale;
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // le texte regarde le joueur (+Z local)

            TextMeshPro texte = go.AddComponent<TextMeshPro>();
            texte.text = contenu;
            texte.fontSize = tailleTexte;
            texte.alignment = TextAlignmentOptions.Center;
            texte.color = new Color(0.55f, 1f, 0.65f);
            texte.rectTransform.sizeDelta = taille;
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
