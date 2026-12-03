using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Gestor global de configuracion visual (brillo / iluminacion 2D).
/// Guarda la preferencia en PlayerPrefs ("BrightnessSetting", rango 0..1)
/// y aplica automaticamente la intensidad de Global Light 2D, LuzVentana,
/// LuzVentana2 y Volumetric Intensity al cargar cualquier escena.
/// </summary>
public class SettingsManager : MonoBehaviour
{
    public const string BrightnessKey = "BrightnessSetting";
    public const float DefaultBrightness = 0.6f;

    public const float GlobalMin = 0.3f;
    public const float GlobalMax = 0.8f;
    public const float WindowMin = 0.5f;
    public const float WindowMax = 1.6f;
    public const float VolumetricMin = 0.01f;
    public const float VolumetricMax = 0.15f;

    public static event Action<float> OnBrightnessChanged;

    static bool initialized;
    static float cachedBrightness = DefaultBrightness;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoInitialize()
    {
        EnsureInitialized();
        ApplyLighting();
    }

    public static void EnsureInitialized()
    {
        if (initialized) return;
        initialized = true;
        cachedBrightness = Mathf.Clamp01(PlayerPrefs.GetFloat(BrightnessKey, DefaultBrightness));
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ApplyLighting();
    }

    public static float GetBrightness()
    {
        EnsureInitialized();
        return cachedBrightness;
    }

    public static void SetBrightness(float value, bool save = true)
    {
        EnsureInitialized();
        cachedBrightness = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(BrightnessKey, cachedBrightness);
        if (save) PlayerPrefs.Save();

        ApplyLighting();
        OnBrightnessChanged?.Invoke(cachedBrightness);
    }

    public static string GetLevelLabel(float value)
    {
        if (value < 0.34f) return "Bajo";
        if (value < 0.67f) return "Medio";
        return "Alto";
    }

    public static string FormatBrightnessText(float value)
    {
        int pct = Mathf.RoundToInt(Mathf.Clamp01(value) * 100f);
        return "Iluminación: " + GetLevelLabel(value) + " (" + pct + "%)";
    }

