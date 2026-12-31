using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using SomeoneSanta.WrappingLine;

namespace SomeoneSanta.Gameplay
{
    /// <summary>Shared gait constants for the rebuilt IK-planted Cat_Walking clip (Final Corrections).</summary>
    public static class CatGait
    {
        // Phase 15 planted clips (Cat_Walking_Planted.anim / Cat_Running_Planted.anim, 30 fps, even frame counts):
        // each diagonal pair is in stance for exactly half a cycle while its paw joint moves backward LINEARLY by
        // 2*0.13 = 0.26 armature units per half cycle, so the body advances 0.52 armature units per cycle.
        // Walk: 28 frames = 0.93333 s. Run: 16 frames = 0.53333 s. Cat model world scale = 0.36.
        public const float WalkFrames = 28f;
        public const float RunFrames = 16f;
        public const float Fps = 30f;
        public const float CycleSeconds = WalkFrames / Fps;            // 0.93333 s
        public const float RunCycleSeconds = RunFrames / Fps;          // 0.53333 s
        public const float ArmatureCycleAdvance = 0.52f;
        public const float ModelScale = 0.36f;
        public const float WalkSpeed = ArmatureCycleAdvance * ModelScale / CycleSeconds;      // 0.2006 m/s at animator speed 1.0
        public const float RunSpeed = ArmatureCycleAdvance * ModelScale / RunCycleSeconds;    // 0.3510 m/s at animator speed 1.0
    }

    /// <summary>
    /// Companion cat: independent cat model instance living in the workshop during normal gameplay.
    /// Final Corrections locomotion: the rebuilt Cat_Walking clip has true planted-stance paws (IK baked).
    /// The controller locks body translation to the gait cadence (displacement = WalkSpeed * animatorSpeed * dt),
    /// stops/slows only by scaling cadence (so planted paws keep zero world slip even while accelerating and
    /// decelerating), rotates IN PLACE (Idle) before walking (never while translating), and plays straight
    /// legs between waypoints. Foot-contact metrics are measured on the real paw bones and Debug.Log'ged.
    /// </summary>
    public class CompanionCat : MonoBehaviour
    {
        private static CompanionCat instance;
        private Animator anim;
        private GameDirector director;
        private Transform player;
        private UnityEngine.Object clone;
        private bool ready;

        private static readonly Vector3[] Waypoints =
        {
            new Vector3(-0.90f, 0f, -2.05f),
            new Vector3(0.30f, 0f, -1.95f),
            new Vector3(1.30f, 0f, -1.80f),
            new Vector3(1.95f, 0f, -1.25f),
            new Vector3(0.70f, 0f, -1.10f),
            new Vector3(-0.55f, 0f, -1.30f),
        };
        private const float WalkSpeed = CatGait.WalkSpeed; // 0.2006 m/s at animator speed 1.0
        private const float RunSpeed = CatGait.RunSpeed;   // 0.3510 m/s at animator speed 1.0
        private bool running;
        private const float CadenceAccel = 5.0f;           // cadence units / s (0 -> 1 in 0.2 s = ~4 frames)
        private const float SlowDist = 0.14f;              // start easing cadence down within this distance
        private const float MinCadence = 0.35f;
        private const float TurnRateDeg = 170f;            // in-place pivot rate (Idle state, no walking)
        private const float ArriveDist = 0.02f;

        private enum Mode { Idle, Turn, Walk, React }
        private Mode mode = Mode.Idle;
        private Vector3 target;
        private Vector3 walkDir;
        private float cadence;
        private float modeTimer;
        private int wpIndex = 0;
        private int legsSinceApproach = 0;
        private float reactCooldownUntil;
        private float lastWalkAnimSpeed;

        // foot-contact instrumentation (world space paw bone sampling against clip stance phases)
        private Transform[] paws = new Transform[4];
        private static readonly string[] PawNames = { "L_FrontPaw", "R_FrontPaw", "L_RearPaw", "R_RearPaw" };
        private static readonly float[] PawPhase = { 0f, Mathf.PI, Mathf.PI, 0f };
        private readonly bool[] wasStance = new bool[4];
        private readonly Vector3[] stanceEntry = new Vector3[4];
        private readonly int[] stanceDispN = new int[4];
        private readonly float[] stanceDispMax = new float[4];
        private readonly float[] stanceDispOverallMax = new float[4];
        private readonly float[] stanceT0 = new float[4];
        private readonly Vector3[] stanceChar0 = new Vector3[4];
        private readonly float[] stanceDispSum = new float[4];
        private readonly float[] stanceEntryNorm = new float[4];
        private int footLogCount;

