using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// A component that makes a NavMeshAgent walk around randomly within a specified radius.
/// Require the AI Navigation package to be installed in the project.
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
public class JNavigationRandomWalk : MonoBehaviour
{
    [SerializeField] private float walkRadius = 10f;
    [SerializeField] private Vector2 idleTimeRange = new Vector2(1f, 3f);

    private NavMeshAgent agent;
    private Vector3 spawnPoint;

    private float idleTimer;
    private bool isIdle;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        spawnPoint = transform.position;
    }

    private void Update()
    {
        if (isIdle)
        {
            idleTimer -= Time.deltaTime;
            if (idleTimer <= 0f)
            {
                isIdle = false;
                SetRandomDestination();
            }
        }
        else
        {
            if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance)
            {
                isIdle = true;
                idleTimer = Random.Range(idleTimeRange.x, idleTimeRange.y);
            }
        }
    }

    private void SetRandomDestination()
    {
        Vector3 randomDirection = Random.insideUnitSphere * walkRadius;
        randomDirection += spawnPoint;

        NavMeshHit hit;
        if (NavMesh.SamplePosition(randomDirection, out hit, walkRadius, NavMesh.AllAreas))
        {
            agent.SetDestination(hit.position);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(Application.isPlaying ? spawnPoint : transform.position, walkRadius);
    }
}