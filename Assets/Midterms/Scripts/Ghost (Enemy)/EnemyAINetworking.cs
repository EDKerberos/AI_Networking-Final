using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Unity.Netcode;

public class EnemyAINetworking : NetworkBehaviour
{
    private enum State
    {
        Patrol,
        Alert,
        Chase,
        Retreat,
        Recovering,
        Attacking
    }

    private enum InvestigationPhase
    {
        Waiting,
        MovingToPosition,
        Searching
    }

    [Header("Enemy Config")]
    [SerializeField] private float attackRange;
    [SerializeField] private float killTime;

    private float killTimer;
    private PlayerControllerNetworking trappedPlayer;

    [Header("Search Config")]
    [SerializeField] private float investigateDelay;
    [SerializeField] private float searchRotationSpeed;
    [SerializeField] private float searchRotations;
    private float searchStartAngle;
    private float searchRotatedAngle;
    private float investigateTimer;
    private bool investigationDestinationSet;

    [Header("Retreat Config")]
    //[SerializeField] private Transform retreatPosition;
    [SerializeField] private float retreatSpeed;
    private RecoveryObject targetRecoveryObject;
    private Vector3 retreatDestination;

    [Header("Recovery Config")]
    [SerializeField] private float recoveryTime;
    private float recoveryTimer;

    private HashSet<ulong> playersWhoDamaged = new();

    private NetworkVariable<bool> isDead = new NetworkVariable<bool>(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private State currentState = State.Patrol;
    private InvestigationPhase investigationPhase;

    private Vector3 rememberPos;
    private NavMeshAgent agent;

    private AgentPatrolNetworking patrolScript;
    private EnemyVisionNetworking vision;

    private Transform visiblePlayer;

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        patrolScript = GetComponent<AgentPatrolNetworking>();
        vision = GetComponent<EnemyVisionNetworking>();
    }     

    void Update()
    {
        if (!IsSpawned || !IsServer || isDead.Value)
            return;

        if (agent == null || vision == null || patrolScript == null)
            return;

        // player detection
        visiblePlayer = vision.VisiblePlayer;

        switch (currentState)
        {
            case State.Patrol:
                Patrol();
                break;

            case State.Alert:
                Alert();
                break;

            case State.Chase:
                Chase();
                break;

            case State.Retreat:
                Retreat();
                break;

            case State.Recovering:
                Recovering();
                break;

            case State.Attacking:
                Attacking();
                break;
        }
    }

    /*
    =================
    PATROL
    =================
    */

    private void Patrol()
    {
        agent.isStopped = false;

        if (visiblePlayer != null)
        {
            patrolScript.isPatroling = false;

            rememberPos = visiblePlayer.position;
            currentState = State.Chase;
            return;
        }

        if (!patrolScript.isPatroling)
        {
            patrolScript.ResumePatrol();
        }
    }

    /*
    =================
    ALERT & INVESTIGATION
    =================
    */

    private void Alert()
    {
        if (visiblePlayer != null)
        {
            rememberPos = visiblePlayer.position;
            currentState = State.Chase;
            return;
        }

        patrolScript.isPatroling = false;

        switch (investigationPhase)
        {
            case InvestigationPhase.Waiting:
            {
                agent.isStopped = true;

                investigateTimer += Time.deltaTime;

                if (investigateTimer >= investigateDelay)
                {
                    investigateTimer = 0f;
                    investigationPhase = InvestigationPhase.MovingToPosition;

                    agent.isStopped = false;

                    investigationDestinationSet = agent.SetDestination(rememberPos);
                }

                break;
            }

            case InvestigationPhase.MovingToPosition:
            {
                agent.isStopped = false;

                if (agent.pathPending)
                    break;

                if (!agent.hasPath)
                {
                    if (Vector3.Distance(transform.position, rememberPos) <= Mathf.Max(agent.stoppingDistance, 0.5f))
                    {
                        StartSearching();
                    }

                    break;
                }

                if (agent.pathStatus == NavMeshPathStatus.PathInvalid || agent.pathStatus == NavMeshPathStatus.PathPartial)
                {
                    investigationDestinationSet = false;
                    break;
                }

                if (agent.hasPath && agent.remainingDistance <= agent.stoppingDistance + 0.15f)
                {
                    StartSearching();
                }

                break;
            }

            case InvestigationPhase.Searching:
            {
                agent.isStopped = true;

                float rotationThisFrame = searchRotationSpeed * Time.deltaTime;

                transform.Rotate(0f, rotationThisFrame, 0f, Space.World);

                searchRotatedAngle += rotationThisFrame;

                // how many full search rotations are needed
                // before the search is finished; full 360 = 1 rotation
                float requiredRotation = 360f * searchRotations;

                if (searchRotatedAngle >= requiredRotation)
                {
                    FinishInvestigation();
                }

                break;
            }
        }
    }

