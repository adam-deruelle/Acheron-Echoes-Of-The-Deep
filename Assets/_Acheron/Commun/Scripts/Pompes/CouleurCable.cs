using UnityEngine;

/// <summary>Couleurs des cables d'alimentation des pompes (tableau electrique de la salle centrale).</summary>
public enum CouleurCable
{
    Rouge,
    Bleu,
    Jaune
}

public static class CouleursCables
{
    public static string Nom(CouleurCable c)
    {
        switch (c)
        {
            case CouleurCable.Rouge: return "ROUGE";
            case CouleurCable.Bleu: return "BLEU";
            default: return "JAUNE";
        }
    }

    public static Color Couleur(CouleurCable c)
    {
        switch (c)
        {
            case CouleurCable.Rouge: return new Color(0.85f, 0.08f, 0.06f);
            case CouleurCable.Bleu: return new Color(0.1f, 0.3f, 0.95f);
            default: return new Color(1f, 0.82f, 0.05f);
        }
    }

    /// <summary>Couleur au format "#RRGGBB" pour les balises TextMeshPro.</summary>
    public static string Hex(CouleurCable c)
    {
        return "#" + ColorUtility.ToHtmlStringRGB(Couleur(c));
    }
}
