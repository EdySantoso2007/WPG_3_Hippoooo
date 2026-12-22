using System.Collections.Generic;
using UnityEngine;

public class NPCPasserbySpawner : MonoBehaviour
{
    [Header("Titik Jalan NPC")]
    public Transform spawnPoint;
    public Transform despawnPoint;

    [Header("Titik Berhenti Berurutan (PC1 -> PC2 -> PC3 -> PC4)")]
    [Tooltip("Drag QTE_Canvas (atau QTE_Container) milik PC1, PC2, PC3, PC4 secara berurutan.")]
    public Transform[] stopPoints;
    [Tooltip("Centang agar posisi Y & Z tetap mengikuti jalur Spawn-Despawn (tidak menabrak meja/melayang).")]
    public bool lockStopPointsToLaneYZ = true;
    [Tooltip("Geser sedikit posisi berhenti di sumbu X jika visual hippo kurang pas di tengah sequence.")]
    public float stopXOffset = 0f;

    [Header("Durasi Berhenti di Tiap PC (detik)")]
    public float minStopDuration = 2.0f;
    public float maxStopDuration = 3.5f;
    [Tooltip("Centang = ganti ke animasi WorkerIdle saat berhenti. Tidak dicentang = tetap animasi lari di tempat.")]
    public bool playIdleWhenStopped = true;

    [Header("Hadap Kamera Saat Berhenti")]
    [Tooltip("Centang agar NPC berputar menghadap kamera ketika berhenti di tiap PC.")]
    public bool faceCameraWhenStopped = true;
    [Tooltip("Opsional. Kosongkan untuk otomatis memakai Main Camera.")]
    public Transform targetCamera;
    [Tooltip("Kecepatan putar badan. 0 = langsung menghadap instan.")]
    public float turnSpeed = 10f;
    [Tooltip("Centang agar NPC tetap tegak lurus (tidak miring ke atas/bawah mengikuti posisi Y kamera).")]
    public bool keepUprightWhenFacingCamera = true;

    [Header("Prefab NPC")]
    public GameObject[] npcPrefabs;

    [Header("Pengaturan Loop & Jeda (detik)")]
    [Tooltip("Centang = langsung spawn saat mulai. Tidak dicentang = tunggu jeda dulu.")]
    public bool spawnOnStart = true;
    [Tooltip("Jeda minimal setelah NPC menghilang sebelum spawn berikutnya.")]
    public float minDelayAfterDespawn = 3f;
    [Tooltip("Jeda maksimal setelah NPC menghilang sebelum spawn berikutnya.")]
    public float maxDelayAfterDespawn = 6f;

    [Header("Gerakan & Orientasi")]
    public float minSpeed = 0.7f;
    public float maxSpeed = 1.0f;
    public bool faceMoveDirection = true;
    [Tooltip("Jika hippo lari miring atau mundur, coba ubah ke 90, -90, atau 180.")]
    public float modelYawOffset = 0f;

    [Header("Pengaman Fisika")]
    [Tooltip("Matikan gravitasi, physics Rigidbody, dan Collider di clone NPC saat spawn agar tidak macet.")]
    public bool disablePhysicsOnSpawn = true;

    [Header("Animator (PlayerAnimation.controller)")]
    public string speedFloatParameter = "Speed";
    public float animatorSpeedValue = 2f;
    public float animatorPlaybackSpeed = 0.7f;

    private GameObject currentNPC;
    private Animator[] currentAnimators;
    private float currentSpeed;

    private readonly List<Vector3> routeTargets = new List<Vector3>();
    private int currentTargetIndex;
    private Vector3 segmentStartPos;
    private float segmentProgress;

    private bool isPausedAtStop;
    private float stopTimer;

    private Quaternion targetRotation = Quaternion.identity;
    private bool hasTargetRotation;

    private float waitTimer;
    private bool isWaiting;

    void Start()
    {
        if (spawnOnStart)
        {
            SpawnNPC();
        }
        else
        {
            StartWaitTimer();
        }
    }

