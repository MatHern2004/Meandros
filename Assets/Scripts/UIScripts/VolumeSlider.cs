using UnityEngine;
using UnityEngine.UI;
using TMPro;

[RequireComponent(typeof(Slider))]
public class VolumeSlider : MonoBehaviour
{
    [SerializeField] private TMP_Text valueLabel;
    private const string VolumePrefKey = "MasterVolume";
    private Slider slider;

    private void Awake()
    {
        slider = GetComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;
    }

    private void OnEnable()
    {
        float savedVolume = PlayerPrefs.GetFloat(VolumePrefKey, 1f);
        slider.SetValueWithoutNotify(savedVolume);
        AudioListener.volume = savedVolume;
        UpdateLabel(savedVolume);

        slider.onValueChanged.AddListener(OnSliderChanged);
    }

    private void OnDisable()
    {
        slider.onValueChanged.RemoveListener(OnSliderChanged);
    }

    private void OnSliderChanged(float value)
    {
        AudioListener.volume = value;
        PlayerPrefs.SetFloat(VolumePrefKey, value);
        PlayerPrefs.Save();
        UpdateLabel(value);
    }

    private void UpdateLabel(float value)
    {
        if (valueLabel != null)
        {
            valueLabel.text = $"VOLUME  {Mathf.RoundToInt(value * 100f)}%";
        }
    }
}