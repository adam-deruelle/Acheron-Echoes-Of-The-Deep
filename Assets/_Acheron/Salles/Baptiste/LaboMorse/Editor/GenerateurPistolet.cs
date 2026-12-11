using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using G = Acheron.Enigmes.Labo.Editeur.GenerateurLaboMorse;

namespace Acheron.Enigmes.Labo.Editeur
{
    /// <summary>
    /// Construit un pistolet semi-automatique 9 mm (dimensions réelles, style polymère compact)
    /// et deux chargeurs pleins, posés sur la paillasse du laboratoire.
    /// Tout est fonctionnel en VR : voir le script Pistolet.
    /// </summary>
    internal static class GenerateurPistolet
    {
        private const string Racine = "Arme_Labo";
        private const string DossierTex = G.DossierLabo + "/Textures";

        // Géométrie (mètres), repère de l'arme : +Z = canon, +Y = haut, +X = droite (fenêtre d'éjection)
        private static readonly Vector3 CentreCrosse = new Vector3(0f, -0.075f, -0.062f);
        private static readonly Quaternion InclinaisonCrosse = Quaternion.Euler(18f, 0f, 0f);

        private static Material mPolymere, mCulasse, mCanon, mMire, mNoir, mLaiton, mOgive,
                                mFlamme, mFumee, mEtincelle, mTrainee, mTrou;

        [MenuItem("Acheron/Labo Baptiste/4 - Pistolet 9 mm et chargeurs", priority = 203)]
        private static void Construire()
        {
            PreparerMateriaux();

            G.Remplacer(Racine);
            GameObject racine = new GameObject(Racine);
            Undo.RegisterCreatedObjectUndo(racine, "Pistolet 9 mm");

            // Emplacement : la paillasse de gauche du labo (sinon le centre de la salle)
            Transform table = TrouverTable(out Vector3 posLocale, out float hauteurPlateau);
            Quaternion couche = Quaternion.LookRotation(Vector3.right, Vector3.forward);   // posé sur le flanc gauche

            GameObject pistolet = ConstruirePistolet(racine.transform);
            GameObject chargeur1 = ConstruireChargeur("Chargeur_1", racine.transform);
            GameObject chargeur2 = ConstruireChargeur("Chargeur_2", racine.transform);

            Placer(pistolet.transform, table, posLocale + new Vector3(0f, hauteurPlateau + 0.02f, 0f), couche);
            Placer(chargeur1.transform, table, posLocale + new Vector3(0.24f, hauteurPlateau + 0.016f, -0.03f), couche);
            Placer(chargeur2.transform, table, posLocale + new Vector3(0.31f, hauteurPlateau + 0.016f, 0.02f), couche * Quaternion.Euler(0f, 0f, 0f));

            G.MarquerScene();
            Selection.activeGameObject = pistolet;
            Debug.Log("[Labo] Pistolet 9 mm et 2 chargeurs (17 cartouches) posés sur " + (table != null ? table.name : "le centre de la salle") + ".", pistolet);
        }

        private static Transform TrouverTable(out Vector3 posLocale, out float hauteurPlateau)
        {
            GameObject paillasse = GameObject.Find(G.RacineDecor + "/Mobilier/Paillasse_1");
            if (paillasse != null)
            {
                posLocale = new Vector3(-0.6f, 0f, -0.12f);
                hauteurPlateau = 0.95f;
                return paillasse.transform;
            }
            Debug.LogWarning("[Labo] Paillasse_1 introuvable (décor pas encore généré ?) : arme posée au centre de la salle.");
            Transform salle = G.TrouverSalle();
            Vector3 centre = salle != null ? G.CentreSalle(salle) : Vector3.zero;
            posLocale = centre + new Vector3(1.2f, 0f, 0f);
            hauteurPlateau = 1.0f;
            return null;
        }

        private static void Placer(Transform t, Transform table, Vector3 posLocale, Quaternion rotLocale)
        {
            if (table != null) t.SetPositionAndRotation(table.TransformPoint(posLocale), table.rotation * rotLocale);
            else t.SetPositionAndRotation(posLocale, rotLocale);
        }

        // ====================================================================
        // Pistolet
        // ====================================================================