    void Update()
    {
        if (spawnPoint == null || despawnPoint == null) return;

        // 1. Jika sedang ada NPC aktif
        if (currentNPC != null)
        {
            // Sedang berhenti di depan salah satu PC
            if (isPausedAtStop)
            {
                if (faceCameraWhenStopped)
                {
                    UpdateCameraTargetRotation(snapImmediate: false);
                }
                ApplyRotation();

                stopTimer -= Time.deltaTime;
                if (stopTimer <= 0f)
                {
                    isPausedAtStop = false;
                    currentTargetIndex++;

                    if (currentTargetIndex >= routeTargets.Count)
                    {
                        DespawnCurrentNPC();
                        return;
                    }

                    segmentStartPos = currentNPC.transform.position;
                    segmentProgress = 0f;
                    SetMoveTargetRotation(segmentStartPos, routeTargets[currentTargetIndex], snapImmediate: false);
                    SetAnimatorMoving(true);
                }
                return;
            }

            // Sedang bergerak menuju titik berikutnya (Stop PC atau Despawn)
            if (currentTargetIndex >= routeTargets.Count)
            {
                DespawnCurrentNPC();
                return;
            }

            Vector3 targetPos = routeTargets[currentTargetIndex];
            float totalDistance = Vector3.Distance(segmentStartPos, targetPos);

            if (totalDistance <= 0.001f)
            {
                segmentProgress = 1f;
            }
            else
            {
                segmentProgress += (currentSpeed / totalDistance) * Time.deltaTime;
            }

            currentNPC.transform.position = Vector3.Lerp(
                segmentStartPos,
                targetPos,
                Mathf.Clamp01(segmentProgress)
            );
            ApplyRotation();

            if (segmentProgress >= 1f)
            {
                bool isStopPoint = currentTargetIndex < routeTargets.Count - 1;
                if (isStopPoint)
                {
                    isPausedAtStop = true;
                    float minD = Mathf.Max(0f, Mathf.Min(minStopDuration, maxStopDuration));
                    float maxD = Mathf.Max(minD, Mathf.Max(minStopDuration, maxStopDuration));
                    stopTimer = Random.Range(minD, maxD);

                    if (playIdleWhenStopped) SetAnimatorMoving(false);
                    if (faceCameraWhenStopped) UpdateCameraTargetRotation(snapImmediate: turnSpeed <= 0f);
                }
                else
                {
                    DespawnCurrentNPC();
                }
            }
            return;
        }

        // 2. Setelah despawn, tunggu jeda acak lalu spawn lagi
        if (!isWaiting)
        {
            StartWaitTimer();
        }

        waitTimer -= Time.deltaTime;
        if (waitTimer <= 0f)
        {
            SpawnNPC();
        }
    }

    public void SpawnNPC()
    {
        if (spawnPoint == null || despawnPoint == null || npcPrefabs == null || npcPrefabs.Length == 0)
        {
            StartWaitTimer();
            return;
        }

        GameObject prefab = GetRandomValidPrefab();
        if (prefab == null)
        {
            StartWaitTimer();
            return;
        }

        BuildRoute();

        Vector3 startPos = spawnPoint.position;
        currentNPC = Instantiate(prefab, startPos, Quaternion.identity);
        currentTargetIndex = 0;
        segmentStartPos = startPos;
        segmentProgress = 0f;
        isPausedAtStop = false;
        hasTargetRotation = false;

        if (disablePhysicsOnSpawn)
        {
            foreach (Rigidbody rb in currentNPC.GetComponentsInChildren<Rigidbody>(true))
            {
                rb.isKinematic = true;
                rb.useGravity = false;
            }
            foreach (Collider col in currentNPC.GetComponentsInChildren<Collider>(true))
            {
                col.enabled = false;
            }
        }

        float lowSpeed = Mathf.Max(0.05f, Mathf.Min(minSpeed, maxSpeed));
        float highSpeed = Mathf.Max(lowSpeed, Mathf.Max(minSpeed, maxSpeed));
        currentSpeed = Random.Range(lowSpeed, highSpeed);

        currentAnimators = currentNPC.GetComponentsInChildren<Animator>(true);

        if (routeTargets.Count > 0)
        {
            SetMoveTargetRotation(startPos, routeTargets[0], snapImmediate: true);
        }
        SetAnimatorMoving(true);

        isWaiting = false;
    }

    private void BuildRoute()
    {
        routeTargets.Clear();

        if (stopPoints != null)
        {
            for (int i = 0; i < stopPoints.Length; i++)
            {
                if (stopPoints[i] != null)
                {
                    routeTargets.Add(ResolveStopPosition(stopPoints[i]));
                }
            }
        }

        routeTargets.Add(despawnPoint.position);
    }

    private Vector3 ResolveStopPosition(Transform stopTransform)
    {
        Vector3 target = stopTransform.position;
        if (!lockStopPointsToLaneYZ || spawnPoint == null || despawnPoint == null)
        {
            target.x += stopXOffset;
            return target;
        }

        Vector3 start = spawnPoint.position;
        Vector3 end = despawnPoint.position;

        float x = target.x + stopXOffset;
        float y = start.y;
        float z = start.z;

        if (!Mathf.Approximately(start.x, end.x))
        {
            float t = Mathf.Clamp01(Mathf.InverseLerp(start.x, end.x, x));
            y = Mathf.Lerp(start.y, end.y, t);
            z = Mathf.Lerp(start.z, end.z, t);
        }

        return new Vector3(x, y, z);
    }