    private void BeginInvestigation()
    {
        investigationPhase = InvestigationPhase.Waiting;
        investigateTimer = 0f;
        investigationDestinationSet = false;

        patrolScript.isPatroling = false;
        agent.isStopped = true;
        agent.ResetPath();

        currentState = State.Alert;
    }

    private void StartSearching()
    {
        investigationPhase = InvestigationPhase.Searching;
        investigateTimer = 0f;
        investigationDestinationSet = false;

        agent.isStopped = true;
        agent.ResetPath();
        agent.velocity = Vector3.zero;

        // save current facing direction
        //searchStartAngle = transform.eulerAngles.y;
        searchRotatedAngle = 0f;
    }

    private void FinishInvestigation()
    {
        investigateTimer = 0f;
        investigationDestinationSet = false;

        agent.isStopped = false;
        agent.ResetPath();

        currentState = State.Patrol;
        patrolScript.ResumePatrol();
    }

    /*
    =================
    CHASE
    =================
    */

    private void Chase()
    {
        patrolScript.isPatroling = false;

        if (visiblePlayer == null)
        {
            BeginInvestigation();
            return;
        }

        agent.isStopped = false;

        rememberPos = visiblePlayer.position;
        agent.SetDestination(rememberPos);

        float distance = Vector3.Distance(transform.position, visiblePlayer.position);

        if (distance <= attackRange)
        {
            StartAttacking();
        }
    }

    /*
    =================
    HAUNTING
    =================
    */

    private void StartAttacking()
    {
        if (visiblePlayer == null)
            return;

        trappedPlayer = visiblePlayer.GetComponentInParent<PlayerControllerNetworking>();

        if (trappedPlayer == null)
            return;

        agent.isStopped = true;
        agent.ResetPath();

        trappedPlayer.SetTrappedServer(true, killTime);

        killTimer = 0f;

        // hide the fovVisual
        vision.SetFOVVisible(false);

        currentState = State.Attacking;
    }

    private void Attacking()
    {
        agent.isStopped = true;

        if (trappedPlayer == null)
            return;

        // to improve; for when player gets freed
        if (!trappedPlayer.IsTrapped)
        {
            trappedPlayer = null;

            // show the fovVisual again
            vision.SetFOVVisible(true);

            if (visiblePlayer != null)
            {
                currentState = State.Chase;
            }
            else
            {
                BeginInvestigation();
            }

            return;
        }

        killTimer += Time.deltaTime;

        if (killTimer >= killTime)
        {
            GameStateManager.Instance.TriggerGameOver();
            killTimer = float.MinValue;
        }
    }

    /*
    =================
    DAMAGE
    =================
    */

    public void TakeDamageServer(ulong playerClientId)
    {
        if (!IsServer || !IsSpawned || isDead.Value)
            return;

        // dmg from the same player is ignored
        if (!playersWhoDamaged.Add(playerClientId))
            return;

        // if dmg from both players has been received,
        // die die die
        if (playersWhoDamaged.Count >= 2)
        {
            DestroyByLightServer();
            return;
        }

        BeginRetreat();
    }

    /*
    =================
    RETREAT
    =================
    */

