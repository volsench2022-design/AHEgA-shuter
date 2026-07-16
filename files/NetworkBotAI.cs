using Fusion;
using UnityEngine;
using UnityEngine.AI;
using NexusArena.Core;

namespace NexusArena.Network
{
    /// <summary>
    /// Networked version of BotAI. Only the State Authority (host) actually
    /// runs the NavMeshAgent and decision logic; clients just see the result
    /// via this object's NetworkTransform component (add one in the Inspector —
    /// no code needed for position/rotation sync).
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class NetworkBotAI : NetworkBehaviour, IDamageable
    {
        [Header("Stats")]
        [SerializeField] private float maxHealth = 60f;
        [SerializeField] private float patrolRadius = 30f;
        [SerializeField] private float sightRange = 22f;
        [SerializeField] private float damageMin = 6f;
        [SerializeField] private float damageMax = 12f;
        [SerializeField] private float respawnDelay = 4f;

        [Header("References")]
        [SerializeField] private Transform eyePoint;
        [SerializeField] private LayerMask sightBlockingLayers;
        [SerializeField] private Transform[] spawnPoints;

        [Networked] public float CurrentHealth { get; set; }
        [Networked] public NetworkBool Alive { get; set; }
        [Networked] private TickTimer RespawnTimer { get; set; }
        [Networked] private TickTimer FireCooldown { get; set; }

        private NavMeshAgent agent;

        public bool IsAlive => Alive;

        public override void Spawned()
        {
            agent = GetComponent<NavMeshAgent>();

            if (Object.HasStateAuthority)
            {
                CurrentHealth = maxHealth;
                Alive = true;
                SetNewPatrolTarget();
            }
            else
            {
                // Non-authority peers don't run pathfinding — they just see the
                // synced Transform (via a NetworkTransform component on this prefab).
                agent.enabled = false;
            }
        }

        public override void FixedUpdateNetwork()
        {
            if (!Object.HasStateAuthority) return;

            if (!Alive)
            {
                if (RespawnTimer.Expired(Runner)) DoRespawn();
                return;
            }

            if (agent.remainingDistance < 1f && !agent.pathPending)
            {
                SetNewPatrolTarget();
            }

            var target = FindNearestPlayer();
            if (target == null) return;

            float dist = Vector3.Distance(transform.position, target.transform.position);
            if (dist < sightRange && HasLineOfSight(target.transform))
            {
                transform.LookAt(new Vector3(target.transform.position.x, transform.position.y, target.transform.position.z));

                if (FireCooldown.ExpiredOrNotRunning(Runner))
                {
                    FireCooldown = TickTimer.CreateFromSeconds(Runner, Random.Range(1.1f, 2.0f));
                    if (Random.value > 0.35f)
                    {
                        var damageable = target.GetComponent<IDamageable>();
                        damageable?.TakeDamage(Random.Range(damageMin, damageMax), false, gameObject.name);
                    }
                }
            }
        }

        private GameObject FindNearestPlayer()
        {
            // Simplified for a small arena. With more than a couple players,
            // replace with a proper nearest-distance search over active players
            // rather than "first Player-tagged object found".
            return GameObject.FindGameObjectWithTag("Player");
        }

        private bool HasLineOfSight(Transform target)
        {
            Vector3 toTarget = target.position - eyePoint.position;
            if (Physics.Raycast(eyePoint.position, toTarget.normalized, out RaycastHit hit, toTarget.magnitude, sightBlockingLayers))
            {
                return hit.collider.CompareTag("Player");
            }
            return true;
        }

        private void SetNewPatrolTarget()
        {
            Vector3 randomPoint = transform.position + Random.insideUnitSphere * patrolRadius;
            if (NavMesh.SamplePosition(randomPoint, out NavMeshHit hit, patrolRadius, NavMesh.AllAreas))
            {
                agent.SetDestination(hit.position);
            }
        }

        public void TakeDamage(float amount, bool isHeadshot, string attackerId)
        {
            RPC_RequestDamage(amount);
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        private void RPC_RequestDamage(float amount)
        {
            if (!Alive) return;
            CurrentHealth -= amount;
            if (CurrentHealth <= 0)
            {
                Alive = false;
                RespawnTimer = TickTimer.CreateFromSeconds(Runner, respawnDelay);
            }
        }

        private void DoRespawn()
        {
            if (spawnPoints != null && spawnPoints.Length > 0)
            {
                var sp = spawnPoints[Random.Range(0, spawnPoints.Length)];
                transform.position = sp.position;
                agent.Warp(sp.position);
            }
            CurrentHealth = maxHealth;
            Alive = true;
            SetNewPatrolTarget();
        }
    }
}
