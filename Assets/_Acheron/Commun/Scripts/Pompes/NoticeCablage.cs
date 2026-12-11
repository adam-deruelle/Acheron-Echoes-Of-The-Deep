using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

/// <summary>
/// Notice de raccordement affichee au mur : pour chaque numero de serie, la couleur de cable a
/// brancher sur L1, L2 et L3. Le texte est genere a partir des pompes (toujours coherent avec leur
/// cablage attendu) et de numeros "leurres" qui se ressemblent, tries par numero de serie.
/// </summary>
[ExecuteAlways]
public class NoticeCablage : MonoBehaviour
{
    [System.Serializable]
    public class LigneNotice
    {
        public string numeroSerie;
        public CouleurCable l1, l2, l3;
    }

    public Pompe[] pompes;
    [Tooltip("Numeros de serie qui ne correspondent a aucune pompe de la salle.")]
    public LigneNotice[] leurres;
    public TMP_Text texte;

    void OnEnable() { Rafraichir(); }
    void OnValidate() { Rafraichir(); }

    [ContextMenu("Rafraichir la notice")]
    public void Rafraichir()
    {
        if (texte == null) return;

        var lignes = new List<LigneNotice>();
        if (pompes != null)
            foreach (var p in pompes)
                if (p != null && p.cablageAttendu != null && p.cablageAttendu.Length >= 3)
                    lignes.Add(new LigneNotice { numeroSerie = p.numeroSerie, l1 = p.cablageAttendu[0], l2 = p.cablageAttendu[1], l3 = p.cablageAttendu[2] });
        if (leurres != null) lignes.AddRange(leurres);
        lignes.Sort((a, b) => string.CompareOrdinal(a.numeroSerie, b.numeroSerie));

        var sb = new StringBuilder();
        sb.Append("<b>N° DE SÉRIE<pos=42%>L1<pos=60%>L2<pos=78%>L3</b>\n");
        foreach (var l in lignes)
        {
            sb.Append(l.numeroSerie)
              .Append("<pos=42%>").Append(Mot(l.l1))
              .Append("<pos=60%>").Append(Mot(l.l2))
              .Append("<pos=78%>").Append(Mot(l.l3))
              .Append('\n');
        }
        texte.text = sb.ToString();
    }

    static string Mot(CouleurCable c)
    {
        return "<color=" + CouleursCables.Hex(c) + ">" + CouleursCables.Nom(c) + "</color>";
    }
}
