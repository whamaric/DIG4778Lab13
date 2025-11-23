using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

public class WeatherManager : MonoBehaviour
{
    // API key embedded
    private const string AppId = "01b317bf6f6ee30e48421b75a004a6d7";

    public enum City
    {
        Orlando,
        Tokyo,
        Reykjavik,
        RioDeJaneiro,
        Perth
    }

    [Header("Select a city to fetch its weather")]
    [SerializeField] private City selectedCity = City.Orlando;

    [Header("Skyboxes (assign Materials created with Shader 'Skybox/Panoramic')")]
    [SerializeField] private Material clearDay;
    [SerializeField] private Material clearNight;
    [SerializeField] private Material cloudsDay;
    [SerializeField] private Material cloudsNight;
    [SerializeField] private Material rainDay;
    [SerializeField] private Material rainNight;
    [SerializeField] private Material snowDay;
    [SerializeField] private Material snowNight;
    [SerializeField] private Material fallbackDay;
    [SerializeField] private Material fallbackNight;

    [Header("Sun / Lighting")]
    [SerializeField] private Light sunLight;
    [SerializeField] private Gradient daySunColor;          // Inspector: left (morning) to right (noon)
    [SerializeField] private Color nightSunColor = new(0.08f, 0.12f, 0.25f); // Dim blueish light at night
    [SerializeField][Range(0f, 2f)] private float baseDayIntensity = 1.2f;
    [SerializeField][Range(0f, 1f)] private float minDayIntensity = 0.35f;
    [SerializeField][Range(0f, 1f)] private float nightIntensity = 0.05f;

    private void OnValidate()
    {
        if (Application.isPlaying)
        {
            StartCoroutine(CallAPI(GetCityUrl(selectedCity), OnWeatherJsonReceived));
        }
    }

    private string GetCityUrl(City city)
    {
        string query = city switch
        {
            City.Orlando => "Orlando,us",
            City.Tokyo => "Tokyo,jp",
            City.Reykjavik => "Reykjavik,is",
            City.RioDeJaneiro => Uri.EscapeDataString("Rio de Janeiro,br"),
            City.Perth => "Perth,au",
            _ => throw new ArgumentOutOfRangeException(nameof(city), city, "Unhandled city")
        };

        // Request JSON (omit mode=xml for simpler parsing)
        return $"https://api.openweathermap.org/data/2.5/weather?q={query}&appid={AppId}&units=metric";
    }

    private IEnumerator CallAPI(string url, Action<string> callback)
    {
        using (UnityWebRequest request = UnityWebRequest.Get(url))
        {
            request.timeout = 10;
            yield return request.SendWebRequest();
            if (request.result == UnityWebRequest.Result.ConnectionError)
            {
                Debug.LogError($"network problem: {request.error}");
            }
            else if (request.result == UnityWebRequest.Result.ProtocolError)
            {
                Debug.LogError($"response error: {request.responseCode}");
            }
            else
            {
                callback(request.downloadHandler.text);
            }
        }
    }
    private void OnWeatherJsonReceived(string json)
    {
        var data = JsonUtility.FromJson<WeatherResponse>(json);
        if (data == null || data.weather == null || data.weather.Length == 0)
        {
            Debug.LogWarning("Weather parse failed; applying fallback.");
            ApplyFallbackSkybox();
            return;
        }

        bool isDay = IsDaytime(data);
        string condition = data.weather[0].main; // e.g. Clear, Clouds, Rain, Snow

        ApplySkybox(condition, isDay);
        UpdateSun(data, isDay);

        DateTimeOffset utcNow = DateTimeOffset.UtcNow;
        TimeSpan cityOffset = TimeSpan.FromSeconds(data.timezone);
        DateTime cityLocal = utcNow.ToOffset(cityOffset).DateTime;
        DateTime systemLocal = DateTime.Now;
        TimeSpan diff = cityLocal - systemLocal;
        string diffText = $"{(diff.TotalMinutes >= 0 ? "+" : "-")}{Math.Abs(diff.Hours)}h";

        Debug.Log($"[{selectedCity}] Condition={condition}, Clouds={data.clouds?.all}%, Is Day={isDay}, City's Local Time={cityLocal:HH:mm:ss}, Time Difference={diffText}");
    }

