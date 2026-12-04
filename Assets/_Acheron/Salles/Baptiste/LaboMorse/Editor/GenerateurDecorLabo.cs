using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Acheron.Enigmes.Labo.Editeur
{
    /// <summary>
    /// Refait entièrement le décor du laboratoire, en ne gardant que la géométrie
    /// de la salle (les murs ne sont jamais touchés, ni déplacés, ni redimensionnés).
    ///
    /// Ce que fait le menu "Refaire tout le décor" :
    ///   1. Les objets de décor d'origine sont RANGÉS (pas supprimés) sous un objet
    ///      désactivé "Decor_Origine_(masque)". Un second menu les remet en place.
    ///   2. La salle est rhabillée : panneaux muraux sombres, sol et plafond taillés
    ///      exactement à la forme de la pièce, tuyauterie, chemins de câbles.
    ///   3. Elle est remeublée : cuves de confinement avec les créatures du projet,
    ///      paillasses, armoires, poste de contrôle, table d'examen, caisses et bidons.
    ///   4. L'éclairage passe en mode "installation abandonnée" : lumière du jour coupée,
    ///      ambiante presque noire, brouillard dense, veilleuses rouges d'urgence.
    ///
    /// Tout est rangé sous l'objet "Decor_Labo", supprimable d'un seul coup.
    /// </summary>
    internal static class GenerateurDecorLabo
    {
        private const string RacineMasque = "Decor_Origine_(masque)";
        private const string DossierMaillages = GenerateurLaboMorse.DossierLabo + "/Maillages";

        /// <summary>Objets de la scène qui ne sont PAS du décor : on n'y touche jamais.</summary>
        private static readonly string[] ANePasMasquer =
        {
            "Labo", "PolyShape", "Plane", "EventSystem",
            "Enigme_Labo_Morse", "Ambiance_Labo", "Decor_Labo", RacineMasque
        };

        private static Material matMur, matPlinthe, matBande, matSol, matCaillebotis, matPlafond,
                                matMetal, matRouille, matTuyau, matVerre, matLiquide, matEcran,
                                matUrgence, matPaillasse, matCable, matBache;

        // ====================================================================
        // Menus
        // ====================================================================

        [MenuItem("Acheron/Labo Baptiste/3 - Refaire tout le décor (sombre)", priority = 202)]
        private static void RefaireDecor()
        {
            Transform salle = GenerateurLaboMorse.TrouverSalle();
            if (salle == null) return;

            CreerMateriaux();
            GenerateurLaboMorse.Remplacer(GenerateurLaboMorse.RacineDecor);

            GameObject racine = new GameObject(GenerateurLaboMorse.RacineDecor);
            Undo.RegisterCreatedObjectUndo(racine, "Refaire le décor du labo");

            int masques = MasquerDecorOrigine();

            List<Transform> murs = GenerateurLaboMorse.ListerMurs(salle);
            Vector3 centre = GenerateurLaboMorse.CentreSalle(salle);
            List<Vector3> contour = ContourInterieur(murs, centre);

            ConstruireSolEtPlafond(racine.transform, contour, centre);
            ConstruireEnveloppe(racine.transform, murs, centre);
            ConstruireTuyauterie(racine.transform, murs, centre);
            ConstruireCuves(racine.transform, murs, centre);
            ConstruireMobilier(racine.transform, murs, centre);
            ConstruireCentreDeSalle(racine.transform, centre);
            ConstruireEclairageSombre(racine.transform, murs, centre);
            AssombrirAmbiance();

            GenerateurLaboMorse.MarquerScene();
            Selection.activeGameObject = racine;

            Debug.Log("[Labo] Décor refait de zéro : " + masques + " objet(s) d'origine rangés sous \"" +
                      RacineMasque + "\" (désactivés, pas supprimés).\n" +
                      "Les murs n'ont pas été modifiés. Menu \"Restaurer le décor d'origine\" pour revenir en arrière.", racine);
        }

        [MenuItem("Acheron/Labo Baptiste/Restaurer le décor d'origine", priority = 221)]
        private static void RestaurerDepuisMenu()
        {
            GenerateurLaboMorse.Remplacer(GenerateurLaboMorse.RacineDecor);
            int restaures = RestaurerOriginaux();
            GenerateurLaboMorse.MarquerScene();
            Debug.Log("[Labo] Décor d'origine restauré (" + restaures + " objet(s)) et nouveau décor supprimé.");
        }

        // ====================================================================
        // Masquer / restaurer le décor d'origine
        // ====================================================================

        /// <summary>
        /// Range tous les objets de décor existants sous un parent désactivé.
        /// Rien n'est supprimé : un seul menu suffit pour tout remettre.
        /// </summary>
        private static int MasquerDecorOrigine()
        {
            GameObject masque = GameObject.Find(RacineMasque);
            if (masque == null)
            {
                masque = new GameObject(RacineMasque);
                Undo.RegisterCreatedObjectUndo(masque, "Masquer le décor d'origine");
            }
            masque.SetActive(true);   // il faut qu'il soit actif pour accueillir les objets

            List<Transform> aRanger = new List<Transform>();
            foreach (GameObject racine in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (racine == masque) continue;
                if (EstAGarder(racine.name)) continue;
                aRanger.Add(racine.transform);
            }

            foreach (Transform t in aRanger)
            {
                Undo.SetTransformParent(t, masque.transform, "Masquer le décor d'origine");
            }

            masque.SetActive(false);
            return aRanger.Count;
        }

        /// <summary>Ressort les objets rangés et supprime le parent de masquage.</summary>
        internal static int RestaurerOriginaux()
        {
            GameObject masque = GameObject.Find(RacineMasque);
            if (masque == null)
            {
                // GameObject.Find ignore les objets désactivés : on cherche dans les racines
                foreach (GameObject racine in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                {
                    if (racine.name == RacineMasque) { masque = racine; break; }
                }
            }
            if (masque == null) return 0;

            masque.SetActive(true);

            List<Transform> enfants = new List<Transform>();
            foreach (Transform enfant in masque.transform) enfants.Add(enfant);

            foreach (Transform enfant in enfants)
            {
                Undo.SetTransformParent(enfant, null, "Restaurer le décor d'origine");
                enfant.gameObject.SetActive(true);
            }

            Undo.DestroyObjectImmediate(masque);
            return enfants.Count;
        }

        private static bool EstAGarder(string nom)
        {
            foreach (string garde in ANePasMasquer)
            {
                if (nom == garde) return true;
            }
            // Le joueur VR et sa plateforme ne sont pas du décor
            return nom.Contains("XR Origin") || nom.Contains("XR Rig") || nom.Contains("XR Interaction");
        }

        // ====================================================================
        // Sol et plafond taillés à la forme exacte de la pièce
        // ====================================================================

        /// <summary>
        /// Calcule le contour intérieur de la salle à partir des murs : pour chaque mur,
        /// ses deux extrémités côté intérieur. Les coins partagés par deux murs sont
        /// fusionnés, puis les points sont triés dans le sens horaire autour du centre.
        /// </summary>
        private static List<Vector3> ContourInterieur(List<Transform> murs, Vector3 centre)
        {
            List<Vector3> bruts = new List<Vector3>();

            foreach (Transform mur in murs)
            {
                Vector3 normale = GenerateurLaboMorse.NormaleInterieure(mur, centre);
                Vector3 leLong = Vector3.Cross(Vector3.up, normale).normalized;
                Vector3 surface = mur.position + normale * (mur.lossyScale.x * 0.5f);
                float demiLongueur = mur.lossyScale.z * 0.5f;

                bruts.Add(new Vector3(surface.x, centre.y, surface.z) + leLong * demiLongueur);
                bruts.Add(new Vector3(surface.x, centre.y, surface.z) - leLong * demiLongueur);
            }

            // Fusion des coins : deux murs voisins se rejoignent à moins d'un mètre
            List<Vector3> points = new List<Vector3>();
            List<int> comptes = new List<int>();

            foreach (Vector3 p in bruts)
            {
                bool fusionne = false;
                for (int i = 0; i < points.Count; i++)
                {
                    if ((points[i] - p).sqrMagnitude < 1.4f)
                    {
                        points[i] = (points[i] * comptes[i] + p) / (comptes[i] + 1);
                        comptes[i]++;
                        fusionne = true;
                        break;
                    }
                }
                if (!fusionne) { points.Add(p); comptes.Add(1); }
            }

            // Tri angulaire autour du centre
            points.Sort((a, b) =>
            {
                float angleA = Mathf.Atan2(a.z - centre.z, a.x - centre.x);
                float angleB = Mathf.Atan2(b.z - centre.z, b.x - centre.x);
                return angleA.CompareTo(angleB);
            });

            return points;
        }

        private static void ConstruireSolEtPlafond(Transform parent, List<Vector3> contour, Vector3 centre)
        {
            if (contour.Count < 3)
            {
                Debug.LogWarning("[Labo] Contour de la salle incalculable : sol et plafond non générés.");
                return;
            }

            GenerateurLaboMorse.CreerDossier(DossierMaillages);

            GameObject groupe = GenerateurLaboMorse.Vide("Sol_Et_Plafond", parent, centre);

            // --- Sol : 2 cm au-dessus du sol existant, sans collider pour ne pas gêner
            //     le déplacement du joueur (c'est le sol d'origine qui reste la surface physique)
            Mesh meshSol = CreerPolygone("Maillage_Sol", contour, centre, 0.35f);
            GameObject sol = CreerObjetMaillage("Sol_Labo", groupe.transform,
                                                new Vector3(centre.x, GenerateurLaboMorse.HauteurSol + 0.02f, centre.z), meshSol, matSol);
            GameObjectUtility.SetStaticEditorFlags(sol, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic);

            // --- Plafond : ferme la pièce, c'est lui qui fait tomber la lumière
            Mesh meshPlafond = CreerPolygone("Maillage_Plafond", contour, centre, 0.5f);
            GameObject plafond = CreerObjetMaillage("Plafond_Labo", groupe.transform,
                                                    new Vector3(centre.x, GenerateurLaboMorse.HauteurSol + 4.25f, centre.z), meshPlafond, matPlafond);
            GameObjectUtility.SetStaticEditorFlags(plafond, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic);

            // Poutres du plafond : la longueur de chacune est calculée pour ne pas dépasser
            // de la pièce (elle rétrécit à mesure qu'on s'écarte du centre).
            float rayon = 0f;
            foreach (Vector3 p in contour) rayon = Mathf.Max(rayon, Vector3.Distance(p, centre));
            rayon *= 0.92f;

            GameObject poutres = GenerateurLaboMorse.Vide("Poutres", groupe.transform, centre);
            for (int i = 0; i < 4; i++)
            {
                float decalage = -5.4f + i * 3.6f;
                float demiLongueur = Mathf.Sqrt(Mathf.Max(0.5f, rayon * rayon - decalage * decalage));

                GameObject poutre = GenerateurLaboMorse.Cube("Poutre_" + (i + 1), poutres.transform, Vector3.zero,
                    new Vector3(0.28f, 0.34f, demiLongueur * 2f), matMetal);
                poutre.transform.position = centre + new Vector3(decalage, GenerateurLaboMorse.HauteurSol + 4.05f, 0f);
            }

            // Caillebotis central + grille d'évacuation
            GameObject caillebotis = GenerateurLaboMorse.Cube("Caillebotis_Central", groupe.transform,
                centre + new Vector3(0f, GenerateurLaboMorse.HauteurSol + 0.05f, 0f),
                new Vector3(4.2f, 0.06f, 4.2f), matCaillebotis);
            caillebotis.transform.position = centre + new Vector3(0f, GenerateurLaboMorse.HauteurSol + 0.05f, 0f);

            for (int i = 0; i < 2; i++)
            {
                Vector3 p = centre + new Vector3(i == 0 ? -3.6f : 3.4f, GenerateurLaboMorse.HauteurSol + 0.04f, i == 0 ? 2.8f : -3.1f);
                GameObject grille = GenerateurLaboMorse.Cube("Grille_Evacuation_" + (i + 1), groupe.transform, p,
                    new Vector3(0.75f, 0.05f, 0.75f), matRouille);
                grille.transform.position = p;
            }
        }

        /// <summary>Construit un polygone horizontal (double face) à partir du contour de la salle.</summary>
        private static Mesh CreerPolygone(string nom, List<Vector3> contour, Vector3 centre, float echelleUv)
        {
            int n = contour.Count;
            Vector3[] sommets = new Vector3[(n + 1) * 2];
            Vector2[] uvs = new Vector2[sommets.Length];
            Vector3[] normales = new Vector3[sommets.Length];

            // Première moitié : face vers le haut. Deuxième moitié : face vers le bas.
            for (int cote = 0; cote < 2; cote++)
            {
                int decalage = cote * (n + 1);
                sommets[decalage] = new Vector3(0f, 0f, 0f);
                uvs[decalage] = new Vector2(0f, 0f);
                normales[decalage] = cote == 0 ? Vector3.up : Vector3.down;

                for (int i = 0; i < n; i++)
                {
                    Vector3 local = contour[i] - centre;
                    sommets[decalage + 1 + i] = new Vector3(local.x, 0f, local.z);
                    uvs[decalage + 1 + i] = new Vector2(local.x * echelleUv, local.z * echelleUv);
                    normales[decalage + 1 + i] = cote == 0 ? Vector3.up : Vector3.down;
                }
            }

            List<int> triangles = new List<int>();
            for (int i = 0; i < n; i++)
            {
                int suivant = (i + 1) % n;
                // Face du dessus
                triangles.Add(0);
                triangles.Add(1 + suivant);
                triangles.Add(1 + i);
                // Face du dessous (ordre inversé)
                triangles.Add(n + 1);
                triangles.Add(n + 2 + i);
                triangles.Add(n + 2 + suivant);
            }

            Mesh mesh = new Mesh { name = nom };
            mesh.vertices = sommets;
            mesh.uv = uvs;
            mesh.normals = normales;
            mesh.triangles = triangles.ToArray();
            mesh.RecalculateBounds();

            string chemin = DossierMaillages + "/" + nom + ".asset";
            Mesh existant = AssetDatabase.LoadAssetAtPath<Mesh>(chemin);
            if (existant != null)
            {
                EditorUtility.CopySerialized(mesh, existant);
                AssetDatabase.SaveAssets();
                return existant;
            }

            AssetDatabase.CreateAsset(mesh, chemin);
            return mesh;
        }

        private static GameObject CreerObjetMaillage(string nom, Transform parent, Vector3 position, Mesh mesh, Material materiau)
        {
            GameObject go = new GameObject(nom, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = materiau;
            return go;
        }

        // ====================================================================
        // Habillage des murs
        // ====================================================================

        private static void ConstruireEnveloppe(Transform parent, List<Transform> murs, Vector3 centre)
        {
            GameObject groupe = GenerateurLaboMorse.Vide("Habillage_Murs", parent, centre);

            for (int i = 0; i < murs.Count; i++)
            {
                Transform mur = murs[i];
                GameObject habillage = GenerateurLaboMorse.PlacerContreMur("Habillage_" + (i + 1), groupe.transform,
                                                                           mur, centre, 0f, 0f, 0.06f);
                Transform h = habillage.transform;
                float longueur = mur.lossyScale.z;

                // Grands panneaux métalliques sombres
                GenerateurLaboMorse.Cube("Panneaux", h, new Vector3(0f, 2.2f, 0f), new Vector3(longueur, 4.4f, 0.08f), matMur);

                // Joints verticaux
                for (int j = 0; j < 5; j++)
                {
                    float x = -longueur * 0.5f + longueur * (j + 0.5f) / 5f;
                    GenerateurLaboMorse.Cube("Joint_" + (j + 1), h, new Vector3(x, 2.2f, -0.05f),
                                             new Vector3(0.06f, 4.4f, 0.04f), matMetal);
                }

                // Plinthe et bandeau de sécurité usé
                GenerateurLaboMorse.Cube("Plinthe", h, new Vector3(0f, 0.18f, -0.04f), new Vector3(longueur, 0.36f, 0.08f), matPlinthe);
                GenerateurLaboMorse.Cube("Bandeau", h, new Vector3(0f, 1.05f, -0.05f), new Vector3(longueur, 0.09f, 0.03f), matBande);

                // Bâche plastique déchirée sur un mur sur deux
                if (i % 2 == 1)
                {
                    GenerateurLaboMorse.Cube("Bache", h, new Vector3(longueur * 0.3f, 2.6f, -0.12f),
                                             new Vector3(1.8f, 3.2f, 0.02f), matBache);
                }
            }
        }

        // ====================================================================
        // Tuyauterie et câbles
        // ====================================================================

        private static void ConstruireTuyauterie(Transform parent, List<Transform> murs, Vector3 centre)
        {
            GameObject groupe = GenerateurLaboMorse.Vide("Tuyauterie", parent, centre);

            for (int i = 0; i < murs.Count; i++)
            {
                Transform mur = murs[i];
                GameObject bloc = GenerateurLaboMorse.PlacerContreMur("Tuyaux_" + (i + 1), groupe.transform,
                                                                      mur, centre, 0f, 0f, 0.4f);
                Transform b = bloc.transform;
                float longueur = mur.lossyScale.z - 0.4f;

                // Un cylindre Unity est vertical : on le couche le long du mur (axe X local)
                Quaternion couche = Quaternion.Euler(0f, 0f, 90f);

                GenerateurLaboMorse.Primitive(PrimitiveType.Cylinder, "Tuyau_Gros", b, new Vector3(0f, 3.75f, 0f),
                    new Vector3(0.26f, longueur * 0.5f, 0.26f), couche, matTuyau, true, false);
                GenerateurLaboMorse.Primitive(PrimitiveType.Cylinder, "Tuyau_Fin", b, new Vector3(0f, 3.48f, 0.05f),
                    new Vector3(0.13f, longueur * 0.5f, 0.13f), couche, matRouille, true, false);

                // Colliers de fixation
                for (int c = 0; c < 3; c++)
                {
                    float x = -longueur * 0.35f + c * longueur * 0.35f;
                    GenerateurLaboMorse.Primitive(PrimitiveType.Cylinder, "Collier_" + (c + 1), b, new Vector3(x, 3.75f, 0f),
                        new Vector3(0.32f, 0.04f, 0.32f), couche, matMetal, true, false);
                }

                // Chemin de câbles + câbles pendants
                GenerateurLaboMorse.Cube("Chemin_Cables", b, new Vector3(0f, 3.15f, 0f),
                                         new Vector3(longueur, 0.07f, 0.3f), matMetal);
                for (int c = 0; c < 2; c++)
                {
                    float x = -longueur * 0.25f + c * longueur * 0.4f;
                    GenerateurLaboMorse.Cube("Cable_Pendant_" + (c + 1), b, new Vector3(x, 2.7f, 0.02f),
                                             new Vector3(0.04f, 0.9f, 0.04f), matCable);
                }

                // Vanne sur un mur sur deux
                if (i % 2 == 0)
                {
                    GenerateurLaboMorse.Primitive(PrimitiveType.Cylinder, "Vanne", b, new Vector3(longueur * 0.2f, 3.75f, -0.2f),
                        new Vector3(0.34f, 0.03f, 0.34f), Quaternion.Euler(90f, 0f, 0f), matRouille, true, false);
                }
            }
        }

        // ====================================================================
        // Cuves de confinement
        // ====================================================================

        /// <summary>
        /// Trois cuves alignées contre le premier mur : verre, liquide éclairé, socle
        /// technique, et à l'intérieur les créatures déjà présentes dans le projet.
        /// </summary>
        private static void ConstruireCuves(Transform parent, List<Transform> murs, Vector3 centre)
        {
            if (murs.Count == 0) return;

            Transform mur = murs[0];
            GameObject groupe = GenerateurLaboMorse.Vide("Cuves_Confinement", parent, centre);

            string[] modeles = { "the_aquatomech_-_monster", "alien_animation_test", "simple_alien_capsule" };
            float[] echelles = { 0.55f, 0.4f, 0.45f };
            float[] hauteurs = { 0.25f, 0.3f, 0.2f };
            float[] decalages = { -3.1f, 0f, 3.1f };

            for (int i = 0; i < 3; i++)
            {
                GameObject cuve = GenerateurLaboMorse.PlacerContreMur("Cuve_" + (i + 1), groupe.transform,
                                                                      mur, centre, decalages[i], 0f, 1f);
                Transform c = cuve.transform;

                // Socle technique
                GenerateurLaboMorse.Primitive(PrimitiveType.Cylinder, "Socle", c, new Vector3(0f, 0.22f, 0f),
                    new Vector3(1.75f, 0.22f, 1.75f), Quaternion.identity, matMetal, true, true);
                GenerateurLaboMorse.Cube("Boitier_Technique", c, new Vector3(0f, 0.45f, 0.85f),
                    new Vector3(0.75f, 0.55f, 0.35f), matRouille);
                GenerateurLaboMorse.Cube("Ecran_Cuve", c, new Vector3(0f, 0.55f, 0.68f),
                    new Vector3(0.4f, 0.26f, 0.03f), matEcran, false, false);

                // Colonne de verre + liquide
                GenerateurLaboMorse.Primitive(PrimitiveType.Cylinder, "Liquide", c, new Vector3(0f, 1.55f, 0f),
                    new Vector3(1.45f, 1.1f, 1.45f), Quaternion.identity, matLiquide, false, false);
                GenerateurLaboMorse.Primitive(PrimitiveType.Cylinder, "Verre", c, new Vector3(0f, 1.6f, 0f),
                    new Vector3(1.6f, 1.2f, 1.6f), Quaternion.identity, matVerre, false, false);

                // Couronnes haute et basse
                GenerateurLaboMorse.Primitive(PrimitiveType.Cylinder, "Couronne_Basse", c, new Vector3(0f, 0.42f, 0f),
                    new Vector3(1.72f, 0.07f, 1.72f), Quaternion.identity, matMetal, true, false);
                GenerateurLaboMorse.Primitive(PrimitiveType.Cylinder, "Couronne_Haute", c, new Vector3(0f, 2.82f, 0f),
                    new Vector3(1.72f, 0.1f, 1.72f), Quaternion.identity, matMetal, true, false);

                // Montants verticaux
                for (int m = 0; m < 4; m++)
                {
                    float angle = m * 90f + 45f;
                    Vector3 p = Quaternion.Euler(0f, angle, 0f) * new Vector3(0.78f, 0f, 0f);
                    GenerateurLaboMorse.Cube("Montant_" + (m + 1), c, new Vector3(p.x, 1.6f, p.z),
                        new Vector3(0.08f, 2.4f, 0.08f), matMetal);
                }

                // Tuyau d'alimentation vers le plafond
                GenerateurLaboMorse.Primitive(PrimitiveType.Cylinder, "Alimentation", c, new Vector3(0.45f, 3.5f, 0.3f),
                    new Vector3(0.12f, 0.75f, 0.12f), Quaternion.identity, matTuyau, true, false);

                // La créature, en suspension dans le liquide
                GameObject modele = GenerateurLaboMorse.ChargerModele(modeles[i]);
                if (modele != null)
                {
                    GameObject specimen = (GameObject)PrefabUtility.InstantiatePrefab(modele, c);
                    specimen.name = "Specimen";
                    specimen.transform.localPosition = new Vector3(0f, hauteurs[i] + 0.9f, 0f);
                    specimen.transform.localScale = Vector3.one * echelles[i];
                    specimen.transform.localRotation = Quaternion.Euler(0f, 150f + i * 60f, 0f);
                }

                // Lumière du liquide
                Light lumiere = GenerateurLaboMorse.Vide("Lumiere_Cuve", c, new Vector3(0f, 1.6f, 0f)).AddComponent<Light>();
                lumiere.type = LightType.Point;
                lumiere.range = 7f;
                lumiere.intensity = 1.5f;
                lumiere.color = new Color(0.25f, 0.95f, 0.6f);
                lumiere.shadows = LightShadows.None;

                AudioSource source = cuve.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = true;
                source.spatialBlend = 1f;

                CuveCreature script = cuve.AddComponent<CuveCreature>();
                Transform creature = cuve.transform.Find("Specimen");
                if (creature != null) GenerateurLaboMorse.DefinirReference(script, "creature", creature);
                GenerateurLaboMorse.DefinirReference(script, "lumiereCuve", lumiere);
                GenerateurLaboMorse.DefinirReference(script, "source", source);
            }
        }

        // ====================================================================
        // Mobilier
        // ====================================================================

        private static void ConstruireMobilier(Transform parent, List<Transform> murs, Vector3 centre)
        {
            GameObject groupe = GenerateurLaboMorse.Vide("Mobilier", parent, centre);

            GameObject verrerie = GenerateurLaboMorse.ChargerModele("lab_glassware");
            GameObject materiel = GenerateurLaboMorse.ChargerModele("lab_things");
            GameObject armoire = GenerateurLaboMorse.ChargerModele("science_lab_cabinet");
            GameObject chariot = GenerateurLaboMorse.ChargerModele("med_table");
            GameObject crane = GenerateurLaboMorse.ChargerModele("alien_skull");

            // --- Paillasses contre le dernier mur
            if (murs.Count >= 5)
            {
                Transform mur = murs[4];
                for (int i = 0; i < 2; i++)
                {
                    float decalage = i == 0 ? -2.6f : 2.6f;
                    GameObject paillasse = ConstruirePaillasse("Paillasse_" + (i + 1), groupe.transform, mur, centre, decalage);
                    GenerateurLaboMorse.PoserModele(verrerie, paillasse.transform, new Vector3(-0.75f, 0.97f, 0f), 0.5f, "Verrerie");
                    GenerateurLaboMorse.PoserModele(materiel, paillasse.transform, new Vector3(0.8f, 0.97f, 0f), 0.02f, "Materiel");
                }
            }

            // --- Armoires de part et d'autre du panneau de lampes
            if (murs.Count >= 2)
            {
                Transform mur = murs[1];
                for (int i = 0; i < 2; i++)
                {
                    float decalage = i == 0 ? -3.6f : 3.6f;
                    GameObject emplacement = GenerateurLaboMorse.PlacerContreMur("Armoire_" + (i + 1), groupe.transform,
                                                                                  mur, centre, decalage, 0f, 0.45f);
                    if (armoire != null)
                    {
                        GenerateurLaboMorse.PoserModele(armoire, emplacement.transform, Vector3.zero, 0.02f, "Modele");
                        emplacement.transform.Find("Modele").localRotation = Quaternion.identity;
                    }
                    else
                    {
                        GenerateurLaboMorse.Cube("Caisson", emplacement.transform, new Vector3(0f, 1f, 0f),
                                                 new Vector3(1f, 2f, 0.5f), matMetal);
                    }
                }
            }

            // --- Poste de contrôle
            if (murs.Count >= 4) ConstruirePosteDeControle(groupe.transform, murs[3], centre);

            // --- Chariot médical et caisses près du coffre
            if (murs.Count >= 3)
            {
                Transform mur = murs[2];

                GameObject emplacementChariot = GenerateurLaboMorse.PlacerContreMur("Chariot", groupe.transform,
                                                                                    mur, centre, 2.6f, 0f, 1.1f);
                if (chariot != null)
                {
                    GenerateurLaboMorse.PoserModele(chariot, emplacementChariot.transform, Vector3.zero, 1.4f, "Modele");
                    emplacementChariot.transform.Find("Modele").localRotation = Quaternion.Euler(0f, 90f, 0f);
                    if (crane != null)
                    {
                        GenerateurLaboMorse.PoserModele(crane, emplacementChariot.transform, new Vector3(0f, 1.05f, 0f), 2.4f, "Crane");
                    }
                }

                GameObject caisses = GenerateurLaboMorse.PlacerContreMur("Caisses", groupe.transform, mur, centre, -3.4f, 0f, 0.6f);
                ConstruireCaisses(caisses.transform);
            }
        }

        private static GameObject ConstruirePaillasse(string nom, Transform parent, Transform mur, Vector3 centre, float decalage)
        {
            GameObject paillasse = GenerateurLaboMorse.PlacerContreMur(nom, parent, mur, centre, decalage, 0f, 0.55f);
            Transform p = paillasse.transform;

            GenerateurLaboMorse.Cube("Plateau", p, new Vector3(0f, 0.92f, 0f), new Vector3(2.4f, 0.08f, 0.8f), matPaillasse, true, true);
            GenerateurLaboMorse.Cube("Dosseret", p, new Vector3(0f, 1.3f, 0.38f), new Vector3(2.4f, 0.7f, 0.05f), matMetal);
            GenerateurLaboMorse.Cube("Etagere_Haute", p, new Vector3(0f, 1.62f, 0.25f), new Vector3(2.3f, 0.05f, 0.3f), matMetal);
            GenerateurLaboMorse.Cube("Etagere_Basse", p, new Vector3(0f, 0.32f, 0f), new Vector3(2.3f, 0.05f, 0.7f), matMetal);

            for (int i = 0; i < 4; i++)
            {
                float x = (i % 2 == 0) ? -1.1f : 1.1f;
                float z = (i < 2) ? -0.32f : 0.32f;
                GenerateurLaboMorse.Cube("Pied_" + (i + 1), p, new Vector3(x, 0.46f, z), new Vector3(0.08f, 0.92f, 0.08f), matMetal);
            }

            // Bocaux à spécimens sur l'étagère haute
            for (int i = 0; i < 3; i++)
            {
                ConstruireBocal(p, new Vector3(-0.7f + i * 0.7f, 1.65f, 0.25f), 0.85f + i * 0.12f);
            }

            // Évier
            GenerateurLaboMorse.Cube("Evier", p, new Vector3(0.95f, 0.9f, 0f), new Vector3(0.45f, 0.12f, 0.5f), matRouille);
            GenerateurLaboMorse.Primitive(PrimitiveType.Cylinder, "Robinet", p, new Vector3(0.95f, 1.08f, 0.2f),
                new Vector3(0.05f, 0.18f, 0.05f), Quaternion.identity, matMetal, true, false);

            return paillasse;
        }

        private static void ConstruireBocal(Transform parent, Vector3 position, float echelle)
        {
            GameObject bocal = GenerateurLaboMorse.Vide("Bocal", parent, position);
            bocal.transform.localScale = Vector3.one * echelle;
            Transform b = bocal.transform;

            GenerateurLaboMorse.Primitive(PrimitiveType.Cylinder, "Liquide", b, new Vector3(0f, 0.15f, 0f),
                new Vector3(0.15f, 0.13f, 0.15f), Quaternion.identity, matLiquide, false, false);
            GenerateurLaboMorse.Primitive(PrimitiveType.Cylinder, "Verre", b, new Vector3(0f, 0.17f, 0f),
                new Vector3(0.17f, 0.17f, 0.17f), Quaternion.identity, matVerre, false, false);
            GenerateurLaboMorse.Primitive(PrimitiveType.Capsule, "Specimen", b, new Vector3(0f, 0.16f, 0f),
                new Vector3(0.07f, 0.06f, 0.07f), Quaternion.Euler(28f, 40f, 12f), matPlinthe, false, false);
            GenerateurLaboMorse.Primitive(PrimitiveType.Cylinder, "Couvercle", b, new Vector3(0f, 0.35f, 0f),
                new Vector3(0.19f, 0.02f, 0.19f), Quaternion.identity, matMetal, true, false);
        }

        private static void ConstruirePosteDeControle(Transform parent, Transform mur, Vector3 centre)
        {
            GameObject poste = GenerateurLaboMorse.PlacerContreMur("Poste_De_Controle", parent, mur, centre, 0f, 0f, 0.6f);
            Transform p = poste.transform;

            GenerateurLaboMorse.Cube("Console", p, new Vector3(0f, 0.5f, 0f), new Vector3(2.8f, 1f, 0.75f), matMetal, true, true);
            GenerateurLaboMorse.Cube("Pupitre", p, new Vector3(0f, 1.02f, -0.1f), new Vector3(2.8f, 0.08f, 0.9f), matPaillasse);

            // Trois écrans morts sauf un
            for (int i = 0; i < 3; i++)
            {
                float x = -0.95f + i * 0.95f;
                GenerateurLaboMorse.Cube("Cadre_Ecran_" + (i + 1), p, new Vector3(x, 1.75f, 0.2f),
                    new Vector3(0.78f, 0.52f, 0.06f), matMetal);
                GenerateurLaboMorse.Cube("Ecran_" + (i + 1), p, new Vector3(x, 1.75f, 0.15f),
                    new Vector3(0.7f, 0.44f, 0.02f), i == 1 ? matEcran : matPlinthe, false, false);
                GenerateurLaboMorse.Cube("Pied_Ecran_" + (i + 1), p, new Vector3(x, 1.3f, 0.25f),
                    new Vector3(0.08f, 0.4f, 0.08f), matMetal);
            }

            // Lueur froide de l'écran allumé
            Light lueur = GenerateurLaboMorse.Vide("Lueur_Ecran", p, new Vector3(0f, 1.7f, -0.35f)).AddComponent<Light>();
            lueur.type = LightType.Point;
            lueur.range = 4f;
            lueur.intensity = 0.9f;
            lueur.color = new Color(0.4f, 0.85f, 0.7f);
            lueur.shadows = LightShadows.None;

            // Chaise renversée
            GameObject chaise = GenerateurLaboMorse.Vide("Chaise_Renversee", p, new Vector3(-1.6f, 0.2f, -1.2f));
            chaise.transform.localRotation = Quaternion.Euler(78f, 25f, 0f);
            GenerateurLaboMorse.Cube("Assise", chaise.transform, Vector3.zero, new Vector3(0.45f, 0.08f, 0.45f), matRouille);
            GenerateurLaboMorse.Cube("Dossier", chaise.transform, new Vector3(0f, 0.3f, -0.2f), new Vector3(0.45f, 0.5f, 0.06f), matRouille);
            GenerateurLaboMorse.Primitive(PrimitiveType.Cylinder, "Pied", chaise.transform, new Vector3(0f, -0.25f, 0f),
                new Vector3(0.06f, 0.25f, 0.06f), Quaternion.identity, matMetal, true, false);
        }

        private static void ConstruireCaisses(Transform parent)
        {
            float[,] donnees =
            {
                //  x      y     z    taille  rotation
                { -0.5f, 0.3f, 0f,   0.6f,  12f },
                {  0.3f, 0.25f, 0.2f, 0.5f, -28f },
                { -0.35f, 0.85f, 0.1f, 0.5f,  6f }
            };

            for (int i = 0; i < donnees.GetLength(0); i++)
            {
                float taille = donnees[i, 3];
                GameObject caisse = GenerateurLaboMorse.Cube("Caisse_" + (i + 1), parent,
                    new Vector3(donnees[i, 0], donnees[i, 1], donnees[i, 2]),
                    new Vector3(taille, taille, taille), matRouille, true, true);
                caisse.transform.localRotation = Quaternion.Euler(0f, donnees[i, 4], 0f);
            }

            // Deux bidons
            for (int i = 0; i < 2; i++)
            {
                GenerateurLaboMorse.Primitive(PrimitiveType.Cylinder, "Bidon_" + (i + 1), parent,
                    new Vector3(0.95f + i * 0.55f, 0.42f, -0.35f), new Vector3(0.42f, 0.42f, 0.42f),
                    Quaternion.Euler(0f, i * 35f, 0f), i == 0 ? matBande : matRouille, true, true);
            }
        }

        // ====================================================================
        // Centre de la salle
        // ====================================================================

        private static void ConstruireCentreDeSalle(Transform parent, Vector3 centre)
        {
            GameObject groupe = GenerateurLaboMorse.Vide("Centre_Salle", parent, centre);

            // Table d'examen
            GameObject table = GenerateurLaboMorse.Vide("Table_Examen", groupe.transform, new Vector3(0f, 0f, 0f));
            table.transform.localRotation = Quaternion.Euler(0f, 18f, 0f);
            Transform t = table.transform;

            GenerateurLaboMorse.Cube("Plateau", t, new Vector3(0f, 0.9f, 0f), new Vector3(0.95f, 0.1f, 2.1f), matMetal, true, true);
            GenerateurLaboMorse.Cube("Rebord_G", t, new Vector3(-0.47f, 0.97f, 0f), new Vector3(0.05f, 0.07f, 2.1f), matMetal);
            GenerateurLaboMorse.Cube("Rebord_D", t, new Vector3(0.47f, 0.97f, 0f), new Vector3(0.05f, 0.07f, 2.1f), matMetal);
            GenerateurLaboMorse.Cube("Colonne", t, new Vector3(0f, 0.45f, 0f), new Vector3(0.3f, 0.9f, 0.4f), matRouille);
            GenerateurLaboMorse.Cube("Socle", t, new Vector3(0f, 0.06f, 0f), new Vector3(0.8f, 0.12f, 1.1f), matMetal);

            // Sangles
            for (int i = 0; i < 2; i++)
            {
                GenerateurLaboMorse.Cube("Sangle_" + (i + 1), t, new Vector3(0f, 0.96f, -0.6f + i * 1.2f),
                    new Vector3(1f, 0.03f, 0.1f), matPlinthe);
            }

            // Lampe scialytique suspendue au-dessus
            GameObject lampe = GenerateurLaboMorse.Vide("Lampe_Operatoire", groupe.transform, new Vector3(0f, 3.1f, 0f));
            GenerateurLaboMorse.Primitive(PrimitiveType.Cylinder, "Tige", lampe.transform, new Vector3(0f, 0.55f, 0f),
                new Vector3(0.07f, 0.55f, 0.07f), Quaternion.identity, matMetal, true, false);
            GenerateurLaboMorse.Primitive(PrimitiveType.Cylinder, "Coupole", lampe.transform, Vector3.zero,
                new Vector3(1.1f, 0.12f, 1.1f), Quaternion.identity, matMetal, true, false);
            GenerateurLaboMorse.Primitive(PrimitiveType.Cylinder, "Verre_Lampe", lampe.transform, new Vector3(0f, -0.1f, 0f),
                new Vector3(0.95f, 0.03f, 0.95f), Quaternion.identity, matEcran, false, false);

            Light projecteur = GenerateurLaboMorse.Vide("Projecteur", lampe.transform, new Vector3(0f, -0.2f, 0f)).AddComponent<Light>();
            projecteur.type = LightType.Spot;
            projecteur.spotAngle = 70f;
            projecteur.range = 7f;
            projecteur.intensity = 2.5f;
            projecteur.color = new Color(0.85f, 0.88f, 0.95f);
            projecteur.shadows = LightShadows.None;
            projecteur.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        }

        // ====================================================================
        // Éclairage sombre
        // ====================================================================

        private static void ConstruireEclairageSombre(Transform parent, List<Transform> murs, Vector3 centre)
        {
            GameObject groupe = GenerateurLaboMorse.Vide("Eclairage", parent, centre);

            // Lumière d'appoint très faible et froide : sans elle, les coins sont totalement noirs
            Light appoint = GenerateurLaboMorse.Vide("Appoint_Tres_Faible", groupe.transform, Vector3.zero).AddComponent<Light>();
            appoint.type = LightType.Directional;
            appoint.intensity = 0.08f;
            appoint.color = new Color(0.45f, 0.55f, 0.7f);
            appoint.shadows = LightShadows.None;
            appoint.transform.rotation = Quaternion.Euler(52f, 140f, 0f);

            // Veilleuses rouges d'urgence au-dessus de chaque mur
            for (int i = 0; i < murs.Count; i++)
            {
                GameObject veilleuse = GenerateurLaboMorse.PlacerContreMur("Veilleuse_" + (i + 1), groupe.transform,
                                                                            murs[i], centre, i % 2 == 0 ? -3.8f : 3.8f, 3.0f, 0.2f);
                GenerateurLaboMorse.Cube("Support", veilleuse.transform, new Vector3(0f, 0f, 0.06f),
                    new Vector3(0.2f, 0.12f, 0.1f), matMetal);
                GenerateurLaboMorse.Primitive(PrimitiveType.Sphere, "Dome", veilleuse.transform, Vector3.zero,
                    new Vector3(0.16f, 0.1f, 0.16f), Quaternion.identity, matUrgence, false, false);

                Light rouge = GenerateurLaboMorse.Vide("Lumiere_Rouge", veilleuse.transform, new Vector3(0f, 0f, -0.1f)).AddComponent<Light>();
                rouge.type = LightType.Point;
                rouge.range = 5f;
                rouge.intensity = 0.9f;
                rouge.color = new Color(1f, 0.15f, 0.1f);
                rouge.shadows = LightShadows.None;
            }
        }

        /// <summary>Règle l'atmosphère de la scène : ambiante presque noire et brouillard dense.</summary>
        private static void AssombrirAmbiance()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.025f, 0.03f, 0.035f);
            RenderSettings.ambientIntensity = 0.25f;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.012f, 0.016f, 0.02f);
            RenderSettings.fogDensity = 0.075f;

            // Si l'ambiance sonore a déjà été générée, on aligne son brouillard sur le nouveau
            AmbianceLabo ambiance = Object.FindFirstObjectByType<AmbianceLabo>();
            if (ambiance != null)
            {
                SerializedObject so = new SerializedObject(ambiance);
                SerializedProperty couleur = so.FindProperty("couleurBrouillard");
                SerializedProperty densite = so.FindProperty("densiteBrouillard");
                if (couleur != null) couleur.colorValue = new Color(0.012f, 0.016f, 0.02f);
                if (densite != null) densite.floatValue = 0.075f;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        // ====================================================================
        // Matériaux
        // ====================================================================

        private static void CreerMateriaux()
        {
            GenerateurLaboMorse.CreerDossier(GenerateurLaboMorse.DossierMateriaux);

            matMur         = GenerateurLaboMorse.Materiau("M_Decor_Mur", new Color(0.075f, 0.082f, 0.088f), 0.3f, 0.55f);
            matPlinthe     = GenerateurLaboMorse.Materiau("M_Decor_Plinthe", new Color(0.04f, 0.042f, 0.046f), 0.2f, 0.3f);
            matBande       = GenerateurLaboMorse.Materiau("M_Decor_Bande", new Color(0.32f, 0.26f, 0.06f), 0.25f, 0.1f);
            matSol         = GenerateurLaboMorse.Materiau("M_Decor_Sol", new Color(0.062f, 0.065f, 0.07f), 0.42f, 0.25f);
            matCaillebotis = GenerateurLaboMorse.Materiau("M_Decor_Caillebotis", new Color(0.09f, 0.093f, 0.1f), 0.6f, 0.8f);
            matPlafond     = GenerateurLaboMorse.Materiau("M_Decor_Plafond", new Color(0.035f, 0.037f, 0.04f), 0.15f, 0.2f);
            matMetal       = GenerateurLaboMorse.Materiau("M_Decor_Metal", new Color(0.13f, 0.14f, 0.15f), 0.5f, 0.85f);
            matRouille     = GenerateurLaboMorse.Materiau("M_Decor_Rouille", new Color(0.16f, 0.11f, 0.08f), 0.2f, 0.35f);
            matTuyau       = GenerateurLaboMorse.Materiau("M_Decor_Tuyau", new Color(0.1f, 0.11f, 0.12f), 0.45f, 0.8f);
            matPaillasse   = GenerateurLaboMorse.Materiau("M_Decor_Paillasse", new Color(0.085f, 0.09f, 0.095f), 0.4f, 0.15f);
            matCable       = GenerateurLaboMorse.Materiau("M_Decor_Cable", new Color(0.03f, 0.03f, 0.032f), 0.3f, 0f);
            matEcran       = GenerateurLaboMorse.Materiau("M_Decor_Ecran", new Color(0.03f, 0.1f, 0.07f), 0.9f, 0f,
                                                          new Color(0.08f, 0.5f, 0.32f));
            matUrgence     = GenerateurLaboMorse.Materiau("M_Decor_Urgence", new Color(0.5f, 0.05f, 0.03f), 0.8f, 0f,
                                                          new Color(1f, 0.12f, 0.08f) * 2.5f);

            matVerre       = MateriauTransparent("M_Decor_Verre", new Color(0.45f, 0.58f, 0.62f, 0.16f), 0.95f);
            matLiquide     = MateriauTransparent("M_Decor_Liquide", new Color(0.12f, 0.62f, 0.38f, 0.65f), 0.8f,
                                                 new Color(0.08f, 0.45f, 0.25f) * 1.4f);
            matBache       = MateriauTransparent("M_Decor_Bache", new Color(0.5f, 0.52f, 0.5f, 0.22f), 0.5f);
        }

        /// <summary>Matériau URP translucide (verre, liquide, bâche plastique).</summary>
        private static Material MateriauTransparent(string nom, Color couleur, float lissage, Color? emission = null)
        {
            string chemin = GenerateurLaboMorse.DossierMateriaux + "/" + nom + ".mat";
            Material existant = AssetDatabase.LoadAssetAtPath<Material>(chemin);
            if (existant != null) return existant;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");

            Material mat = new Material(shader) { color = couleur };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", couleur);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", lissage);

            // Passage en transparent (réglages URP)
            if (mat.HasProperty("_Surface"))
            {
                mat.SetFloat("_Surface", 1f);                 // 0 = opaque, 1 = transparent
                mat.SetFloat("_Blend", 0f);                   // alpha
                mat.SetFloat("_SrcBlend", 5f);                // SrcAlpha
                mat.SetFloat("_DstBlend", 10f);               // OneMinusSrcAlpha
                mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }

            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }

            AssetDatabase.CreateAsset(mat, chemin);
            return mat;
        }
    }
}