    private void BeginRetreat()
    {
        // failsafe
        if (RecoveryObjectsManager.Instance == null)
        {
            FailedRetreat();
            return;
        }

        var recoveryObjects = RecoveryObjectsManager.Instance.RecoveryObjects;

        RecoveryObject bestObject = null;
        Vector3 bestPosition = Vector3.zero;

        float shortestDistance = float.MaxValue;

        foreach (RecoveryObject recoveryObject in recoveryObjects)
        {
            if (recoveryObject == null)
                continue;

            if (!recoveryObject.GetReachablePosition(agent, out Vector3 candidate))
                continue;

            float distance = Vector3.Distance(transform.position, candidate);

            if (distance < shortestDistance)
            {
                shortestDistance = distance;
                bestObject = recoveryObject;
                bestPosition = candidate;
            }
        }

        if (bestObject == null)
        {
            FailedRetreat();
            return;
        }

        agent.isStopped = false;
        agent.ResetPath();
        agent.speed = retreatSpeed;

        if (!agent.SetDestination(bestPosition))
        {
            FailedRetreat();
            return;
        }

        targetRecoveryObject = bestObject;
        retreatDestination = bestPosition;

        patrolScript.isPatroling = false;

        if (trappedPlayer != null)
        {
            trappedPlayer.SetTrappedServer(false);
            trappedPlayer = null;
        }

        //vision.SetFOVVisible(true);

        patrolScript.isPatroling = false;
        currentState = State.Retreat;
    }

    private void Retreat()
    {
        agent.isStopped = false;

        if (targetRecoveryObject == null)
        {
            FailedRetreat();
            return;
        } 

        if (agent.pathPending)
            return;

        if (!agent.hasPath)
        {
            if (Vector3.Distance(transform.position, retreatDestination) <= agent.stoppingDistance + 0.15f)
            {
                BeginRecovery();
            }
            else
            {
                FailedRetreat();
            }

            return;
        }

        if (agent.pathStatus == NavMeshPathStatus.PathInvalid || agent.pathStatus == NavMeshPathStatus.PathPartial)
        {
            FailedRetreat();
            return;
        }

        if (agent.remainingDistance <= agent.stoppingDistance + 0.15f)
        {
            BeginRecovery();
        }
    }

    private void FailedRetreat()
    {
        if (trappedPlayer != null)
        {
            trappedPlayer.SetTrappedServer(false);
            trappedPlayer = null;
        }

        agent.isStopped = false;
        agent.ResetPath();
        agent.speed = patrolScript.DefaultSpeed;

        vision.SetFOVVisible(true);

        if (visiblePlayer != null)
        {
            currentState = State.Chase;
        }
        else
        {
            BeginInvestigation();
        }
    }

    /*
    =================
    RECOVERY
    =================
    */

    private void BeginRecovery()
    {
        agent.isStopped = true;
        agent.ResetPath();
        agent.velocity = Vector3.zero;

        recoveryTimer = 0f;

        currentState = State.Recovering;
    }

    private void Recovering()
    {
        agent.isStopped = true;

        recoveryTimer += Time.deltaTime;

        if (recoveryTimer >= recoveryTime)
        {
            FinishRecovery();
        }
    }

    private void FinishRecovery()
    {
        recoveryTimer = 0f;

        playersWhoDamaged.Clear();
        targetRecoveryObject = null;

        agent.speed = patrolScript.DefaultSpeed;
        agent.isStopped = false;

        vision.SetFOVVisible(true);

        currentState = State.Patrol;

        patrolScript.ResumePatrol();
    }

    /*
    =================
    DEATH AF
    =================
    */

    public void DestroyByLightServer()
    {
        if (!IsServer || !IsSpawned || isDead.Value)
            return;

        if (trappedPlayer != null)
        {
            trappedPlayer.SetTrappedServer(false);
            trappedPlayer = null;
        }

        isDead.Value = true;
    }

    private void OnDeadChanged(bool previous, bool current)
    {
        if (current)
            ApplyDeadState();
    }

    private void ApplyDeadState()
    {
        if (agent != null)
            agent.enabled = false;

        foreach (Renderer renderer in GetComponentsInChildren<Renderer>())
        {
            renderer.enabled = false;
        }

        foreach (Collider col in GetComponentsInChildren<Collider>())
        {
            col.enabled = false;
        }
    }

    //

    public void HearSound(Vector3 soundPos)
    {
        if (!IsServer || currentState == State.Chase || currentState == State.Retreat ||
            currentState == State.Recovering || isDead.Value)
            return;

        rememberPos = soundPos;

        BeginInvestigation();
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }

    /*
    =================
    NETWORKING STUFF
    =================
    */

    public override void OnNetworkSpawn()
    {
        isDead.OnValueChanged += OnDeadChanged;

        if (isDead.Value)
            ApplyDeadState();
    }

    [ClientRpc]
    private void GameOverClientRpc()
    {
        GameStateManager.Instance.TriggerGameOver();
    }

    public override void OnNetworkDespawn()
    {
        isDead.OnValueChanged -= OnDeadChanged;
    }
}
