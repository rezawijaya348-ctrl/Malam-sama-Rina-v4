using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace MRezStudio
{
    public enum RinaState { Idle, Patrol, Investigate, Chase, Search, Return, Attack }

    [RequireComponent(typeof(NavMeshAgent))]
    public class RinaAI : MonoBehaviour
    {
        public PlayerController playerCtl;
        public RinaAnimation anim;
        public float patrolSpeed = 1.3f, investigateSpeed = 2.0f, chaseSpeed = 3.7f, chaseSpeedMax = 4.3f;
        public float viewRange = 13f, viewHalfAngle = 70f, closeSense = 1.8f, attackRange = 1.15f;
        public float loseSightTime = 4f, chaseTimeout = 28f, headHeight = 1.2f;

        public RinaState State { get; private set; }

        NavMeshAgent agent;
        readonly List<Vector3> patrol = new List<Vector3>();
        int patrolIdx = -1;
        float stateTimer, chaseTime, lastSeen, cooldownUntil, repathTimer, stepAcc, beatTimer, lastVoice = -99f;
        Vector3 lastKnown, investigatePoint;
        int searchLeft;
        bool waiting, arrivedLook, checkedHide;
        Transform player { get { return playerCtl.transform; } }

        void Awake() { agent = GetComponent<NavMeshAgent>(); }
        void OnEnable() { NoiseSystem.OnNoise += OnNoise; }
        void OnDisable() { NoiseSystem.OnNoise -= OnNoise; }

        /// <summary>Dipanggil GameManager setelah NavMesh siap.</summary>
        public void Init(Bounds houseBounds, Vector3 playerSpawn)
        {
            BuildPatrolPoints(houseBounds, playerSpawn);
            Vector3 start = FarthestPatrolFrom(playerSpawn);
            Warp(start);
            Enter(RinaState.Idle);
        }

        void BuildPatrolPoints(Bounds b, Vector3 ref0)
        {
            patrol.Clear();
            NavMeshHit rh; NavMesh.SamplePosition(ref0, out rh, 3f, NavMesh.AllAreas);
            var rng = new System.Random(7);
            for (int i = 0; i < 400 && patrol.Count < 12; i++)
            {
                Vector3 p = new Vector3(Mathf.Lerp(b.min.x, b.max.x, (float)rng.NextDouble()), b.center.y, Mathf.Lerp(b.min.z, b.max.z, (float)rng.NextDouble()));
                NavMeshHit h;
                if (!NavMesh.SamplePosition(p, out h, 2f, NavMesh.AllAreas)) continue;
                if (SafeZone.I != null && SafeZone.I.Contains(h.position, 1.5f)) continue;
                bool far = true;
                foreach (var q in patrol) if ((q - h.position).sqrMagnitude < 3.5f * 3.5f) { far = false; break; }
                if (!far) continue;
                var path = new NavMeshPath();
                if (!NavMesh.CalculatePath(rh.position, h.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                patrol.Add(h.position);
            }
            if (patrol.Count == 0) Debug.LogError("[Rina] Tidak ada titik patroli di NavMesh!");
        }

        Vector3 FarthestPatrolFrom(Vector3 p)
        {
            Vector3 best = transform.position; float bd = -1f;
            foreach (var q in patrol) { float d = (q - p).sqrMagnitude; if (d > bd) { bd = d; best = q; } }
            return best;
        }

        void Warp(Vector3 p)
        {
            NavMeshHit h;
            if (NavMesh.SamplePosition(p, out h, 3f, NavMesh.AllAreas)) p = h.position;
            agent.enabled = true;
            agent.Warp(p);
            agent.ResetPath();
        }

        public void ResetToPatrol()
        {
            Warp(FarthestPatrolFrom(player.position));
            agent.isStopped = false;
            anim.ToLocomotion();
            AudioManager.I.PlayMusic("music_game");
            cooldownUntil = Time.time + 6f;
            Enter(RinaState.Idle);
        }

        // ------------------------------------------------------------------ update
        void Update()
        {
            var gm = GameManager.I;
            if (gm == null || !agent.isOnNavMesh) return;
            if (gm.State != GameState.Playing) { agent.isStopped = true; anim.SetSpeed(0f); return; }
            agent.isStopped = false;

            // Rina tidak boleh berada di Safe Zone
            if (SafeZone.I != null && SafeZone.I.Contains(transform.position, 0.1f)) EjectFromSafeZone();

            anim.SetSpeed(agent.velocity.magnitude);
            FootstepsAndHeartbeat();

            switch (State)
            {
                case RinaState.Idle: UpdateIdle(); break;
                case RinaState.Patrol: UpdatePatrol(); break;
                case RinaState.Investigate: UpdateInvestigate(); break;
                case RinaState.Chase: UpdateChase(); break;
                case RinaState.Search: UpdateSearch(); break;
                case RinaState.Return: UpdateReturn(); break;
                case RinaState.Attack: break;
            }
        }

        void EjectFromSafeZone()
        {
            Vector3 c = SafeZone.I.bounds.center;
            Vector3 away = transform.position - c; away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
            Warp(transform.position + away.normalized * 3.5f);
        }

        bool SenseAndMaybeChase()
        {
            if (Time.time < cooldownUntil && !CanSeePlayer(3f)) return false;
            if (CanSeePlayer(viewRange)) { StartChase(); return true; }
            return false;
        }

        void UpdateIdle()
        {
            if (SenseAndMaybeChase()) return;
            stateTimer -= Time.deltaTime;
            if (stateTimer <= 0f) Enter(RinaState.Patrol);
        }

        void UpdatePatrol()
        {
            if (SenseAndMaybeChase()) return;
            if (waiting)
            {
                stateTimer -= Time.deltaTime;
                if (stateTimer <= 0f) { waiting = false; anim.SetSearch(false); NextPatrolPoint(); }
                return;
            }
            if (Arrived())
            {
                // variasi perilaku: kadang menoleh-noleh, kadang langsung lanjut
                waiting = true;
                bool look = Random.value < 0.4f;
                stateTimer = look ? Random.Range(2.5f, 4f) : Random.Range(0.5f, 1.5f);
                anim.SetSearch(look);
            }
        }

        void UpdateInvestigate()
        {
            if (SenseAndMaybeChase()) return;
            if (!arrivedLook && Arrived())
            {
                arrivedLook = true; stateTimer = 3f; anim.SetSearch(true);
            }
            if (arrivedLook)
            {
                stateTimer -= Time.deltaTime;
                if (stateTimer <= 0f) { anim.SetSearch(false); Enter(RinaState.Return); }
            }
        }

        void UpdateChase()
        {
            chaseTime += Time.deltaTime;
            agent.speed = Mathf.Lerp(chaseSpeed, chaseSpeedMax, Mathf.Clamp01(chaseTime / 20f));
            bool vis = CanSeePlayer(viewRange * 1.2f);
            if (vis) { lastKnown = player.position; lastSeen = Time.time; }

            repathTimer -= Time.deltaTime;
            if (repathTimer <= 0f) { repathTimer = 0.15f; SetDest(lastKnown); }

            Vector3 d = player.position - transform.position; d.y = 0f;
            if (vis && d.magnitude <= attackRange) { Attack(); return; }

            float giveUp = playerCtl.InSafeZone ? 1.5f : loseSightTime;
            if (!vis && Time.time - lastSeen > giveUp) EndChase(0f);
            else if (chaseTime > chaseTimeout) EndChase(8f);   // tidak mengejar tanpa batas
        }

        void UpdateSearch()
        {
            if (CanSeePlayer(viewRange)) { StartChase(); return; }
            if (!checkedHide && playerCtl.IsHidden && (player.position - transform.position).sqrMagnitude < 2.5f * 2.5f)
            {
                checkedHide = true;
                if (Random.value < 0.35f) { Attack(); return; }   // Rina memeriksa lemari
            }
            if (waiting)
            {
                stateTimer -= Time.deltaTime;
                if (stateTimer <= 0f)
                {
                    waiting = false;
                    if (searchLeft-- > 0) GoRandomNear(lastKnown, 7f);
                    else { anim.SetSearch(false); Enter(RinaState.Return); }
                }
                return;
            }
            if (Arrived()) { waiting = true; stateTimer = 2.2f; anim.SetSearch(true); }
        }

        void UpdateReturn()
        {
            if (SenseAndMaybeChase()) return;
            if (Arrived()) Enter(RinaState.Patrol);
        }

        // ------------------------------------------------------------------ transitions
        void Enter(RinaState s)
        {
            State = s; waiting = false; arrivedLook = false;
            anim.SetSearch(false);
            switch (s)
            {
                case RinaState.Idle: agent.speed = 0f; agent.ResetPath(); stateTimer = Random.Range(2f, 4f); break;
                case RinaState.Patrol: agent.speed = patrolSpeed; NextPatrolPoint(); break;
                case RinaState.Investigate: agent.speed = investigateSpeed; SetDest(investigatePoint); break;
                case RinaState.Search: agent.speed = investigateSpeed; searchLeft = 2; checkedHide = false; SetDest(lastKnown); break;
                case RinaState.Return:
                    agent.speed = patrolSpeed;
                    if (patrol.Count > 0) SetDest(NearestPatrol());
                    break;
            }
        }

        void StartChase()
        {
            State = RinaState.Chase; chaseTime = 0f; lastSeen = Time.time; lastKnown = player.position;
            waiting = false; anim.SetSearch(false); agent.speed = chaseSpeed;
            AudioManager.I.PlayMusic("music_chase");
            if (Time.time - lastVoice > 10f) { lastVoice = Time.time; AudioManager.I.Play3D("rina_chase", transform.position); }
        }

        void EndChase(float cooldown)
        {
            cooldownUntil = Time.time + cooldown;
            AudioManager.I.PlayMusic("music_game");
            Enter(RinaState.Search);
        }

        void Attack()
        {
            var gm = GameManager.I;
            if (!gm.CanCatch()) { EndChase(3f); return; }
            State = RinaState.Attack;
            agent.ResetPath();
            Vector3 d = player.position - transform.position; d.y = 0f;
            if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(d);
            anim.Fire("Catch");
            gm.TryCatchPlayer(player.position);
        }

        public void PlayAngry() { agent.enabled = false; anim.Fire("Angry"); }
        public void PlayEat() { anim.Fire("Eat"); }

        // ------------------------------------------------------------------ perception
        bool CanSeePlayer(float range)
        {
            if (playerCtl.IsHidden || playerCtl.InSafeZone || GameManager.I.PlayerInvulnerable) return false;
            Vector3 eye = transform.position + Vector3.up * headHeight;
            Vector3 target = player.position + Vector3.up * (playerCtl.IsCrouching ? 0.6f : 1.2f);
            Vector3 to = target - eye; float dist = to.magnitude;
            float r = range * (playerCtl.IsCrouching ? 0.65f : 1f) * (playerCtl.FlashlightOn ? 1.15f : 1f);
            if (dist > r) return false;
            if (dist > closeSense)
            {
                Vector3 flat = new Vector3(to.x, 0f, to.z);
                if (Vector3.Angle(transform.forward, flat) > viewHalfAngle) return false;
            }
            RaycastHit hit;
            if (Physics.Raycast(eye, to, out hit, dist + 0.1f, ~0, QueryTriggerInteraction.Ignore))
                if (!hit.collider.transform.IsChildOf(player)) return false;
            return true;
        }

        void OnNoise(Vector3 pos, float radius)
        {
            if (GameManager.I == null || GameManager.I.State != GameState.Playing) return;
            if (State == RinaState.Chase || State == RinaState.Attack) return;
            if (SafeZone.I != null && SafeZone.I.Contains(pos)) return;
            if ((transform.position - pos).magnitude > radius) return;
            investigatePoint = pos;
            Enter(RinaState.Investigate);
        }

        // ------------------------------------------------------------------ helpers
        bool Arrived() { return !agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.25f; }

        void SetDest(Vector3 p)
        {
            NavMeshHit h;
            if (NavMesh.SamplePosition(p, out h, 3f, NavMesh.AllAreas)) p = h.position;   // tujuan di Safe Zone otomatis bergeser keluar
            agent.SetDestination(p);
        }

        void NextPatrolPoint()
        {
            if (patrol.Count == 0) return;
            int n; int guard = 0;
            do { n = Random.Range(0, patrol.Count); } while (n == patrolIdx && patrol.Count > 1 && guard++ < 10);
            patrolIdx = n; agent.speed = patrolSpeed; SetDest(patrol[n]);
        }

        Vector3 NearestPatrol()
        {
            Vector3 best = patrol[0]; float bd = float.MaxValue;
            foreach (var q in patrol) { float d = (q - transform.position).sqrMagnitude; if (d < bd) { bd = d; best = q; } }
            return best;
        }

        void GoRandomNear(Vector3 c, float r)
        {
            for (int i = 0; i < 8; i++)
            {
                Vector2 o = Random.insideUnitCircle * r;
                NavMeshHit h;
                if (NavMesh.SamplePosition(c + new Vector3(o.x, 0f, o.y), out h, 2f, NavMesh.AllAreas) && (SafeZone.I == null || !SafeZone.I.Contains(h.position, 1f)))
                { SetDest(h.position); return; }
            }
            SetDest(c);
        }

        void FootstepsAndHeartbeat()
        {
            float v = agent.velocity.magnitude;
            stepAcc += v * Time.deltaTime;
            if (stepAcc > 1.4f) { stepAcc = 0f; AudioManager.I.Play3D("footstep", transform.position, 0.8f); }
            if (State == RinaState.Chase)
            {
                float d = Vector3.Distance(transform.position, player.position);
                beatTimer -= Time.deltaTime;
                if (d < 12f && beatTimer <= 0f)
                {
                    beatTimer = Mathf.Lerp(0.55f, 1.3f, d / 12f);
                    AudioManager.I.PlayUI("heartbeat");
                }
            }
        }
    }
}
