using UnityEngine;

/// <summary>
/// Animacion visual sutil para los sprites de basura (trash1 a trash10) sobre las mesas:
/// - Respiracion continua tipo squash-and-stretch (~7% en X e Y en fase inversa).
/// - Sacudida breve de inclinacion (+-8 grados durante 0.25s) cada 2 a 2.5 segundos.
/// - Destello/estrella blanca sutil en la esquina superior derecha que parpadea cada ~2s.
/// No modifica colisionadores ni mecanicas de limpieza; al desactivarse la basura el efecto se oculta automaticamente.
/// </summary>
public class TrashVisualPulse : MonoBehaviour
{
    [Header("Respiración (Squash & Stretch)")]
    [Range(0.02f, 0.15f)] public float breathAmplitude = 0.07f;
    public float breathSpeed = 3.2f;

    [Header("Sacudida Periódica")]
    public float shakeIntervalMin = 2.0f;
    public float shakeIntervalMax = 2.5f;
    public float shakeDuration = 0.25f;
    public float shakeAngleDegrees = 8f;
    public float shakeFrequency = 36f;

    [Header("Destello Indicador")]
    public float sparklePeriod = 2.0f;
    public float sparkleDuration = 0.55f;
    public float sparkleMaxScale = 0.22f;

    Vector3 baseScale = Vector3.one;
    float baseRotZ;
    bool baseCaptured;

    float phaseOffset;
    float sparkleOffset;
    float nextShakeTimer;
    float shakeTimeLeft;

    Transform sparkleTransform;
    SpriteRenderer sparkleRenderer;

    static Sprite sparkleSprite;
    static Material sparkleUnlitMat;

    void Awake()
    {
        phaseOffset = Random.Range(0f, Mathf.PI * 2f);
        sparkleOffset = Random.Range(0f, sparklePeriod);
        if (!baseCaptured) CaptureBaseTransform();
        EnsureSparkle();
        ScheduleNextShake();
    }

    void OnEnable()
    {
        if (!baseCaptured) CaptureBaseTransform();
        EnsureSparkle();
        shakeTimeLeft = 0f;
        ScheduleNextShake();
        ApplyRestPose();
    }

    void OnDisable()
    {
        ApplyRestPose();
        if (sparkleRenderer != null)
        {
            Color c = sparkleRenderer.color;
            c.a = 0f;
            sparkleRenderer.color = c;
        }
    }

    public void CaptureBaseTransform()
    {
        baseScale = transform.localScale;
        if (Mathf.Approximately(baseScale.x, 0f)) baseScale.x = 1f;
        if (Mathf.Approximately(baseScale.y, 0f)) baseScale.y = 1f;
        if (Mathf.Approximately(baseScale.z, 0f)) baseScale.z = 1f;
        baseRotZ = transform.localEulerAngles.z;
        baseCaptured = true;
    }

    public void SetBaseTransform(Vector3 scale, float rotZ)
    {
        baseScale = scale;
        if (!baseCaptured) baseRotZ = rotZ;
        baseCaptured = true;
        ApplyRestPose();
        UpdateSparkleOffsetFromSprite();
    }

    void ApplyRestPose()
    {
        if (!baseCaptured) return;
        transform.localScale = baseScale;
        transform.localRotation = Quaternion.Euler(0f, 0f, baseRotZ);
    }

    void ScheduleNextShake()
    {
        float lo = Mathf.Min(shakeIntervalMin, shakeIntervalMax);
        float hi = Mathf.Max(shakeIntervalMin, shakeIntervalMax);
        nextShakeTimer = Random.Range(lo, hi);
    }

    void Update()
    {
        GameManager gm = GameManager.Instance;
        if (gm != null && gm.IsPaused) return;

        float dt = Time.deltaTime;
        float t = Time.time;

        // 1. Respiracion organica squash-and-stretch (~7% en X e Y en fase inversa)
        float s = Mathf.Sin(t * breathSpeed + phaseOffset) * breathAmplitude;
        transform.localScale = new Vector3(
            baseScale.x * (1f + s),
            baseScale.y * (1f - s),
            baseScale.z
        );

        // 2. Breve sacudida de rotacion Z (+-8 grados durante 0.25s) cada 2 - 2.5s
        float zOffset = 0f;
        if (shakeTimeLeft > 0f)
        {
            shakeTimeLeft -= dt;
            float norm = Mathf.Clamp01(shakeTimeLeft / Mathf.Max(0.01f, shakeDuration));
            float env = Mathf.Sin(norm * Mathf.PI); // entrada y salida suave
            zOffset = Mathf.Sin((shakeDuration - shakeTimeLeft) * shakeFrequency) * shakeAngleDegrees * env;
            if (shakeTimeLeft <= 0f)
            {
                shakeTimeLeft = 0f;
                ScheduleNextShake();
            }
        }
        else
        {
            nextShakeTimer -= dt;
            if (nextShakeTimer <= 0f)
            {
                shakeTimeLeft = shakeDuration;
            }
        }
        transform.localRotation = Quaternion.Euler(0f, 0f, baseRotZ + zOffset);

        // 3. Destello sutil tipo estrella blanca cada ~2 segundos
        UpdateSparkle(t);
    }