        // Phase 15 gait evidence hooks (used by CatGaitEvidence; normal gameplay untouched)
        public static bool VerboseFootLog;
        public static event System.Action<string> FootStanceRecorded;
        private bool evidenceActive;
        private bool evidenceRunning;
        private Vector3 evidenceOrigin;
        private Vector3 evidenceDir;
        private const float EvidenceLegLength = 2.4f;
        public static bool EvidenceActive => instance != null && instance.evidenceActive;

        /// <summary>Phase 15 evidence: drive the companion at constant full cadence along a straight line (walk or run).</summary>
        public static bool StartGaitEvidence(bool running, Vector3 origin, Vector3 dir)
        {
            if (instance == null || !instance.ready) return false;
            instance.evidenceActive = true;
            instance.evidenceRunning = running;
            instance.evidenceOrigin = new Vector3(origin.x, 0f, origin.z);
            instance.evidenceDir = new Vector3(dir.x, 0f, dir.z).normalized;
            instance.transform.position = instance.evidenceOrigin;
            instance.transform.rotation = Quaternion.LookRotation(instance.evidenceDir, Vector3.up);
            instance.running = running;
            instance.mode = Mode.Walk;
            instance.walkDir = instance.evidenceDir;
            instance.target = instance.evidenceOrigin + instance.evidenceDir * 100f;
            instance.cadence = 1f;
            for (int i = 0; i < 4; i++) { instance.wasStance[i] = false; instance.stanceDispMax[i] = 0f; }
            if (instance.anim != null)
            {
                instance.anim.speed = 1f;
                if (instance.anim.runtimeAnimatorController != null) instance.anim.Play(running ? "Cat_Running" : "Cat_Walking", 0, 0f);
            }
            instance.lastWalkAnimSpeed = 1f;
            return true;
        }

        public static void StopGaitEvidence()
        {
            if (instance == null) return;
            instance.evidenceActive = false;
            instance.EnterIdle(1.5f);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (instance != null) return;
            var go = new GameObject("CompanionCatRig");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<CompanionCat>();
        }

        private IEnumerator Start()
        {
            // Phase 15: wait for the game scene without a 20 s timeout. In normal play the scene is already
            // loaded when this rig boots; in the PlayMode test runner the game scene is loaded later, and
            // the cat gait evidence tests need this rig to initialise once it appears.
            CatCompanion src = null;
            GameDirector dir = null;
            while (src == null || dir == null)
            {
                if (src == null) src = FindAnyObjectByType<CatCompanion>(FindObjectsInactive.Include);
                if (dir == null) dir = FindAnyObjectByType<GameDirector>();
                if (src == null || dir == null) yield return null;
            }
            if (src.catRoot == null) { Debug.LogWarning("[CompanionCat] no cat model source"); yield break; }
            director = dir;
            GameObject cloneGo = Instantiate(src.catRoot);
            cloneGo.name = "CompanionCatModel";
            clone = cloneGo;
            var oldComp = cloneGo.GetComponent<CatCompanion>();
            if (oldComp != null) { oldComp.enabled = false; Destroy(oldComp); }
            cloneGo.transform.SetParent(transform, false);
            cloneGo.transform.localPosition = Vector3.zero;
            cloneGo.transform.localRotation = Quaternion.AngleAxis(180f, Vector3.up);
            cloneGo.SetActive(true);
            anim = cloneGo.GetComponentInChildren<Animator>(true);
            if (anim != null)
            {
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                if (anim.runtimeAnimatorController != null) anim.Play("Idle_Angry", 0, 0f);
            }
            // cache paw bones for world-space foot-contact sampling
            var all = cloneGo.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < PawNames.Length; i++)
                foreach (var tr in all) if (tr.name == PawNames[i]) { paws[i] = tr; break; }
            transform.position = Waypoints[0];
            target = transform.position;
            mode = Mode.Idle;
            modeTimer = 1.2f;
            if (director != null)
            {
                director.GiftInitialized += OnGiftEvent;
                if (director.machine != null) director.machine.WrappingCompleted += OnWrapEvent;
            }
            ready = true;
            Debug.Log("[CompanionCat] ready at " + transform.position + " animator=" + (anim != null) + " scale=" + cloneGo.transform.localScale.x + " gaitSpeed=" + WalkSpeed.ToString("F3") + " paws=" + (paws[0] != null && paws[1] != null && paws[2] != null && paws[3] != null));
        }

