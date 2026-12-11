using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Ambiance "fond des abysses" de la salle centrale (toit en verre).
///  - Au demarrage : ciel (eau sombre), lumiere ambiante, brouillard d'eau et reflets.
///    Les reglages sont portes par la salle : ils suivent le prefab dans n'importe quelle scene.
///  - En continu : fait onduler les caustiques projetees par la lumiere de l'eau (cookie).
/// Tout est pense pour un casque autonome : aucune post-production, une seule lumiere principale.
/// </summary>
public class AmbianceSousMarine : MonoBehaviour
{
    [Header("Ciel et lumiere ambiante")]
    public bool appliquerAuDemarrage = true;
    public Material cielAbysses;
    public Color ambianceHaut = new Color(0.10f, 0.22f, 0.27f);
    public Color ambianceHorizon = new Color(0.06f, 0.10f, 0.12f);
    public Color ambianceSol = new Color(0.025f, 0.025f, 0.03f);
    [Tooltip("Reflets pre-calcules de la salle (cubemap).")]
    public Cubemap reflets;
    [Range(0f, 1f)] public float intensiteReflets = 0.8f;

    [Header("Brouillard (l'eau au-dela du verre)")]
    public bool brouillard = true;
    public Color couleurBrouillard = new Color(0.012f, 0.045f, 0.06f);
    public float debutBrouillard = 10f;
    public float finBrouillard = 55f;

    [Header("Caustiques (lumiere qui traverse l'eau et le toit)")]
    public Light lumiereEau;
    public float tailleCaustiques = 7f;
    public float vitesse = 0.22f;
    [Range(0f, 0.3f)] public float respiration = 0.08f;

    UniversalAdditionalLightData donneesLumiere;

    void Start()
    {
        if (appliquerAuDemarrage) Appliquer();
    }

    [ContextMenu("Appliquer a la scene")]
    public void Appliquer()
    {
        if (cielAbysses != null) RenderSettings.skybox = cielAbysses;

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = ambianceHaut;
        RenderSettings.ambientEquatorColor = ambianceHorizon;
        RenderSettings.ambientGroundColor = ambianceSol;
        // La sonde ambiante n'est pas recalculee sans "Generate Lighting" : on la construit nous-memes.
        var sh = new SphericalHarmonicsL2();
        // (les couleurs de l'inspecteur sont en sRGB, la sonde travaille en lineaire)
        Color haut = ambianceHaut.linear, horizon = ambianceHorizon.linear, sol = ambianceSol.linear;
        sh.AddAmbientLight(sol);
        sh.AddDirectionalLight(Vector3.up, haut - sol, 0.9f);
        sh.AddAmbientLight((horizon - sol) * 0.6f);
        RenderSettings.ambientProbe = sh;

        RenderSettings.fog = brouillard;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = couleurBrouillard;
        RenderSettings.fogStartDistance = debutBrouillard;
        RenderSettings.fogEndDistance = finBrouillard;

        if (reflets != null)
        {
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = reflets;
            RenderSettings.reflectionIntensity = intensiteReflets;
        }

        if (lumiereEau != null) RenderSettings.sun = lumiereEau;
    }

    void Update()
    {
        if (lumiereEau == null || lumiereEau.cookie == null) return;
        if (donneesLumiere == null)
        {
            donneesLumiere = lumiereEau.GetComponent<UniversalAdditionalLightData>();
            if (donneesLumiere == null) return;
        }

        // Derive lente et irreguliere + legere "respiration" de la taille : l'eau bouge au-dessus du verre.
        float t = Time.time * vitesse;
        donneesLumiere.lightCookieOffset = new Vector2(
            Mathf.Sin(t * 0.71f) * 1.3f + t * 0.40f,
            Mathf.Cos(t * 0.53f) * 1.1f + t * 0.27f);
        float s = tailleCaustiques * (1f + respiration * Mathf.Sin(t * 1.7f));
        donneesLumiere.lightCookieSize = new Vector2(s, s * 0.93f);
    }
}