        private static GameObject ConstruirePistolet(Transform parent)
        {
            GameObject arme = new GameObject("Pistolet_9mm");
            arme.transform.SetParent(parent, false);
            Transform a = arme.transform;

            Transform visuel = G.Vide("Visuel", a, Vector3.zero).transform;

            // ---------- Culasse (mobile) ----------
            GameObject culasse = G.Vide("Culasse", visuel, new Vector3(0f, 0.004f, 0f));
            Transform c = culasse.transform;
            Boite("Corps_Culasse", c, new Vector3(0f, 0f, -0.002f), new Vector3(0.0255f, 0.028f, 0.186f), mCulasse);
            Boite("Chanfrein_Avant", c, new Vector3(0f, 0.008f, 0.086f), new Vector3(0.0235f, 0.014f, 0.016f), mCulasse, Quaternion.Euler(-25f, 0f, 0f));
            // Fenêtre d'éjection (côté droit) et le haut du canon visible à travers
            Boite("Fenetre_Ejection", c, new Vector3(0.0124f, 0.007f, 0.028f), new Vector3(0.0012f, 0.011f, 0.034f), mNoir);
            Boite("Ouverture_Haut", c, new Vector3(0.003f, 0.0142f, 0.028f), new Vector3(0.016f, 0.0008f, 0.034f), mNoir);
            Boite("Tenon_Canon", c, new Vector3(0f, 0.0146f, 0.029f), new Vector3(0.011f, 0.0006f, 0.03f), mCanon);
            Boite("Extracteur", c, new Vector3(0.0131f, 0.006f, 0.008f), new Vector3(0.0008f, 0.004f, 0.012f), mCanon);
            // Stries de préhension arrière
            for (int i = 0; i < 8; i++)
            {
                float z = -0.088f + i * 0.0035f;
                Boite("Strie_D_" + (i + 1), c, new Vector3(0.0129f, -0.002f, z), new Vector3(0.0008f, 0.02f, 0.0013f), mNoir);
                Boite("Strie_G_" + (i + 1), c, new Vector3(-0.0129f, -0.002f, z), new Vector3(0.0008f, 0.02f, 0.0013f), mNoir);
            }
            // Organes de visée (points luminescents)
            Boite("Guidon", c, new Vector3(0f, 0.0165f, 0.082f), new Vector3(0.0035f, 0.005f, 0.005f), mNoir);
            Boite("Guidon_Point", c, new Vector3(0f, 0.0172f, 0.0795f), new Vector3(0.0018f, 0.0018f, 0.0005f), mMire);
            for (int s = -1; s <= 1; s += 2)
            {
                Boite("Hausse_" + (s < 0 ? "G" : "D"), c, new Vector3(s * 0.0058f, 0.0167f, -0.084f), new Vector3(0.0048f, 0.0055f, 0.006f), mNoir);
                Boite("Hausse_Point_" + (s < 0 ? "G" : "D"), c, new Vector3(s * 0.0058f, 0.0172f, -0.0873f), new Vector3(0.0018f, 0.0018f, 0.0005f), mMire);
            }
            // Bouche du canon
            Cylindre("Canon_Bouche", c, new Vector3(0f, -0.001f, 0.0912f), new Vector3(0.0135f, 0.0006f, 0.0135f), mCanon);
            Cylindre("Ame_Canon", c, new Vector3(0f, -0.001f, 0.0916f), new Vector3(0.009f, 0.0004f, 0.009f), mNoir);

            BoxCollider colCulasse = culasse.AddComponent<BoxCollider>();
            colCulasse.center = new Vector3(0f, 0f, -0.002f);
            colCulasse.size = new Vector3(0.028f, 0.03f, 0.188f);

            // ---------- Carcasse en polymère ----------
            Boite("Carcasse_Avant", visuel, new Vector3(0f, -0.0175f, 0.022f), new Vector3(0.0275f, 0.014f, 0.14f), mPolymere);
            Boite("Rail_Accessoires", visuel, new Vector3(0f, -0.0255f, 0.06f), new Vector3(0.022f, 0.004f, 0.045f), mPolymere);
            for (int i = 0; i < 3; i++) Boite("Rainure_Rail_" + (i + 1), visuel, new Vector3(0f, -0.0275f, 0.045f + i * 0.012f), new Vector3(0.0225f, 0.0015f, 0.004f), mNoir);
            Boite("Carcasse_Arriere", visuel, new Vector3(0f, -0.0185f, -0.07f), new Vector3(0.0275f, 0.016f, 0.05f), mPolymere);
            Boite("Queue_De_Castor", visuel, new Vector3(0f, -0.021f, -0.094f), new Vector3(0.026f, 0.012f, 0.014f), mPolymere, Quaternion.Euler(20f, 0f, 0f));
            Boite("Arretoir_Culasse", visuel, new Vector3(-0.0145f, -0.012f, -0.012f), new Vector3(0.0015f, 0.004f, 0.014f), mCulasse);
            Boite("Levier_Demontage", visuel, new Vector3(0f, -0.0165f, 0.03f), new Vector3(0.029f, 0.0025f, 0.004f), mCulasse);

            // Crosse inclinée, avec texture de prise (petits plots) et bouton d'arrêtoir de chargeur
            Transform crosse = G.Vide("Crosse", visuel, CentreCrosse).transform;
            crosse.localRotation = InclinaisonCrosse;
            Boite("Poignee", crosse, Vector3.zero, new Vector3(0.0305f, 0.108f, 0.049f), mPolymere);
            Boite("Busc_Arriere", crosse, new Vector3(0f, 0.015f, -0.0255f), new Vector3(0.028f, 0.06f, 0.004f), mPolymere);
            Boite("Embase_Puits", crosse, new Vector3(0f, -0.0545f, 0f), new Vector3(0.032f, 0.006f, 0.052f), mPolymere);
            Boite("Ouverture_Puits", crosse, new Vector3(0f, -0.0575f, 0.002f), new Vector3(0.023f, 0.0008f, 0.034f), mNoir);
            for (int r = 0; r < 6; r++)
                for (int col = 0; col < 4; col++)
                {
                    float y = -0.038f + r * 0.013f, z = -0.015f + col * 0.01f;
                    Boite("Plot_D", crosse, new Vector3(0.0155f, y, z), new Vector3(0.0008f, 0.006f, 0.006f), mPolymere);
                    Boite("Plot_G", crosse, new Vector3(-0.0155f, y, z), new Vector3(0.0008f, 0.006f, 0.006f), mPolymere);
                }
            for (int i = 0; i < 3; i++) Boite("Doigtier_" + (i + 1), crosse, new Vector3(0f, -0.03f + i * 0.022f, 0.0255f), new Vector3(0.028f, 0.008f, 0.004f), mPolymere);
            Boite("Bouton_Chargeur", visuel, new Vector3(-0.0155f, -0.036f, -0.03f), new Vector3(0.0025f, 0.008f, 0.0065f), mPolymere);

            // Pontet et détente (avec la petite lame de sécurité)
            Boite("Pontet_Bas", visuel, new Vector3(0f, -0.051f, 0.012f), new Vector3(0.011f, 0.0045f, 0.052f), mPolymere);
            Boite("Pontet_Avant", visuel, new Vector3(0f, -0.038f, 0.037f), new Vector3(0.011f, 0.028f, 0.005f), mPolymere, Quaternion.Euler(-12f, 0f, 0f));
            GameObject detente = G.Vide("Detente", visuel, new Vector3(0f, -0.026f, 0.008f));
            Boite("Lame", detente.transform, new Vector3(0f, -0.011f, 0f), new Vector3(0.0065f, 0.021f, 0.0035f), mPolymere, Quaternion.Euler(-14f, 0f, 0f));
            Boite("Securite", detente.transform, new Vector3(0f, -0.012f, 0.002f), new Vector3(0.0018f, 0.012f, 0.0035f), mNoir, Quaternion.Euler(-14f, 0f, 0f));

            // ---------- Points de référence ----------
            Transform bouche = G.Vide("Bouche", visuel, new Vector3(0f, 0.003f, 0.094f)).transform;
            Transform fenetre = G.Vide("Fenetre_Ejection", a, new Vector3(0.016f, 0.016f, 0.03f)).transform;

            Transform logement = G.Vide("Logement_Chargeur", visuel, CentreCrosse + InclinaisonCrosse * new Vector3(0f, 0.004f, 0.002f)).transform;
            logement.localRotation = InclinaisonCrosse;
            Transform entree = G.Vide("Entree_Puits", a, CentreCrosse + InclinaisonCrosse * new Vector3(0f, -0.06f, 0.002f)).transform;

            Transform prise = G.Vide("Point_Prise", a, CentreCrosse + InclinaisonCrosse * new Vector3(0f, 0.022f, 0f)).transform;

            // ---------- Flamme de bouche, lumière, fumée ----------
            GameObject flamme = G.Vide("Flamme", bouche, Vector3.zero);
            Quad("Etoile", flamme.transform, new Vector3(0f, 0f, 0.012f), Quaternion.identity, new Vector3(0.07f, 0.07f, 1f), mFlamme);
            Quad("Langue_1", flamme.transform, new Vector3(0f, 0f, 0.04f), Quaternion.Euler(0f, 90f, 0f), new Vector3(0.09f, 0.045f, 1f), mFlamme);
            Quad("Langue_2", flamme.transform, new Vector3(0f, 0f, 0.04f), Quaternion.Euler(0f, 0f, 90f) * Quaternion.Euler(0f, 90f, 0f), new Vector3(0.09f, 0.045f, 1f), mFlamme);
            flamme.SetActive(false);

            Light lumiere = G.Vide("Lumiere_Flamme", bouche, new Vector3(0f, 0f, 0.05f)).AddComponent<Light>();
            lumiere.type = LightType.Point; lumiere.range = 5f; lumiere.intensity = 6f;
            lumiere.color = new Color(1f, 0.62f, 0.3f); lumiere.shadows = LightShadows.None; lumiere.enabled = false;

            ParticleSystem fumee = CreerFumee(bouche);

            // ---------- Physique et interaction ----------
            List<Collider> colliders = new List<Collider>
            {
                CollBoite("Col_Carcasse", a, new Vector3(0f, -0.019f, 0.01f), new Vector3(0.029f, 0.018f, 0.19f), Quaternion.identity),
                CollBoite("Col_Crosse", a, CentreCrosse, new Vector3(0.032f, 0.115f, 0.052f), InclinaisonCrosse),
                CollBoite("Col_Pontet", a, new Vector3(0f, -0.04f, 0.022f), new Vector3(0.013f, 0.024f, 0.036f), Quaternion.identity)
            };

            Rigidbody rb = arme.AddComponent<Rigidbody>();
            rb.mass = 0.75f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            AudioSource source = arme.AddComponent<AudioSource>();
            source.playOnAwake = false; source.spatialBlend = 1f; source.minDistance = 1f; source.maxDistance = 30f;
            source.dopplerLevel = 0f;

            XRGrabInteractable grab = arme.AddComponent<XRGrabInteractable>();
            grab.colliders.Clear();
            grab.colliders.AddRange(colliders);     // la culasse a son propre interactable
            grab.attachTransform = prise;
            grab.useDynamicAttach = false;
            grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            grab.throwOnDetach = true;
            EditorUtility.SetDirty(grab);

            CulasseInteractable ci = culasse.AddComponent<CulasseInteractable>();
            ci.colliders.Clear();
            ci.colliders.Add(colCulasse);
            EditorUtility.SetDirty(ci);

            Pistolet script = arme.AddComponent<Pistolet>();
            G.DefinirReference(script, "visuel", visuel);
            G.DefinirReference(script, "culasse", c);
            G.DefinirReference(script, "detente", detente.transform);
            G.DefinirReference(script, "bouche", bouche);
            G.DefinirReference(script, "fenetreEjection", fenetre);
            G.DefinirReference(script, "logementChargeur", logement);
            G.DefinirReference(script, "entreePuits", entree);
            G.DefinirTableau(script, "collidersArme", colliders.ToArray());
            G.DefinirReference(script, "flamme", flamme);
            G.DefinirReference(script, "lumiereFlamme", lumiere);
            G.DefinirReference(script, "fumee", fumee);
            G.DefinirReference(script, "source", source);
            G.DefinirReference(script, "matTrou", mTrou);
            G.DefinirReference(script, "matEtincelle", mEtincelle);
            G.DefinirReference(script, "matFumee", mFumee);
            G.DefinirReference(script, "matTrainee", mTrainee);
            G.DefinirReference(script, "matLaiton", mLaiton);
            G.DefinirReference(script, "matOgive", mOgive);
            G.DefinirReference(ci, "pistolet", script);

            return arme;
        }