        private void OnDestroy()
        {
            if (director != null)
            {
                director.GiftInitialized -= OnGiftEvent;
                if (director.machine != null) director.machine.WrappingCompleted -= OnWrapEvent;
            }
            if (instance == this) instance = null;
        }

        private void OnGiftEvent(Gift gift, GiftType type)
        {
            if (gift == null) return;
            TryReact(gift.transform.position, type != GiftType.Normal);
        }
        private void OnWrapEvent(Gift gift) { if (gift != null) TryReact(gift.transform.position, true); }

        private void TryReact(Vector3 at, bool important)
        {
            if (!ready || evidenceActive || mode == Mode.React) return;
            if (Time.time < reactCooldownUntil) return;
            if (!important && Random.value > 0.35f) return;
            float d = Vector3.Distance(new Vector3(at.x, 0f, at.z), new Vector3(transform.position.x, 0f, transform.position.z));
            if (d > 4.2f) return;
            reactCooldownUntil = Time.time + 5f;
            mode = Mode.React;
            modeTimer = 1.0f;
            cadence = 0f;
            if (anim != null) { anim.speed = 1f; anim.Play("Alert", 0, 0f); }
        }

        private void Update()
        {
            if (!ready) return;
            float dt = Time.deltaTime;
            if (evidenceActive)
            {
                cadence = Mathf.MoveTowards(cadence, 1f, CadenceAccel * dt);
                float spd = evidenceRunning ? RunSpeed : WalkSpeed;
                Vector3 pos = transform.position + evidenceDir * (spd * cadence * dt);
                pos.y = 0f;
                if (Vector3.Distance(pos, evidenceOrigin) > EvidenceLegLength)
                {
                    pos = evidenceOrigin;
                    for (int i = 0; i < 4; i++) { wasStance[i] = false; stanceDispMax[i] = 0f; }
                }
                transform.position = pos;
                transform.rotation = Quaternion.LookRotation(evidenceDir, Vector3.up);
                if (anim != null) { anim.speed = cadence; lastWalkAnimSpeed = cadence; }
                SampleFootContact();
                return;
            }
            if (director != null && director.player != null) player = director.player.transform;

            switch (mode)
            {
                case Mode.React:
                    modeTimer -= dt;
                    if (modeTimer <= 0f) { EnterIdle(Random.Range(0.8f, 2.2f)); }
                    break;

                case Mode.Idle:
                    modeTimer -= dt;
                    if (modeTimer <= 0f) ChooseNextLeg();
                    break;

                case Mode.Turn:
                    {
                        Vector3 to = target - transform.position; to.y = 0f;
                        if (to.sqrMagnitude < 0.0004f) { EnterIdle(Random.Range(1.2f, 2.6f)); break; }
                        Quaternion want = Quaternion.LookRotation(to.normalized, Vector3.up);
                        transform.rotation = Quaternion.RotateTowards(transform.rotation, want, TurnRateDeg * dt);
                        if (Quaternion.Angle(transform.rotation, want) <= 3.0f)
                        {
                            transform.rotation = want;
                            BeginWalk(to.normalized);
                        }
                        break;
                    }

                case Mode.Walk:
                    {
                        Vector3 to = target - transform.position; to.y = 0f;
                        float dist = to.magnitude;
                        if (dist <= ArriveDist) { EnterIdle(Random.Range(1.6f, 3.8f)); break; }
                        // slow only through cadence (keeps planted paws locked: displacement and clip speed scale together)
                        float wantCadence = Mathf.Clamp(dist / SlowDist, MinCadence, 1f);
                        cadence = Mathf.MoveTowards(cadence, wantCadence, CadenceAccel * dt);
                        float moveSpeed = running ? RunSpeed : WalkSpeed;
                        float stepLen = moveSpeed * cadence * dt;
                        if (stepLen >= dist) { transform.position = new Vector3(target.x, 0f, target.z); EnterIdle(Random.Range(1.6f, 3.8f)); break; }
                        // straight-line translation along the heading the cat turned to before walking (no sliding turns)
                        transform.position = new Vector3(transform.position.x + walkDir.x * stepLen, 0f, transform.position.z + walkDir.z * stepLen);
                        if (anim != null) anim.speed = cadence;
                        lastWalkAnimSpeed = cadence;
                        SampleFootContact();
                        break;
                    }
            }
        }

