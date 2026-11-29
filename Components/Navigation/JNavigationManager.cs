using UnityEngine;
using Unity.AI.Navigation;

/// <summary>
/// A singleton manager for handling navigation-related tasks, such as building and refreshing the NavMesh.
/// Require the AI Navigation package to be installed in the project.
/// </summary>
[RequireComponent(typeof(NavMeshSurface))]
public class JNavigationManager : MonoBehaviour
{
    [SerializeField] private NavMeshSurface navMeshSurface;

    public static JNavigationManager Instance { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this.gameObject);
            return;
        }
        Instance = this;
    }

    private void Start()
    {
        navMeshSurface.BuildNavMesh();
    }

    public void RefreshNavMesh()
    {
        navMeshSurface.UpdateNavMesh(navMeshSurface.navMeshData);
    }
}