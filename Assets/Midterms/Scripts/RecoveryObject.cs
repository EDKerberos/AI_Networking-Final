using UnityEngine;
using UnityEngine.AI;

public class RecoveryObject : MonoBehaviour
{
    [Header("Recovery Settings")]
    [SerializeField] private float recoveryRadius;
    private int sampleAttempts = 25;
    private float navMeshSampleDistance = 3f;

    public float RecoveryRadius => recoveryRadius;

    private void OnEnable()
    {
        if (RecoveryObjectsManager.Instance != null) RecoveryObjectsManager.Instance.Register(this);
    }

    private void OnDisable()
    {
        if (RecoveryObjectsManager.Instance != null) RecoveryObjectsManager.Instance.Unregister(this);
    }

    public bool GetReachablePosition(NavMeshAgent agent, out Vector3 destination)
    {
        destination = Vector3.zero;

        if (agent == null || !agent.isOnNavMesh)
            return false;

        NavMeshPath path = new NavMeshPath();

        float shortestPath = float.MaxValue;
        bool foundPosition = false;

        for (int i = 0; i < sampleAttempts; i++)
        {
            Vector2 randomPoint = Random.insideUnitCircle * recoveryRadius;

            Vector3 candidate = transform.position + new Vector3(randomPoint.x, 0f, randomPoint.y);

            if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, navMeshSampleDistance, agent.areaMask))
                continue;

            Vector3 offset = hit.position - transform.position;
            offset.y = 0f;

            if (offset.magnitude > recoveryRadius)
                continue;

            if (!NavMesh.CalculatePath(agent.transform.position, hit.position, agent.areaMask, path))
                continue;

            if (path.status != NavMeshPathStatus.PathComplete)
                continue;

            float pathLength = GetPathLength(path);

            if (pathLength < shortestPath)
            {
                shortestPath = pathLength;
                destination = hit.position;
                foundPosition = true;
            }
        }

        return foundPosition;
    }

    private float GetPathLength(NavMeshPath path)
    {
        float length = 0f;

        for (int i = 1; i < path.corners.Length; i++)
        {
            length += Vector3.Distance(
                path.corners[i - 1],
                path.corners[i]
            );
        }

        return length;
    }
}
