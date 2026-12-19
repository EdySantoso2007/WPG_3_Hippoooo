using System.Collections.Generic;
using UnityEngine;

public class NPCPasserbySpawner : MonoBehaviour
{
    [Header("Titik Jalan NPC")]
    public Transform spawnPoint;
    public Transform despawnPoint;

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
    private float currentSpeed;
    private float travelProgress;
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

        // 1. Jika ada NPC aktif, gerakkan berdasarkan progres 0..1 (kebal dorongan collider/gravitasi)
        if (currentNPC != null)
        {
            float totalDistance = Vector3.Distance(spawnPoint.position, despawnPoint.position);
            if (totalDistance <= 0.001f)
            {
                DespawnCurrentNPC();
                return;
            }

            travelProgress += (currentSpeed / totalDistance) * Time.deltaTime;
            currentNPC.transform.position = Vector3.Lerp(
                spawnPoint.position,
                despawnPoint.position,
                Mathf.Clamp01(travelProgress)
            );

            if (travelProgress >= 1f)
            {
                DespawnCurrentNPC();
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

        Vector3 startPos = spawnPoint.position;
        Vector3 dir = despawnPoint.position - startPos;
        Quaternion rot = Quaternion.identity;

        if (faceMoveDirection && dir.sqrMagnitude > 0.0001f)
        {
            rot = Quaternion.LookRotation(dir.normalized, Vector3.up) * Quaternion.Euler(0f, modelYawOffset, 0f);
        }

        currentNPC = Instantiate(prefab, startPos, rot);
        travelProgress = 0f;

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

        foreach (Animator anim in currentNPC.GetComponentsInChildren<Animator>(true))
        {
            anim.applyRootMotion = false;
            anim.speed = Mathf.Max(0f, animatorPlaybackSpeed);

            if (!string.IsNullOrEmpty(speedFloatParameter) && HasParameter(anim, speedFloatParameter, AnimatorControllerParameterType.Float))
            {
                anim.SetFloat(speedFloatParameter, Mathf.Max(currentSpeed, animatorSpeedValue));
            }
        }

        isWaiting = false;
    }

    private void DespawnCurrentNPC()
    {
        if (currentNPC != null)
        {
            Destroy(currentNPC);
            currentNPC = null;
        }
        travelProgress = 0f;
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

        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(spawnPoint.position, despawnPoint.position);
    }
}