        /// <summary>World-space stance-phase paw displacement (mm) measured on the real paw bones during gameplay.</summary>
        private void SampleFootContact()
        {
            if (anim == null || paws[0] == null) return;
            var st = anim.GetCurrentAnimatorStateInfo(0);
            if (!st.IsName("Cat_Walking") && !st.IsName("Cat_Running")) return;
            float cyc = Mathf.Repeat(st.normalizedTime, 1f);
            float phase = cyc * 2f * Mathf.PI;
            for (int i = 0; i < 4; i++)
            {
                Transform p = paws[i]; if (p == null) continue;
                bool inStance = Mathf.Repeat(phase + PawPhase[i], 2f * Mathf.PI) < Mathf.PI;
                Vector3 wp = p.position;
                if (inStance && !wasStance[i]) { stanceEntry[i] = wp; wasStance[i] = true; stanceT0[i] = Time.time; stanceChar0[i] = transform.position; stanceEntryNorm[i] = cyc; }
                else if (inStance && wasStance[i])
                {
                    // horizontal slip of the paw joint relative to floor while it is in stance
                    float dx = wp.x - stanceEntry[i].x, dz = wp.z - stanceEntry[i].z;
                    float slip = Mathf.Sqrt(dx * dx + dz * dz);
                    if (slip > stanceDispMax[i]) stanceDispMax[i] = slip;
                }
                else if (!inStance && wasStance[i])
                {
                    wasStance[i] = false;
                    // total drift accumulated since the paw planted = max slip recorded during this stance
                    float slip = stanceDispMax[i];
                    if (slip > stanceDispOverallMax[i]) stanceDispOverallMax[i] = slip;
                    stanceDispSum[i] += slip; stanceDispN[i]++;
                    if (VerboseFootLog || stanceDispN[i] % 5 == 1)
                    {
                        string stName = st.IsName("Cat_Running") ? "Cat_Running" : "Cat_Walking";
                        string stPaw = PawNames[i];
                        float charDisp = Vector3.Distance(new Vector3(transform.position.x, 0f, transform.position.z), new Vector3(stanceChar0[i].x, 0f, stanceChar0[i].z));
                        float pawDisp = Vector2.Distance(new Vector2(wp.x, wp.z), new Vector2(stanceEntry[i].x, stanceEntry[i].z));
                        string csv = string.Format(CultureInfo.InvariantCulture, "{0},{1},{2:F3},{3:F4},{4:F3},{5:F3},{6:F3},{7:F2},{8:F2},{9:F2},{10:F3},{11},{12:F2}",
                            stName, stPaw, Time.time, cyc, stanceEntryNorm[i], anim.speed, Time.time - stanceT0[i], slip * 1000f, charDisp * 1000f, (running ? RunSpeed : WalkSpeed) * cadence, pawDisp * 1000f, stanceDispN[i], 0f);
                        FootStanceRecorded?.Invoke(csv);
                        Debug.Log("[CatFootStance] state=" + stName + " paw=" + stPaw + " t=" + Time.time.ToString("F3", CultureInfo.InvariantCulture) + " norm=" + cyc.ToString("F3", CultureInfo.InvariantCulture) + " animSpeed=" + anim.speed.ToString("F3", CultureInfo.InvariantCulture) + " stance_s=" + (Time.time - stanceT0[i]).ToString("F3", CultureInfo.InvariantCulture) + " paw_slip_mm=" + (slip * 1000f).ToString("F2", CultureInfo.InvariantCulture) + " char_disp_mm=" + (charDisp * 1000f).ToString("F2", CultureInfo.InvariantCulture) + " char_speed=" + ((running ? RunSpeed : WalkSpeed) * cadence).ToString("F3", CultureInfo.InvariantCulture) + " sample=" + stanceDispN[i]);
                    }
                    stanceDispMax[i] = 0f;
                }
            }
        }