    private bool IsDaytime(WeatherResponse data)
    {
        // OpenWeather supplies UTC-based timestamps (seconds)
        DateTimeOffset utcNow = DateTimeOffset.UtcNow;
        DateTimeOffset sunrise = DateTimeOffset.FromUnixTimeSeconds(data.sys.sunrise);
        DateTimeOffset sunset = DateTimeOffset.FromUnixTimeSeconds(data.sys.sunset);

        // Adjust utcNow to city local time using timezone offset (seconds)
        DateTimeOffset cityNow = utcNow.ToOffset(TimeSpan.FromSeconds(data.timezone));
        return cityNow >= sunrise.ToOffset(TimeSpan.FromSeconds(data.timezone)) &&
               cityNow < sunset.ToOffset(TimeSpan.FromSeconds(data.timezone));
    }

    private void ApplySkybox(string condition, bool isDay)
    {
        Material chosen = null;
        switch (condition)
        {
            case "Clear":
                chosen = isDay ? clearDay : clearNight;
                break;
            case "Clouds":
                chosen = isDay ? cloudsDay : cloudsNight;
                break;
            case "Rain":
            case "Drizzle":
            case "Thunderstorm":
                chosen = isDay ? rainDay : rainNight;
                break;
            case "Snow":
                chosen = isDay ? snowDay : snowNight;
                break;
            default:
                chosen = isDay ? fallbackDay : fallbackNight;
                break;
        }

        if (chosen == null)
        {
            Debug.LogWarning($"No skybox material assigned for {condition} (day={isDay}); using fallback.");
            chosen = isDay ? fallbackDay : fallbackNight;
        }

        if (chosen != null)
        {
            RenderSettings.skybox = chosen;
            DynamicGI.UpdateEnvironment();
        }
    }

    private void ApplyFallbackSkybox()
    {
        RenderSettings.skybox = fallbackDay != null ? fallbackDay : fallbackNight;
        DynamicGI.UpdateEnvironment();
    }

    private void UpdateSun(WeatherResponse data, bool isDay)
    {
        if (sunLight == null) return;

        float clouds = data.clouds != null ? Mathf.Clamp01(data.clouds.all / 100f) : 0f;

        if (isDay)
        {
            // Dim by cloud cover
            float intensity = Mathf.Lerp(baseDayIntensity, minDayIntensity, clouds);
            sunLight.intensity = intensity;

            // Approximate time-of-day factor using position between sunrise and sunset
            float dayProgress = ComputeDayProgress(data);
            var color = daySunColor != null ? daySunColor.Evaluate(dayProgress) : Color.white;
            // Slight desaturation with heavy clouds
            color = Color.Lerp(color, new Color(0.6f, 0.65f, 0.7f), clouds * 0.5f);
            sunLight.color = color;
        }
        else
        {
            sunLight.intensity = nightIntensity;
            sunLight.color = nightSunColor;
        }
    }

    private float ComputeDayProgress(WeatherResponse data)
    {
        DateTimeOffset utcNow = DateTimeOffset.UtcNow;
        TimeSpan offset = TimeSpan.FromSeconds(data.timezone);
        DateTimeOffset cityNow = utcNow.ToOffset(offset);
        DateTimeOffset sunrise = DateTimeOffset.FromUnixTimeSeconds(data.sys.sunrise).ToOffset(offset);
        DateTimeOffset sunset = DateTimeOffset.FromUnixTimeSeconds(data.sys.sunset).ToOffset(offset);

        double total = (sunset - sunrise).TotalSeconds;
        if (total <= 0) return 0.5f;
        double elapsed = (cityNow - sunrise).TotalSeconds;
        return Mathf.Clamp01((float)(elapsed / total));
    }

    // Data models for JSON (only required fields)
    [Serializable]
    private class WeatherResponse
    {
        public WeatherCondition[] weather;
        public CloudInfo clouds;
        public SysInfo sys;
        public int timezone;
    }

    [Serializable]
    private class WeatherCondition
    {
        public string main;
        public string description;
        public string icon;
    }

    [Serializable]
    private class CloudInfo
    {
        public int all; // percentage cloud cover
    }

    [Serializable]
    private class SysInfo
    {
        public long sunrise;
        public long sunset;
    }
}