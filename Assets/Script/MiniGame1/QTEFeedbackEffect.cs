using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class QTEFeedbackEffect : MonoBehaviour
{
    [Header("Target")]
    public RectTransform shakeTarget;   // Drag QTE_Container (kolom WWADS)
    public Image flashImage;            // Opsional: overlay WrongFlash

    [Header("Shake (Piksel Layar 1080p)")]
    public float shakeDuration = 0.25f;
    [Tooltip("Jarak getar dalam piksel layar 1080p. 8-15 biasanya pas untuk QTE.")]
    public float shakeStrengthPx = 12f;
    public float shakeSpeed = 55f;
    public bool horizontalOnly = true;

    [Header("Efek Merah pada Ikon")]
    public bool tintIconsRed = true;
    public Color iconWrongColor = new Color(1f, 0.2f, 0.2f, 1f);
    [Range(0f, 1f)] public float iconTintStrength = 0.85f;

    [Header("Flash Overlay (Opsional jika flashImage diisi)")]
    public Color flashColor = new Color(1f, 0f, 0f, 0.45f);
    public float flashDuration = 0.25f;

    private Vector2 restPos;
    private bool hasRestPos;
    private Coroutine shakeRoutine;
    private Coroutine flashRoutine;
    private readonly Dictionary<Graphic, Color> originalColors = new Dictionary<Graphic, Color>();

    void Awake()
    {
        if (shakeTarget == null) shakeTarget = GetComponent<RectTransform>();

        if (flashImage != null)
        {
            flashImage.raycastTarget = false;
            flashImage.color = Color.clear;
        }
    }

    void OnDisable()
    {
        if (hasRestPos && shakeTarget != null) shakeTarget.anchoredPosition = restPos;
        ResetFlashState();
        shakeRoutine = null;
        flashRoutine = null;
        hasRestPos = false;
    }

    public void PlayWrong()
    {
        if (!isActiveAndEnabled || shakeTarget == null) return;

        // Simpan posisi asal hanya saat tidak sedang shake
        if (shakeRoutine == null)
        {
            restPos = shakeTarget.anchoredPosition;
            hasRestPos = true;
        }
        else
        {
            StopCoroutine(shakeRoutine);
            shakeTarget.anchoredPosition = restPos;
        }
        shakeRoutine = StartCoroutine(Shake());

        // Jalankan warna merah (bisa di ikon langsung, di flashImage, atau keduanya)
        if (flashImage != null || tintIconsRed)
        {
            if (flashRoutine != null)
            {
                StopCoroutine(flashRoutine);
                ResetFlashState();
            }

            if (tintIconsRed) CacheIconColors();
            flashRoutine = StartCoroutine(Flash());
        }
    }

    IEnumerator Shake()
    {
        GetScreenPixelAxesInParent(out Vector2 rightPerPx, out Vector2 upPerPx);
        float resScale = Screen.height > 0 ? Screen.height / 1080f : 1f;
        float ampPx = shakeStrengthPx * resScale;
        float dur = Mathf.Max(0.01f, shakeDuration);

        float t = 0f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float fade = Mathf.Clamp01(1f - (t / dur));

            float x = Mathf.Sin(t * shakeSpeed) * ampPx * fade;
            float y = horizontalOnly ? 0f : Mathf.Cos(t * shakeSpeed * 1.3f) * ampPx * fade;

            shakeTarget.anchoredPosition = restPos + rightPerPx * x + upPerPx * y;
            yield return null;
        }

        shakeTarget.anchoredPosition = restPos;
        shakeRoutine = null;
        hasRestPos = false;
    }

    IEnumerator Flash()
    {
        float dur = Mathf.Max(0.01f, flashDuration);
        float t = 0f;

        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float fade = Mathf.Clamp01(1f - (t / dur));

            if (flashImage != null)
            {
                flashImage.color = Color.Lerp(Color.clear, flashColor, fade);
            }

            if (tintIconsRed)
            {
                foreach (var kv in originalColors)
                {
                    if (kv.Key == null) continue;
                    Color targetRed = new Color(iconWrongColor.r, iconWrongColor.g, iconWrongColor.b, kv.Value.a);
                    kv.Key.color = Color.Lerp(kv.Value, targetRed, fade * iconTintStrength);
                }
            }

            yield return null;
        }

        ResetFlashState();
        flashRoutine = null;
    }

    private void CacheIconColors()
    {
        originalColors.Clear();
        Graphic[] graphics = shakeTarget.GetComponentsInChildren<Graphic>(true);
        for (int i = 0; i < graphics.Length; i++)
        {
            Graphic g = graphics[i];
            if (g == null || g == flashImage) continue;
            originalColors[g] = g.color;
        }
    }

    private void ResetFlashState()
    {
        if (flashImage != null) flashImage.color = Color.clear;

        foreach (var kv in originalColors)
        {
            if (kv.Key != null) kv.Key.color = kv.Value;
        }
        originalColors.Clear();
    }

    // Konversi 1 piksel layar -> satuan lokal parent RectTransform
    // agar aman di Screen Space Overlay, Camera, World Space, maupun parent yang di-scale.
    private void GetScreenPixelAxesInParent(out Vector2 rightPerPx, out Vector2 upPerPx)
    {
        rightPerPx = Vector2.right;
        upPerPx = Vector2.up;

        RectTransform parentRect = shakeTarget.parent as RectTransform;
        if (parentRect == null) return;

        Canvas canvas = shakeTarget.GetComponentInParent<Canvas>();
        Camera cam = null;
        if (canvas != null && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
        {
            cam = canvas.rootCanvas.worldCamera != null ? canvas.rootCanvas.worldCamera : Camera.main;
        }

        Vector2 screenOrigin = RectTransformUtility.WorldToScreenPoint(cam, shakeTarget.position);
        const float samplePx = 100f;

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, screenOrigin, cam, out Vector2 p0)
            && RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, screenOrigin + Vector2.right * samplePx, cam, out Vector2 pR)
            && RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, screenOrigin + Vector2.up * samplePx, cam, out Vector2 pU))
        {
            Vector2 r = (pR - p0) / samplePx;
            Vector2 u = (pU - p0) / samplePx;

            if (r.sqrMagnitude > 1e-8f && !float.IsNaN(r.x) && !float.IsNaN(r.y))
                rightPerPx = r;
            if (u.sqrMagnitude > 1e-8f && !float.IsNaN(u.x) && !float.IsNaN(u.y))
                upPerPx = u;
        }
    }
}