    void EnsureSparkle()
    {
        if (sparkleTransform == null)
        {
            Transform existing = transform.Find("Destello");
            if (existing != null)
            {
                sparkleTransform = existing;
                sparkleRenderer = existing.GetComponent<SpriteRenderer>();
            }
        }

        if (sparkleTransform == null)
        {
            GameObject go = new GameObject("Destello");
            go.transform.SetParent(transform, false);
            sparkleTransform = go.transform;
            sparkleRenderer = go.AddComponent<SpriteRenderer>();
        }

        if (sparkleRenderer != null)
        {
            sparkleRenderer.sprite = GetSparkleSprite();
            sparkleRenderer.sortingLayerName = "Default";
            sparkleRenderer.sortingOrder = 10;
            sparkleRenderer.color = new Color(1f, 0.99f, 0.88f, 0f);

            Material mat = GetSparkleUnlitMaterial();
            if (mat != null) sparkleRenderer.sharedMaterial = mat;
        }

        UpdateSparkleOffsetFromSprite();
    }

    void UpdateSparkleOffsetFromSprite()
    {
        if (sparkleTransform == null) return;

        SpriteRenderer parentSr = GetComponent<SpriteRenderer>();
        if (parentSr != null && parentSr.sprite != null)
        {
            Vector3 ext = parentSr.sprite.bounds.extents;
            sparkleTransform.localPosition = new Vector3(ext.x * 0.65f, ext.y * 0.65f, 0f);
        }
        else
        {
            sparkleTransform.localPosition = new Vector3(0.16f, 0.16f, 0f);
        }
        sparkleTransform.localScale = Vector3.zero;
    }

    void UpdateSparkle(float t)
    {
        if (sparkleTransform == null || sparkleRenderer == null) return;

        float cycle = Mathf.Repeat(t + sparkleOffset, Mathf.Max(0.2f, sparklePeriod));
        if (cycle < sparkleDuration)
        {
            float u = cycle / Mathf.Max(0.01f, sparkleDuration);
            float pulse = Mathf.Sin(u * Mathf.PI); // 0 -> 1 -> 0 suave
            float invScaleX = Mathf.Approximately(baseScale.x, 0f) ? 1f : 1f / Mathf.Abs(baseScale.x);
            float invScaleY = Mathf.Approximately(baseScale.y, 0f) ? 1f : 1f / Mathf.Abs(baseScale.y);
            float s = sparkleMaxScale * pulse;

            sparkleTransform.localScale = new Vector3(s * invScaleX, s * invScaleY, 1f);
            sparkleTransform.localRotation = Quaternion.Euler(0f, 0f, u * 45f);
            sparkleRenderer.color = new Color(1f, 0.98f, 0.84f, 0.92f * pulse);
        }
        else
        {
            sparkleTransform.localScale = Vector3.zero;
            Color c = sparkleRenderer.color;
            if (c.a > 0f)
            {
                c.a = 0f;
                sparkleRenderer.color = c;
            }
        }
    }

    static Sprite GetSparkleSprite()
    {
        if (sparkleSprite != null) return sparkleSprite;

        const int size = 11;
        int center = size / 2;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                int dx = Mathf.Abs(x - center);
                int dy = Mathf.Abs(y - center);

                float alpha = 0f;
                if (dx == 0 && dy == 0) alpha = 1f;
                else if (dx == 0 || dy == 0)
                {
                    int d = Mathf.Max(dx, dy);
                    alpha = Mathf.Clamp01(1f - (d / (float)(center + 1)));
                }
                else if (dx == 1 && dy == 1)
                {
                    alpha = 0.65f;
                }

                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        tex.Apply();
        tex.hideFlags = HideFlags.HideAndDontSave;
        sparkleSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        sparkleSprite.hideFlags = HideFlags.HideAndDontSave;
        return sparkleSprite;
    }

    static Material GetSparkleUnlitMaterial()
    {
        if (sparkleUnlitMat == null)
        {
            Shader s = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (s == null) s = Shader.Find("Sprites/Default");
            if (s != null) sparkleUnlitMat = new Material(s);
        }
        return sparkleUnlitMat;
    }
}
