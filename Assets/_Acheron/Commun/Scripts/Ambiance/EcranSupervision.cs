using System.Text;
using TMPro;
using UnityEngine;

/// <summary>
/// Ecrans de la console de supervision : etat des pompes, des sas et de la station.
/// Lit l'etat reel de l'enigme (pompes cablees, pression, portes) : la salle "gere le batiment".
/// Rafraichi quelques fois par seconde seulement (cout negligeable sur casque).
/// </summary>
public class EcranSupervision : MonoBehaviour
{
    public ControlePressionPortes controle;
    [Tooltip("Vide : trouvees automatiquement au demarrage.")]
    public Pompe[] pompes;

    [Header("Ecrans")]
    public TMP_Text texteReseau;
    public TMP_Text texteStation;
    public TMP_Text texteAlerte;

    [Header("Station")]
    public float profondeur = 2418f;
    public float integriteCoque = 87f;
    public float periode = 0.4f;

    const string Vert = "#46FF7A", Rouge = "#FF4A3D", Ambre = "#FFB238", Gris = "#7FA3A8";

    readonly StringBuilder sb = new StringBuilder(512);
    float prochain;
    bool clignote;

    void Start()
    {
        if (controle == null) controle = FindFirstObjectByType<ControlePressionPortes>();
        // (dans le prefab, les pompes de la scene ne sont pas referencables : cases vides -> recherche)
        bool incomplet = pompes == null || pompes.Length == 0;
        if (!incomplet) foreach (var p in pompes) if (p == null) { incomplet = true; break; }
        if (incomplet)
        {
            pompes = FindObjectsByType<Pompe>(FindObjectsSortMode.None);
            System.Array.Sort(pompes, (a, b) => string.CompareOrdinal(a.nomPompe, b.nomPompe));
        }
        Rafraichir();
    }

    void Update()
    {
        if (Time.time < prochain) return;
        prochain = Time.time + periode;
        clignote = !clignote;
        Rafraichir();
    }

    [ContextMenu("Rafraichir")]
    public void Rafraichir()
    {
        bool valide = controle != null && controle.PressionAtteinte;

        if (texteReseau != null)
        {
            sb.Length = 0;
            sb.Append("<b>RESEAU HYDRAULIQUE</b>\n");
            if (pompes != null)
                foreach (var p in pompes)
                {
                    if (p == null) continue;
                    sb.Append("POMPE ").Append(p.nomPompe).Append("<pos=30%><color=").Append(Gris).Append('>').Append(p.numeroSerie).Append("</color><pos=72%>");
                    if (p.Alimentee) sb.Append("<color=").Append(Vert).Append(">MARCHE</color>\n");
                    else sb.Append("<color=").Append(Rouge).Append(">ARRET</color>\n");
                }
            if (controle != null)
            {
                float pr = controle.PressionTotale();
                string c = valide || controle.ConditionRemplie() ? Vert : controle.PressionDansLaPlage() ? Ambre : Rouge;
                sb.Append("\nPRESSION RESEAU<pos=72%><color=").Append(c).Append('>').Append(pr.ToString("0.0")).Append(" bar</color>\n");
                sb.Append("<color=").Append(Gris).Append(">CIBLE ").Append(controle.pressionMin.ToString("0.0")).Append(" - ")
                  .Append(controle.pressionMax.ToString("0.0")).Append(" bar / VANNE A FERMEE</color>\n");
                if (controle.portes != null)
                {
                    sb.Append('\n');
                    foreach (var porte in controle.portes)
                    {
                        if (porte == null) continue;
                        sb.Append("SAS ").Append(porte.name.Replace("Porte_", "").ToUpperInvariant()).Append("<pos=72%>");
                        if (porte.EstVerrouillee) sb.Append("<color=").Append(Rouge).Append(">VERROUILLE</color>\n");
                        else sb.Append("<color=").Append(Vert).Append(">OUVERT</color>\n");
                    }
                }
            }
            texteReseau.text = sb.ToString();
        }

        if (texteStation != null)
        {
            float t = Time.time;
            float prof = profondeur + Mathf.Sin(t * 0.21f) * 0.6f;
            float pext = prof * 0.1005f + Mathf.Sin(t * 1.3f) * 0.05f;
            sb.Length = 0;
            sb.Append("<b>STATION ACHERON</b>\n");
            sb.Append("PROFONDEUR<pos=66%>").Append(prof.ToString("0")).Append(" m\n");
            sb.Append("PRESSION EXT.<pos=66%>").Append(pext.ToString("0.0")).Append(" bar\n");
            sb.Append("ETAT COQUE<pos=66%><color=").Append(Ambre).Append('>').Append(integriteCoque.ToString("0")).Append(" %</color>\n");
            sb.Append("TEMP. EAU<pos=66%>").Append((2.1f + Mathf.Sin(t * 0.07f) * 0.1f).ToString("0.0")).Append(" °C\n");
            sb.Append("OXYGENE<pos=66%>").Append((20.6f + Mathf.Sin(t * 0.11f) * 0.2f).ToString("0.0")).Append(" %\n");
            texteStation.text = sb.ToString();
        }

        if (texteAlerte != null)
        {
            if (valide) texteAlerte.text = "<color=" + Vert + ">SYSTEMES NOMINAUX - SAS DEVERROUILLES</color>";
            else texteAlerte.text = clignote ? "<color=" + Rouge + ">ALERTE : PRESSION RESEAU HORS NORME</color>"
                                             : "<color=" + Rouge + ">SAS VERROUILLES - INTERVENTION REQUISE</color>";
        }
    }
}
