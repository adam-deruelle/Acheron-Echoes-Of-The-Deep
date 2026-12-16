using UnityEngine;

namespace Acheron.Commun
{
    /// <summary>
    /// Le code à 4 chiffres de la fin du jeu (moitié sur la plaque du piano, moitié dans le hublot AR).
    /// Il n'est écrit qu'ici : le pavé numérique de la salle finale le lit dans cet asset.
    /// Asset : Assets/_Acheron/Commun/Donnees/CodeFinal.asset
    /// </summary>
    [CreateAssetMenu(fileName = "CodeFinal", menuName = "Acheron/Code final")]
    public class CodeFinal : ScriptableObject
    {
        [Tooltip("Le code à taper sur le pavé numérique (chiffres uniquement)")]
        [SerializeField] private string code = "0000";

        /// <summary>Le code attendu.</summary>
        public string Code => code;

        /// <summary>Nombre de chiffres du code.</summary>
        public int Longueur => code.Length;

        private void OnValidate()
        {
            // On ne garde que les chiffres
            var propre = new System.Text.StringBuilder();
            foreach (char c in code ?? "")
            {
                if (c >= '0' && c <= '9') propre.Append(c);
            }
            code = propre.ToString();

            if (code.Length != 4)
            {
                Debug.LogWarning("[CodeFinal] Le code devrait faire 4 chiffres (actuellement \"" + code + "\").", this);
            }
        }
    }
}
