using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Construit (ou reconstruit) le prefab Environnement_FondMarin : sol, rochers, algues, ruines,
/// epave, rayons et particules autour des salles. Menu : Acheron > Regenerer le fond marin.
/// Tout est fusionne en quelques meshes et 3 materiaux ; l'eclairage est peint dans les sommets.
/// Les particules sont des copies de celles d'Ewen (Salle_Centrale), qui n'est jamais modifiee.
/// Les coordonnees sont celles de Scene.unity : le prefab se place en (0,0,0).
/// </summary>
public static class GenerateurFondMarin
{
    const string Dossier = "Assets/_Acheron/Commun/Environnement_FondMarin";
    const string CheminPrefab = "Assets/_Acheron/Commun/Prefabs/Environnement_FondMarin.prefab";
    const string CheminCentrale = "Assets/_Acheron/Commun/Prefabs/Salles/Salle_Centrale.prefab";
    const string CheminCaustiques = "Assets/_Acheron/Commun/SalleCentrale_Ambiance/Textures/T_Caustiques.png";

    // ---- Reperes de la scene (m) ----
    static readonly Vector2 Centre = new Vector2(5.5f, 16f);
    static readonly Vector2 SallePiano = new Vector2(15f, 16f), SalleCentrale = new Vector2(-4.06f, 16.2f);
    static readonly Vector2 SalleTuto = new Vector2(4.14f, 1.24f), SalleLabo = new Vector2(-23.27f, 16.22f);
    // Aile ouest du tuto (passage + grille d'aeration), hors de l'hexagone.
    static readonly Vector2 PassageTutoA = new Vector2(-8.5f, -3f), PassageTutoB = new Vector2(-8.5f, 10f);
    const float RayonSalle = 10.3f;
    // Fenetre (nord-ouest) et hublot (nord-est) de la salle du piano : position et direction de sortie.
    static readonly Vector2 Fenetre = new Vector2(10.94f, 23.10f), DirFenetre = new Vector2(-0.5f, 0.866f);
    static readonly Vector2 Hublot = new Vector2(19.14f, 23.18f), DirHublot = new Vector2(0.5f, 0.866f);
    // Zones gardees plates et vides pour les futures salles (porte du laboratoire, porte finale).
    static readonly Vector2 LaboA = new Vector2(-12.5f, 16f), LaboB = new Vector2(-34f, 16f);
    static readonly Vector2 FinaleA = new Vector2(-8f, 23.4f), FinaleB = new Vector2(-18.5f, 42.5f);

    const float NiveauSol = -0.44f;

    // ---- Teintes (sRGB) ----
    static readonly Color Sable = new Color(0.21f, 0.35f, 0.35f), SableSombre = new Color(0.12f, 0.23f, 0.25f);
    static readonly Color Roche = new Color(0.12f, 0.20f, 0.22f), Pierre = new Color(0.17f, 0.29f, 0.31f);
    static readonly Color Laiton = new Color(0.36f, 0.31f, 0.17f), Rouille = new Color(0.25f, 0.19f, 0.15f);
    static readonly Color Lueur = new Color(0.80f, 0.58f, 0.30f);

    class Amas
    {
        public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>();
        public readonly List<Vector2> U = new List<Vector2>();
        public readonly List<Color> C = new List<Color>();
        public readonly List<int> T = new List<int>();

