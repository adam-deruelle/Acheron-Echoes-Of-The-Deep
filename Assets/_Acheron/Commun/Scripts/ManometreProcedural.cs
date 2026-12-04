using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Manometre entierement genere par script (boitier, cadran gradue en bar, aiguille, afficheur digital).
/// Plus besoin d'un modele 3D avec un cadran imprime : l'echelle est calee automatiquement
/// sur la pression max de la vanne, donc l'aiguille indique toujours la bonne valeur.
///
/// Convention : le cadran regarde vers -Z local (comme un Quad / un texte TMP).
/// Diametre du cadran = 1 unite locale (boitier = 1.1). Pour changer la taille, changer le scale.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class ManometreProcedural : MonoBehaviour
{
    const string NOM_VISUEL = "_Visuel (genere)";

    [Header("Source de pression")]
    [Tooltip("Vanne lue par le manometre. Si vide, cherche une GestionVannes dans les parents.")]
    public GestionVannes vanne;

    [Header("Echelle")]
    [Tooltip("Utilise la valeurMaxPression de la vanne comme fond d'echelle.")]
    public bool echelleAuto = true;
    [Tooltip("Fond d'echelle utilise si echelleAuto est decoche (ou sans vanne).")]
    public float valeurMax = 200f;
    public string unite = "bar";
    [Tooltip("Debut de la zone rouge, en fraction de l'echelle (0..1). >= 1 pour la desactiver.")]
    [Range(0f, 1f)] public float debutZoneRouge = 0.85f;
    [Tooltip("Zone verte optionnelle (en bar). Desactivee si max <= min.")]
    public float zoneVerteMin = 0f;
    public float zoneVerteMax = 0f;

    [Header("Aiguille")]
    [Tooltip("Temps de reponse de l'aiguille (s).")]
    public float lissage = 0.15f;
    [Tooltip("Leger tremblement de l'aiguille sous pression (degres).")]
    public float tremblement = 0.4f;

    [Header("Afficheur digital")]
    public bool afficheurDigital = true;
    public TMP_FontAsset policeDigitale;
    public TMP_FontAsset policeChiffres;
    public Color couleurDigitale = new Color(0.2f, 1f, 0.45f);
    public Color couleurDanger = new Color(1f, 0.15f, 0.1f);

    [Header("Couleurs")]
    public Color couleurCadran = new Color(0.94f, 0.92f, 0.86f);
    public Color couleurGraduations = new Color(0.08f, 0.08f, 0.08f);
    public Color couleurAiguille = new Color(0.8f, 0.05f, 0.04f);
    public Color couleurBoitier = new Color(0.13f, 0.13f, 0.14f);
    public Color couleurChrome = new Color(0.78f, 0.78f, 0.8f);

    // Geometrie du cadran : balayage de 270 degres, 0 en bas a gauche, max en bas a droite
    const float ANGLE_MIN = -135f;
    const float BALAYAGE = 270f;

    /// <summary>Pression affichee actuellement (lissee).</summary>
    public float PressionAffichee => pressionLissee;

    Transform visuel, pivotAiguille;
    TextMeshPro texteDigital;
    float maxConstruit = -1f;
    float pressionLissee, vitesseAiguille;
    readonly List<Object> generes = new List<Object>();
    bool reconstruireDemande;

    // ------------------------------------------------------------------ cycle de vie

    void OnEnable()
    {
        if (!EstDansUneScene()) return;
        if (vanne == null) vanne = TrouverVanne();
        if (visuel == null) Construire();
    }

    void OnValidate()
    {
        if (!EstDansUneScene()) return;
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            UnityEditor.EditorApplication.delayCall += () => { if (this != null && isActiveAndEnabled) Reconstruire(); };
            return;
        }
#endif
        reconstruireDemande = true;
    }

    void OnDestroy() => LibererRessources();

    void Update()
    {
        if (!EstDansUneScene()) return;
        if (reconstruireDemande || visuel == null || !Mathf.Approximately(MaxEchelle(), maxConstruit))
        {
            reconstruireDemande = false;
            Reconstruire();
        }

        float max = maxConstruit;
        float cible = vanne != null ? vanne.pression : 0f;
        cible = Mathf.Clamp(cible, 0f, max);

        if (Application.isPlaying)
            pressionLissee = Mathf.SmoothDamp(pressionLissee, cible, ref vitesseAiguille, Mathf.Max(0.001f, lissage));
        else
            pressionLissee = cible;

        float angle = ANGLE_MIN + BALAYAGE * (pressionLissee / max);
        if (Application.isPlaying && tremblement > 0f && pressionLissee > 0.01f * max)
            angle += (Mathf.PerlinNoise(Time.time * 18f, GetInstanceID() * 0.01f) - 0.5f) * 2f * tremblement;

        // Rotation horaire (vue de face) => angle negatif autour de Z
        if (pivotAiguille != null) pivotAiguille.localRotation = Quaternion.Euler(0f, 0f, -angle);

        if (texteDigital != null)
        {
            bool danger = debutZoneRouge < 1f && pressionLissee >= debutZoneRouge * max;
            // InvariantCulture : point decimal ("2.45") meme sur un PC en francais
            texteDigital.text = pressionLissee.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
            Color c = danger ? couleurDanger : couleurDigitale;
            if (danger && Application.isPlaying && Mathf.Repeat(Time.time, 0.6f) > 0.4f) c *= 0.35f;
            texteDigital.color = c;
        }
    }

    // ------------------------------------------------------------------ API publique

    /// <summary>Detruit et regenere tout le visuel (a appeler apres avoir change la vanne par script).</summary>
    public void Reconstruire()
    {
        if (!EstDansUneScene()) return;
        if (visuel != null) DetruireObjet(visuel.gameObject);
        visuel = null;
        Construire();
    }

    public float MaxEchelle()
    {
        if (echelleAuto && vanne != null && vanne.valeurMaxPression > 0f) return vanne.valeurMaxPression;
        return Mathf.Max(1f, valeurMax);
    }

    // ------------------------------------------------------------------ construction

    bool EstDansUneScene()
    {
        // Ne jamais rien generer dans l'asset prefab lui-meme
        return this != null && gameObject.scene.IsValid();
    }

    GestionVannes TrouverVanne()
    {
        for (Transform t = transform.parent; t != null; t = t.parent)
        {
            var v = t.GetComponentInChildren<GestionVannes>(true);
            if (v != null) return v;
        }
        return null;
    }

    void Construire()
    {
        // Nettoie un eventuel visuel orphelin (apres recompilation des scripts par ex.)
        foreach (Transform enfant in transform)
            if (enfant.name == NOM_VISUEL) DetruireObjet(enfant.gameObject);

        LibererRessources();

        float max = MaxEchelle();
        maxConstruit = max;
        CalculerGraduations(max, out float pasMajeur, out int sousDivisions);

        var go = new GameObject(NOM_VISUEL);
        go.hideFlags = HideFlags.DontSave;
        visuel = go.transform;
        visuel.SetParent(transform, false);

        // Materiaux
        Material matBoitier = CreerMateriau(couleurBoitier, 0.85f, 0.45f);
        Material matChrome = CreerMateriau(couleurChrome, 1f, 0.85f);
        Material matCadran = CreerMateriau(Color.white, 0f, 0.35f);
        matCadran.SetTexture("_BaseMap", GenererTextureCadran(max, pasMajeur, sousDivisions));
        matCadran.mainTexture = matCadran.GetTexture("_BaseMap");
        Material matAiguille = CreerMateriau(couleurAiguille, 0.2f, 0.6f, couleurAiguille * 0.25f);
        Material matEcran = CreerMateriau(new Color(0.03f, 0.04f, 0.035f), 0f, 0.9f);

        // Boitier + lunette chromee
        CreerMorceau("Boitier", Tube(0f, 0.55f, 0f, 0.18f, 64), matBoitier);
        CreerMorceau("Lunette", Tube(0.49f, 0.56f, -0.04f, 0.001f, 64), matChrome);
        CreerMorceau("Cadran", Disque(0.5f, -0.004f, 64), matCadran);

        // Chiffres des graduations
        int nbMajeurs = Mathf.FloorToInt(max / pasMajeur + 0.001f);
        var valeursChiffres = new List<float>();
        for (int i = 0; i <= nbMajeurs; i++) valeursChiffres.Add(i * pasMajeur);
        if (max - nbMajeurs * pasMajeur > 0.4f * pasMajeur) valeursChiffres.Add(max);
        float tailleChiffres = valeursChiffres.Count > 8 ? 0.055f : 0.07f;
        foreach (float valeur in valeursChiffres)
        {
            float a = (ANGLE_MIN + BALAYAGE * valeur / max) * Mathf.Deg2Rad;
            Vector3 pos = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f) * 0.315f;
            pos.z = -0.007f;
            CreerTexte("Chiffre " + valeur, FormatValeur(valeur), pos, new Vector2(0.14f, tailleChiffres),
                       policeChiffres, couleurGraduations, FontStyles.Bold);
        }
        CreerTexte("Unite", unite, new Vector3(0f, 0.17f, -0.007f), new Vector2(0.16f, 0.06f),
                   policeChiffres, couleurGraduations, FontStyles.Normal);

        // Afficheur digital
        texteDigital = null;
        if (afficheurDigital)
        {
            CreerMorceau("Ecran", Rectangle(0.27f, 0.095f, new Vector2(0f, -0.33f), -0.006f), matEcran);
            texteDigital = CreerTexte("Valeur digitale", "0.00", new Vector3(0f, -0.33f, -0.008f),
                                      new Vector2(0.23f, 0.075f), policeDigitale, couleurDigitale, FontStyles.Normal);
        }

        // Aiguille (pivot au centre, pointe vers +Y au repos)
        pivotAiguille = new GameObject("Pivot aiguille").transform;
        pivotAiguille.gameObject.hideFlags = HideFlags.DontSave;
        pivotAiguille.SetParent(visuel, false);
        pivotAiguille.localPosition = new Vector3(0f, 0f, -0.02f);
        CreerMorceau("Aiguille", Aiguille(0.41f, 0.016f, 0.1f), matAiguille, pivotAiguille);
        CreerMorceau("Capuchon", Tube(0f, 0.035f, -0.05f, -0.015f, 24), matChrome);

        pivotAiguille.localRotation = Quaternion.Euler(0f, 0f, -ANGLE_MIN);
    }

    static void CalculerGraduations(float max, out float pasMajeur, out int sousDivisions)
    {
        // Pas "propre" (1, 2, 2.5, 5 x 10^n) donnant au plus 8 intervalles
        float[] bases = { 1f, 2f, 2.5f, 5f };
        sousDivisions = 5;
        float p10 = Mathf.Pow(10f, Mathf.Floor(Mathf.Log10(max)) - 2f);
        for (int n = 0; n < 6; n++, p10 *= 10f)
            foreach (float b in bases)
                if (max / (b * p10) <= 8.0001f) { pasMajeur = b * p10; return; }
        pasMajeur = max;
    }

    static string FormatValeur(float v)
    {
        return Mathf.Approximately(v, Mathf.Round(v)) ? Mathf.RoundToInt(v).ToString() : v.ToString("0.#");
    }

    // ------------------------------------------------------------------ texture du cadran

    Texture2D GenererTextureCadran(float max, float pasMajeur, int sousDivisions)
    {
        const int N = 512;
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "Cadran manometre", hideFlags = HideFlags.DontSave };
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.anisoLevel = 4;
        generes.Add(tex);

        var px = new Color32[N * N];
        float pas = 2f / N;
        float pasMineur = pasMajeur / sousDivisions;
        float demiBalayageRad = BALAYAGE * 0.5f * Mathf.Deg2Rad;
        Color rouge = new Color(0.85f, 0.12f, 0.1f);
        Color vert = new Color(0.15f, 0.65f, 0.25f);

        for (int j = 0; j < N; j++)
        {
            for (int i = 0; i < N; i++)
            {
                float x = (i + 0.5f) * pas - 1f;
                float y = (j + 0.5f) * pas - 1f;
                float rho = Mathf.Sqrt(x * x + y * y);
                float theta = Mathf.Atan2(x, y); // 0 en haut, sens horaire positif (radians)

                // Fond legerement vignette
                Color c = couleurCadran * Mathf.Lerp(1.02f, 0.88f, rho * rho);
                c.a = 1f;

                float valeur = (theta * Mathf.Rad2Deg - ANGLE_MIN) / BALAYAGE * max;
                bool dansBalayage = Mathf.Abs(theta) <= demiBalayageRad + 0.004f;

                // Zones colorees
                if (dansBalayage && rho > 0.80f && rho < 0.865f)
                {
                    float couv = Bande(rho, 0.80f, 0.865f, pas);
                    if (debutZoneRouge < 1f && valeur >= debutZoneRouge * max)
                        c = Color.Lerp(c, rouge, couv);
                    else if (zoneVerteMax > zoneVerteMin && valeur >= zoneVerteMin && valeur <= zoneVerteMax)
                        c = Color.Lerp(c, vert, couv);
                }

                if (dansBalayage)
                {
                    // Arc exterieur
                    c = Color.Lerp(c, couleurGraduations, Bande(rho, 0.915f, 0.93f, pas));

                    // Graduation la plus proche
                    int k = Mathf.RoundToInt(Mathf.Clamp(valeur, 0f, max) / pasMineur);
                    float vk = Mathf.Min(k * pasMineur, max);
                    float thetaK = (ANGLE_MIN + BALAYAGE * vk / max) * Mathf.Deg2Rad;
                    float d = rho * Mathf.Abs(theta - thetaK);
                    bool majeur = k % sousDivisions == 0 || Mathf.Approximately(vk, max);
                    float demiLargeur = majeur ? 0.012f : 0.005f;
                    float rInt = majeur ? 0.79f : 0.86f;
                    float couvTrait = Mathf.Clamp01((demiLargeur - d) / pas + 0.5f) * Bande(rho, rInt, 0.93f, pas);
                    c = Color.Lerp(c, couleurGraduations, couvTrait);
                }

                // Anneau noir exterieur (sous la lunette)
                c = Color.Lerp(c, new Color(0.05f, 0.05f, 0.05f), Mathf.Clamp01((rho - 0.965f) / pas + 0.5f));
                c.a = 1f;
                px[j * N + i] = c;
            }
        }

        tex.SetPixels32(px);
        tex.Apply(true, false);
        return tex;
    }

    static float Bande(float r, float rMin, float rMax, float pas)
    {
        return Mathf.Clamp01((r - rMin) / pas + 0.5f) * Mathf.Clamp01((rMax - r) / pas + 0.5f);
    }

    // ------------------------------------------------------------------ helpers objets

    Material CreerMateriau(Color couleur, float metal, float lisse, Color? emission = null)
    {
        Shader s = Shader.Find("Universal Render Pipeline/Lit");
        if (s == null) s = Shader.Find("Standard");
        var m = new Material(s) { name = "Manometre (genere)", hideFlags = HideFlags.DontSave };
        m.SetColor("_BaseColor", couleur);
        m.color = couleur;
        m.SetFloat("_Metallic", metal);
        m.SetFloat("_Smoothness", lisse);
        m.SetFloat("_Glossiness", lisse);
        if (emission.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission.Value);
        }
        generes.Add(m);
        return m;
    }

    void CreerMorceau(string nom, Mesh mesh, Material mat, Transform parent = null)
    {
        var go = new GameObject(nom) { hideFlags = HideFlags.DontSave };
        go.transform.SetParent(parent != null ? parent : visuel, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
    }

    TextMeshPro CreerTexte(string nom, string contenu, Vector3 pos, Vector2 taille, TMP_FontAsset police, Color couleur, FontStyles style)
    {
        var go = new GameObject(nom) { hideFlags = HideFlags.DontSave };
        go.transform.SetParent(visuel, false);
        var t = go.AddComponent<TextMeshPro>();
        if (police != null) t.font = police;
        t.rectTransform.sizeDelta = taille;
        t.rectTransform.localPosition = pos;
        t.text = contenu;
        t.color = couleur;
        t.fontStyle = style;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        t.enableAutoSizing = true;
        t.fontSizeMin = 0.01f;
        t.fontSizeMax = taille.y * 10f;
        t.margin = Vector4.zero;
        return t;
    }

    void DetruireObjet(Object o)
    {
        if (o == null) return;
        if (Application.isPlaying) { Destroy(o); return; }
#if UNITY_EDITOR
        // En mode edition on differe la destruction (interdite pendant OnEnable/OnValidate)
        if (o is GameObject g) g.name += " (a detruire)";
        UnityEditor.EditorApplication.delayCall += () => { if (o != null) DestroyImmediate(o); };
#else
        DestroyImmediate(o);
#endif
    }

    void LibererRessources()
    {
        foreach (var o in generes)
        {
            if (o == null) continue;
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }
        generes.Clear();
    }

    // ------------------------------------------------------------------ meshes

    Mesh NouveauMesh(string nom, List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t)
    {
        var m = new Mesh { name = nom, hideFlags = HideFlags.DontSave };
        m.SetVertices(v);
        m.SetNormals(n);
        m.SetUVs(0, uv);
        m.SetTriangles(t, 0);
        m.RecalculateBounds();
        m.RecalculateTangents();
        generes.Add(m);
        return m;
    }

    /// <summary>Disque plein face a -Z, UV = cadran complet.</summary>
    Mesh Disque(float r, float z, int seg)
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        v.Add(new Vector3(0, 0, z)); n.Add(Vector3.back); uv.Add(new Vector2(0.5f, 0.5f));
        for (int i = 0; i <= seg; i++)
        {
            float a = i * Mathf.PI * 2f / seg;
            float s = Mathf.Sin(a), c = Mathf.Cos(a);
            v.Add(new Vector3(s * r, c * r, z)); n.Add(Vector3.back); uv.Add(new Vector2(s * 0.5f + 0.5f, c * 0.5f + 0.5f));
        }
        for (int i = 1; i <= seg; i++) { t.Add(0); t.Add(i); t.Add(i + 1); }
        return NouveauMesh("Disque", v, n, uv, t);
    }

    /// <summary>Rectangle plat face a -Z.</summary>
    Mesh Rectangle(float largeur, float hauteur, Vector2 centre, float z)
    {
        float l = largeur * 0.5f, h = hauteur * 0.5f;
        var v = new List<Vector3> {
            new Vector3(centre.x - l, centre.y + h, z), new Vector3(centre.x + l, centre.y + h, z),
            new Vector3(centre.x + l, centre.y - h, z), new Vector3(centre.x - l, centre.y - h, z) };
        var n = new List<Vector3> { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
        var uv = new List<Vector2> { new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), new Vector2(0, 0) };
        var t = new List<int> { 0, 1, 2, 0, 2, 3 };
        return NouveauMesh("Rectangle", v, n, uv, t);
    }

    /// <summary>Aiguille en losange effile, pointe vers +Y, face a -Z.</summary>
    Mesh Aiguille(float longueur, float demiLargeur, float queue)
    {
        var v = new List<Vector3> {
            new Vector3(0, longueur, 0), new Vector3(demiLargeur, 0, 0),
            new Vector3(0, -queue, 0), new Vector3(-demiLargeur, 0, 0),
            // contrepoids
            new Vector3(-demiLargeur * 1.6f, -queue * 0.6f, 0), new Vector3(demiLargeur * 1.6f, -queue * 0.6f, 0) };
        var n = new List<Vector3>(); var uv = new List<Vector2>();
        foreach (var p in v) { n.Add(Vector3.back); uv.Add(new Vector2(p.x, p.y)); }
        // Sens horaire vu de face (-Z) : corps (pointe/droite/queue, pointe/queue/gauche) + ailes du contrepoids
        var t = new List<int> { 0, 1, 2, 0, 2, 3, 1, 5, 2, 3, 2, 4 };
        return NouveauMesh("Aiguille", v, n, uv, t);
    }

    /// <summary>Tube (ou cylindre plein si rInt = 0) d'axe Z, entre zAvant (cote cadran) et zArriere.</summary>
    Mesh Tube(float rInt, float rExt, float zAvant, float zArriere, int seg)
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb)
        {
            // a,b,c,d dans le sens horaire vu depuis la normale
            int i0 = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            n.Add(na); n.Add(nb); n.Add(nb); n.Add(na);
            uv.Add(Vector2.zero); uv.Add(Vector2.right); uv.Add(Vector2.one); uv.Add(Vector2.up);
            t.Add(i0); t.Add(i0 + 1); t.Add(i0 + 2); t.Add(i0); t.Add(i0 + 2); t.Add(i0 + 3);
        }

        for (int i = 0; i < seg; i++)
        {
            float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
            Vector3 d0 = new Vector3(Mathf.Sin(a0), Mathf.Cos(a0), 0f), d1 = new Vector3(Mathf.Sin(a1), Mathf.Cos(a1), 0f);
            Vector3 zf = new Vector3(0, 0, zAvant), zb = new Vector3(0, 0, zArriere);

            // Face avant (normale -Z)
            Quad(d0 * rExt + zf, d1 * rExt + zf, d1 * rInt + zf, d0 * rInt + zf, Vector3.back, Vector3.back);
            // Face arriere (normale +Z)
            Quad(d0 * rInt + zb, d1 * rInt + zb, d1 * rExt + zb, d0 * rExt + zb, Vector3.forward, Vector3.forward);
            // Paroi exterieure
            Quad(d0 * rExt + zb, d1 * rExt + zb, d1 * rExt + zf, d0 * rExt + zf, d0, d1);
            // Paroi interieure
            if (rInt > 0f)
                Quad(d0 * rInt + zf, d1 * rInt + zf, d1 * rInt + zb, d0 * rInt + zb, -d0, -d1);
        }
        return NouveauMesh("Tube", v, n, uv, t);
    }
}
