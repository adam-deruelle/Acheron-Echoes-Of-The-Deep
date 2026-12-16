using TMPro;
using UnityEngine;

namespace Acheron.SalleFinale
{
    /// <summary>Afficheur de profondeur de la cabine (police DSEG7) : "312" ... "000".</summary>
    public class AfficheurProfondeur : MonoBehaviour
    {
        [SerializeField] private TMP_Text texte;

        [Tooltip("Nombre de chiffres affichés (complété par des zéros)")]
        [SerializeField] private int nbChiffres = 3;

        private int derniereValeur = int.MinValue;

        /// <summary>Affiche une profondeur en mètres (arrondie au mètre).</summary>
        public void Afficher(float metres)
        {
            int valeur = Mathf.Max(0, Mathf.RoundToInt(metres));
            if (valeur == derniereValeur || texte == null) return;
            derniereValeur = valeur;
            texte.text = valeur.ToString().PadLeft(nbChiffres, '0');
        }
    }
}
