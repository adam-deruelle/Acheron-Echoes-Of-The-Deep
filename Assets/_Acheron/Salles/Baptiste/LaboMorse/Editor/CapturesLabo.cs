using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Acheron.Enigmes.Labo.Editeur
{
    /// <summary>
    /// Photographie le labo depuis plusieurs points de vue à hauteur d'yeux (1,65 m) et
    /// enregistre les images dans le dossier "Captures_Labo" à la racine du projet
    /// (hors du dossier Assets : rien n'est importé dans le projet).
    ///
    /// Sert à contrôler le rendu du décor sans casque : entrée, chaque mur, plafond.
    /// La caméra utilisée est temporaire et supprimée aussitôt.
    /// </summary>
    internal static class CapturesLabo
    {
        private const int Largeur = 1280;
        private const int Hauteur = 720;
        private const float HauteurYeux = 1.65f;

        [MenuItem("Acheron/Labo Baptiste/Outils/Captures de contrôle", priority = 300)]
        private static void Capturer()
        {
            Transform salle = GenerateurLaboMorse.TrouverSalle();
            if (salle == null) return;

            List<Transform> murs = GenerateurLaboMorse.ListerMurs(salle);
            Vector3 centre = GenerateurLaboMorse.CentreSalle(salle);

            string dossier = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Captures_Labo"));
            Directory.CreateDirectory(dossier);
            foreach (string ancien in Directory.GetFiles(dossier, "*.png")) File.Delete(ancien);

            GameObject go = new GameObject("Camera_Capture_Temporaire");
            go.hideFlags = HideFlags.HideAndDontSave;
            Camera cam = go.AddComponent<Camera>();
            cam.fieldOfView = 80f;
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 60f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;

            UniversalAdditionalCameraData donnees = go.AddComponent<UniversalAdditionalCameraData>();
            donnees.renderPostProcessing = true;
            donnees.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            RenderTexture rt = new RenderTexture(Largeur, Hauteur, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.antiAliasing = 1;
            cam.targetTexture = rt;
            Texture2D image = new Texture2D(Largeur, Hauteur, TextureFormat.RGB24, false);

            int n = 0;
            try
            {
                // 1. Depuis l'entrée (le côté sans mur), regard vers le fond de la salle
                if (murs.Count > 0)
                {
                    Vector3 versFond = (murs[0].position - centre); versFond.y = 0f; versFond.Normalize();
                    Vector3 entree = centre - versFond * 6.8f;
                    Prendre(cam, rt, image, dossier, ++n + "_entree", entree, centre + versFond * 4f + Vector3.up * 1.3f);
                }

                // 2. Face à chaque mur, depuis 5 m
                for (int i = 0; i < murs.Count; i++)
                {
                    Vector3 normale = GenerateurLaboMorse.NormaleInterieure(murs[i], centre);
                    Vector3 surface = GenerateurLaboMorse.PointSurMur(murs[i], centre, 0f, 1.4f, 0f);
                    Vector3 position = surface + normale * 5f;
                    Prendre(cam, rt, image, dossier, ++n + "_mur_" + (i + 1) + "_" + murs[i].name.Replace(" ", "").Replace("(", "").Replace(")", ""),
                            position, surface);
                }

                // 3. Plafond (lampes morse), depuis le centre
                Prendre(cam, rt, image, dossier, ++n + "_plafond", centre + new Vector3(-2.5f, 0f, 0f),
                        centre + new Vector3(1.5f, 3.6f, 0f));

                // 4. Gros plan d'une cuve (si présente)
                GameObject cuve = GameObject.Find("Cuve_2") ?? GameObject.Find("Cuve_1");
                if (cuve != null)
                {
                    Vector3 devant = cuve.transform.position - cuve.transform.forward * 2.3f;
                    Prendre(cam, rt, image, dossier, ++n + "_cuve", devant, cuve.transform.position + Vector3.up * 1.5f);
                }

                // 5. Gros plan du pistolet (s'il est présent)
                GameObject arme = GameObject.Find("Pistolet_9mm");
                if (arme != null)
                {
                    Vector3 p = arme.transform.position;
                    float fov = cam.fieldOfView;
                    cam.fieldOfView = 40f;
                    Prendre(cam, rt, image, dossier, ++n + "_pistolet_dessus", p + new Vector3(0f, 0.55f, 0f) - arme.transform.up * 0.35f, p + Vector3.up * 0.0f);
                    Prendre(cam, rt, image, dossier, ++n + "_pistolet_profil", p - arme.transform.up * 0.5f + Vector3.up * 0.12f, p);
                    cam.fieldOfView = fov;
                }
            }
            finally
            {
                cam.targetTexture = null;
                RenderTexture.active = null;
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(image);
                Object.DestroyImmediate(go);
            }

            Debug.Log("[Labo] " + n + " capture(s) enregistrée(s) dans " + dossier);
        }

        private static void Prendre(Camera cam, RenderTexture rt, Texture2D image, string dossier, string nom,
                                    Vector3 position, Vector3 cible)
        {
            cam.transform.position = new Vector3(position.x, Mathf.Max(position.y, 0f) + (position.y < 0.5f ? HauteurYeux : 0f), position.z);
            cam.transform.rotation = Quaternion.LookRotation(cible - cam.transform.position, Vector3.up);

            cam.Render();

            RenderTexture.active = rt;
            image.ReadPixels(new Rect(0, 0, Largeur, Hauteur), 0, 0);
            image.Apply();
            RenderTexture.active = null;

            File.WriteAllBytes(Path.Combine(dossier, nom + ".png"), image.EncodeToPNG());
        }
    }
}
