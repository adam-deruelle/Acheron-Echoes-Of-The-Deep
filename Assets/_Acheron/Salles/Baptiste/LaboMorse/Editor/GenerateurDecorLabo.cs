using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;
using G = Acheron.Enigmes.Labo.Editeur.GenerateurLaboMorse;

namespace Acheron.Enigmes.Labo.Editeur
{
    /// <summary>
    /// Décor complet du laboratoire (version 2) : on ne garde QUE la géométrie de la salle.
    ///
    ///   - Murs : carrelage blanc sale et fissuré jusqu'à 2,10 m, béton peint écaillé au-dessus.
    ///   - Sol en béton taché, plafond en dalles auréolées d'humidité (UV calées sur le monde,
    ///     donc rien n'est étiré).
    ///   - Trois cuves : deux habitées (les créatures sont mises à l'échelle pour tenir DANS le
    ///     liquide, éclairées par-dessous), la troisième éventrée et vide. La chose a filé par la
    ///     bouche d'aération voisine, où brillent deux yeux.
    ///   - Mise en scène : sang, traînées, griffures, housse mortuaire sur un brancard,
    ///     casiers, étagère à spécimens, poste de contrôle, papiers au sol, gyrophare d'alarme.
    ///   - Rendu : ombres douces sur les lumières clés, sonde de réflexion, brouillard bas,
    ///     poussière en suspension, post-traitement (bloom, ACES, vignette, grain).
    ///
    /// Les objets d'origine sont rangés (désactivés, pas supprimés) sous "Decor_Origine_(masque)".
    /// </summary>
    internal static class GenerateurDecorLabo
    {
        private const string RacineMasque = "Decor_Origine_(masque)";
        private const string Dossier = G.DossierLabo;
        private const string DossierMaillages = Dossier + "/Maillages";
        private const string DossierTextures = Dossier + "/Textures";
        private const string DossierTexturesCommun = "Assets/_Acheron/Commun/Textures";
        private const string CheminProfil = Dossier + "/Profil_PostTraitement_Labo.asset";

        private const float HauteurPlafond = 4.25f;
        private const float HauteurCarrelage = 2.1f;
        private const float HauteurDecalSol = 0.03f;

        private static readonly string[] ANePasMasquer =
        {
            "Labo", "PolyShape", "Plane", "EventSystem",
            "Enigme_Labo_Morse", "Ambiance_Labo", "Decor_Labo", "Arme_Labo", "Impacts_Balles", RacineMasque
        };

        private static Material mCarrelage, mPeinture, mSol, mPlafond, mMetal, mMetalFonce, mRouille, mMeuble,
                                mVerre, mLiquide, mEcran, mUrgence, mCable, mHousse, mMatelas, mNoir, mYeux,
                                mBlouse, mJaune, mParticule, mBulle,
                                dSangFlaque, dSangTrainee, dSangEclab, dGriffures, dVertFlaque, dVertTrainee,
                                dPapier, dEau, dFissures;

        private static readonly List<Transform> reperesMurs = new List<Transform>();

        // ====================================================================
        // Menus
        // ====================================================================

        [MenuItem("Acheron/Labo Baptiste/3 - Refaire tout le décor (sombre)", priority = 202)]
        private static void RefaireDecor()
        {
            Transform salle = G.TrouverSalle();
            if (salle == null) return;

            UnityEngine.Random.InitState(2026);   // même tirage à chaque génération

            PreparerTextures();
            CreerMateriaux();

            G.Remplacer(G.RacineDecor);
            paquets.Clear();
            GameObject racine = new GameObject(G.RacineDecor);
            Undo.RegisterCreatedObjectUndo(racine, "Refaire le décor du labo");

            int masques = MasquerDecorOrigine();
            SupprimerAnciennesCuvesAmbiance();

            List<Transform> murs = G.ListerMurs(salle);
            Vector3 centre = G.CentreSalle(salle);
            List<Vector3> contour = ContourInterieur(murs, centre);
            reperesMurs.Clear();

            Transform r = racine.transform;
            ConstruireSolEtPlafond(r, contour, centre);
            ConstruireMurs(r, murs, centre);
            ConstruireTuyauterie(r, murs, centre);
            ConstruireCuves(r, murs, centre);
            ConstruireMobilier(r, murs, centre);
            ConstruireCentreDeSalle(r, murs, centre);
            ConstruireEclairage(r, murs, centre);
            ConstruireParticules(r, centre);
            ConfigurerPostTraitement(r);
            ActiverLumieresAdditionnelles();
            ReglerAtmosphere();

            AssetDatabase.SaveAssets();
            G.MarquerScene();
            Selection.activeGameObject = racine;

            Debug.Log("[Labo] Décor v2 généré. " + masques + " objet(s) d'origine rangés sous \"" + RacineMasque +
                      "\". Les murs de la salle n'ont pas été modifiés.", racine);
        }

        [MenuItem("Acheron/Labo Baptiste/Restaurer le décor d'origine", priority = 221)]
        private static void RestaurerDepuisMenu()
        {
            G.Remplacer(G.RacineDecor);
            int restaures = RestaurerOriginaux();
            G.MarquerScene();
            Debug.Log("[Labo] Décor d'origine restauré (" + restaures + " objet(s)) et nouveau décor supprimé.");
        }

        // ====================================================================
        // Masquer / restaurer le décor d'origine
        // ====================================================================

        private static int MasquerDecorOrigine()
        {
            GameObject masque = TrouverRacine(RacineMasque);
            if (masque == null)
            {
                masque = new GameObject(RacineMasque);
                Undo.RegisterCreatedObjectUndo(masque, "Masquer le décor d'origine");
            }
            masque.SetActive(true);

            List<Transform> aRanger = new List<Transform>();
            foreach (GameObject racine in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (racine == masque || EstAGarder(racine.name)) continue;
                aRanger.Add(racine.transform);
            }
            foreach (Transform t in aRanger) Undo.SetTransformParent(t, masque.transform, "Masquer le décor d'origine");

            masque.SetActive(false);
            return aRanger.Count;
        }

        internal static int RestaurerOriginaux()
        {
            GameObject masque = TrouverRacine(RacineMasque);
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

        private static GameObject TrouverRacine(string nom)
        {
            foreach (GameObject racine in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (racine.name == nom) return racine;
            }
            return null;
        }

        private static bool EstAGarder(string nom)
        {
            foreach (string garde in ANePasMasquer) if (nom == garde) return true;
            return nom.Contains("XR Origin") || nom.Contains("XR Rig") || nom.Contains("XR Interaction");
        }

        /// <summary>L'ancienne ambiance avait ses propres lumières de cuves, placées sur les modèles d'origine : on les retire.</summary>
        private static void SupprimerAnciennesCuvesAmbiance()
        {
            GameObject ambiance = GameObject.Find("Ambiance_Labo");
            if (ambiance == null) return;
            Transform cuves = ambiance.transform.Find("Cuves");
            if (cuves != null) Undo.DestroyObjectImmediate(cuves.gameObject);
        }

        // ====================================================================
        // Textures et matériaux
        // ====================================================================

        private static void PreparerTextures()
        {
            G.CreerDossier(DossierTextures);
            G.CreerDossier(DossierMaillages);

            // Copie du carrelage du projet (on ne touche pas aux réglages des originaux)
            CopierSiAbsent(DossierTexturesCommun + "/Tiles133C_2K-JPG_Color.jpg", DossierTextures + "/Carrelage_Couleur.jpg");
            CopierSiAbsent(DossierTexturesCommun + "/Tiles133C_2K-JPG_NormalGL.jpg", DossierTextures + "/Carrelage_Normal.jpg");
            CopierSiAbsent(DossierTexturesCommun + "/Tiles133C_2K-JPG_AmbientOcclusion.jpg", DossierTextures + "/Carrelage_AO.jpg");

            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { DossierTextures }))
            {
                string chemin = AssetDatabase.GUIDToAssetPath(guid);
                string nom = System.IO.Path.GetFileNameWithoutExtension(chemin);

                bool normale = nom.EndsWith("_Normal");
                bool donnees = nom.EndsWith("_Masque") || nom.EndsWith("_AO");
                bool decal = nom.StartsWith("T_Sang") || nom.StartsWith("T_Griffures") || nom.StartsWith("T_Liquide") ||
                             nom.StartsWith("T_Papier") || nom.StartsWith("T_Particule") || nom.StartsWith("T_Verre_Fissures");
                bool alpha = decal || nom.StartsWith("T_Verre");

                TextureImporter ti = AssetImporter.GetAtPath(chemin) as TextureImporter;
                if (ti == null) continue;

                bool change = false;
                TextureImporterType type = normale ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (ti.textureType != type) { ti.textureType = type; change = true; }
                bool srgb = !(normale || donnees);
                if (ti.sRGBTexture != srgb) { ti.sRGBTexture = srgb; change = true; }
                TextureWrapMode wrap = decal ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                if (ti.wrapMode != wrap) { ti.wrapMode = wrap; change = true; }
                if (ti.alphaIsTransparency != alpha) { ti.alphaIsTransparency = alpha; change = true; }
                if (ti.anisoLevel != 8) { ti.anisoLevel = 8; change = true; }
                if (ti.maxTextureSize != 2048) { ti.maxTextureSize = 2048; change = true; }
                if (change) ti.SaveAndReimport();
            }
        }