        private void EnterIdle(float dwell)
        {
            mode = Mode.Idle;
            modeTimer = dwell;
            cadence = 0f;
            if (anim != null)
            {
                anim.speed = 1f;
                // near the elf: companion shows the curious/happy idle (head tilt, scanning, raised happy tail)
                bool nearPlayer = player != null && Vector3.Distance(new Vector3(player.position.x, 0f, player.position.z), new Vector3(transform.position.x, 0f, transform.position.z)) < 1.9f;
                string idle = (nearPlayer && anim.runtimeAnimatorController != null && Random.value < 0.55f) ? "Cat_Curious" : "Idle_Angry";
                if (anim.runtimeAnimatorController != null) anim.Play(idle, 0, 0f);
            }
            for (int i = 0; i < 4; i++) { wasStance[i] = false; stanceDispMax[i] = 0f; }
        }

        private void ChooseNextLeg()
        {
            legsSinceApproach++;
            Vector3 p = transform.position;
            Vector3 dest;
            if (player != null && (legsSinceApproach >= 3 || Random.value < 0.25f))
            {
                Vector3 pp = player.position;
                Vector3 side = Random.value < 0.5f ? Vector3.left : Vector3.right;
                Vector3 spot = pp + side * 0.95f + new Vector3(0f, 0f, Random.Range(-0.25f, 0.25f));
                spot = new Vector3(Mathf.Clamp(spot.x, -1.25f, 2.05f), 0f, Mathf.Clamp(spot.z, -2.0f, -1.05f));
                dest = spot;
                if (Vector3.Distance(new Vector3(p.x, 0f, p.z), spot) > 0.35f) legsSinceApproach = 0;
                else dest = NextWaypoint(p);
            }
            else dest = NextWaypoint(p);
            target = new Vector3(dest.x, 0f, dest.z);
            Vector3 to = target - transform.position; to.y = 0f;
            if (to.magnitude <= 0.08f) { EnterIdle(Random.Range(1.0f, 2.2f)); return; }
            Quaternion want = Quaternion.LookRotation(to.normalized, Vector3.up);
            if (Quaternion.Angle(transform.rotation, want) > 4.0f)
            {
                mode = Mode.Turn;
                if (anim != null) { anim.speed = 0.7f; if (anim.runtimeAnimatorController != null) anim.Play("Idle_Angry", 0, 0f); }
            }
            else { transform.rotation = want; BeginWalk(to.normalized); }
        }

        private Vector3 NextWaypoint(Vector3 p)
        {
            wpIndex = (wpIndex + 1 + (Random.value < 0.3f ? 1 : 0)) % Waypoints.Length;
            Vector3 wp = Waypoints[wpIndex];
            if (Vector3.Distance(new Vector3(p.x, 0f, p.z), wp) < 0.3f) wpIndex = (wpIndex + 1) % Waypoints.Length;
            return Waypoints[wpIndex];
        }

        private void BeginWalk(Vector3 dir)
        {
            mode = Mode.Walk;
            walkDir = new Vector3(dir.x, 0f, dir.z).normalized;
            running = (target - transform.position).magnitude > 1.35f;
            cadence = 0f;
            for (int i = 0; i < 4; i++) { wasStance[i] = false; stanceDispMax[i] = 0f; }
            if (anim != null)
            {
                anim.speed = 0f;
                if (anim.runtimeAnimatorController != null) anim.Play(running ? "Cat_Running" : "Cat_Walking", 0, 0f);
            }
            lastWalkAnimSpeed = 0f;
        }

        /// <summary>Evidence helper: current logical state + position + animator state name.</summary>
        public static string DebugState()
        {
            if (instance == null || !instance.ready) return "not-ready";
            var a = instance.anim;
            string st = a == null ? "no-anim" : a.GetCurrentAnimatorStateInfo(0).IsName("Cat_Walking") ? "Cat_Walking" : a.GetCurrentAnimatorStateInfo(0).IsName("Idle_Angry") ? "Idle_Angry" : a.GetCurrentAnimatorStateInfo(0).IsName("Cat_Running") ? "Cat_Running" : a.GetCurrentAnimatorStateInfo(0).IsName("Cat_Curious") ? "Cat_Curious" : a.GetCurrentAnimatorStateInfo(0).IsName("Alert") ? "Alert" : "other";
            float spd = instance.mode == Mode.Walk ? (instance.running ? CatGait.RunSpeed : CatGait.WalkSpeed) * instance.cadence : 0f;
            return instance.mode + "|" + st + "|" + instance.transform.position.x.ToString("F2") + "," + instance.transform.position.z.ToString("F2") + "|speed=" + spd.ToString("F3") + "|animSpeed=" + instance.lastWalkAnimSpeed.ToString("F2");
        }
    }
}
