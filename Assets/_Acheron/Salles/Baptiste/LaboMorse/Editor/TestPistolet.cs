using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Acheron.Enigmes.Labo.Editeur
{
    /// <summary>
    /// Test automatique du pistolet, à lancer EN MODE PLAY (sans casque) :
    /// insère un chargeur, arme, tire 3 coups, éjecte le chargeur, et écrit le bilan dans la console.
    /// </summary>
    internal static class TestPistolet
    {
        private static Pistolet arme;
        private static double debut;
        private static int etape;

        [MenuItem("Acheron/Labo Baptiste/Outils/Tester le pistolet (en mode Play)", priority = 301)]
        private static void Lancer()
        {
            if (!Application.isPlaying) { Debug.LogWarning("[Test arme] Lance d'abord le mode Play."); return; }
            arme = Object.FindFirstObjectByType<Pistolet>();
            if (arme == null) { Debug.LogWarning("[Test arme] Aucun pistolet dans la scène."); return; }
            etape = 0;
            debut = EditorApplication.timeSinceStartup;
            EditorApplication.update -= Avancer;
            EditorApplication.update += Avancer;
        }

        private static void Appeler(string methode)
        {
            typeof(Pistolet).GetMethod(methode, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Invoke(arme, null);
        }

        private static void Avancer()
        {
            if (arme == null || !Application.isPlaying) { EditorApplication.update -= Avancer; return; }
            double t = EditorApplication.timeSinceStartup - debut;
            if (t < etape * 0.6) return;

            switch (etape)
            {
                case 0: Appeler("Tirer"); Debug.Log("[Test arme] Tir sans chargeur → clic attendu. Munitions : " + arme.MunitionsRestantes); break;
                case 1: Appeler("TestInserer"); Debug.Log("[Test arme] Chargeur inséré. Munitions (chargeur + chambre) : " + arme.MunitionsRestantes); break;
                case 2: Appeler("TestArmer"); break;
                case 3: Debug.Log("[Test arme] Armé. Munitions : " + arme.MunitionsRestantes + " (attendu 17)"); Appeler("Tirer"); break;
                case 4: Appeler("Tirer"); break;
                case 5: Appeler("Tirer"); break;
                case 6:
                    Debug.Log("[Test arme] 3 tirs. Munitions : " + arme.MunitionsRestantes + " (attendu 14). Douilles au sol : " +
                              Object.FindObjectsByType<Douille>(FindObjectsSortMode.None).Length +
                              ", trous de balle : " + (GameObject.Find("Impacts_Balles") != null ? GameObject.Find("Impacts_Balles").transform.childCount : 0));
                    Appeler("EjecterChargeur");
                    break;
                case 7:
                    Debug.Log("[Test arme] Chargeur éjecté. Munitions dans l'arme : " + arme.MunitionsRestantes + " (attendu 1, la balle chambrée). Test terminé.");
                    EditorApplication.update -= Avancer;
                    break;
            }
            etape++;
        }
    }
}
