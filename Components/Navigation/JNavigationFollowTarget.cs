using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// A component that makes a NavMeshAgent follow a specified target.
/// Require the AI Navigation package to be installed in the project.
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
public class JNavigationFollowTarget : MonoBehaviour
{
    [SerializeField] private float proximityThreshold = 2f;
    [Tooltip("Optional")]
    [SerializeField] private Transform target;

    public Transform Target => target;

    private Vector3 spawnPoint;
    private NavMeshAgent agent;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        spawnPoint = transform.position;
    }

    private void Start()
    {
        SetTarget(target);
        agent.stoppingDistance = proximityThreshold;
    }

    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
        if (target)
        {
            agent.SetDestination(target.position);
        }
    }

    public void BackToSpawnPoint()
    {
        target = null;
        agent.SetDestination(spawnPoint);
    }
}