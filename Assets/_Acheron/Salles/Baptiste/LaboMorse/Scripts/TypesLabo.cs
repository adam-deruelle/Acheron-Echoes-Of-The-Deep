using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Acheron.Enigmes.Labo
{
    /// <summary>
    /// Les deux durées possibles d'un éclat de lampe.
    /// Court = un point (·), Long = un trait (-).
    /// </summary>
    public enum SymboleMorse
    {
        Court = 0,
        Long = 1
    }

    /// <summary>
    /// Table morse internationale + conversion ASCII.
    ///
    /// Principe de l'énigme du labo :
    ///   1. Les lampes clignotent : --·  ·  ··  ··
    ///   2. Le joueur décode en morse        -> G E I I
    ///   3. Il convertit chaque lettre en ASCII -> 71 69 73 73
    ///   4. Il tape ces chiffres sur le clavier du coffre.
    ///
    /// Tout part du "mot secret" : changer "GEII" en autre chose met automatiquement
    /// à jour les lampes ET le code attendu par le coffre.
    /// </summary>
    public static class OutilsMorse
    {
        /// <summary>Morse international. '.' = court, '-' = long.</summary>
        private static readonly Dictionary<char, string> Table = new Dictionary<char, string>
        {
            { 'A', ".-" },    { 'B', "-..." },  { 'C', "-.-." }, { 'D', "-.." },
            { 'E', "." },     { 'F', "..-." },  { 'G', "--." },  { 'H', "...." },
            { 'I', ".." },    { 'J', ".---" },  { 'K', "-.-" },  { 'L', ".-.." },
            { 'M', "--" },    { 'N', "-." },    { 'O', "---" },  { 'P', ".--." },
            { 'Q', "--.-" },  { 'R', ".-." },   { 'S', "..." },  { 'T', "-" },
            { 'U', "..-" },   { 'V', "...-" },  { 'W', ".--" },  { 'X', "-..-" },
            { 'Y', "-.--" },  { 'Z', "--.." },
            { '0', "-----" }, { '1', ".----" }, { '2', "..---" }, { '3', "...--" },
            { '4', "....-" }, { '5', "....." }, { '6', "-...." }, { '7', "--..." },
            { '8', "---.." }, { '9', "----." }
        };

        /// <summary>Le morse d'un caractère ("G" -> "--."), chaîne vide si inconnu.</summary>
        public static string Morse(char caractere)
        {
            char c = char.ToUpperInvariant(caractere);
            return Table.TryGetValue(c, out string morse) ? morse : string.Empty;
        }

        /// <summary>
        /// Découpe un mot en lettres, chaque lettre devenant une liste de symboles.
        /// "GEII" -> [ [Long,Long,Court], [Court], [Court,Court], [Court,Court] ]
        /// </summary>
        public static List<List<SymboleMorse>> Lettres(string mot)
        {
            List<List<SymboleMorse>> lettres = new List<List<SymboleMorse>>();
            if (string.IsNullOrEmpty(mot)) return lettres;

            foreach (char c in mot)
            {
                string morse = Morse(c);
                if (morse.Length == 0) continue;

                List<SymboleMorse> symboles = new List<SymboleMorse>(morse.Length);
                foreach (char s in morse)
                {
                    symboles.Add(s == '-' ? SymboleMorse.Long : SymboleMorse.Court);
                }
                lettres.Add(symboles);
            }
            return lettres;
        }

        /// <summary>Nombre total de symboles d'un mot = nombre de lampes nécessaires. "GEII" -> 8.</summary>
        public static int NombreDeSymboles(string mot)
        {
            int total = 0;
            foreach (List<SymboleMorse> lettre in Lettres(mot)) total += lettre.Count;
            return total;
        }

        /// <summary>Le code ASCII à taper sur le coffre. "GEII" -> "71697373".</summary>
        public static string CodeAscii(string mot)
        {
            if (string.IsNullOrEmpty(mot)) return string.Empty;

            StringBuilder sb = new StringBuilder();
            foreach (char c in mot)
            {
                if (Morse(c).Length == 0) continue;   // on ignore espaces et caractères inconnus
                sb.Append((int)char.ToUpperInvariant(c));
            }
            return sb.ToString();
        }

        /// <summary>Version lisible pour les logs : "GEII  ->  --. / . / .. / ..  ->  71 69 73 73".</summary>
        public static string Resume(string mot)
        {
            if (string.IsNullOrEmpty(mot)) return "(mot vide)";

            StringBuilder morse = new StringBuilder();
            StringBuilder ascii = new StringBuilder();
            foreach (char c in mot)
            {
                string m = Morse(c);
                if (m.Length == 0) continue;
                if (morse.Length > 0) { morse.Append(" / "); ascii.Append(' '); }
                morse.Append(m);
                ascii.Append((int)char.ToUpperInvariant(c));
            }
            return mot.ToUpperInvariant() + "  ->  " + morse + "  ->  " + ascii;
        }
    }
}
