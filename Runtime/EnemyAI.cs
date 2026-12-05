using System.Collections;
using System.Diagnostics;
using TappyTale.GameEditor.Data;
using TappyTale.Runtime.Prototype;
using UnityEngine;
using UnityEngine.AI;
using Debug = UnityEngine.Debug;

namespace TappyTale.Runtime.AI
{
    public enum EnemyState { Idle, Patrol, Chase, Attack, Dead }

    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class EnemyAI : MonoBehaviour
    {
        public EnemyDefinition characterData;
        public float detectionRange = 14f;
        public float attackRange = 2.1f;
        public float attackCooldown = 1.4f;
        public float patrolRadius = 5f;

        private NavMeshAgent agent;
        //private RuntimeStats stats;
        private Transform player;
        private Vector3 origin;
        private float nextAttack;
        private float nextPatrol;
        private EnemyState state;

        public EnemyState State => state;

        // private void Awake()
        // {
        //     agent = GetComponent<NavMeshAgent>();
        //     stats = GetComponent<RuntimeStats>();
        //     stats.Configure(characterData, false);
        //     stats.Died += Die;
        //     origin = transform.position;
        //     if (characterData != null)
        //     {
        //         agent.speed = characterData.moveSpeed;
        //         attackRange = characterData.attackRange;
        //     }
        // }

        // private void Start()
        // {
        //     ActivateOnNavMesh();
        //     var playerObject = GameObject.FindGameObjectWithTag("Player");
        //     player = playerObject != null ? playerObject.transform : null;
        //     ChangeState(EnemyState.Idle);
        // }

        private void ActivateOnNavMesh()
        {
            // Keep the native agent disabled in serialized scenes. A standalone player
            // restores NavMeshSurface data during OnEnable, before this Start callback.
            // Enabling here avoids the native "no valid NavMesh" warning at scene load.
            if (agent.enabled && agent.isOnNavMesh) return;
            agent.enabled = false;
            if (NavMesh.SamplePosition(transform.position, out var hit, 3f, NavMesh.AllAreas))
            {
                transform.position = hit.position;
                agent.enabled = true;
            }
            if (!agent.enabled || !agent.isOnNavMesh)
                Debug.Log(name + " could not join the baked NavMesh" + LogType.Error);
        }

        private void Update()
        {
            //if (!stats.IsAlive || player == null || !agent.enabled || !agent.isOnNavMesh) return;
            var distance = Vector3.Distance(transform.position, player.position);
            if (distance <= attackRange)
            {
                ChangeState(EnemyState.Attack);
                agent.isStopped = true;
                Face(player.position);
                if (Time.time >= nextAttack) StartCoroutine(AttackRoutine());
            }
            else if (distance <= detectionRange)
            {
                ChangeState(EnemyState.Chase);
                agent.isStopped = false;
                agent.speed = characterData != null ? characterData.moveSpeed * 1.25f : 4f;
                agent.SetDestination(player.position);
            }
            else
            {
                Patrol();
            }
        }

        private void Patrol()
        {
            ChangeState(EnemyState.Patrol);
            agent.isStopped = false;
            agent.speed = characterData != null ? characterData.moveSpeed * 0.6f : 2f;
            if (agent.hasPath && agent.remainingDistance > 0.5f || Time.time < nextPatrol) return;
            nextPatrol = Time.time + 2.5f;
            var random = origin + new Vector3(Random.Range(-patrolRadius, patrolRadius), 0f, Random.Range(-patrolRadius, patrolRadius));
            if (NavMesh.SamplePosition(random, out var hit, patrolRadius, NavMesh.AllAreas)) agent.SetDestination(hit.position);
        }

        private IEnumerator AttackRoutine()
        {
            nextAttack = Time.time + attackCooldown;
            Debug.Log(name + " attack windup");
            yield return new WaitForSeconds(0.35f);
            //     if (!stats.IsAlive || player == null || Vector3.Distance(transform.position, player.position) > attackRange + 0.6f) yield break;
            //     var target = player.GetComponent<RuntimeStats>();
            //     if (target == null) yield break;
            //     var damage = characterData != null ? characterData.attackDamage : 10f;
            //     var controller = player.GetComponent<PlayerController>();
            //     if (controller != null && controller.IsBlocking)
            //     {
            //         damage *= 0.25f;
            //         GameplayEvents.Log("Blocked enemy attack");
            //     }
            // target.TakeDamage(damage, gameObject);
        }

        private void Face(Vector3 target)
        {
            var direction = Vector3.ProjectOnPlane(target - transform.position, Vector3.up);
            if (direction.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), 10f * Time.deltaTime);
        }

        private void ChangeState(EnemyState next)
        {
            if (state == next) return;
            state = next;
            Debug.Log("name" + " state -> " + state);
        }

        private void Die()
        {
            ChangeState(EnemyState.Dead);
            StopAllCoroutines();
            if (agent.enabled && agent.isOnNavMesh) agent.isStopped = true;
            agent.enabled = false;
            foreach (var collider in GetComponentsInChildren<Collider>()) collider.enabled = false;
            StartCoroutine(SinkAndDestroy());
        }

        private IEnumerator SinkAndDestroy()
        {
            yield return new WaitForSeconds(1.5f);
            var elapsed = 0f;
            while (elapsed < 1.2f)
            {
                elapsed += Time.deltaTime;
                transform.position += Vector3.down * Time.deltaTime;
                yield return null;
            }
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            //if (stats != null) stats.Died -= Die;
        }
    }
}
