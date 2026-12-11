using UnityEngine;

/// <summary>
/// Marque un decor dont les pieces statiques ont ete fusionnees (un mesh par materiau) pour
/// limiter les draw calls sur casque autonome. Les objets d'origine restent dans la hierarchie
/// (colliders, edition), seul leur rendu est coupe.
/// Menu : Acheron > Decor > Fusionner / Defusionner la selection.
/// </summary>
public class DecorFusionne : MonoBehaviour
{
    [Tooltip("Objet qui porte les meshes fusionnes.")]
    public GameObject fusion;
    [Tooltip("Renderers d'origine desactives par la fusion.")]
    public MeshRenderer[] originaux;
}