    public static void ApplyLighting()
    {
        EnsureInitialized();
        float b = cachedBrightness;

        float globalIntensity = Mathf.Lerp(GlobalMin, GlobalMax, b);
        float windowIntensity = Mathf.Lerp(WindowMin, WindowMax, b);
        float volumetricIntensity = Mathf.Lerp(VolumetricMin, VolumetricMax, b);

        Light2D[] lights = UnityEngine.Object.FindObjectsByType<Light2D>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < lights.Length; i++)
        {
            Light2D light = lights[i];
            if (light == null) continue;

            if (light.lightType == Light2D.LightType.Global || light.name == "Global Light 2D")
            {
                light.intensity = globalIntensity;
            }
            else if (light.name == "LuzVentana" || light.name == "LuzVentana2" || light.lightType == Light2D.LightType.Point)
            {
                light.intensity = windowIntensity;
                light.volumetricEnabled = true;
                light.volumeIntensity = volumetricIntensity;
            }
        }
    }

    /// <summary>
    /// Crea un control Slider estilizado de Iluminación con etiqueta sincronizada.
    /// </summary>
    public static Slider CreateBrightnessSlider(
        Transform parent,
        Font font,
        Vector2 sliderPos,
        Vector2 sliderSize,
        Vector2 labelPos,
        Vector2 labelSize,
        TextAnchor labelAnchor,
        int labelFontSize,
        out Text labelText)
    {
        if (font == null)
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        // Etiqueta de Iluminacion
        GameObject lblGO = new GameObject("LabelIluminacion", typeof(RectTransform));
        lblGO.layer = 5;
        lblGO.transform.SetParent(parent, false);
        RectTransform rtLbl = lblGO.GetComponent<RectTransform>();
        rtLbl.anchorMin = new Vector2(0.5f, 0.5f);
        rtLbl.anchorMax = new Vector2(0.5f, 0.5f);
        rtLbl.pivot = new Vector2(0.5f, 0.5f);
        rtLbl.anchoredPosition = labelPos;
        rtLbl.sizeDelta = labelSize;

        labelText = lblGO.AddComponent<Text>();
        labelText.font = font;
        labelText.fontSize = labelFontSize;
        labelText.color = new Color(0.95f, 0.95f, 0.98f, 1f);
        labelText.alignment = labelAnchor;
        labelText.horizontalOverflow = HorizontalWrapMode.Overflow;
        labelText.raycastTarget = false;
        labelText.text = FormatBrightnessText(GetBrightness());

        // Raiz del Slider
        GameObject sliderGO = new GameObject("SliderIluminacion", typeof(RectTransform));
        sliderGO.layer = 5;
        sliderGO.transform.SetParent(parent, false);
        RectTransform rtSlider = sliderGO.GetComponent<RectTransform>();
        rtSlider.anchorMin = new Vector2(0.5f, 0.5f);
        rtSlider.anchorMax = new Vector2(0.5f, 0.5f);
        rtSlider.pivot = new Vector2(0.5f, 0.5f);
        rtSlider.anchoredPosition = sliderPos;
        rtSlider.sizeDelta = sliderSize;

        Slider slider = sliderGO.AddComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.wholeNumbers = false;

        // Fondo de la barra
        GameObject bgGO = new GameObject("Background", typeof(RectTransform));
        bgGO.layer = 5;
        bgGO.transform.SetParent(sliderGO.transform, false);
        RectTransform rtBg = bgGO.GetComponent<RectTransform>();
        rtBg.anchorMin = new Vector2(0f, 0.30f);
        rtBg.anchorMax = new Vector2(1f, 0.70f);
        rtBg.offsetMin = Vector2.zero;
        rtBg.offsetMax = Vector2.zero;
        Image imgBg = bgGO.AddComponent<Image>();
        imgBg.color = new Color(0.20f, 0.23f, 0.32f, 1f);

        // Area de relleno
        GameObject fillAreaGO = new GameObject("Fill Area", typeof(RectTransform));
        fillAreaGO.layer = 5;
        fillAreaGO.transform.SetParent(sliderGO.transform, false);
        RectTransform rtFillArea = fillAreaGO.GetComponent<RectTransform>();
        rtFillArea.anchorMin = new Vector2(0f, 0.30f);
        rtFillArea.anchorMax = new Vector2(1f, 0.70f);
        rtFillArea.offsetMin = new Vector2(6f, 0f);
        rtFillArea.offsetMax = new Vector2(-6f, 0f);

        GameObject fillGO = new GameObject("Fill", typeof(RectTransform));
        fillGO.layer = 5;
        fillGO.transform.SetParent(fillAreaGO.transform, false);
        RectTransform rtFill = fillGO.GetComponent<RectTransform>();
        rtFill.anchorMin = Vector2.zero;
        rtFill.anchorMax = Vector2.one;
        rtFill.offsetMin = Vector2.zero;
        rtFill.offsetMax = Vector2.zero;
        Image imgFill = fillGO.AddComponent<Image>();
        imgFill.color = new Color(1.0f, 0.84f, 0.38f, 1f);

        // Area del manejador (Handle)
        GameObject handleAreaGO = new GameObject("Handle Slide Area", typeof(RectTransform));
        handleAreaGO.layer = 5;
        handleAreaGO.transform.SetParent(sliderGO.transform, false);
        RectTransform rtHandleArea = handleAreaGO.GetComponent<RectTransform>();
        rtHandleArea.anchorMin = Vector2.zero;
        rtHandleArea.anchorMax = Vector2.one;
        rtHandleArea.offsetMin = new Vector2(12f, 0f);
        rtHandleArea.offsetMax = new Vector2(-12f, 0f);

        GameObject handleGO = new GameObject("Handle", typeof(RectTransform));
        handleGO.layer = 5;
        handleGO.transform.SetParent(handleAreaGO.transform, false);
        RectTransform rtHandle = handleGO.GetComponent<RectTransform>();
        rtHandle.sizeDelta = new Vector2(26f, 38f);
        Image imgHandle = handleGO.AddComponent<Image>();
        imgHandle.color = new Color(0.98f, 0.98f, 1f, 1f);

        slider.fillRect = rtFill;
        slider.handleRect = rtHandle;
        slider.targetGraphic = imgHandle;
        slider.direction = Slider.Direction.LeftToRight;
        slider.SetValueWithoutNotify(GetBrightness());

        Text capturedLabel = labelText;
        slider.onValueChanged.AddListener(val =>
        {
            SetBrightness(val, true);
            if (capturedLabel != null)
                capturedLabel.text = FormatBrightnessText(val);
        });

        return slider;
    }
}