        private static ParticleSystem CreerFumee(Transform bouche)
        {
            GameObject go = G.Vide("Fumee", bouche, new Vector3(0f, 0f, 0.01f));
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.loop = false; main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.35f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.06f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.7f, 0.7f, 0.68f, 0.28f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -0.02f;
            main.maxParticles = 60;
            ParticleSystem.EmissionModule em = ps.emission; em.rateOverTime = 0f;
            ParticleSystem.ShapeModule sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 18f; sh.radius = 0.003f;
            ParticleSystem.SizeOverLifetimeModule sz = ps.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 2.5f));
            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime; col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
            ParticleSystem.NoiseModule n = ps.noise; n.enabled = true; n.strength = 0.08f; n.frequency = 1.2f;
            ParticleSystemRenderer pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = mFumee; pr.shadowCastingMode = ShadowCastingMode.Off; pr.receiveShadows = false;
            return ps;
        }

        // ====================================================================
        // Chargeur
        // ====================================================================

        private static GameObject ConstruireChargeur(string nom, Transform parent)
        {
            GameObject go = new GameObject(nom);
            go.transform.SetParent(parent, false);
            Transform t = go.transform;

            Boite("Corps", t, Vector3.zero, new Vector3(0.021f, 0.118f, 0.03f), mPolymere);
            Boite("Dos_Acier", t, new Vector3(0f, 0.002f, -0.0152f), new Vector3(0.0205f, 0.11f, 0.0012f), mCulasse);
            Boite("Semelle", t, new Vector3(0f, -0.062f, 0.001f), new Vector3(0.025f, 0.008f, 0.036f), mPolymere);
            Boite("Levres_D", t, new Vector3(0.0085f, 0.0595f, 0f), new Vector3(0.002f, 0.004f, 0.022f), mCulasse);
            Boite("Levres_G", t, new Vector3(-0.0085f, 0.0595f, 0f), new Vector3(0.002f, 0.004f, 0.022f), mCulasse);
            for (int i = 0; i < 6; i++)   // trous témoins à l'arrière
                Boite("Temoin_" + (i + 1), t, new Vector3(0f, -0.035f + i * 0.014f, -0.0159f), new Vector3(0.003f, 0.003f, 0.0006f), mNoir);

            GameObject cartouche = G.Vide("Cartouche_Visible", t, new Vector3(0f, 0.064f, -0.002f));
            Cylindre("Etui", cartouche.transform, new Vector3(0f, 0f, -0.003f), new Vector3(0.0099f, 0.0095f, 0.0099f), mLaiton, Quaternion.Euler(90f, 0f, 0f));
            GameObject ogive = G.Primitive(PrimitiveType.Sphere, "Ogive", cartouche.transform, new Vector3(0f, 0f, 0.0085f),
                                           new Vector3(0.0088f, 0.0088f, 0.013f), Quaternion.identity, mOgive, false, false);
            ogive.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            Transform haut = G.Vide("Point_Haut", t, new Vector3(0f, 0.06f, 0f)).transform;

            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.size = new Vector3(0.025f, 0.13f, 0.036f);
            bc.center = new Vector3(0f, -0.001f, 0f);

            Rigidbody rb = go.AddComponent<Rigidbody>();
            rb.mass = 0.27f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            XRGrabInteractable grab = go.AddComponent<XRGrabInteractable>();
            grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            grab.useDynamicAttach = true;
            grab.throwOnDetach = true;
            EditorUtility.SetDirty(grab);

            Chargeur ch = go.AddComponent<Chargeur>();
            G.DefinirReference(ch, "pointHaut", haut);
            G.DefinirReference(ch, "cartoucheVisible", cartouche);
            return go;
        }

        // ====================================================================
        // Matériaux
        // ====================================================================

        private static void PreparerMateriaux()
        {
            mPolymere = Lit("M_Arme_Polymere", new Color(0.032f, 0.032f, 0.034f), 0.32f, 0f);
            mCulasse  = Lit("M_Arme_Culasse", new Color(0.075f, 0.077f, 0.08f), 0.58f, 0.85f);
            mCanon    = Lit("M_Arme_Canon", new Color(0.22f, 0.21f, 0.19f), 0.65f, 1f);
            mNoir     = Lit("M_Arme_Noir", new Color(0.004f, 0.004f, 0.004f), 0.1f, 0f);
            mMire     = Lit("M_Arme_Mire", new Color(0.7f, 0.85f, 0.7f), 0.5f, 0f, new Color(0.25f, 1f, 0.4f) * 1.2f);
            mLaiton   = Lit("M_Arme_Laiton", new Color(0.8f, 0.58f, 0.27f), 0.78f, 1f);
            mOgive    = Lit("M_Arme_Ogive", new Color(0.62f, 0.38f, 0.24f), 0.62f, 1f);

            Texture2D particule = AssetDatabase.LoadAssetAtPath<Texture2D>(DossierTex + "/T_Particule.png");
            mFlamme    = Particules("P_Arme_Flamme", particule, new Color(1f, 0.62f, 0.28f, 1f), true);
            mEtincelle = Particules("P_Arme_Etincelle", particule, new Color(1f, 0.8f, 0.45f, 1f), true);
            mTrainee   = Particules("P_Arme_Trainee", particule, new Color(1f, 0.85f, 0.55f, 0.3f), true);
            mFumee     = Particules("P_Arme_Fumee", particule, new Color(0.75f, 0.75f, 0.72f, 1f), false);

            string cheminTrou = DossierTex + "/T_Impact_Balle.png";
            TextureImporter ti = AssetImporter.GetAtPath(cheminTrou) as TextureImporter;
            if (ti != null && (!ti.alphaIsTransparency || ti.wrapMode != TextureWrapMode.Clamp))
            {
                ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport();
            }
            mTrou = Lit("M_Arme_Trou_Balle", Color.white, 0.2f, 0f, null, AssetDatabase.LoadAssetAtPath<Texture2D>(cheminTrou));
            mTrou.SetFloat("_Surface", 1f);
            mTrou.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mTrou.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mTrou.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            mTrou.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            mTrou.SetFloat("_ZWrite", 0f);
            mTrou.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mTrou.SetShaderPassEnabled("ShadowCaster", false);
            mTrou.renderQueue = (int)RenderQueue.Transparent + 30;
            mTrou.SetOverrideTag("RenderType", "Transparent");
            EditorUtility.SetDirty(mTrou);
        }

        private static Material Lit(string nom, Color couleur, float lissage, float metal, Color? emission = null, Texture2D albedo = null)
        {
            string chemin = G.DossierMateriaux + "/" + nom + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
            bool nouveau = m == null;
            if (nouveau) m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", couleur);
            m.SetTexture("_BaseMap", albedo);
            m.SetFloat("_Smoothness", lissage);
            m.SetFloat("_Metallic", metal);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            if (nouveau) AssetDatabase.CreateAsset(m, chemin); else EditorUtility.SetDirty(m);
            return m;
        }

        private static Material Particules(string nom, Texture2D tex, Color couleur, bool additif)
        {
            string chemin = G.DossierMateriaux + "/" + nom + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
            bool nouveau = m == null;
            if (nouveau) m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", couleur);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additif ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additif ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent + 60;
            if (nouveau) AssetDatabase.CreateAsset(m, chemin); else EditorUtility.SetDirty(m);
            return m;
        }

        // ====================================================================
        // Petites primitives (pas de collider, pas statiques : l'arme bouge)
        // ====================================================================

        private static GameObject Boite(string nom, Transform parent, Vector3 pos, Vector3 taille, Material mat, Quaternion? rot = null)
        {
            GameObject go = G.Primitive(PrimitiveType.Cube, nom, parent, pos, taille, rot ?? Quaternion.identity, mat, false, false);
            Renderer r = go.GetComponent<Renderer>();
            if (taille.x < 0.004f || taille.y < 0.004f || taille.z < 0.004f) r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        private static GameObject Cylindre(string nom, Transform parent, Vector3 pos, Vector3 echelle, Material mat, Quaternion? rot = null)
        {
            // Cylindre couché dans l'axe du canon par défaut
            return G.Primitive(PrimitiveType.Cylinder, nom, parent, pos, echelle, rot ?? Quaternion.Euler(90f, 0f, 0f), mat, false, false);
        }

        private static void Quad(string nom, Transform parent, Vector3 pos, Quaternion rot, Vector3 echelle, Material mat)
        {
            GameObject q = G.Primitive(PrimitiveType.Quad, nom, parent, pos, echelle, rot, mat, false, false);
            q.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        private static Collider CollBoite(string nom, Transform parent, Vector3 pos, Vector3 taille, Quaternion rot)
        {
            GameObject go = new GameObject(nom);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.size = taille;
            return bc;
        }
    }
}