    private void SetMoveTargetRotation(Vector3 from, Vector3 to, bool snapImmediate)
    {
        if (!faceMoveDirection || currentNPC == null) return;

        Vector3 dir = to - from;
        if (dir.sqrMagnitude > 0.0001f)
        {
            targetRotation = Quaternion.LookRotation(dir.normalized, Vector3.up) * Quaternion.Euler(0f, modelYawOffset, 0f);
            hasTargetRotation = true;
            if (snapImmediate || turnSpeed <= 0f)
            {
                currentNPC.transform.rotation = targetRotation;
            }
        }
    }

    private void UpdateCameraTargetRotation(bool snapImmediate)
    {
        if (currentNPC == null) return;

        Transform cam = targetCamera != null
            ? targetCamera
            : (Camera.main != null ? Camera.main.transform : null);
        if (cam == null) return;

        Vector3 dir = cam.position - currentNPC.transform.position;
        if (keepUprightWhenFacingCamera) dir.y = 0f;

        if (dir.sqrMagnitude > 0.0001f)
        {
            targetRotation = Quaternion.LookRotation(dir.normalized, Vector3.up) * Quaternion.Euler(0f, modelYawOffset, 0f);
            hasTargetRotation = true;
            if (snapImmediate || turnSpeed <= 0f)
            {
                currentNPC.transform.rotation = targetRotation;
            }
        }
    }

    private void ApplyRotation()
    {
        if (!hasTargetRotation || currentNPC == null) return;

        if (turnSpeed <= 0f)
        {
            currentNPC.transform.rotation = targetRotation;
        }
        else
        {
            currentNPC.transform.rotation = Quaternion.Slerp(
                currentNPC.transform.rotation,
                targetRotation,
                turnSpeed * Time.deltaTime
            );
        }
    }

    private void SetAnimatorMoving(bool isMoving)
    {
        if (currentAnimators == null) return;

        float targetSpeed = isMoving ? Mathf.Max(currentSpeed, animatorSpeedValue) : 0f;
        float targetPlayback = isMoving ? Mathf.Max(0f, animatorPlaybackSpeed) : 1f;

        for (int i = 0; i < currentAnimators.Length; i++)
        {
            Animator anim = currentAnimators[i];
            if (anim == null) continue;

            anim.applyRootMotion = false;
            anim.speed = targetPlayback;

            if (!string.IsNullOrEmpty(speedFloatParameter) && HasParameter(anim, speedFloatParameter, AnimatorControllerParameterType.Float))
            {
                anim.SetFloat(speedFloatParameter, targetSpeed);
            }
        }
    }

    private void DespawnCurrentNPC()
    {
        if (currentNPC != null)
        {
            Destroy(currentNPC);
            currentNPC = null;
        }
        currentAnimators = null;
        routeTargets.Clear();
        isPausedAtStop = false;
        hasTargetRotation = false;
        segmentProgress = 0f;
        StartWaitTimer();
    }

    private void StartWaitTimer()
    {
        float minD = Mathf.Max(0f, Mathf.Min(minDelayAfterDespawn, maxDelayAfterDespawn));
        float maxD = Mathf.Max(minD, Mathf.Max(minDelayAfterDespawn, maxDelayAfterDespawn));
        waitTimer = Random.Range(minD, maxD);
        isWaiting = true;
    }

    private GameObject GetRandomValidPrefab()
    {
        List<GameObject> valid = new List<GameObject>();
        for (int i = 0; i < npcPrefabs.Length; i++)
        {
            if (npcPrefabs[i] != null) valid.Add(npcPrefabs[i]);
        }
        return valid.Count > 0 ? valid[Random.Range(0, valid.Count)] : null;
    }

    private bool HasParameter(Animator anim, string paramName, AnimatorControllerParameterType type)
    {
        foreach (AnimatorControllerParameter p in anim.parameters)
        {
            if (p.type == type && p.name == paramName)
                return true;
        }
        return false;
    }

    void OnDrawGizmos()
    {
        if (spawnPoint == null || despawnPoint == null) return;

        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(spawnPoint.position, 0.12f);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(despawnPoint.position, 0.12f);

        Vector3 prev = spawnPoint.position;
        if (stopPoints != null)
        {
            Gizmos.color = Color.cyan;
            for (int i = 0; i < stopPoints.Length; i++)
            {
                if (stopPoints[i] == null) continue;
                Vector3 stopPos = ResolveStopPosition(stopPoints[i]);
                Gizmos.DrawWireSphere(stopPos, 0.10f);

                Gizmos.color = Color.yellow;
                Gizmos.DrawLine(prev, stopPos);
                Gizmos.color = Color.cyan;
                prev = stopPos;
            }
        }

        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(prev, despawnPoint.position);
    }
}