        private static void CopierSiAbsent(string source, string destination)
        {
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(destination) != null) return;
            if (!AssetDatabase.CopyAsset(source, destination))
                Debug.LogWarning("[Labo] Texture introuvable : " + source);
        }

        private static Texture2D Tex(string nom)
        {
            foreach (string ext in new[] { ".png", ".jpg" })
            {
                Texture2D t = AssetDatabase.LoadAssetAtPath<Texture2D>(DossierTextures + "/" + nom + ext);
                if (t != null) return t;
            }
            Debug.LogWarning("[Labo] Texture manquante : " + nom);
            return null;
        }

        private static void CreerMateriaux()
        {
            G.CreerDossier(G.DossierMateriaux);

            // Surfaces (les UV des murs, du sol et du plafond sont en mètres : la tuile = 1)
            mCarrelage = Mat("M2_Carrelage", new Color(0.78f, 0.8f, 0.78f), 0.45f, 0f, Tex("Carrelage_Couleur"), Tex("Carrelage_Normal"), 1.2f, null, Tex("Carrelage_AO"));
            mPeinture  = Mat("M2_Peinture", Color.white, 0.3f, 0f, Tex("T_Mur_Albedo"), Tex("T_Mur_Normal"), 1f, Tex("T_Mur_Masque"));
            mSol       = Mat("M2_Sol", new Color(0.85f, 0.85f, 0.85f), 1f, 0f, Tex("T_Sol_Albedo"), Tex("T_Sol_Normal"), 1f, Tex("T_Sol_Masque"));
            mPlafond   = Mat("M2_Plafond", new Color(0.55f, 0.55f, 0.53f), 0.1f, 0f, Tex("T_Plafond_Albedo"), Tex("T_Plafond_Normal"), 1f);

            // Métaux et mobilier (cubes : la texture couvre chaque face)
            mMetal      = Mat("M2_Metal", Color.white, 1f, 1f, Tex("T_Metal_Albedo"), Tex("T_Metal_Normal"), 0.8f, Tex("T_Metal_Masque"));
            mMetalFonce = Mat("M2_MetalFonce", new Color(0.35f, 0.36f, 0.38f), 0.9f, 1f, Tex("T_Metal_Albedo"), Tex("T_Metal_Normal"), 0.8f, Tex("T_Metal_Masque"));
            mRouille    = Mat("M2_Rouille", new Color(0.75f, 0.55f, 0.45f), 0.6f, 0.4f, Tex("T_Metal_Albedo"), Tex("T_Metal_Normal"), 1.2f, Tex("T_Metal_Masque"));
            mMeuble     = Mat("M2_Meuble", new Color(0.42f, 0.5f, 0.55f), 0.7f, 0.6f, Tex("T_Metal_Albedo"), Tex("T_Metal_Normal"), 0.6f, Tex("T_Metal_Masque"));
            mCable      = Mat("M2_Cable", new Color(0.025f, 0.025f, 0.028f), 0.35f, 0f);
            mNoir       = Mat("M2_Noir", new Color(0.005f, 0.005f, 0.006f), 0.05f, 0f);
            mHousse     = Mat("M2_Housse", new Color(0.02f, 0.022f, 0.025f), 0.78f, 0f);
            mMatelas    = Mat("M2_Matelas", new Color(0.16f, 0.2f, 0.22f), 0.35f, 0f);
            mBlouse     = Mat("M2_Blouse", new Color(0.62f, 0.62f, 0.58f), 0.2f, 0f);
            mJaune      = Mat("M2_Jaune", new Color(0.72f, 0.56f, 0.05f), 0.35f, 0f);
            mEcran      = Mat("M2_Ecran", new Color(0.02f, 0.06f, 0.04f), 0.9f, 0f, null, null, 1f, null, null, new Color(0.06f, 0.4f, 0.22f));
            mUrgence    = Mat("M2_Urgence", new Color(0.4f, 0.03f, 0.02f), 0.8f, 0f, null, null, 1f, null, null, new Color(1f, 0.08f, 0.05f) * 3f);
            mYeux       = Mat("M2_Yeux", new Color(0.3f, 0.35f, 0.1f), 0.9f, 0f, null, null, 1f, null, null, new Color(0.85f, 1f, 0.35f) * 4f);

            // Verre et liquide des cuves
            mVerre   = MatTransparent("M2_Verre", new Color(0.8f, 0.92f, 0.9f, 0.7f), 0.96f, Tex("T_Verre_Sale"), null, 10);
            mLiquide = MatTransparent("M2_Liquide", new Color(0.1f, 0.35f, 0.24f, 0.26f), 0.97f, null, new Color(0.004f, 0.03f, 0.016f), 5);

            // Décalcomanies (posées à plat sur le sol ou contre les murs)
            dSangFlaque  = MatTransparent("D_Sang_Flaque", Color.white, 0.88f, Tex("T_Sang_Flaque"), null, 20);
            dSangTrainee = MatTransparent("D_Sang_Trainee", Color.white, 0.8f, Tex("T_Sang_Trainee"), null, 21);
            dSangEclab   = MatTransparent("D_Sang_Eclaboussures", Color.white, 0.75f, Tex("T_Sang_Eclaboussures"), null, 22);
            dGriffures   = MatTransparent("D_Griffures", Color.white, 0.2f, Tex("T_Griffures"), null, 23);
            dVertFlaque  = MatTransparent("D_Liquide_Flaque", new Color(0.35f, 0.5f, 0.35f, 0.9f), 0.95f, Tex("T_Liquide_Flaque"), new Color(0.003f, 0.025f, 0.012f), 24);
            dVertTrainee = MatTransparent("D_Liquide_Trainee", new Color(0.35f, 0.5f, 0.35f, 0.9f), 0.92f, Tex("T_Liquide_Trainee"), new Color(0.003f, 0.02f, 0.01f), 25);
            dPapier      = Mat("D_Papier", new Color(0.8f, 0.79f, 0.74f), 0.15f, 0f, Tex("T_Papier"));
            dEau         = MatTransparent("D_Eau", new Color(0.12f, 0.14f, 0.15f, 0.85f), 0.98f, Tex("T_Liquide_Flaque"), null, 26);
            dFissures    = MatTransparent("D_Verre_Fissures", Color.white, 0.9f, Tex("T_Verre_Fissures"), null, 27);

            // Particules
            mParticule = MatParticule("P2_Brume", Tex("T_Particule"), new Color(0.6f, 0.68f, 0.68f, 1f), false);
            mBulle     = MatParticule("P2_Bulle", Tex("T_Particule"), new Color(0.6f, 1f, 0.8f, 1f), true);
        }

        /// <summary>Matériau URP/Lit opaque (créé ou mis à jour : relancer le menu applique les nouveaux réglages).</summary>
        private static Material Mat(string nom, Color teinte, float lissage, float metal, Texture2D albedo = null,
                                    Texture2D normale = null, float forceNormale = 1f, Texture2D masque = null,
                                    Texture2D occlusion = null, Color? emission = null)
        {
            string chemin = G.DossierMateriaux + "/" + nom + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
            bool nouveau = m == null;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (nouveau) m = new Material(shader); else m.shader = shader;

            m.SetColor("_BaseColor", teinte);
            m.SetTexture("_BaseMap", albedo);
            m.SetTextureScale("_BaseMap", Vector2.one);
            m.SetFloat("_Smoothness", lissage);
            m.SetFloat("_Metallic", metal);

            Activer(m, "_NORMALMAP", normale != null);
            m.SetTexture("_BumpMap", normale);
            m.SetFloat("_BumpScale", forceNormale);

            Activer(m, "_METALLICSPECGLOSSMAP", masque != null);
            m.SetTexture("_MetallicGlossMap", masque);

            Activer(m, "_OCCLUSIONMAP", occlusion != null);
            m.SetTexture("_OcclusionMap", occlusion);
            m.SetFloat("_OcclusionStrength", 1f);

            Activer(m, "_EMISSION", emission.HasValue);
            m.SetColor("_EmissionColor", emission ?? Color.black);
            m.globalIlluminationFlags = emission.HasValue ? MaterialGlobalIlluminationFlags.RealtimeEmissive : MaterialGlobalIlluminationFlags.EmissiveIsBlack;

            // Opaque
            m.SetFloat("_Surface", 0f);
            m.SetFloat("_SrcBlend", 1f);
            m.SetFloat("_DstBlend", 0f);
            m.SetFloat("_ZWrite", 1f);
            m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = -1;

            if (nouveau) AssetDatabase.CreateAsset(m, chemin); else EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Matériau URP/Lit transparent (verre, liquide, décalcomanies).</summary>
        private static Material MatTransparent(string nom, Color teinte, float lissage, Texture2D albedo, Color? emission, int ordre)
        {
            Material m = Mat(nom, teinte, lissage, 0f, albedo, null, 1f, null, null, emission);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.SetShaderPassEnabled("ShadowCaster", false);
            m.renderQueue = (int)RenderQueue.Transparent + ordre;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material MatParticule(string nom, Texture2D tex, Color couleur, bool additif)
        {
            string chemin = G.DossierMateriaux + "/" + nom + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
            bool nouveau = m == null;
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (nouveau) m = new Material(shader); else m.shader = shader;

            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", couleur);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additif ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additif ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent + 50;

            if (nouveau) AssetDatabase.CreateAsset(m, chemin); else EditorUtility.SetDirty(m);
            return m;
        }

        private static void Activer(Material m, string motCle, bool actif)
        {
            if (actif) m.EnableKeyword(motCle); else m.DisableKeyword(motCle);
        }

        // ====================================================================
        // Maillages sur mesure (UV en mètres : les textures ne sont jamais étirées)
        // ====================================================================

        private static readonly Dictionary<string, Object> paquets = new Dictionary<string, Object>();

        /// <summary>
        /// Range un maillage dans un fichier "paquet" (un fichier .asset par groupe au lieu de
        /// dizaines de petits fichiers). Les paquets sont recréés à chaque génération.
        /// </summary>
        private static Mesh Empaqueter(Mesh mesh, string paquet)
        {
            string chemin = DossierMaillages + "/" + paquet + ".asset";
            if (!paquets.TryGetValue(chemin, out Object principal))
            {
                AssetDatabase.DeleteAsset(chemin);
                AssetDatabase.CreateAsset(mesh, chemin);
                paquets[chemin] = mesh;
                return mesh;
            }
            AssetDatabase.AddObjectToAsset(mesh, principal);
            return mesh;
        }

        private static Mesh Sauver(Mesh mesh, string nom)
        {
            string chemin = DossierMaillages + "/" + nom + ".asset";
            Mesh existant = AssetDatabase.LoadAssetAtPath<Mesh>(chemin);
            if (existant != null)
            {
                EditorUtility.CopySerialized(mesh, existant);
                EditorUtility.SetDirty(existant);
                return existant;
            }
            AssetDatabase.CreateAsset(mesh, chemin);
            return mesh;
        }

        /// <summary>Panneau vertical tourné vers -Z (vers la salle), de y0 à y1, UV en mètres / taille de tuile.</summary>
        private static Mesh MeshMur(string nom, float x0, float x1, float y0, float y1, float tuile, string paquet)
        {
            Mesh m = new Mesh { name = nom };
            m.vertices = new[] { new Vector3(x0, y0, 0f), new Vector3(x0, y1, 0f), new Vector3(x1, y1, 0f), new Vector3(x1, y0, 0f) };
            m.uv = new[] { new Vector2(x0 / tuile, y0 / tuile), new Vector2(x0 / tuile, y1 / tuile), new Vector2(x1 / tuile, y1 / tuile), new Vector2(x1 / tuile, y0 / tuile) };
            m.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.RecalculateTangents();
            m.RecalculateBounds();
            return Empaqueter(m, paquet);
        }

        private static GameObject ObjetMaillage(string nom, Transform parent, Mesh mesh, Material mat, bool ombres = true)
        {
            GameObject go = new GameObject(nom, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ombres ? ShadowCastingMode.On : ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic);
            return go;
        }

        // ====================================================================
        // Sol et plafond
        // ====================================================================

        private static List<Vector3> ContourInterieur(List<Transform> murs, Vector3 centre)
        {
            List<Vector3> bruts = new List<Vector3>();
            foreach (Transform mur in murs)
            {
                Vector3 normale = G.NormaleInterieure(mur, centre);
                Vector3 leLong = Vector3.Cross(Vector3.up, normale).normalized;
                Vector3 surface = mur.position + normale * (mur.lossyScale.x * 0.5f);
                float demi = mur.lossyScale.z * 0.5f;
                bruts.Add(new Vector3(surface.x, centre.y, surface.z) + leLong * demi);
                bruts.Add(new Vector3(surface.x, centre.y, surface.z) - leLong * demi);
            }

            List<Vector3> points = new List<Vector3>();
            List<int> comptes = new List<int>();
            foreach (Vector3 p in bruts)
            {
                bool fusion = false;
                for (int i = 0; i < points.Count; i++)
                {
                    if ((points[i] - p).sqrMagnitude < 1.4f)
                    {
                        points[i] = (points[i] * comptes[i] + p) / (comptes[i] + 1);
                        comptes[i]++; fusion = true; break;
                    }
                }
                if (!fusion) { points.Add(p); comptes.Add(1); }
            }

            points.Sort((a, b) => Mathf.Atan2(a.z - centre.z, a.x - centre.x).CompareTo(Mathf.Atan2(b.z - centre.z, b.x - centre.x)));
            return points;
        }

        private static void Dalles(Transform parent, List<Vector3> contour, Vector3 centre, float tuile, bool versLeHaut, Material mat, string paquet)
        {
            const float pas = 2.5f;
            List<Vector2> poly = new List<Vector2>();
            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            foreach (Vector3 p in contour)
            {
                Vector2 l = new Vector2(p.x - centre.x, p.z - centre.z);
                poly.Add(l);
                minX = Mathf.Min(minX, l.x); maxX = Mathf.Max(maxX, l.x); minZ = Mathf.Min(minZ, l.y); maxZ = Mathf.Max(maxZ, l.y);
            }
            int n = 0;
            for (float x = minX; x < maxX - 0.01f; x += pas)
            {
                for (float z = minZ; z < maxZ - 0.01f; z += pas)
                {
                    List<Vector2> cellule = new List<Vector2>
                    {
                        new Vector2(x, z), new Vector2(x + pas, z), new Vector2(x + pas, z + pas), new Vector2(x, z + pas)
                    };
                    List<Vector2> morceau = Decouper(cellule, poly);
                    if (morceau.Count < 3 || Aire(morceau) < 0.01f) continue;
                    n++;
                    Mesh mesh = MeshDalle((versLeHaut ? "Sol_" : "Plafond_") + n, morceau, tuile, versLeHaut, paquet);
                    ObjetMaillage("Dalle_" + n, parent, mesh, mat, !versLeHaut);
                }
            }
        }

        /// <summary>Découpe un polygone convexe par un autre (Sutherland-Hodgman).</summary>
        private static List<Vector2> Decouper(List<Vector2> sujet, List<Vector2> clip)
        {
            float sens = Mathf.Sign(AireSignee(clip));
            List<Vector2> sortie = new List<Vector2>(sujet);
            for (int i = 0; i < clip.Count && sortie.Count > 0; i++)
            {
                Vector2 a = clip[i], b = clip[(i + 1) % clip.Count];
                List<Vector2> entree = sortie;
                sortie = new List<Vector2>();
                for (int j = 0; j < entree.Count; j++)
                {
                    Vector2 p = entree[j], q = entree[(j + 1) % entree.Count];
                    float dp = sens * Croix(b - a, p - a), dq = sens * Croix(b - a, q - a);
                    if (dp >= 0f) sortie.Add(p);
                    if ((dp >= 0f) != (dq >= 0f)) sortie.Add(p + (q - p) * (dp / (dp - dq)));
                }
            }
            return sortie;
        }

        private static float Croix(Vector2 a, Vector2 b) { return a.x * b.y - a.y * b.x; }

        private static float AireSignee(List<Vector2> p)
        {
            float s = 0f;
            for (int i = 0; i < p.Count; i++) s += Croix(p[i], p[(i + 1) % p.Count]);
            return s * 0.5f;
        }

        private static float Aire(List<Vector2> p) { return Mathf.Abs(AireSignee(p)); }

        private static Mesh MeshDalle(string nom, List<Vector2> poly, float tuile, bool versLeHaut, string paquet)
        {
            int n = poly.Count;
            Vector3[] v = new Vector3[n];
            Vector2[] uv = new Vector2[n];
            Vector3[] nor = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                v[i] = new Vector3(poly[i].x, 0f, poly[i].y);
                uv[i] = poly[i] / tuile;
                nor[i] = versLeHaut ? Vector3.up : Vector3.down;
            }
            // Triangles orientés pour que la face visible regarde vers le haut (sol) ou le bas (plafond)
            bool trigo = AireSignee(poly) > 0f;   // sens trigo dans le plan (x, z)
            List<int> tri = new List<int>();
            for (int i = 1; i < n - 1; i++)
            {
                bool inverser = trigo == versLeHaut;
                if (inverser) { tri.Add(0); tri.Add(i + 1); tri.Add(i); }
                else { tri.Add(0); tri.Add(i); tri.Add(i + 1); }
            }
            Mesh m = new Mesh { name = nom, vertices = v, uv = uv, normals = nor, triangles = tri.ToArray() };
            m.RecalculateTangents();
            m.RecalculateBounds();
            return Empaqueter(m, paquet);
        }

        /// <summary>Polygone horizontal double face (sol / plafond), UV en mètres / tuile.</summary>
        private static Mesh MeshPolygone(string nom, List<Vector3> contour, Vector3 centre, float tuile)
        {
            int n = contour.Count;
            Vector3[] v = new Vector3[(n + 1) * 2];
            Vector2[] uv = new Vector2[v.Length];
            Vector3[] nor = new Vector3[v.Length];

            for (int cote = 0; cote < 2; cote++)
            {
                int d = cote * (n + 1);
                v[d] = Vector3.zero; uv[d] = Vector2.zero; nor[d] = cote == 0 ? Vector3.up : Vector3.down;
                for (int i = 0; i < n; i++)
                {
                    Vector3 l = contour[i] - centre;
                    v[d + 1 + i] = new Vector3(l.x, 0f, l.z);
                    uv[d + 1 + i] = new Vector2(l.x / tuile, l.z / tuile);
                    nor[d + 1 + i] = nor[d];
                }
            }

            List<int> tri = new List<int>();
            for (int i = 0; i < n; i++)
            {
                int s = (i + 1) % n;
                tri.Add(0); tri.Add(1 + s); tri.Add(1 + i);
                tri.Add(n + 1); tri.Add(n + 2 + i); tri.Add(n + 2 + s);
            }

            Mesh m = new Mesh { name = nom, vertices = v, uv = uv, normals = nor, triangles = tri.ToArray() };
            m.RecalculateTangents();
            m.RecalculateBounds();
            return Sauver(m, nom);
        }

        private static void ConstruireSolEtPlafond(Transform parent, List<Vector3> contour, Vector3 centre)
        {
            if (contour.Count < 3) { Debug.LogWarning("[Labo] Contour de la salle incalculable."); return; }

            GameObject groupe = G.Vide("Sol_Et_Plafond", parent, centre);

            // Découpés en dalles de 2,5 m (même raison que les murs : 4 lumières max par objet)
            GameObject sol = G.Vide("Sol", groupe.transform, Vector3.zero);
            sol.transform.position = new Vector3(centre.x, G.HauteurSol + 0.02f, centre.z);
            GameObject plafond = G.Vide("Plafond", groupe.transform, Vector3.zero);
            plafond.transform.position = new Vector3(centre.x, G.HauteurSol + HauteurPlafond, centre.z);
            Dalles(sol.transform, contour, centre, 4f, true, mSol, "Paquet_Sol");
            Dalles(plafond.transform, contour, centre, 2.4f, false, mPlafond, "Paquet_Plafond");

            // Poutres : longueur calculée pour rester dans la pièce
            float rayon = 0f;
            foreach (Vector3 p in contour) rayon = Mathf.Max(rayon, Vector3.Distance(p, centre));
            rayon *= 0.9f;
            for (int i = 0; i < 4; i++)
            {
                float x = -5.4f + i * 3.6f;
                float demi = Mathf.Sqrt(Mathf.Max(0.5f, rayon * rayon - x * x));
                GameObject poutre = G.Cube("Poutre_" + (i + 1), groupe.transform, Vector3.zero, new Vector3(0.26f, 0.32f, demi * 2f), mMetalFonce);
                poutre.transform.position = centre + new Vector3(x, G.HauteurSol + HauteurPlafond - 0.18f, 0f);
            }

            // Deux grilles d'évacuation, dont une qui déborde (eau stagnante)
            for (int i = 0; i < 2; i++)
            {
                Vector3 p = centre + new Vector3(i == 0 ? -3.2f : 3.6f, G.HauteurSol + 0.035f, i == 0 ? 2.6f : -3.0f);
                GameObject grille = G.Cube("Grille_Evacuation_" + (i + 1), groupe.transform, Vector3.zero, new Vector3(0.6f, 0.03f, 0.6f), mRouille);
                grille.transform.position = p;
                for (int b = 0; b < 5; b++)
                {
                    G.Cube("Fente_" + (b + 1), grille.transform, new Vector3(-0.32f + b * 0.16f, 0.6f, 0f), new Vector3(0.06f, 0.2f, 0.8f), mNoir, false, false);
                }
                if (i == 1) DecalSol("Eau_Stagnante", groupe.transform, p + new Vector3(0.4f, 0f, 0.3f), new Vector2(2.2f, 1.6f), 25f, dEau);
            }
        }

        // ====================================================================
        // Murs : carrelage + béton peint
        // ====================================================================

        private static void ConstruireMurs(Transform parent, List<Transform> murs, Vector3 centre)
        {
            GameObject groupe = G.Vide("Murs", parent, centre);
            for (int i = 0; i < murs.Count; i++)
            {
                Transform mur = murs[i];
                float L = mur.lossyScale.z;

                GameObject h = G.PlacerContreMur("Mur_" + (i + 1), groupe.transform, mur, centre, 0f, 0f, 0.015f);
                Transform t = h.transform;

                // Découpé en tronçons d'environ 2,5 m : URP n'éclaire chaque objet qu'avec ses
                // 4 lumières les plus proches, un mur d'un seul tenant resterait presque noir.
                int troncons = Mathf.Max(1, Mathf.RoundToInt(L / 2.5f));
                for (int k = 0; k < troncons; k++)
                {
                    float x0 = -L * 0.5f + L * k / troncons, x1 = -L * 0.5f + L * (k + 1) / troncons;
                    string n = "Mur_" + (i + 1) + "_" + (k + 1);
                    ObjetMaillage("Carrelage_" + (k + 1), t, MeshMur(n + "_Carrelage", x0, x1, 0f, HauteurCarrelage, 1.6f, "Paquet_Murs"), mCarrelage);
                    ObjetMaillage("Peinture_" + (k + 1), t, MeshMur(n + "_Peinture", x0, x1, HauteurCarrelage, HauteurPlafond, 2f, "Paquet_Murs"), mPeinture);
                }

                G.Cube("Listel", t, new Vector3(0f, HauteurCarrelage, -0.02f), new Vector3(L, 0.05f, 0.04f), mMetalFonce);
                G.Cube("Plinthe", t, new Vector3(0f, 0.07f, -0.015f), new Vector3(L, 0.14f, 0.03f), mMetalFonce);

                reperesMurs.Add(t);
            }
        }

        // ====================================================================
        // Tuyauterie
        // ====================================================================

        private static void ConstruireTuyauterie(Transform parent, List<Transform> murs, Vector3 centre)
        {
            GameObject groupe = G.Vide("Tuyauterie", parent, centre);
            Quaternion couche = Quaternion.Euler(0f, 0f, 90f);

            for (int i = 0; i < murs.Count; i++)
            {
                GameObject bloc = G.PlacerContreMur("Tuyaux_" + (i + 1), groupe.transform, murs[i], centre, 0f, 0f, 0.35f);
                Transform b = bloc.transform;
                float L = murs[i].lossyScale.z - 0.5f;

                G.Primitive(PrimitiveType.Cylinder, "Tuyau_Gros", b, new Vector3(0f, 3.8f, 0f), new Vector3(0.24f, L * 0.5f, 0.24f), couche, mMetal, true, false);
                G.Primitive(PrimitiveType.Cylinder, "Tuyau_Fin", b, new Vector3(0f, 3.52f, 0.06f), new Vector3(0.12f, L * 0.5f, 0.12f), couche, mRouille, true, false);
                for (int c = 0; c < 4; c++)
                {
                    float x = -L * 0.4f + c * L * 0.27f;
                    G.Primitive(PrimitiveType.Cylinder, "Collier_" + (c + 1), b, new Vector3(x, 3.8f, 0f), new Vector3(0.3f, 0.035f, 0.3f), couche, mMetalFonce, true, false);
                    G.Cube("Support_" + (c + 1), b, new Vector3(x, 3.8f, 0.2f), new Vector3(0.04f, 0.04f, 0.4f), mMetalFonce);
                }
                G.Cube("Chemin_Cables", b, new Vector3(0f, 3.25f, 0.05f), new Vector3(L, 0.06f, 0.3f), mMetalFonce);
            }
        }

        // ====================================================================
        // Cuves
        // ====================================================================

        private static void ConstruireCuves(Transform parent, List<Transform> murs, Vector3 centre)
        {
            if (murs.Count == 0) return;
            Transform mur = murs[0];
            GameObject groupe = G.Vide("Cuves_Confinement", parent, centre);

            // Celle du milieu, face à l'entrée, abrite la plus grosse créature
            string[] modeles = { "alien_animation_test", "the_aquatomech_-_monster", null };
            float[] decalages = { -3.1f, 0f, 3.1f };
            float[] rotations = { 200f, 160f, 0f };

            for (int i = 0; i < 3; i++)
            {
                GameObject cuve = G.PlacerContreMur("Cuve_" + (i + 1), groupe.transform, mur, centre, decalages[i], 0f, 1.05f);
                Transform c = cuve.transform;
                bool brisee = modeles[i] == null;

                // Structure commune
                G.Primitive(PrimitiveType.Cylinder, "Socle", c, new Vector3(0f, 0.22f, 0f), new Vector3(1.8f, 0.22f, 1.8f), Quaternion.identity, mMetalFonce, true, true);
                G.Primitive(PrimitiveType.Cylinder, "Couronne_Basse", c, new Vector3(0f, 0.47f, 0f), new Vector3(1.74f, 0.05f, 1.74f), Quaternion.identity, mMetal, true, false);
                G.Primitive(PrimitiveType.Cylinder, "Couronne_Haute", c, new Vector3(0f, 2.8f, 0f), new Vector3(1.74f, 0.1f, 1.74f), Quaternion.identity, mMetal, true, false);
                G.Primitive(PrimitiveType.Cylinder, "Chapeau", c, new Vector3(0f, 2.95f, 0f), new Vector3(1.2f, 0.06f, 1.2f), Quaternion.identity, mMetalFonce, true, false);
                for (int m = 0; m < 4; m++)
                {
                    Vector3 p = Quaternion.Euler(0f, m * 90f + 45f, 0f) * new Vector3(0.8f, 0f, 0f);
                    G.Cube("Montant_" + (m + 1), c, new Vector3(p.x, 1.62f, p.z), new Vector3(0.07f, 2.35f, 0.07f), mMetal);
                }
                G.Cube("Boitier_Technique", c, new Vector3(0f, 0.48f, 0.88f), new Vector3(0.7f, 0.6f, 0.32f), mRouille);
                G.Cube("Ecran_Cuve", c, new Vector3(0f, 0.6f, 0.715f), new Vector3(0.36f, 0.22f, 0.02f), brisee ? mNoir : mEcran, false, false);
                for (int k = 0; k < 3; k++)
                {
                    G.Primitive(PrimitiveType.Cylinder, "Gaine_" + (k + 1), c, new Vector3(-0.35f + k * 0.35f, 3.6f, 0.25f),
                                new Vector3(0.1f, 0.65f, 0.1f), Quaternion.Euler(k * 6f - 6f, 0f, 0f), mCable, true, false);
                }

                if (!brisee)
                {
                    AudioSource source = cuve.AddComponent<AudioSource>();
                    source.playOnAwake = false; source.loop = true; source.spatialBlend = 1f;

                    G.Primitive(PrimitiveType.Cylinder, "Liquide", c, new Vector3(0f, 1.6f, 0f), new Vector3(1.48f, 1.12f, 1.48f), Quaternion.identity, mLiquide, false, false)
                     .GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                    G.Primitive(PrimitiveType.Cylinder, "Verre", c, new Vector3(0f, 1.62f, 0f), new Vector3(1.6f, 1.17f, 1.6f), Quaternion.identity, mVerre, false, false)
                     .GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

                    // La créature du milieu est très large (tentacules) : on lui laisse tout le diamètre du liquide
                    bool large = i == 1;
                    GameObject specimen = PlacerSpecimen(G.ChargerModele(modeles[i]), c, new Vector3(0f, 1.6f, 0f),
                                                         large ? 2.0f : 1.75f, large ? 1.42f : 1.12f, rotations[i]);
                    if (specimen != null) specimen.AddComponent<AnimationLente>();

                    // Éclairage par-dessous : la silhouette se découpe dans le liquide
                    Light dessous = G.Vide("Lumiere_Dessous", c, new Vector3(0f, 0.55f, 0f)).AddComponent<Light>();
                    dessous.type = LightType.Spot; dessous.spotAngle = 75f; dessous.innerSpotAngle = 30f;
                    dessous.range = 3.6f; dessous.intensity = 5f; dessous.color = new Color(0.4f, 1f, 0.72f);
                    dessous.shadows = LightShadows.Soft;
                    dessous.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

                    Light lueur = G.Vide("Lueur_Cuve", c, new Vector3(0f, 2.4f, -1.8f)).AddComponent<Light>();
                    lueur.type = LightType.Point; lueur.range = 5.5f; lueur.intensity = 2.2f; lueur.color = new Color(0.3f, 0.95f, 0.65f);
                    lueur.shadows = LightShadows.None;

                    CreerBulles(c, new Vector3(0f, 0.55f, 0f));

                    CuveCreature script = cuve.AddComponent<CuveCreature>();
                    if (specimen != null) G.DefinirReference(script, "creature", specimen.transform);
                    G.DefinirReference(script, "lumiereCuve", lueur);
                    G.DefinirReference(script, "source", source);
                    G.DefinirFloat(script, "intensite", 2.2f);
                }
                else
                {
                    ConstruireCuveBrisee(c, cuve.transform.position, cuve.transform.forward, parent);
                }
            }

            ConstruireBoucheAeration(groupe.transform, mur, centre,
                G.PointSurMur(mur, centre, decalages[2], 0f, 1.05f));
        }

        /// <summary>
        /// Instancie un modèle et le met à l'échelle pour qu'il tienne entièrement dans le volume
        /// demandé (hauteur et diamètre max), centré sur un point local de la cuve.
        /// Indépendant de l'échelle et du pivot d'origine du modèle.
        /// </summary>
        private static GameObject PlacerSpecimen(GameObject modele, Transform cuve, Vector3 centreLocal, float hauteurMax, float diametreMax, float rotationY)
        {
            if (modele == null) return null;

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(modele, cuve);
            inst.name = "Specimen";
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.Euler(0f, rotationY, 0f);
            inst.transform.localScale = Vector3.one;

            if (!Bornes(inst, out Bounds b) || b.size.y <= 0.0001f) return inst;

            float echelle = Mathf.Min(hauteurMax / b.size.y, diametreMax / Mathf.Max(b.size.x, b.size.z, 0.0001f));
            inst.transform.localScale = Vector3.one * echelle;

            Bornes(inst, out b);
            inst.transform.position += cuve.TransformPoint(centreLocal) - b.center;

            Bornes(inst, out b);
            Debug.Log("[Labo] Spécimen " + modele.name + " : échelle " + echelle.ToString("0.###") + ", taille " + b.size.ToString("0.00") +
                      ", centre " + b.center.ToString("0.00"));
            foreach (Collider col in inst.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(col);
            foreach (Renderer rend in inst.GetComponentsInChildren<Renderer>()) rend.shadowCastingMode = ShadowCastingMode.On;
            return inst;
        }

        private static bool Bornes(GameObject go, out Bounds b)
        {
            b = new Bounds();
            bool init = false;
            foreach (Renderer rend in go.GetComponentsInChildren<Renderer>())
            {
                if (!init) { b = rend.bounds; init = true; } else b.Encapsulate(rend.bounds);
            }
            return init;
        }

        private static void CreerBulles(Transform parent, Vector3 position)
        {
            GameObject go = G.Vide("Bulles", parent, position);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.55f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.035f);
            main.startColor = new Color(0.7f, 1f, 0.85f, 0.55f);
            main.maxParticles = 120;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.prewarm = true;

            ParticleSystem.EmissionModule em = ps.emission; em.rateOverTime = 14f;
            ParticleSystem.ShapeModule sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.55f;
            sh.rotation = new Vector3(-90f, 0f, 0f);   // le cercle à plat, émission vers le haut

            ParticleSystem.NoiseModule noise = ps.noise; noise.enabled = true; noise.strength = 0.06f; noise.frequency = 0.8f;

            ParticleSystemRenderer pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = mBulle; pr.shadowCastingMode = ShadowCastingMode.Off; pr.receiveShadows = false;
        }

        /// <summary>La cuve éventrée : un anneau de verre déchiqueté, des éclats partout, plus de liquide.</summary>
        private static void ConstruireCuveBrisee(Transform c, Vector3 position, Vector3 versLeMur, Transform racineDecor)
        {
            G.Primitive(PrimitiveType.Cylinder, "Verre_Restant", c, new Vector3(0f, 0.63f, 0f), new Vector3(1.6f, 0.14f, 1.6f), Quaternion.identity, mVerre, false, false)
             .GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            // Éclats encore debout (en bas) et pendants (en haut)
            for (int k = 0; k < 11; k++)
            {
                float angle = k * (360f / 11f) + Random.Range(-10f, 10f);
                float h = Random.Range(0.2f, 0.85f);
                float l = Random.Range(0.14f, 0.3f);
                GameObject eclat = G.Vide("Eclat_Bas_" + (k + 1), c, Vector3.zero);
                eclat.transform.localRotation = Quaternion.Euler(0f, angle, 0f);
                GameObject piece = G.Cube("Piece", eclat.transform, new Vector3(0f, 0.77f + h * 0.5f, 0.79f), new Vector3(l, h, 0.012f), mVerre, false, false);
                piece.transform.localRotation = Quaternion.Euler(Random.Range(-18f, 4f), 0f, Random.Range(-14f, 14f));
                piece.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            for (int k = 0; k < 7; k++)
            {
                float angle = k * (360f / 7f) + Random.Range(-15f, 15f);
                float h = Random.Range(0.15f, 0.6f);
                GameObject eclat = G.Vide("Eclat_Haut_" + (k + 1), c, Vector3.zero);
                eclat.transform.localRotation = Quaternion.Euler(0f, angle, 0f);
                GameObject piece = G.Cube("Piece", eclat.transform, new Vector3(0f, 2.75f - h * 0.5f, 0.79f), new Vector3(Random.Range(0.12f, 0.26f), h, 0.012f), mVerre, false, false);
                piece.transform.localRotation = Quaternion.Euler(Random.Range(-6f, 12f), 0f, Random.Range(-10f, 10f));
                piece.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            // Éclats au sol, projetés vers la salle, et la flaque du liquide répandu
            Vector3 versSalle = -versLeMur; versSalle.y = 0f; versSalle.Normalize();
            GameObject sol = G.Vide("Debris_Cuve_Brisee", racineDecor, Vector3.zero);
            for (int k = 0; k < 22; k++)
            {
                Vector3 p = position + versSalle * Random.Range(0.9f, 2.6f) + Vector3.Cross(Vector3.up, versSalle) * Random.Range(-1.3f, 1.3f);
                float t = Random.Range(0.03f, 0.13f);
                GameObject d = G.Cube("Eclat_Sol_" + (k + 1), sol.transform, Vector3.zero, new Vector3(t, 0.008f, t * Random.Range(0.4f, 1f)), mVerre, false, false);
                d.transform.position = new Vector3(p.x, G.HauteurSol + 0.035f, p.z);
                d.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                d.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            DecalSol("Flaque_Liquide", sol.transform, position + versSalle * 1.5f, new Vector2(3.4f, 2.6f), Random.Range(0f, 360f), dVertFlaque);

            // Lumière verte faible et un court-circuit au sommet
            Light reste = G.Vide("Lueur_Residuelle", c, new Vector3(0f, 0.7f, -0.6f)).AddComponent<Light>();
            reste.type = LightType.Point; reste.range = 4f; reste.intensity = 1.6f; reste.color = new Color(0.3f, 0.9f, 0.6f); reste.shadows = LightShadows.None;

            GameObject arc = G.Vide("Court_Circuit", c, new Vector3(0.5f, 2.85f, -0.55f));
            GameObject a = G.Vide("Borne_A", arc.transform, new Vector3(-0.08f, 0f, 0f));
            GameObject b = G.Vide("Borne_B", arc.transform, new Vector3(0.1f, -0.22f, 0f));
            LineRenderer trait = arc.AddComponent<LineRenderer>();
            trait.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(G.DossierMateriaux + "/M_Labo_Arc.mat");
            trait.widthMultiplier = 0.01f; trait.useWorldSpace = true; trait.shadowCastingMode = ShadowCastingMode.Off;
            Light flash = G.Vide("Flash", arc.transform, Vector3.zero).AddComponent<Light>();
            flash.type = LightType.Point; flash.range = 4f; flash.intensity = 4f; flash.color = new Color(0.7f, 0.85f, 1f); flash.enabled = false;
            AudioSource s = arc.AddComponent<AudioSource>(); s.playOnAwake = false; s.spatialBlend = 1f;
            ArcElectrique script = arc.AddComponent<ArcElectrique>();
            G.DefinirReference(script, "depart", a.transform);
            G.DefinirReference(script, "arrivee", b.transform);
            G.DefinirReference(script, "flash", flash);
            G.DefinirReference(script, "source", s);
        }

        /// <summary>Bouche d'aération arrachée, au ras du sol : la chose s'y est faufilée. Deux yeux brillent au fond.</summary>
        private static void ConstruireBoucheAeration(Transform parent, Transform mur, Vector3 centre, Vector3 positionCuveBrisee)
        {
            GameObject bouche = G.PlacerContreMur("Bouche_Aeration", parent, mur, centre, 4.35f, 0.4f, 0.02f);
            Transform b = bouche.transform;

            G.Cube("Fond", b, new Vector3(0f, 0f, 0.012f), new Vector3(0.7f, 0.48f, 0.02f), mNoir, true, false);
            G.Cube("Cadre_Haut", b, new Vector3(0f, 0.27f, -0.02f), new Vector3(0.82f, 0.06f, 0.05f), mMetal);
            G.Cube("Cadre_Bas", b, new Vector3(0f, -0.27f, -0.02f), new Vector3(0.82f, 0.06f, 0.05f), mMetal);
            G.Cube("Cadre_Gauche", b, new Vector3(-0.38f, 0f, -0.02f), new Vector3(0.06f, 0.6f, 0.05f), mMetal);
            G.Cube("Cadre_Droit", b, new Vector3(0.38f, 0f, -0.02f), new Vector3(0.06f, 0.6f, 0.05f), mMetal);

            GameObject oeilG = G.Primitive(PrimitiveType.Sphere, "Oeil_Gauche", b, new Vector3(-0.075f, 0.03f, 0.0f), new Vector3(0.04f, 0.022f, 0.02f), Quaternion.Euler(0f, 0f, 12f), mYeux, false, false);
            GameObject oeilD = G.Primitive(PrimitiveType.Sphere, "Oeil_Droit", b, new Vector3(0.075f, 0.03f, 0.0f), new Vector3(0.04f, 0.022f, 0.02f), Quaternion.Euler(0f, 0f, -12f), mYeux, false, false);

            AudioSource source = bouche.AddComponent<AudioSource>();
            source.playOnAwake = false; source.spatialBlend = 1f; source.minDistance = 1f; source.maxDistance = 14f;
            YeuxVentilation yeux = bouche.AddComponent<YeuxVentilation>();
            G.DefinirTableau(yeux, "yeux", new Object[] { oeilG.GetComponent<Renderer>(), oeilD.GetComponent<Renderer>() });
            G.DefinirReference(yeux, "source", source);

            // La grille arrachée, tombée au sol devant
            GameObject grille = G.Vide("Grille_Arrachee", b, new Vector3(0.25f, -0.36f, -0.42f));
            grille.transform.localRotation = Quaternion.Euler(84f, 28f, 0f);
            Transform g = grille.transform;
            G.Cube("Cadre", g, Vector3.zero, new Vector3(0.76f, 0.56f, 0.02f), mMetal, false, false);
            for (int i = 0; i < 6; i++) G.Cube("Lame_" + (i + 1), g, new Vector3(0f, -0.22f + i * 0.088f, -0.012f), new Vector3(0.7f, 0.035f, 0.012f), mMetalFonce, false, false);

            // Griffures autour de l'ouverture, et traînée de liquide depuis la cuve
            Transform repere = b;
            DecalVertical("Griffures_Bouche", repere, new Vector3(0.55f, 0.15f, -0.03f), new Vector2(0.55f, 0.55f), -10f, dGriffures);
            DecalVertical("Griffures_Bouche_2", repere, new Vector3(-0.5f, 0.35f, -0.03f), new Vector2(0.45f, 0.45f), 20f, dGriffures);

            Vector3 arrivee = bouche.transform.position - bouche.transform.forward * 0.3f;
            DecalEntre("Trainee_Liquide", parent, positionCuveBrisee - bouche.transform.forward * 0.6f, arrivee, 0.6f, dVertTrainee);
        }

        // ====================================================================
        // Mobilier
        // ====================================================================

        private static void ConstruireMobilier(Transform parent, List<Transform> murs, Vector3 centre)
        {
            GameObject groupe = G.Vide("Mobilier", parent, centre);
            Transform m = groupe.transform;

            if (murs.Count >= 2)
            {
                ConstruireCasiers(m, murs[1], centre, -2.7f);
                ConstruireEtagereSpecimens(m, murs[1], centre, 2.6f);
                ConstruirePanneauDanger(m, murs[1], centre, 2.6f, 2.45f);
            }
            if (murs.Count >= 3)
            {
                ConstruireCaisses(m, murs[2], centre, -3.4f);
                ConstruireBrancard(m, murs[2], centre, 2.9f);
            }
            if (murs.Count >= 4) ConstruirePosteDeControle(m, murs[3], centre);
            if (murs.Count >= 5)
            {
                for (int i = 0; i < 2; i++)
                {
                    float d = i == 0 ? -2.6f : 2.6f;
                    ConstruirePaillasse("Paillasse_" + (i + 1), m, murs[4], centre, d);
                }
                if (reperesMurs.Count >= 5)
                {
                    DecalVertical("Sang_Mur_Paillasse", reperesMurs[4], new Vector3(-2.2f, 1.75f, -0.008f), new Vector2(1.5f, 1.5f), 8f, dSangEclab);
                    DecalVertical("Griffures_Mur", reperesMurs[4], new Vector3(0.4f, 1.5f, -0.008f), new Vector2(0.9f, 0.9f), -15f, dGriffures);
                }
            }
        }

        private static void ConstruireCasiers(Transform parent, Transform mur, Vector3 centre, float decalage)
        {
            GameObject casiers = G.PlacerContreMur("Casiers", parent, mur, centre, decalage, 0f, 0.3f);
            Transform c = casiers.transform;
            for (int i = 0; i < 6; i++)
            {
                float x = -1.05f + i * 0.42f;
                G.Cube("Caisson_" + (i + 1), c, new Vector3(x, 0.95f, 0f), new Vector3(0.41f, 1.85f, 0.5f), mMeuble, true, true);
                GameObject pivot = G.Vide("Pivot_Porte_" + (i + 1), c, new Vector3(x - 0.2f, 0.95f, -0.255f));
                if (i == 3) pivot.transform.localRotation = Quaternion.Euler(0f, -105f, 0f);   // un casier forcé, porte ouverte
                if (i == 1) pivot.transform.localRotation = Quaternion.Euler(0f, -12f, 0f);    // un autre entrouvert
                G.Cube("Porte", pivot.transform, new Vector3(0.2f, 0f, -0.01f), new Vector3(0.39f, 1.78f, 0.02f), mMeuble);
                for (int f = 0; f < 4; f++) G.Cube("Aeration_" + (f + 1), pivot.transform, new Vector3(0.2f, 0.7f - f * 0.05f, -0.022f), new Vector3(0.22f, 0.012f, 0.005f), mNoir, true, false);
                G.Cube("Poignee", pivot.transform, new Vector3(0.34f, 0.05f, -0.03f), new Vector3(0.02f, 0.12f, 0.02f), mMetal);
            }
            // Dans le casier ouvert : une blouse tachée de sang
            G.Cube("Interieur_Sombre", c, new Vector3(0.21f, 0.95f, 0.0f), new Vector3(0.37f, 1.8f, 0.45f), mNoir, true, false);
            GameObject blouse = G.Cube("Blouse", c, new Vector3(0.21f, 1.2f, -0.05f), new Vector3(0.3f, 0.95f, 0.08f), mBlouse);
            blouse.transform.localRotation = Quaternion.Euler(0f, 0f, 4f);
            GameObject tache = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(tache.GetComponent<Collider>());
            tache.name = "Sang_Blouse"; tache.transform.SetParent(blouse.transform, false);
            tache.transform.localPosition = new Vector3(0.1f, -0.1f, -0.51f); tache.transform.localScale = new Vector3(1.6f, 0.7f, 1f);
            tache.GetComponent<Renderer>().sharedMaterial = dSangEclab;
        }

        private static void ConstruireEtagereSpecimens(Transform parent, Transform mur, Vector3 centre, float decalage)
        {
            GameObject etagere = G.PlacerContreMur("Etagere_Specimens", parent, mur, centre, decalage, 0f, 0.3f);
            Transform e = etagere.transform;
            for (int i = 0; i < 4; i++)
            {
                float x = (i % 2 == 0) ? -0.95f : 0.95f; float z = (i < 2) ? -0.2f : 0.2f;
                G.Cube("Montant_" + (i + 1), e, new Vector3(x, 1.0f, z), new Vector3(0.04f, 2.0f, 0.04f), mMetalFonce);
            }
            float[] niveaux = { 0.35f, 0.95f, 1.55f };
            Color[] liquides = { new Color(0.6f, 0.5f, 0.2f, 0.6f), new Color(0.2f, 0.45f, 0.3f, 0.6f), new Color(0.45f, 0.08f, 0.06f, 0.65f) };
            for (int n = 0; n < niveaux.Length; n++)
            {
                G.Cube("Tablette_" + (n + 1), e, new Vector3(0f, niveaux[n], 0f), new Vector3(1.95f, 0.03f, 0.45f), mMetal, true, true);
                for (int k = 0; k < 4; k++)
                {
                    if (n == 1 && k == 1) continue;   // place du grand bocal
                    ConstruireBocal(e, new Vector3(-0.72f + k * 0.48f, niveaux[n] + 0.016f, 0f), 0.9f + 0.25f * ((k + n) % 3), liquides[(k + n) % 3]);
                }
            }
            // Grand bocal avec le crâne extraterrestre
            GameObject grand = G.Vide("Grand_Bocal", e, new Vector3(-0.24f, 0.95f + 0.016f, 0f));
            Transform g = grand.transform;
            G.Primitive(PrimitiveType.Cylinder, "Liquide", g, new Vector3(0f, 0.22f, 0f), new Vector3(0.32f, 0.2f, 0.32f), Quaternion.identity,
                        MatTransparent("M2_Liquide_Bocal_Ambre", new Color(0.55f, 0.42f, 0.12f, 0.55f), 0.95f, null, new Color(0.08f, 0.05f, 0.01f), 6), false, false);
            G.Primitive(PrimitiveType.Cylinder, "Verre", g, new Vector3(0f, 0.24f, 0f), new Vector3(0.35f, 0.24f, 0.35f), Quaternion.identity, mVerre, false, false);
            G.Primitive(PrimitiveType.Cylinder, "Couvercle", g, new Vector3(0f, 0.49f, 0f), new Vector3(0.37f, 0.02f, 0.37f), Quaternion.identity, mMetal, true, false);
            PlacerSpecimen(G.ChargerModele("alien_skull"), g, new Vector3(0f, 0.22f, 0f), 0.3f, 0.26f, 140f);
        }

        private static void ConstruireBocal(Transform parent, Vector3 position, float echelle, Color liquide)
        {
            GameObject bocal = G.Vide("Bocal", parent, position);
            bocal.transform.localScale = Vector3.one * echelle;
            Transform b = bocal.transform;
            string nomMat = "M2_Liquide_Bocal_" + Mathf.RoundToInt(liquide.r * 100) + "_" + Mathf.RoundToInt(liquide.g * 100);
            G.Primitive(PrimitiveType.Cylinder, "Liquide", b, new Vector3(0f, 0.13f, 0f), new Vector3(0.14f, 0.12f, 0.14f), Quaternion.identity,
                        MatTransparent(nomMat, liquide, 0.95f, null, new Color(liquide.r, liquide.g, liquide.b) * 0.12f, 6), false, false);
            G.Primitive(PrimitiveType.Cylinder, "Verre", b, new Vector3(0f, 0.15f, 0f), new Vector3(0.16f, 0.15f, 0.16f), Quaternion.identity, mVerre, false, false);
            GameObject specimen = G.Primitive(PrimitiveType.Capsule, "Specimen", b, new Vector3(0f, 0.13f, 0f), new Vector3(0.07f, 0.055f, 0.06f),
                                              Quaternion.Euler(Random.Range(0f, 60f), Random.Range(0f, 360f), Random.Range(0f, 40f)), mMatelas, false, false);
            specimen.GetComponent<Renderer>().sharedMaterial = Mat("M2_Chair", new Color(0.32f, 0.22f, 0.2f), 0.6f, 0f);
            G.Primitive(PrimitiveType.Cylinder, "Couvercle", b, new Vector3(0f, 0.31f, 0f), new Vector3(0.17f, 0.012f, 0.17f), Quaternion.identity, mMetalFonce, true, false);
        }

        private static void ConstruirePanneauDanger(Transform parent, Transform mur, Vector3 centre, float decalage, float hauteur)
        {
            GameObject panneau = G.PlacerContreMur("Panneau_Danger", parent, mur, centre, decalage, hauteur, 0.03f);
            Transform p = panneau.transform;
            G.Cube("Plaque", p, Vector3.zero, new Vector3(0.9f, 0.42f, 0.01f), mJaune);
            G.Cube("Bordure", p, new Vector3(0f, 0f, 0.003f), new Vector3(0.94f, 0.46f, 0.008f), mNoir);
            G.CreerTexte("Texte", p, new Vector3(0f, 0f, -0.007f), new Vector2(0.84f, 0.36f), 0.085f,
                         "DANGER\nRISQUE BIOLOGIQUE\nNIVEAU 4", new Color(0.04f, 0.03f, 0.01f));
        }

        private static void ConstruireCaisses(Transform parent, Transform mur, Vector3 centre, float decalage)
        {
            GameObject caisses = G.PlacerContreMur("Caisses", parent, mur, centre, decalage, 0f, 0.6f);
            Transform t = caisses.transform;
            float[,] d = { { -0.5f, 0.3f, 0f, 0.6f, 12f }, { 0.25f, 0.25f, 0.15f, 0.5f, -25f }, { -0.38f, 0.85f, 0.05f, 0.5f, 7f } };
            for (int i = 0; i < d.GetLength(0); i++)
            {
                GameObject c = G.Cube("Caisse_" + (i + 1), t, new Vector3(d[i, 0], d[i, 1], d[i, 2]), Vector3.one * d[i, 3], mRouille, true, true);
                c.transform.localRotation = Quaternion.Euler(0f, d[i, 4], 0f);
            }
            for (int i = 0; i < 2; i++)
            {
                G.Primitive(PrimitiveType.Cylinder, "Bidon_" + (i + 1), t, new Vector3(0.95f + i * 0.55f, 0.42f, -0.3f), new Vector3(0.42f, 0.42f, 0.42f),
                            Quaternion.Euler(0f, i * 35f, 0f), i == 0 ? mJaune : mRouille, true, true);
            }
            // Un bidon renversé qui a fui
            GameObject renverse = G.Primitive(PrimitiveType.Cylinder, "Bidon_Renverse", t, new Vector3(1.3f, 0.21f, -0.95f), new Vector3(0.42f, 0.42f, 0.42f),
                                              Quaternion.Euler(90f, 30f, 0f), mRouille, true, true);
            DecalSol("Fuite_Bidon", parent, renverse.transform.position + new Vector3(0.3f, 0f, -0.2f), new Vector2(1.2f, 0.9f), 40f, dEau);
        }

        /// <summary>Brancard avec une housse mortuaire fermée (forme humaine), sang au sol.</summary>
        private static void ConstruireBrancard(Transform parent, Transform mur, Vector3 centre, float decalage)
        {
            GameObject brancard = G.PlacerContreMur("Brancard", parent, mur, centre, decalage, 0f, 0.75f);
            Transform b = brancard.transform;
            brancard.transform.rotation *= Quaternion.Euler(0f, 8f, 0f);

            G.Cube("Plateau", b, new Vector3(0f, 0.78f, 0f), new Vector3(1.95f, 0.05f, 0.62f), mMetal, true, true);
            G.Cube("Matelas", b, new Vector3(0f, 0.83f, 0f), new Vector3(1.85f, 0.06f, 0.56f), mMatelas);
            for (int i = 0; i < 4; i++)
            {
                float x = (i % 2 == 0) ? -0.85f : 0.85f; float z = (i < 2) ? -0.26f : 0.26f;
                G.Primitive(PrimitiveType.Cylinder, "Pied_" + (i + 1), b, new Vector3(x, 0.42f, z), new Vector3(0.035f, 0.38f, 0.035f), Quaternion.identity, mMetal, true, false);
                G.Primitive(PrimitiveType.Sphere, "Roue_" + (i + 1), b, new Vector3(x, 0.05f, z), Vector3.one * 0.09f, Quaternion.identity, mCable, true, false);
            }
            G.Cube("Barre", b, new Vector3(0f, 0.25f, 0f), new Vector3(1.7f, 0.03f, 0.03f), mMetal);

            // Housse : torse, tête, jambes, puis la fermeture éclair
            Transform h = G.Vide("Housse_Mortuaire", b, new Vector3(0f, 0.96f, 0f)).transform;
            G.Primitive(PrimitiveType.Capsule, "Torse", h, new Vector3(-0.15f, 0f, 0f), new Vector3(0.48f, 0.45f, 0.26f), Quaternion.Euler(0f, 0f, 90f), mHousse, false, false);
            G.Primitive(PrimitiveType.Sphere, "Tete", h, new Vector3(-0.72f, 0.01f, 0f), new Vector3(0.24f, 0.2f, 0.24f), Quaternion.identity, mHousse, false, false);
            G.Primitive(PrimitiveType.Capsule, "Jambes", h, new Vector3(0.48f, -0.03f, 0f), new Vector3(0.36f, 0.42f, 0.18f), Quaternion.Euler(0f, 0f, 90f), mHousse, false, false);
            G.Cube("Fermeture", h, new Vector3(-0.05f, 0.13f, 0f), new Vector3(1.4f, 0.01f, 0.015f), mMetal, false, false);

            DecalSol("Sang_Brancard", parent, brancard.transform.position + brancard.transform.forward * -0.1f, new Vector2(1.4f, 1.4f), 70f, dSangFlaque);
        }

        private static GameObject ConstruirePaillasse(string nom, Transform parent, Transform mur, Vector3 centre, float decalage)
        {
            GameObject paillasse = G.PlacerContreMur(nom, parent, mur, centre, decalage, 0f, 0.5f);
            Transform p = paillasse.transform;
            G.Cube("Plateau", p, new Vector3(0f, 0.92f, 0f), new Vector3(2.4f, 0.06f, 0.8f), mMetalFonce, true, true);
            G.Cube("Caisson", p, new Vector3(0f, 0.45f, 0.05f), new Vector3(2.3f, 0.88f, 0.68f), mMeuble, true, true);
            for (int i = 0; i < 4; i++) G.Cube("Tiroir_" + (i + 1), p, new Vector3(-0.85f + i * 0.57f, 0.68f, -0.295f), new Vector3(0.52f, 0.3f, 0.02f), mMeuble);
            for (int i = 0; i < 4; i++) G.Cube("Poignee_" + (i + 1), p, new Vector3(-0.85f + i * 0.57f, 0.72f, -0.31f), new Vector3(0.16f, 0.02f, 0.02f), mMetal);
            G.Cube("Dosseret", p, new Vector3(0f, 1.3f, 0.38f), new Vector3(2.4f, 0.7f, 0.04f), mMetalFonce);
            G.Cube("Etagere_Haute", p, new Vector3(0f, 1.62f, 0.26f), new Vector3(2.3f, 0.04f, 0.28f), mMetal, true, true);
            Color[] liquides = { new Color(0.5f, 0.42f, 0.15f, 0.6f), new Color(0.2f, 0.45f, 0.3f, 0.6f), new Color(0.45f, 0.08f, 0.06f, 0.65f) };
            for (int i = 0; i < 3; i++) ConstruireBocal(p, new Vector3(-0.7f + i * 0.7f, 1.64f, 0.26f), 0.85f + i * 0.12f, liquides[i]);
            G.Cube("Evier", p, new Vector3(0.95f, 0.91f, -0.05f), new Vector3(0.45f, 0.05f, 0.5f), mNoir);
            G.Primitive(PrimitiveType.Cylinder, "Robinet", p, new Vector3(0.95f, 1.08f, 0.22f), new Vector3(0.04f, 0.16f, 0.04f), Quaternion.identity, mMetal, true, false);
            return paillasse;
        }

        private static void ConstruirePosteDeControle(Transform parent, Transform mur, Vector3 centre)
        {
            GameObject poste = G.PlacerContreMur("Poste_De_Controle", parent, mur, centre, 0f, 0f, 0.6f);
            Transform p = poste.transform;
            G.Cube("Console", p, new Vector3(0f, 0.5f, 0f), new Vector3(2.8f, 1f, 0.75f), mMeuble, true, true);
            G.Cube("Pupitre", p, new Vector3(0f, 1.02f, -0.1f), new Vector3(2.8f, 0.06f, 0.9f), mMetalFonce, true, true);
            for (int i = 0; i < 3; i++)
            {
                float x = -0.95f + i * 0.95f;
                G.Cube("Cadre_Ecran_" + (i + 1), p, new Vector3(x, 1.75f, 0.2f), new Vector3(0.78f, 0.52f, 0.06f), mMetalFonce);
                G.Cube("Ecran_" + (i + 1), p, new Vector3(x, 1.75f, 0.165f), new Vector3(0.7f, 0.44f, 0.01f), i == 1 ? mEcran : mNoir, false, false);
                G.Cube("Pied_Ecran_" + (i + 1), p, new Vector3(x, 1.3f, 0.25f), new Vector3(0.06f, 0.42f, 0.06f), mMetal);
            }
            G.CreerTexte("Texte_Ecran", p, new Vector3(0f, 1.75f, 0.155f), new Vector2(0.64f, 0.38f), 0.045f,
                         "CONFINEMENT\nCUVE 03 : RUPTURE\n\nSUJET : INTROUVABLE", new Color(0.4f, 1f, 0.6f));

            Light lueur = G.Vide("Lueur_Ecran", p, new Vector3(0f, 1.7f, -0.35f)).AddComponent<Light>();
            lueur.type = LightType.Point; lueur.range = 4.5f; lueur.intensity = 2.2f; lueur.color = new Color(0.4f, 0.9f, 0.6f); lueur.shadows = LightShadows.None;

            GameObject chaise = G.Vide("Chaise_Renversee", p, new Vector3(-1.5f, 0.22f, -1.25f));
            chaise.transform.localRotation = Quaternion.Euler(80f, 25f, 0f);
            G.Cube("Assise", chaise.transform, Vector3.zero, new Vector3(0.45f, 0.07f, 0.45f), mMatelas);
            G.Cube("Dossier", chaise.transform, new Vector3(0f, 0.3f, -0.2f), new Vector3(0.45f, 0.5f, 0.05f), mMatelas);
            G.Primitive(PrimitiveType.Cylinder, "Pied", chaise.transform, new Vector3(0f, -0.25f, 0f), new Vector3(0.05f, 0.25f, 0.05f), Quaternion.identity, mMetal, true, false);

            // Feuilles éparpillées sur le pupitre et au sol
            for (int i = 0; i < 9; i++)
            {
                GameObject f = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.DestroyImmediate(f.GetComponent<Collider>());
                f.name = "Feuille_" + (i + 1);
                f.transform.SetParent(p, false);
                bool auSol = i >= 3;
                f.transform.localPosition = auSol
                    ? new Vector3(Random.Range(-1.6f, 1.4f), G.HauteurSol + 0.032f - poste.transform.position.y, Random.Range(-1.9f, -0.6f))
                    : new Vector3(-0.9f + i * 0.55f, 1.056f, -0.25f);
                f.transform.localRotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
                f.transform.localScale = new Vector3(0.21f, 0.297f, 1f);
                f.GetComponent<Renderer>().sharedMaterial = dPapier;
                f.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        // ====================================================================
        // Centre de la salle : table d'examen
        // ====================================================================

        private static void ConstruireCentreDeSalle(Transform parent, List<Transform> murs, Vector3 centre)
        {
            GameObject groupe = G.Vide("Centre_Salle", parent, centre);
            Transform g = groupe.transform;

            GameObject table = G.Vide("Table_Examen", g, Vector3.zero);
            table.transform.localRotation = Quaternion.Euler(0f, 18f, 0f);
            Transform t = table.transform;
            G.Cube("Plateau", t, new Vector3(0f, 0.9f, 0f), new Vector3(0.95f, 0.08f, 2.1f), mMetal, true, true);
            G.Cube("Rebord_G", t, new Vector3(-0.47f, 0.96f, 0f), new Vector3(0.04f, 0.06f, 2.1f), mMetal);
            G.Cube("Rebord_D", t, new Vector3(0.47f, 0.96f, 0f), new Vector3(0.04f, 0.06f, 2.1f), mMetal);
            G.Cube("Colonne", t, new Vector3(0f, 0.45f, 0f), new Vector3(0.28f, 0.9f, 0.4f), mMetalFonce);
            G.Cube("Socle", t, new Vector3(0f, 0.05f, 0f), new Vector3(0.8f, 0.1f, 1.1f), mMetalFonce);
            G.Cube("Sangle_1", t, new Vector3(0f, 0.955f, -0.55f), new Vector3(1.0f, 0.02f, 0.09f), mCable);
            GameObject sangle = G.Cube("Sangle_Arrachee", t, new Vector3(0.52f, 0.75f, 0.45f), new Vector3(0.02f, 0.4f, 0.09f), mCable);
            sangle.transform.localRotation = Quaternion.Euler(0f, 0f, 12f);

            // Sang sur la table et dessous
            GameObject surTable = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(surTable.GetComponent<Collider>());
            surTable.name = "Sang_Table"; surTable.transform.SetParent(t, false);
            surTable.transform.localPosition = new Vector3(0.05f, 0.942f, 0.2f);
            surTable.transform.localRotation = Quaternion.Euler(90f, 30f, 0f);
            surTable.transform.localScale = new Vector3(0.9f, 1.2f, 1f);
            surTable.GetComponent<Renderer>().sharedMaterial = dSangFlaque;
            DecalSol("Sang_Sous_Table", g, centre + new Vector3(0.2f, 0f, 0.3f), new Vector2(2.4f, 2.0f), 10f, dSangFlaque);

            // Plateau d'instruments
            GameObject chariot = G.Vide("Chariot_Instruments", g, new Vector3(1.1f, 0f, -0.6f));
            Transform c = chariot.transform;
            G.Primitive(PrimitiveType.Cylinder, "Tige", c, new Vector3(0f, 0.45f, 0f), new Vector3(0.04f, 0.45f, 0.04f), Quaternion.identity, mMetal, true, false);
            G.Cube("Plateau", c, new Vector3(0f, 0.92f, 0f), new Vector3(0.5f, 0.02f, 0.35f), mMetal, true, true);
            for (int i = 0; i < 5; i++)
            {
                GameObject outil = G.Cube("Instrument_" + (i + 1), c, new Vector3(-0.18f + i * 0.09f, 0.935f, Random.Range(-0.08f, 0.08f)), new Vector3(0.012f, 0.008f, 0.18f), mMetal, false, false);
                outil.transform.localRotation = Quaternion.Euler(0f, Random.Range(-20f, 20f), 0f);
            }

            // Lampe opératoire, avec ombres douces
            GameObject lampe = G.Vide("Lampe_Operatoire", g, new Vector3(0f, 3.1f, 0f));
            G.Primitive(PrimitiveType.Cylinder, "Tige", lampe.transform, new Vector3(0f, 0.55f, 0f), new Vector3(0.06f, 0.55f, 0.06f), Quaternion.identity, mMetal, true, false);
            G.Primitive(PrimitiveType.Cylinder, "Coupole", lampe.transform, Vector3.zero, new Vector3(1.0f, 0.1f, 1.0f), Quaternion.identity, mMetal, true, false);
            G.Primitive(PrimitiveType.Cylinder, "Verre_Lampe", lampe.transform, new Vector3(0f, -0.09f, 0f), new Vector3(0.85f, 0.02f, 0.85f), Quaternion.identity,
                        Mat("M2_Verre_Lampe", new Color(0.8f, 0.85f, 0.9f), 0.9f, 0f, null, null, 1f, null, null, new Color(0.7f, 0.75f, 0.85f) * 1.2f), false, false);
            Light projecteur = G.Vide("Projecteur", lampe.transform, new Vector3(0f, -0.15f, 0f)).AddComponent<Light>();
            projecteur.type = LightType.Spot; projecteur.spotAngle = 65f; projecteur.innerSpotAngle = 35f; projecteur.range = 7f;
            projecteur.intensity = 9f; projecteur.color = new Color(0.9f, 0.93f, 1f); projecteur.shadows = LightShadows.Soft;
            projecteur.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            // Traînée de sang de la table jusqu'au brancard
            if (murs.Count >= 3)
            {
                Vector3 brancard = G.PointSurMur(murs[2], centre, 2.9f, 0f, 1.1f);
                DecalEntre("Trainee_Sang", g, centre + (brancard - centre).normalized * 0.9f, brancard, 0.7f, dSangTrainee);
            }
        }

        // ====================================================================
        // Décalcomanies
        // ====================================================================

        private static GameObject DecalSol(string nom, Transform parent, Vector3 positionMonde, Vector2 taille, float angleY, Material mat)
        {
            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.name = nom;
            q.transform.SetParent(parent, true);
            q.transform.position = new Vector3(positionMonde.x, G.HauteurSol + HauteurDecalSol, positionMonde.z);
            q.transform.rotation = Quaternion.Euler(90f, angleY, 0f);
            q.transform.localScale = new Vector3(taille.x, taille.y, 1f);
            Renderer rend = q.GetComponent<Renderer>();
            rend.sharedMaterial = mat;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            return q;
        }

        /// <summary>Décalcomanie au sol étirée d'un point à un autre (la texture s'estompe vers l'arrivée).</summary>
        private static GameObject DecalEntre(string nom, Transform parent, Vector3 depart, Vector3 arrivee, float largeur, Material mat)
        {
            Vector3 d = arrivee - depart; d.y = 0f;
            float angle = Mathf.Atan2(-d.z, d.x) * Mathf.Rad2Deg;
            return DecalSol(nom, parent, (depart + arrivee) * 0.5f, new Vector2(d.magnitude, largeur), angle, mat);
        }

        private static GameObject DecalVertical(string nom, Transform repere, Vector3 positionLocale, Vector2 taille, float angleZ, Material mat)
        {
            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.name = nom;
            q.transform.SetParent(repere, false);
            q.transform.localPosition = positionLocale;
            q.transform.localRotation = Quaternion.Euler(0f, 0f, angleZ);
            q.transform.localScale = new Vector3(taille.x, taille.y, 1f);
            Renderer rend = q.GetComponent<Renderer>();
            rend.sharedMaterial = mat;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            return q;
        }

        // ====================================================================
        // Éclairage, reflets, particules, post-traitement
        // ====================================================================

        private static void ConstruireEclairage(Transform parent, List<Transform> murs, Vector3 centre)
        {
            GameObject groupe = G.Vide("Eclairage", parent, centre);

            for (int i = 0; i < murs.Count; i++)
            {
                GameObject v = G.PlacerContreMur("Veilleuse_" + (i + 1), groupe.transform, murs[i], centre, i % 2 == 0 ? -3.8f : 3.8f, 3.0f, 0.2f);
                G.Cube("Support", v.transform, new Vector3(0f, 0f, 0.06f), new Vector3(0.2f, 0.12f, 0.1f), mMetalFonce);
                G.Primitive(PrimitiveType.Sphere, "Dome", v.transform, Vector3.zero, new Vector3(0.16f, 0.1f, 0.16f), Quaternion.identity, mUrgence, false, false);
                Light rouge = G.Vide("Lumiere_Rouge", v.transform, new Vector3(0f, 0f, -0.1f)).AddComponent<Light>();
                rouge.type = LightType.Point; rouge.range = 4f; rouge.intensity = 1.2f; rouge.color = new Color(1f, 0.12f, 0.08f); rouge.shadows = LightShadows.None;
            }

            // Gyrophare d'alarme près de l'entrée
            if (murs.Count > 0)
            {
                Vector3 versFond = murs[0].position - centre; versFond.y = 0f; versFond.Normalize();
                GameObject gyro = G.Vide("Gyrophare", groupe.transform, Vector3.zero);
                gyro.transform.position = centre - versFond * 5.8f + Vector3.up * (HauteurPlafond - 0.2f);
                G.Primitive(PrimitiveType.Cylinder, "Embase", gyro.transform, new Vector3(0f, 0.12f, 0f), new Vector3(0.22f, 0.05f, 0.22f), Quaternion.identity, mMetalFonce, false, false);
                G.Primitive(PrimitiveType.Sphere, "Dome", gyro.transform, Vector3.zero, new Vector3(0.2f, 0.24f, 0.2f), Quaternion.identity, mUrgence, false, false);
                GameObject pivot = G.Vide("Pivot", gyro.transform, Vector3.zero);
                for (int k = 0; k < 2; k++)
                {
                    Light faisceau = G.Vide("Faisceau_" + (k + 1), pivot.transform, Vector3.zero).AddComponent<Light>();
                    faisceau.type = LightType.Spot; faisceau.spotAngle = 40f; faisceau.innerSpotAngle = 10f;
                    faisceau.range = 14f; faisceau.intensity = 12f; faisceau.color = new Color(1f, 0.08f, 0.04f); faisceau.shadows = LightShadows.None;
                    faisceau.transform.localRotation = Quaternion.Euler(18f, k * 180f, 0f);
                }
                G.DefinirReference(gyro.AddComponent<Gyrophare>(), "pivot", pivot.transform);
            }

            // Sonde de réflexion : métal, verre et liquides reflètent vraiment la salle
            GameObject sonde = G.Vide("Sonde_Reflets", groupe.transform, Vector3.zero);
            sonde.transform.position = centre + Vector3.up * 1.7f;
            ReflectionProbe rp = sonde.AddComponent<ReflectionProbe>();
            rp.mode = ReflectionProbeMode.Realtime;
            rp.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            rp.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            rp.size = new Vector3(18f, 4.6f, 18f);
            rp.center = new Vector3(0f, 0.4f, 0f);
            rp.boxProjection = true;
            rp.resolution = 128;
        }

        private static void ConstruireParticules(Transform parent, Vector3 centre)
        {
            GameObject groupe = G.Vide("Particules", parent, centre);

            // Brume au ras du sol
            ParticleSystem brume = NouveauSysteme("Brume_Sol", groupe.transform, new Vector3(0f, 0.25f, 0f), mParticule);
            ParticleSystem.MainModule m = brume.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(12f, 18f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.08f);
            m.startSize = new ParticleSystem.MinMaxCurve(2.5f, 4.5f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            m.startColor = new Color(0.55f, 0.65f, 0.65f, 0.07f);
            m.maxParticles = 70;
            ParticleSystem.EmissionModule e = brume.emission; e.rateOverTime = 4f;
            ParticleSystem.ShapeModule s = brume.shape; s.shapeType = ParticleSystemShapeType.Box; s.scale = new Vector3(13f, 0.15f, 13f);
            Estomper(brume);
            ParticleSystem.RotationOverLifetimeModule rot = brume.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);

            // Poussière en suspension (visible dans les faisceaux)
            ParticleSystem poussiere = NouveauSysteme("Poussiere", groupe.transform, new Vector3(0f, 1.8f, 0f), mBulle);
            m = poussiere.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(8f, 14f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0.03f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.016f);
            m.startColor = new Color(0.9f, 0.92f, 0.85f, 0.35f);
            m.maxParticles = 250;
            e = poussiere.emission; e.rateOverTime = 20f;
            s = poussiere.shape; s.shapeType = ParticleSystemShapeType.Box; s.scale = new Vector3(13f, 3.4f, 13f);
            ParticleSystem.NoiseModule n = poussiere.noise; n.enabled = true; n.strength = 0.05f; n.frequency = 0.3f;
            Estomper(poussiere);
        }

        private static ParticleSystem NouveauSysteme(string nom, Transform parent, Vector3 position, Material mat)
        {
            GameObject go = G.Vide(nom, parent, position);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.prewarm = true;
            main.loop = true;
            ParticleSystemRenderer pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = mat; pr.shadowCastingMode = ShadowCastingMode.Off; pr.receiveShadows = false;
            return ps;
        }

        private static void Estomper(ParticleSystem ps)
        {
            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
        }

        /// <summary>
        /// Post-traitement : bloom (les néons, écrans et yeux "bavent"), tonemapping ACES,
        /// contraste, couleurs désaturées et froides, vignette et léger grain.
        /// Active aussi le post-traitement sur les caméras de la scène (dont celle du joueur VR).
        /// </summary>
        private static void ConfigurerPostTraitement(Transform parent)
        {
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(CheminProfil) != null) AssetDatabase.DeleteAsset(CheminProfil);

            VolumeProfile profil = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profil, CheminProfil);

            Bloom bloom = profil.Add<Bloom>(true);
            bloom.threshold.Override(0.85f); bloom.intensity.Override(0.9f); bloom.scatter.Override(0.7f);

            Tonemapping tone = profil.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);

            ColorAdjustments couleurs = profil.Add<ColorAdjustments>(true);
            couleurs.postExposure.Override(0.9f);
            couleurs.contrast.Override(18f);
            couleurs.saturation.Override(-25f);
            couleurs.colorFilter.Override(new Color(0.9f, 1f, 0.96f));

            Vignette vignette = profil.Add<Vignette>(true);
            vignette.intensity.Override(0.3f); vignette.smoothness.Override(0.5f);

            FilmGrain grain = profil.Add<FilmGrain>(true);
            grain.type.Override(FilmGrainLookup.Thin1); grain.intensity.Override(0.22f);

            foreach (VolumeComponent composant in profil.components) AssetDatabase.AddObjectToAsset(composant, profil);
            EditorUtility.SetDirty(profil);
            AssetDatabase.SaveAssets();

            GameObject go = G.Vide("Volume_PostTraitement", parent, Vector3.zero);
            Volume volume = go.AddComponent<Volume>();
            volume.priority = 10f;
            volume.sharedProfile = profil;

            foreach (Camera cam in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                UniversalAdditionalCameraData donnees = cam.GetUniversalAdditionalCameraData();
                if (donnees == null || donnees.renderPostProcessing) continue;
                Undo.RecordObject(donnees, "Post-traitement caméra");
                donnees.renderPostProcessing = true;
                PrefabUtility.RecordPrefabInstancePropertyModifications(donnees);
                EditorUtility.SetDirty(donnees);
            }
        }

        /// <summary>
        /// Le profil URP du projet (qualité "Low", celle du Quest) avait les lumières additionnelles
        /// DÉSACTIVÉES : seules les lumières directionnelles éclairaient, toutes les lampes, néons,
        /// veilleuses et lueurs de cuves n'avaient aucun effet. On les active (par pixel, 4 par objet)
        /// sur chaque profil URP utilisé par le projet.
        /// </summary>
        private static void ActiverLumieresAdditionnelles()
        {
            HashSet<Object> profils = new HashSet<Object>();
            if (GraphicsSettings.defaultRenderPipeline != null) profils.Add(GraphicsSettings.defaultRenderPipeline);
            for (int i = 0; i < QualitySettings.count; i++)
            {
                RenderPipelineAsset rp = QualitySettings.GetRenderPipelineAssetAt(i);
                if (rp != null) profils.Add(rp);
            }

            foreach (Object profil in profils)
            {
                if (!(profil is UniversalRenderPipelineAsset)) continue;
                SerializedObject so = new SerializedObject(profil);
                SerializedProperty mode = so.FindProperty("m_AdditionalLightsRenderingMode");
                SerializedProperty limite = so.FindProperty("m_AdditionalLightsPerObjectLimit");
                bool change = false;
                if (mode != null && mode.intValue != 1) { mode.intValue = 1; change = true; }          // 1 = par pixel
                if (limite != null && limite.intValue < 4) { limite.intValue = 4; change = true; }
                if (!change) continue;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(profil);
                Debug.Log("[Labo] Lumières additionnelles activées (par pixel, 4 par objet) dans " + AssetDatabase.GetAssetPath(profil));
            }
            AssetDatabase.SaveAssets();
        }

        private static void ReglerAtmosphere()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.05f, 0.056f, 0.06f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = new Color(0.01f, 0.013f, 0.014f);
            RenderSettings.fogDensity = 0.028f;

            AmbianceLabo ambiance = Object.FindFirstObjectByType<AmbianceLabo>();
            if (ambiance != null)
            {
                SerializedObject so = new SerializedObject(ambiance);
                SerializedProperty couleur = so.FindProperty("couleurBrouillard");
                SerializedProperty densite = so.FindProperty("densiteBrouillard");
                SerializedProperty activer = so.FindProperty("activerBrouillard");
                if (couleur != null) couleur.colorValue = RenderSettings.fogColor;
                if (densite != null) densite.floatValue = RenderSettings.fogDensity;
                if (activer != null) activer.boolValue = false;   // le brouillard de la scène (réglé ici) fait foi
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }
}