        public void Sommet(Vector3 p, Vector3 n, Color lin, Vector2 uv) { V.Add(p); N.Add(n); C.Add(lin); U.Add(uv); }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 versExterieur, Color srgb, bool eclaire = true)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-10f) n = Vector3.Cross(c - a, d - a);
            n.Normalize();
            bool ok = Vector3.Dot(n, versExterieur) >= 0f;
            if (!ok) n = -n;
            int i = V.Count;
            foreach (var p in new[] { a, b, c, d })
                Sommet(p, n, eclaire ? Ombrer(srgb, n, p) : Fixe(srgb), Uv(p, n));
            T.AddRange(ok ? new[] { i, i + 1, i + 2, i, i + 2, i + 3 } : new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
        }
    }

    static Dictionary<string, Amas> amas;
    static System.Random alea;

    static Amas A(string cle) { if (!amas.TryGetValue(cle, out var a)) amas[cle] = a = new Amas(); return a; }
    static float R(float min, float max) => min + (max - min) * (float)alea.NextDouble();

    static Color Fixe(Color srgb) { var c = srgb.linear; c.a = 0f; return c; }

    /// Lumiere venue du haut + assombrissement pres du sol, peints dans le sommet.
    static Color Ombrer(Color srgb, Vector3 n, Vector3 p)
    {
        float l = Mathf.Lerp(0.32f, 1.1f, n.y * 0.5f + 0.5f) * (1f + 0.12f * n.x);
        l *= Mathf.Lerp(0.6f, 1f, Mathf.Clamp01((p.y - NiveauSol) / 1.5f));
        var c = srgb.linear * l; c.a = 0f;
        return c;
    }

    static Vector2 Uv(Vector3 p, Vector3 n)
    {
        float x = Mathf.Abs(n.x), y = Mathf.Abs(n.y), z = Mathf.Abs(n.z);
        Vector2 uv = y >= x && y >= z ? new Vector2(p.x, p.z) : x >= z ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y);
        return uv / 3f;
    }

    // ------------------------------------------------------------------ terrain
    static float DistSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        return Vector2.Distance(p, a + ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude));
    }

    static float DistSalles(Vector2 p) => Mathf.Min(Mathf.Min(
        Mathf.Min(Mathf.Min(Vector2.Distance(p, SallePiano), Vector2.Distance(p, SalleCentrale)),
                  Mathf.Min(Vector2.Distance(p, SalleTuto), Vector2.Distance(p, SalleLabo))) - RayonSalle,
        DistSegment(p, SallePiano, SalleCentrale) - 2f),
        DistSegment(p, PassageTutoA, PassageTutoB) - 4.5f);

    static float DistReserves(Vector2 p) => Mathf.Min(DistSegment(p, LaboA, LaboB), DistSegment(p, FinaleA, FinaleB)) - 8f;

    static float Hauteur(Vector2 p)
    {
        float libre = Mathf.Min(DistSalles(p), DistReserves(p));
        float m = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 16f, libre));
        float petites = Mathf.PerlinNoise(p.x * 0.16f + 40f, p.y * 0.16f + 90f) - 0.35f;
        float grandes = Mathf.PerlinNoise(p.x * 0.045f + 11f, p.y * 0.045f + 7f) - 0.3f;
        return NiveauSol + m * (petites * 0.9f + grandes * 3.2f);
    }

    static void Sol()
    {
        const int anneaux = 34, secteurs = 72; const float rayon = 78f;
        var a = A("Sol");
        for (int i = 0; i <= anneaux; i++)
        {
            float r = rayon * Mathf.Pow(i / (float)anneaux, 1.25f);
            for (int s = 0; s <= secteurs; s++)
            {
                float t = s * Mathf.PI * 2f / secteurs;
                var p = Centre + new Vector2(Mathf.Sin(t), Mathf.Cos(t)) * r;
                const float e = 0.4f;
                float h = Hauteur(p);
                var n = new Vector3(Hauteur(p - Vector2.right * e) - Hauteur(p + Vector2.right * e), 2f * e,
                                    Hauteur(p - Vector2.up * e) - Hauteur(p + Vector2.up * e)).normalized;
                float k = Mathf.Clamp01(Mathf.PerlinNoise(p.x * 0.3f + 5f, p.y * 0.3f + 60f) * 1.3f - 0.15f);
                var c = Color.Lerp(SableSombre, Sable, k).linear * Mathf.Lerp(0.55f, 1.05f, Mathf.Pow(n.y, 6f)); c.a = 0f;
                a.Sommet(new Vector3(p.x, h, p.y), n, c, p / 3f);
            }
        }
        int w = secteurs + 1;
        for (int i = 0; i < anneaux; i++)
            for (int s = 0; s < secteurs; s++)
            {
                int q = i * w + s;
                a.T.AddRange(new[] { q, q + w, q + w + 1 });
                if (i > 0) a.T.AddRange(new[] { q, q + w + 1, q + 1 });
            }
    }

    // ------------------------------------------------------------------ formes simples
    static void Boite(Amas a, Matrix4x4 m, Vector3 centre, Vector3 taille, Color c, bool eclaire = true)
    {
        Vector3 h = taille * 0.5f;
        foreach (var n in new[] { Vector3.up, Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
        {
            Vector3 u = n.y != 0 ? Vector3.right : Vector3.up, v = Vector3.Cross(n, u);
            System.Func<float, float, Vector3> P = (su, sv) => m.MultiplyPoint3x4(centre + Vector3.Scale(n + u * su + v * sv, h));
            a.Quad(P(-1, -1), P(1, -1), P(1, 1), P(-1, 1), m.MultiplyVector(n), c, eclaire);
        }
    }

    static void Cylindre(Amas a, Matrix4x4 m, float r0, float r1, float y0, float y1, int cotes, Color c, bool bouchon = true)
    {
        Vector3 haut = m.MultiplyPoint3x4(new Vector3(0, y1, 0));
        for (int i = 0; i < cotes; i++)
        {
            float t0 = i * Mathf.PI * 2f / cotes, t1 = (i + 1) * Mathf.PI * 2f / cotes;
            Vector3 d0 = new Vector3(Mathf.Cos(t0), 0, Mathf.Sin(t0)), d1 = new Vector3(Mathf.Cos(t1), 0, Mathf.Sin(t1));
            Vector3 p0 = m.MultiplyPoint3x4(d0 * r0 + Vector3.up * y0), p1 = m.MultiplyPoint3x4(d1 * r0 + Vector3.up * y0);
            Vector3 q0 = m.MultiplyPoint3x4(d0 * r1 + Vector3.up * y1), q1 = m.MultiplyPoint3x4(d1 * r1 + Vector3.up * y1);
            a.Quad(p0, p1, q1, q0, m.MultiplyVector(d0 + d1), c);
            if (bouchon) a.Quad(haut, q0, q1, haut, m.MultiplyVector(Vector3.up), c);
        }
    }

    static Matrix4x4 Pose(Vector2 p, float y, Quaternion q, float s = 1f) => Matrix4x4.TRS(new Vector3(p.x, y, p.y), q, Vector3.one * s);

    static string Secteur(Vector2 p)
    {
        Vector2 d = p - Centre;
        return Mathf.Abs(d.x) > Mathf.Abs(d.y) ? (d.x > 0 ? "Est" : "Ouest") : (d.y > 0 ? "Nord" : "Sud");
    }

    // ------------------------------------------------------------------ rochers
    static Vector3[] icoV; static int[] icoT;

    static void Icosphere()
    {
        float t = (1f + Mathf.Sqrt(5f)) / 2f;
        var v = new List<Vector3> { new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0), new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t), new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1) };
        var f = new List<int> { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
        for (int i = 0; i < v.Count; i++) v[i] = v[i].normalized;
        var milieux = new Dictionary<long, int>(); var g = new List<int>();
        System.Func<int, int, int> Mil = (x, y) =>
        {
            long k = ((long)Mathf.Min(x, y) << 32) + Mathf.Max(x, y);
            if (!milieux.TryGetValue(k, out int r)) { r = v.Count; v.Add((v[x] + v[y]).normalized); milieux[k] = r; }
            return r;
        };
        for (int i = 0; i < f.Count; i += 3)
        {
            int x = f[i], y = f[i + 1], z = f[i + 2], xy = Mil(x, y), yz = Mil(y, z), zx = Mil(z, x);
            g.AddRange(new[] { x, xy, zx, y, yz, xy, z, zx, yz, xy, yz, zx });
        }
        icoV = v.ToArray(); icoT = g.ToArray();
    }

    static void Rocher(Amas a, Vector2 p, float taille)
    {
        var q = Quaternion.Euler(R(-15, 15), R(0, 360), R(-15, 15));
        var s = new Vector3(R(0.8f, 1.3f), R(0.55f, 1.0f), R(0.8f, 1.2f)) * taille;
        float graine = R(0, 100);
        var pts = new Vector3[icoV.Length];
        for (int i = 0; i < pts.Length; i++)
        {
            var d = icoV[i];
            float b = Mathf.PerlinNoise(d.x * 1.3f + d.y + graine, d.z * 1.3f - d.y * 0.7f + graine);
            pts[i] = q * Vector3.Scale(d * (0.65f + 0.75f * b), s) + new Vector3(p.x, Hauteur(p) + s.y * 0.25f, p.y);
        }
        // facettes : plus lisible dans la brume que des normales lissees
        var c = Color.Lerp(Roche, Sable, R(0f, 0.35f)); var centre = new Vector3(p.x, Hauteur(p), p.y);
        for (int i = 0; i < icoT.Length; i += 3)
        {
            Vector3 x = pts[icoT[i]], y = pts[icoT[i + 1]], z = pts[icoT[i + 2]];
            if (Mathf.Max(x.y, Mathf.Max(y.y, z.y)) < centre.y - 0.4f) continue; // enterre
            Vector3 n = Vector3.Cross(y - x, z - x).normalized; bool ok = Vector3.Dot(n, (x + y + z) / 3f - centre) >= 0;
            if (!ok) n = -n;
            int k = a.V.Count;
            foreach (var w in new[] { x, y, z }) a.Sommet(w, n, Ombrer(c, n, w), Uv(w, n));
            a.T.AddRange(ok ? new[] { k, k + 1, k + 2 } : new[] { k, k + 2, k + 1 });
        }
    }

    static Vector2 Devant(Vector2 origine, Vector2 dir, float loin, float droite) =>
        origine + dir * loin + new Vector2(dir.y, -dir.x) * droite;

    static void Rochers()
    {
        // premier plan, devant la fenetre et le hublot
        foreach (var r in new[] { new Vector3(4.2f, 2.6f, 0.75f), new Vector3(5.2f, 3.6f, 1.2f), new Vector3(6.5f, -1.8f, 0.6f), new Vector3(9f, 5.5f, 1.8f), new Vector3(11.5f, -2.5f, 1.1f), new Vector3(13f, 8f, 2.6f), new Vector3(8f, 0.8f, 0.35f), new Vector3(24f, 11f, 4.2f), new Vector3(25f, -4f, 2.6f) })
        { var p = Devant(Fenetre, DirFenetre, r.x, r.y); Rocher(A("Rochers_" + Secteur(p)), p, r.z); }
        foreach (var r in new[] { new Vector3(4.5f, -1.4f, 0.8f), new Vector3(6.5f, 2.2f, 1.3f), new Vector3(10f, -3.5f, 2f), new Vector3(15f, 3f, 2.8f), new Vector3(21f, -2f, 3.8f) })
        { var p = Devant(Hublot, DirHublot, r.x, r.y); Rocher(A("Rochers_" + Secteur(p)), p, r.z); }
        for (int i = 0, essais = 0; i < 34 && essais < 600; essais++)
        {
            float t = R(0, Mathf.PI * 2f), r = R(17f, 46f), taille = R(0.5f, 3.2f);
            var p = Centre + new Vector2(Mathf.Sin(t), Mathf.Cos(t)) * r;
            if (DistSalles(p) < taille + 2f || DistReserves(p) < taille) continue;
            if (Vector2.Angle(p - Fenetre, DirFenetre) < 24f && Vector2.Distance(p, Fenetre) < 24f) continue; // vue degagee
            Rocher(A("Rochers_" + Secteur(p)), p, taille); i++;
        }
    }

    // ------------------------------------------------------------------ algues et eponges
    static void Algue(Amas a, Vector2 p, float hauteur, Color c)
    {
        const int seg = 6;
        float sol = Hauteur(p) - 0.05f, angle = R(0, Mathf.PI * 2f), largeur = R(0.06f, 0.13f), courbe = R(0.1f, 0.35f) * hauteur, phase = R(0, 6f);
        Vector3 cote = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)), penche = Quaternion.Euler(0, R(0, 360), 0) * Vector3.forward;
        int k = a.V.Count;
        for (int i = 0; i <= seg; i++)
        {
            float t = i / (float)seg;
            Vector3 m = new Vector3(p.x, sol + hauteur * t, p.y) + penche * (courbe * t * t) + cote * (Mathf.Sin(t * 7f + phase) * 0.07f);
            float l = largeur * Mathf.Sin(Mathf.Lerp(0.5f, Mathf.PI, t));
            var lin = c.linear * Mathf.Lerp(0.35f, 1.5f, t); lin.a = Mathf.Pow(t, 1.4f) * Mathf.Clamp01(hauteur / 3f);
            a.Sommet(m - cote * l, Vector3.up * 0.3f + penche, lin, new Vector2(0f, t * hauteur * 0.5f));
            a.Sommet(m + cote * l, Vector3.up * 0.3f + penche, lin, new Vector2(0.15f, t * hauteur * 0.5f));
            if (i < seg) a.T.AddRange(new[] { k + i * 2, k + i * 2 + 2, k + i * 2 + 1, k + i * 2 + 1, k + i * 2 + 2, k + i * 2 + 3 });
        }
    }

    static void Bosquet(string cle, Vector2 p, int nb, float hMax, float etendue)
    {
        for (int i = 0; i < nb; i++)
        {
            var q = p + new Vector2(R(-1, 1), R(-1, 1)) * etendue;
            if (DistSalles(q) < 0.8f) continue;
            Algue(A(cle), q, hMax * R(0.45f, 1f), Color.Lerp(new Color(0.12f, 0.27f, 0.17f), new Color(0.24f, 0.30f, 0.13f), R(0, 1)));
        }
    }

    static void Eponges(Vector2 p, Color c)
    {
        for (int i = 0; i < 6; i++)
        {
            var q = p + new Vector2(R(-0.3f, 0.3f), R(-0.3f, 0.3f)); float h = R(0.25f, 0.75f), r = R(0.05f, 0.1f);
            Cylindre(A("Rochers_" + Secteur(p)), Pose(q, Hauteur(q) - 0.05f, Quaternion.Euler(R(-14, 14), 0, R(-14, 14))), r * 0.7f, r * 1.2f, 0, h, 6, c);
        }
    }

    static void Algues()
    {
        foreach (var b in new[] { new Vector4(3.2f, -2.7f, 9, 3.2f), new Vector4(3.6f, 2.5f, 10, 3.6f), new Vector4(5.5f, 4.2f, 9, 4.2f), new Vector4(7f, -3.2f, 9, 3.4f), new Vector4(9f, 2.6f, 7, 2.2f), new Vector4(11f, 6.5f, 10, 4.8f), new Vector4(14f, -2f, 8, 3f), new Vector4(17f, 9f, 9, 5f) })
            Bosquet("Algues_Fenetre", Devant(Fenetre, DirFenetre, b.x, b.y), (int)b.z, b.w, 0.8f);
        foreach (var b in new[] { new Vector4(3f, 0.9f, 7, 2.4f), new Vector4(4.2f, -1.8f, 8, 3.4f), new Vector4(7f, 1.2f, 8, 3f), new Vector4(10f, -1.5f, 8, 4f) })
            Bosquet("Algues_Hublot", Devant(Hublot, DirHublot, b.x, b.y), (int)b.z, b.w, 0.7f);
        var rose = new Color(0.36f, 0.19f, 0.22f); var ambre = new Color(0.36f, 0.27f, 0.16f);
        Eponges(Devant(Fenetre, DirFenetre, 4.6f, 1.5f), rose); Eponges(Devant(Fenetre, DirFenetre, 5.8f, -1.1f), ambre);
        Eponges(Devant(Fenetre, DirFenetre, 7.2f, 2.2f), rose); Eponges(Devant(Hublot, DirHublot, 4f, 0.4f), ambre);
    }

    // ------------------------------------------------------------------ cite engloutie (art deco)
    static void Tour(float azimut, float rayon, float hauteur, float largeur, float penche)
    {
        float t = azimut * Mathf.Deg2Rad; var p = Centre + new Vector2(Mathf.Sin(t), Mathf.Cos(t)) * rayon;
        var a = A("Cite_" + Secteur(p));
        var m = Pose(p, Hauteur(p) - 1f, Quaternion.Euler(0, azimut + R(-18, 18), 0) * Quaternion.Euler(penche, 0, penche * 0.6f));
        float y = 0f, l = largeur; int etages = hauteur > 15f ? 4 : 3;
        for (int e = 0; e < etages; e++)
        {
            float h = (hauteur + 1f) * (e == 0 ? 0.44f : e == 1 ? 0.28f : e == 2 ? 0.17f : 0.11f);
            Boite(a, m, new Vector3(0, y + h / 2, 0), new Vector3(l, h, l), Pierre);
            Boite(a, m, new Vector3(0, y + h - 0.12f, 0), new Vector3(l + 0.3f, 0.24f, l + 0.3f), Laiton);
            if (e < 3) // nervures verticales qui depassent de chaque gradin
                foreach (float x in new[] { -0.3f, 0f, 0.3f })
                {
                    float hn = h + (x == 0f ? 0.9f : 0.4f);
                    Boite(a, m, new Vector3(x * l, y + hn / 2, -l / 2), new Vector3(l * 0.09f, hn, 0.5f), Pierre * 1.25f);
                    Boite(a, m, new Vector3(x * l, y + hn / 2, l / 2), new Vector3(l * 0.09f, hn, 0.5f), Pierre * 1.25f);
                }
            // quelques fenetres encore allumees, tournees vers les salles
            for (int i = 0; i < 4 - e; i++)
            {
                if (R(0, 1) > 0.5f) continue;
                float fx = (R(0, 1) < 0.5f ? -0.15f : 0.15f) * l, fy = y + h * R(0.3f, 0.85f);
                System.Func<float, float, Vector3> P = (u, v) => m.MultiplyPoint3x4(new Vector3(fx + u * 0.17f, fy + v * 0.38f, -l / 2 - 0.04f));
                a.Quad(P(-1, -1), P(1, -1), P(1, 1), P(-1, 1), m.MultiplyVector(Vector3.back), Lueur, false);
            }
            y += h; l *= 0.7f;
        }
        Cylindre(a, m, 0.22f, 0.03f, y, y + hauteur * 0.13f, 6, Laiton, false);
    }

    static void Colonne(Amas a, Matrix4x4 m, float h, bool entiere)
    {
        Boite(a, m, new Vector3(0, 0.2f, 0), new Vector3(1.3f, 0.7f, 1.3f), Pierre);
        Cylindre(a, m, 0.44f, 0.38f, 0.5f, h, 10, Pierre * 1.1f);
        if (!entiere) return;
        Boite(a, m, new Vector3(0, h + 0.12f, 0), new Vector3(1.0f, 0.24f, 1.0f), Laiton);
        Boite(a, m, new Vector3(0, h + 0.36f, 0), new Vector3(1.3f, 0.26f, 1.3f), Pierre);
    }

    static void Cite()
    {
        foreach (var t in new[] {
            new[] { -44f, 41f, 17f, 6f, 0f }, new[] { -31f, 46f, 19f, 6.5f, 0f }, new[] { -20f, 37f, 13f, 5f, 4f }, new[] { -8f, 45f, 18f, 6.5f, 0f },
            new[] { 5f, 37f, 10f, 5.5f, -5f }, new[] { 18f, 43f, 17f, 6f, 0f }, new[] { 31f, 36f, 14f, 5f, 3f }, new[] { 43f, 45f, 19f, 7f, 0f },
            new[] { 66f, 43f, 13f, 5.5f, 0f }, new[] { 98f, 42f, 16f, 6f, 0f }, new[] { 140f, 40f, 14f, 5.5f, -4f }, new[] { 172f, 43f, 18f, 6.5f, 0f },
            new[] { 203f, 39f, 15f, 5.5f, 0f }, new[] { 232f, 44f, 17f, 6f, 3f }, new[] { 304f, 47f, 18f, 6f, 0f } })
            Tour(t[0], t[1], t[2], t[3], t[4]);

        // colonnade effondree : a gauche de la fenetre, elle habille le mur exterieur de la salle centrale
        var a = A("Vestiges"); var q = Quaternion.LookRotation(new Vector3(DirFenetre.x, 0, DirFenetre.y));
        var c1 = Devant(Fenetre, DirFenetre, 7.5f, -4.9f); var c2 = Devant(Fenetre, DirFenetre, 10.8f, -5.6f);
        var c3 = Devant(Fenetre, DirFenetre, 14.1f, -6.3f); var c4 = Devant(Fenetre, DirFenetre, 17.4f, -7f);
        Colonne(a, Pose(c1, NiveauSol, q), 5f, true); Colonne(a, Pose(c2, NiveauSol, q), 5f, true);
        Colonne(a, Pose(c3, NiveauSol, q), 2.6f, false); Colonne(a, Pose(c4, NiveauSol, q), 5f, true);
        Vector3 u = new Vector3(c1.x, NiveauSol + 5.75f, c1.y), v = new Vector3(c2.x, NiveauSol + 5.75f, c2.y);
        Boite(a, Matrix4x4.TRS((u + v) / 2, Quaternion.LookRotation(v - u), Vector3.one), Vector3.zero, new Vector3(0.9f, 0.5f, 4.6f), Pierre);
        Boite(a, Matrix4x4.TRS((u + v) / 2, Quaternion.LookRotation(v - u), Vector3.one), new Vector3(0, 0.32f, 0), new Vector3(1.1f, 0.14f, 4.8f), Laiton);
        var chute = Devant(Fenetre, DirFenetre, 12.5f, -2.8f);
        Cylindre(a, Pose(chute, Hauteur(chute) + 0.25f, Quaternion.Euler(0, 35f, 0) * Quaternion.Euler(86f, 0, 0)), 0.4f, 0.38f, -1.6f, 1.6f, 10, Pierre * 1.1f);
    }

    // ------------------------------------------------------------------ epave
    static void Coque(Amas a, Matrix4x4 m, float s0, float s1, float longueur)
    {
        const int n = 9, k = 8;
        System.Func<float, float, Vector3> P = (s, t) =>
        {
            float forme = Mathf.Pow(Mathf.Max(0.0001f, 1f - Mathf.Pow(Mathf.Abs(s), 2.6f)), 0.6f), ang = Mathf.PI * t;
            float x = -Mathf.Cos(ang) * 2.1f * forme, y = -Mathf.Pow(Mathf.Max(0f, Mathf.Sin(ang)), 0.7f) * 2.4f * Mathf.Lerp(0.5f, 1f, forme);
            return new Vector3(x, y + 0.7f * s * s, s * longueur / 2);
        };
        for (int i = 0; i < n; i++)
        {
            float u = Mathf.Lerp(s0, s1, i / (float)n), v = Mathf.Lerp(s0, s1, (i + 1) / (float)n);
            for (int j = 0; j < k; j++)
            {
                Vector3 p0 = P(u, j / (float)k), p1 = P(u, (j + 1) / (float)k), q0 = P(v, j / (float)k), q1 = P(v, (j + 1) / (float)k);
                Vector3 ext = (p0 + p1 + q0 + q1) / 4f; ext = new Vector3(ext.x, ext.y + 0.6f, 0);
                a.Quad(m.MultiplyPoint3x4(p0), m.MultiplyPoint3x4(p1), m.MultiplyPoint3x4(q1), m.MultiplyPoint3x4(q0), m.MultiplyVector(ext), j == 0 || j == k - 1 ? Rouille * 1.2f : Rouille);
            }
            a.Quad(m.MultiplyPoint3x4(P(u, 0)), m.MultiplyPoint3x4(P(u, 1)), m.MultiplyPoint3x4(P(v, 1)), m.MultiplyPoint3x4(P(v, 0)), m.MultiplyVector(Vector3.up), Pierre * 0.8f);
        }
        foreach (float s in new[] { s0, s1 }) // cloisons des bouts
            for (int j = 0; j < k; j++)
                a.Quad(m.MultiplyPoint3x4(P(s, 0.5f) * 0.5f + P(s, 0f) * 0.5f), m.MultiplyPoint3x4(P(s, j / (float)k)), m.MultiplyPoint3x4(P(s, (j + 1) / (float)k)), m.MultiplyPoint3x4(P(s, 0.5f) * 0.5f + P(s, 1f) * 0.5f), m.MultiplyVector(s == s0 ? Vector3.back : Vector3.forward), Roche * 0.5f);
    }

    static void Epave()
    {
        var a = A("Vestiges"); const float L = 17f;
        var p = Devant(Fenetre, DirFenetre, 19f, 2.5f); float cap = Mathf.Atan2(DirFenetre.y, -DirFenetre.x) * Mathf.Rad2Deg - 18f;
        var m = Pose(p, Hauteur(p) + 1.5f, Quaternion.Euler(0, cap, 0) * Quaternion.Euler(-5f, 0, 14f));
        Coque(a, m, -0.98f, 0.12f, L);
        Boite(a, m, new Vector3(0, 0.7f, -1.2f), new Vector3(2.6f, 1.4f, 5f), Pierre * 0.9f);
        Boite(a, m, new Vector3(0, 1.9f, -1.8f), new Vector3(2f, 1f, 2.6f), Pierre * 0.9f);
        Boite(a, m, new Vector3(0, 1.44f, -1.2f), new Vector3(2.9f, 0.1f, 5.3f), Laiton);
        Cylindre(a, m * Matrix4x4.Rotate(Quaternion.Euler(-8f, 0, 0)), 0.5f, 0.44f, 2.2f, 4.2f, 10, Rouille);
        Cylindre(a, m, 0.07f, 0.03f, 0f, 5.2f, 5, Laiton, false);
        var b = Devant(Fenetre, DirFenetre, 20.5f, 10.5f);
        Coque(a, Pose(b, Hauteur(b) + 1.1f, Quaternion.Euler(0, cap + 24f, 0) * Quaternion.Euler(9f, 0, -22f)) * Matrix4x4.Translate(new Vector3(0, 0, -0.55f * L / 2)), 0.2f, 0.98f, L);
    }

    // ------------------------------------------------------------------ rayons
    static void Rayon(Vector2 p, float bas, float haut)
    {
        var a = A("Rayons"); float phase = R(0, 1), sol = Hauteur(p), h = 21f;
        var penche = new Vector3(3.2f, 0, -2.2f);
        foreach (float ang in new[] { 25f, 115f })
        {
            Vector3 cote = Quaternion.Euler(0, ang + R(-15, 15), 0) * Vector3.right; int k = a.V.Count;
            float[] t = { 0f, 0.25f, 0.7f, 1f }, al = { 0f, 0.85f, 0.9f, 0f };
            for (int i = 0; i < 4; i++)
                for (int j = -1; j <= 1; j++)
                    a.Sommet(new Vector3(p.x, sol + h * t[i], p.y) + penche * t[i] + cote * (j * Mathf.Lerp(bas, haut, t[i]) / 2f),
                        Vector3.up, new Color(phase, 0, 0, j == 0 ? al[i] : 0f), Vector2.zero);
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 2; j++)
                { int q = k + i * 3 + j; a.T.AddRange(new[] { q, q + 3, q + 1, q + 1, q + 3, q + 4 }); }
        }
    }

    static void Rayons()
    {
        foreach (var r in new[] { new Vector2(8.5f, -2.2f), new Vector2(12f, 3f), new Vector2(17f, -3.5f), new Vector2(22f, 5f) }) Rayon(Devant(Fenetre, DirFenetre, r.x, r.y), 3.4f, 1.3f);
        foreach (var r in new[] { new Vector2(8f, 0.6f), new Vector2(15f, -2.5f) }) Rayon(Devant(Hublot, DirHublot, r.x, r.y), 3f, 1.2f);
    }

    // ------------------------------------------------------------------ assemblage
    [MenuItem("Acheron/Regenerer le fond marin")]
    public static void Generer()
    {
        amas = new Dictionary<string, Amas>(); alea = new System.Random(1937); Icosphere();
        Sol(); Rochers(); Algues(); Cite(); Epave(); Rayons();

        foreach (var d in new[] { "Materiaux", "Meshes", "Textures" })
            if (!AssetDatabase.IsValidFolder(Dossier + "/" + d)) AssetDatabase.CreateFolder(Dossier, d);
        var grain = Grain();
        var decor = Materiau("M_FM_Decor", "Acheron/Fond Marin Decor", grain);
        var algues = Materiau("M_FM_Algues", "Acheron/Fond Marin Decor", grain);
        if (algues.GetFloat("_Cull") != 0f) { algues.SetFloat("_Cull", 0f); EditorUtility.SetDirty(algues); }
        var rayons = Materiau("M_FM_Rayons", "Acheron/Fond Marin Rayons", null);

        var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
        try
        {
            var racine = new GameObject("Environnement_FondMarin");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(racine, scene);
            int tris = 0;
            foreach (var kv in amas)
            {
                var go = new GameObject("FM_" + kv.Key); go.transform.SetParent(racine.transform, false);
                var mesh = EnregistrerMesh(kv.Key, kv.Value); tris += kv.Value.T.Count / 3;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = kv.Key == "Rayons" ? rayons : kv.Key.StartsWith("Algues") ? algues : decor;
                mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
                mr.lightProbeUsage = LightProbeUsage.Off; mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            }
            Particules(racine.transform);
            PrefabUtility.SaveAsPrefabAsset(racine, CheminPrefab);
            Debug.Log("Fond marin : " + amas.Count + " meshes, " + tris + " triangles.");
        }
        finally { UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene); }
        AssetDatabase.SaveAssets();
        amas = null;
    }

    static void Particules(Transform racine)
    {
        var ext = AssetDatabase.LoadAssetAtPath<GameObject>(CheminCentrale).transform.Find("Decor_SalleCentrale/Exterieur");
        var capFenetre = Quaternion.LookRotation(new Vector3(DirFenetre.x, 0, DirFenetre.y));
        var capHublot = Quaternion.LookRotation(new Vector3(DirHublot.x, 0, DirHublot.y));
        // (les boites et les cercles restent dehors : aucun ne touche les salles)
        Copier(ext, "Banc_Poissons", "FM_Poissons_Fenetre", racine, Devant(Fenetre, DirFenetre, 11.5f, 2f), 2.9f, capFenetre, 24, 0.40f, Vector3.zero, 6.5f);
        Copier(ext, "Banc_Poissons", "FM_Poissons_Hublot", racine, Devant(Hublot, DirHublot, 8f, 0f), 2.3f, capHublot, 14, 0.24f, Vector3.zero, 4.5f);
        Copier(ext, "Plancton_Bioluminescent", "FM_Plancton", racine, Devant(Fenetre, DirFenetre, 9.5f, 1f), 3f, capFenetre, 30, 3.5f, new Vector3(13f, 5f, 14f), 0f);
        Copier(ext, "Neige_Marine", "FM_Neige_Fenetre", racine, Devant(Fenetre, DirFenetre, 7.5f, 0.5f), 4.2f, capFenetre, 90, 8f, new Vector3(11f, 4f, 11f), 0f);
        Copier(ext, "Neige_Marine", "FM_Neige_Hublot", racine, Devant(Hublot, DirHublot, 5f, 0f), 3.6f, capHublot, 30, 3f, new Vector3(5f, 3f, 7f), 0f);
    }

    static void Copier(Transform source, string nom, string nouveau, Transform parent, Vector2 p, float y, Quaternion q, int max, float debit, Vector3 boite, float rayon)
    {
        var s = source.Find(nom);
        if (s == null) { Debug.LogWarning("Fond marin : particules introuvables : " + nom); return; }
        var go = Object.Instantiate(s.gameObject, parent); go.name = nouveau;
        go.transform.SetPositionAndRotation(new Vector3(p.x, y, p.y), q);
        var ps = go.GetComponent<ParticleSystem>();
        var main = ps.main; main.maxParticles = max;
        var em = ps.emission; em.rateOverTime = debit;
        var sh = ps.shape; if (rayon > 0f) sh.radius = rayon; else sh.scale = boite;
    }

    static Mesh EnregistrerMesh(string cle, Amas a)
    {
        string chemin = Dossier + "/Meshes/Mesh_FM_" + cle + ".asset";
        var m = AssetDatabase.LoadAssetAtPath<Mesh>(chemin); bool nouveau = m == null;
        if (nouveau) m = new Mesh { name = "Mesh_FM_" + cle }; else m.Clear();
        if (a.V.Count > 65000) m.indexFormat = IndexFormat.UInt32;
        m.SetVertices(a.V); m.SetNormals(a.N); m.SetColors(a.C); m.SetUVs(0, a.U); m.SetTriangles(a.T, 0); m.RecalculateBounds();
        if (nouveau) AssetDatabase.CreateAsset(m, chemin); else EditorUtility.SetDirty(m);
        return m;
    }

    /// Les materiaux existants ne sont pas reecrits : les reglages faits a la main sont conserves.
    static Material Materiau(string nom, string shader, Texture2D grain)
    {
        string chemin = Dossier + "/Materiaux/" + nom + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        if (m != null) return m;
        m = new Material(Shader.Find(shader)) { name = nom };
        if (grain != null)
        {
            m.SetTexture("_BaseMap", grain);
            m.SetTexture("_CausticMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CheminCaustiques));
        }
        AssetDatabase.CreateAsset(m, chemin);
        return m;
    }

    static Texture2D Grain()
    {
        string chemin = Dossier + "/Textures/T_FM_Grain.png";
        var t = AssetDatabase.LoadAssetAtPath<Texture2D>(chemin);
        if (t != null) return t;
        const int n = 256; var tex = new Texture2D(n, n, TextureFormat.RGB24, false);
        System.Func<float, float, float, float> Bruit = (u, v, f) => // raccord parfait par fondu des bords
        {
            System.Func<float, float, float> P = (x, y) => Mathf.PerlinNoise(x * f + 31f, y * f + 17f);
            return Mathf.Lerp(Mathf.Lerp(P(u, v), P(u - 1, v), u), Mathf.Lerp(P(u, v - 1), P(u - 1, v - 1), u), v);
        };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = x / (float)n, v = y / (float)n;
                float g = 0.5f + (Bruit(u, v, 6f) - 0.5f) * 0.35f + (Bruit(u, v, 22f) - 0.5f) * 0.3f + (Bruit(u, v, 70f) - 0.5f) * 0.25f;
                tex.SetPixel(x, y, new Color(g, g, g));
            }
        File.WriteAllBytes(chemin, tex.EncodeToPNG()); Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(chemin);
        var imp = (TextureImporter)AssetImporter.GetAtPath(chemin);
        imp.sRGBTexture = false; imp.wrapMode = TextureWrapMode.Repeat; imp.mipmapEnabled = true; imp.maxTextureSize = 256; imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(chemin);
    }
}
