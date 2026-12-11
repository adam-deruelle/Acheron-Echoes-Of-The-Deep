using TMPro;
using UnityEngine;

public class AfficheurPression : MonoBehaviour
{
    public GestionVannes vanne1, vanne2, vanne3;
    public TMP_Text texte;
    public bool pressionBon, pressionDanger;

    [Tooltip("Si renseigne : l'afficheur suit la condition d'ouverture des portes (pression totale sous le seuil + vannes obligatoires fermees).")]
    public ControlePressionPortes controle;

    void Update()
    {
        float pressionTotale = vanne1.pression + vanne2.pression + vanne3.pression;

        if (controle != null)
        {
            // Pression totale avec 1 decimale (point decimal, la police 7 segments l'affiche)
            texte.text = pressionTotale.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);

            bool dansLaPlage = controle.PressionDansLaPlage();
            pressionBon = controle.PressionAtteinte || controle.ConditionRemplie();
            pressionDanger = false;

            if (pressionBon)
                texte.color = Color.green;                    // portes ouvrables
            else if (dansLaPlage)
                texte.color = Color.red;                      // pression OK mais la vanne obligatoire n'est pas a 0
            else
                texte.color = new Color(1f, 0.5f, 0f);        // orange : pression hors de la plage
            return;
            return;
        }

        // Ancien fonctionnement (sans controleur de portes)
        texte.text = pressionTotale.ToString("F0");

        if (pressionTotale > 620)
        {
            texte.color = Color.red;
            pressionBon = false;
            pressionDanger = true;
        }
        else if (pressionTotale <= 620 && pressionTotale >= 580)
        {
            texte.color = Color.green;
            pressionBon = true;
            pressionDanger = false;
        }
        else
        {
            texte.color = new Color(1f, 0.5f, 0f); // orange
            pressionBon = false;
            pressionDanger = false;
        }
    }
}