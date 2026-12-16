using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Acheron.SalleFinale.Editeur
{
    /// <summary>
    /// Prépare le modèle "Elevator" (sam_designs, CC-BY 4.0) pour la salle finale :
    ///   - découpe le maillage : la cabine d'un côté, les deux battants de porte de l'autre
    ///     (pour pouvoir les faire coulisser) ;
    ///   - met tout en mètres, à l'échelle 0,014, origine au milieu du seuil de la porte, au sol ;
    ///   - crée des copies URP/Lit des matériaux glTF (+ une copie transparente "_Fondu" de chacune,
    ///     pour le fondu de fin).
    /// Résultat dans SalleFinale/Meshes et SalleFinale/Materiaux. Le modèle d'origine n'est pas touché.
    /// Menu : Acheron > Salle finale > 1. Préparer le modèle de l'ascenseur
    /// </summary>
    public static class PreparerModeleAscenseur
    {
        public const string Dossier = "Assets/_Acheron/Salles/Adam/SalleFinale";
        public const string CheminModele = "Assets/_Acheron/Commun/Prefabs/elevator/scene.gltf";
        public const float Echelle = 0.014f;

        public const string MeshCabine = Dossier + "/Meshes/Ascenseur_Cabine.asset";
        public const string MeshBattantGauche = Dossier + "/Meshes/Ascenseur_BattantGauche.asset";
        public const string MeshBattantDroit = Dossier + "/Meshes/Ascenseur_BattantDroit.asset";

        // Nom du matériau glTF -> nom du matériau URP créé
        private static readonly string[,] Correspondances =
        {
            { "Material_38", "M_Ascenseur_Metal" },
            { "Material_2", "M_Ascenseur_Rampes" },
            { "Material_3", "M_Ascenseur_Panneau" },
            { "Material_259_Main_Body", "M_Ascenseur_Plinthe" },
            { "Material_172", "M_Ascenseur_Boutons" },
        };

        /// <summary>Course d'un battant (m), mesurée sur le modèle (position ouverte - position fermée).</summary>
        public static float Course { get; private set; }

        /// <summary>Position locale (x) du centre de chaque battant fermé.</summary>
        public static float CentreBattantFerme { get; private set; }

        [MenuItem("Acheron/Salle finale/1. Préparer le modèle de l'ascenseur")]
        public static void Preparer()
        {
            CreerDossier(Dossier, "Meshes");
            CreerDossier(Dossier, "Materiaux");

            var modele = AssetDatabase.LoadAssetAtPath<GameObject>(CheminModele);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(modele);
            try
            {
                instance.transform.position = Vector3.zero;
                instance.transform.localScale = Vector3.one * Echelle;
                Decouper(instance);
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Salle finale] Modèle de l'ascenseur préparé (course des battants : " + Course.ToString("F3") + " m).");
        }

        // ------------------------------------------------------------------

        private class Morceau
        {
            public Material materiau;
            public List<Vector3> positions = new List<Vector3>();
            public List<Vector3> normales = new List<Vector3>();
            public List<Vector2> uvs = new List<Vector2>();
            public List<int> triangles = new List<int>();
            public Bounds limites;
        }

        private static void Decouper(GameObject instance)
        {
            // 1. Chaque maillage est séparé en morceaux connexes, en coordonnées monde (m)
            var morceaux = new List<Morceau>();
            foreach (MeshFilter mf in instance.GetComponentsInChildren<MeshFilter>())
            {
                Material mat = mf.GetComponent<Renderer>().sharedMaterial;
                foreach (Morceau m in MorceauxConnexes(mf.sharedMesh, mf.transform.localToWorldMatrix)) { m.materiau = mat; morceaux.Add(m); }
            }

            // 2. Les battants : grands panneaux fins (2,1 m de haut, moins de 15 cm d'épaisseur)
            Morceau corps = null;
            var battants = new List<Morceau>();
            foreach (Morceau m in morceaux)
            {
                if (corps == null || m.triangles.Count > corps.triangles.Count) corps = m;
                if (m.limites.size.y > 1.8f && m.limites.size.z < 0.15f && m.limites.size.x < 1f) battants.Add(m);
            }
            if (battants.Count != 2)
            {
                Debug.LogError("[Salle finale] Découpe : 2 battants attendus, " + battants.Count + " trouvés.");
                return;
            }
            battants.Sort((a, b) => a.limites.center.x.CompareTo(b.limites.center.x));

            // 3. Nouvelle origine : milieu de la porte, au sol, sur la face avant de la cabine
            float milieuPorte = (battants[0].limites.center.x + battants[1].limites.center.x) * 0.5f;
            Vector3 decalage = new Vector3(-milieuPorte, -corps.limites.min.y, -corps.limites.min.z);
            float largeurBattant = battants[1].limites.size.x;
            CentreBattantFerme = largeurBattant * 0.5f;
            Course = (battants[1].limites.center.x - milieuPorte) - CentreBattantFerme;

            // 4. Cabine : tout sauf les battants, un sous-maillage par matériau
            var parMateriau = new List<Morceau>();
            foreach (Morceau m in morceaux)
            {
                if (battants.Contains(m)) continue;
                Morceau groupe = parMateriau.Find(g => g.materiau == m.materiau);
                if (groupe == null) { groupe = new Morceau { materiau = m.materiau }; parMateriau.Add(groupe); }
                Ajouter(groupe, m, decalage);
            }
            // Sous-maillages toujours dans l'ordre du tableau Correspondances
            parMateriau.Sort((a, b) => IndexMateriau(a.materiau.name).CompareTo(IndexMateriau(b.materiau.name)));
            Enregistrer(CreerMesh("Ascenseur_Cabine", parMateriau), MeshCabine);

            // 5. Battants : pivot au centre du battant fermé
            for (int i = 0; i < 2; i++)
            {
                float signe = i == 0 ? -1f : 1f;
                float xOuvert = battants[i].limites.center.x - milieuPorte;
                var b = new Morceau { materiau = battants[i].materiau };
                Ajouter(b, battants[i], decalage - new Vector3(xOuvert, 0f, 0f));
                Enregistrer(CreerMesh(i == 0 ? "Ascenseur_BattantGauche" : "Ascenseur_BattantDroit", new List<Morceau> { b }),
                    i == 0 ? MeshBattantGauche : MeshBattantDroit);
            }

            // 6. Matériaux URP
            for (int i = 0; i < Correspondances.GetLength(0); i++)
            {
                Material source = null;
                foreach (Morceau m in morceaux) if (m.materiau.name == Correspondances[i, 0]) source = m.materiau;
                if (source != null) CreerMateriaux(source, Correspondances[i, 1]);
            }
        }

        private static List<Morceau> MorceauxConnexes(Mesh mesh, Matrix4x4 matrice)
        {
            Vector3[] v = mesh.vertices;
            Vector3[] n = mesh.normals;
            Vector2[] uv = mesh.uv;
            int[] t = mesh.triangles;

            // Union-find : sommets reliés par un triangle, ou au même endroit
            var parent = new int[v.Length];
            for (int i = 0; i < v.Length; i++) parent[i] = i;
            int Racine(int a) { while (parent[a] != a) { parent[a] = parent[parent[a]]; a = parent[a]; } return a; }
            void Unir(int a, int b) { parent[Racine(a)] = Racine(b); }

            var memePosition = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 w = matrice.MultiplyPoint3x4(v[i]);
                var cle = new Vector3Int(Mathf.RoundToInt(w.x * 1000f), Mathf.RoundToInt(w.y * 1000f), Mathf.RoundToInt(w.z * 1000f));
                if (memePosition.TryGetValue(cle, out int j)) Unir(i, j); else memePosition[cle] = i;
            }
            for (int i = 0; i < t.Length; i += 3) { Unir(t[i], t[i + 1]); Unir(t[i], t[i + 2]); }

            var parRacine = new Dictionary<int, Morceau>();
            var index = new Dictionary<int, Dictionary<int, int>>();
            for (int i = 0; i < t.Length; i += 3)
            {
                int r = Racine(t[i]);
                if (!parRacine.TryGetValue(r, out Morceau m))
                {
                    m = new Morceau();
                    parRacine[r] = m;
                    index[r] = new Dictionary<int, int>();
                    m.limites = new Bounds(matrice.MultiplyPoint3x4(v[t[i]]), Vector3.zero);
                }
                for (int k = 0; k < 3; k++)
                {
                    int s = t[i + k];
                    if (!index[r].TryGetValue(s, out int nouveau))
                    {
                        nouveau = m.positions.Count;
                        index[r][s] = nouveau;
                        Vector3 w = matrice.MultiplyPoint3x4(v[s]);
                        m.positions.Add(w);
                        m.normales.Add(n.Length > 0 ? matrice.MultiplyVector(n[s]).normalized : Vector3.up);
                        m.uvs.Add(uv.Length > 0 ? uv[s] : Vector2.zero);
                        m.limites.Encapsulate(w);
                    }
                    m.triangles.Add(nouveau);
                }
            }
            return new List<Morceau>(parRacine.Values);
        }

        private static void Ajouter(Morceau groupe, Morceau m, Vector3 decalage)
        {
            int depart = groupe.positions.Count;
            foreach (Vector3 p in m.positions) groupe.positions.Add(p + decalage);
            groupe.normales.AddRange(m.normales);
            groupe.uvs.AddRange(m.uvs);
            foreach (int i in m.triangles) groupe.triangles.Add(depart + i);
        }

        private static Mesh CreerMesh(string nom, List<Morceau> sousMaillages)
        {
            var mesh = new Mesh { name = nom };
            var positions = new List<Vector3>();
            var normales = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<List<int>>();
            foreach (Morceau m in sousMaillages)
            {
                int depart = positions.Count;
                positions.AddRange(m.positions);
                normales.AddRange(m.normales);
                uvs.AddRange(m.uvs);
                var tris = new List<int>();
                foreach (int i in m.triangles) tris.Add(depart + i);
                triangles.Add(tris);
            }
            mesh.SetVertices(positions);
            mesh.SetNormals(normales);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = triangles.Count;
            for (int i = 0; i < triangles.Count; i++) mesh.SetTriangles(triangles[i], i);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        private static void Enregistrer(Mesh mesh, string chemin)
        {
            var existant = AssetDatabase.LoadAssetAtPath<Mesh>(chemin);
            if (existant != null)
            {
                existant.Clear();
                EditorUtility.CopySerialized(mesh, existant);
                EditorUtility.SetDirty(existant);
            }
            else
            {
                AssetDatabase.CreateAsset(mesh, chemin);
            }
        }

        private static int IndexMateriau(string nomGltf)
        {
            for (int i = 0; i < Correspondances.GetLength(0); i++)
                if (Correspondances[i, 0] == nomGltf) return i;
            return 99;
        }

        /// <summary>Un matériau URP de l'ascenseur ("M_Ascenseur_Metal"...), opaque ou transparent.</summary>
        public static Material Materiau(string nom, bool fondu = false)
        {
            return AssetDatabase.LoadAssetAtPath<Material>(Dossier + "/Materiaux/" + nom + (fondu ? "_Fondu" : "") + ".mat");
        }

        /// <summary>Les matériaux de la cabine, dans l'ordre de ses sous-maillages.</summary>
        public static Material[] MateriauxCabine(bool fondu = false)
        {
            var mats = new Material[Correspondances.GetLength(0)];
            for (int i = 0; i < mats.Length; i++) mats[i] = Materiau(Correspondances[i, 1], fondu);
            return mats;
        }

        private static void CreerMateriaux(Material source, string nom)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            Texture tex = source.HasProperty("baseColorTexture") ? source.GetTexture("baseColorTexture") : null;
            Color couleur = source.HasProperty("baseColorFactor") ? source.GetColor("baseColorFactor") : Color.white;
            bool metal = nom == "M_Ascenseur_Metal";

            for (int fondu = 0; fondu < 2; fondu++)
            {
                string chemin = Dossier + "/Materiaux/" + nom + (fondu == 1 ? "_Fondu" : "") + ".mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(chemin);
                if (mat == null)
                {
                    mat = new Material(lit);
                    AssetDatabase.CreateAsset(mat, chemin);
                }
                mat.shader = lit;
                mat.SetTexture("_BaseMap", tex);
                mat.SetColor("_BaseColor", couleur);
                // Sans sonde de réflexion, un métal pur paraît noir : on le garde à mi-chemin
                mat.SetFloat("_Metallic", metal ? 0.45f : 0f);
                mat.SetFloat("_Smoothness", metal ? 0.4f : 0.25f);
                mat.enableInstancing = true;
                if (fondu == 1) RendreTransparent(mat); else RendreOpaque(mat);
                EditorUtility.SetDirty(mat);
            }
        }

        public static void RendreTransparent(Material mat)
        {
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.SetShaderPassEnabled("ShadowCaster", false);
            mat.SetShaderPassEnabled("DepthOnly", false);
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }

        public static void RendreOpaque(Material mat)
        {
            mat.SetFloat("_Surface", 0f);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.Zero);
            mat.SetFloat("_ZWrite", 1f);
            mat.SetOverrideTag("RenderType", "Opaque");
            mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetShaderPassEnabled("ShadowCaster", true);
            mat.SetShaderPassEnabled("DepthOnly", true);
            mat.renderQueue = -1;
        }

        public static void CreerDossier(string parent, string nom)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + nom)) AssetDatabase.CreateFolder(parent, nom);
        }
    }
}
