using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Windows.Devices.Geolocation;

namespace NotchyReimagined;

public enum Sky { Clear, PartlyCloudy, Cloudy, Fog, Rain, Snow, Storm }

public enum WeatherProblem { None, NoLocation, Offline }

public sealed record WeatherHour(DateTime Time, double Temp, Sky Sky, bool Day);
public sealed record WeatherDay(DateTime Date, double Max, double Min, Sky Sky);

public sealed record WeatherNow(string City, double Temp, double Feels, Sky Sky, bool Day,
    double TodayMax, double TodayMin,
    IReadOnlyList<WeatherHour> Hours, IReadOnlyList<WeatherDay> Days, DateTime Fetched);

/// <summary>
/// The weather where you are (adapted from the reference Notchy's WeatherService):
/// the forecast from Open-Meteo (free, no account or key), the city name from
/// BigDataCloud's free reverse geocoding, and — only when the user enables automatic
/// location — your position from Windows' location service. Refreshes every ~30
/// minutes; failures degrade to <see cref="WeatherProblem"/> states, never throws.
/// </summary>
public sealed class WeatherService
{
    private static readonly HttpClient Http = CreateClient();
    private (double lat, double lon)? _where;
    private DateTime _whereAt;
    private string _city = "";
    private string _usedPlace = "";

    public WeatherNow? Current { get; private set; }
    public WeatherProblem Problem { get; private set; }

    /// <summary>Raised on the calling thread when <see cref="Current"/>/<see cref="Problem"/> change.</summary>
    public event Action? Changed;

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("NotchyReimagined/1.0");
        return client;
    }

    /// <summary>Automatic (Windows location) or the city picked by hand, as a key: a change means fetching again.</summary>
    private static string PlaceKey(Settings s) =>
        s.WeatherAuto || !s.HasManualWeatherPlace
            ? "auto"
            : $"{s.WeatherLat:0.###},{s.WeatherLon:0.###}";

    /// <summary>The place changed in the settings: fetch for the new one.</summary>
    public bool PlaceChanged(Settings s) => PlaceKey(s) != _usedPlace;

    public async Task RefreshAsync(Settings s, bool force = false)
    {
        if (PlaceChanged(s)) force = true;
        if (!force && Current != null && DateTime.Now - Current.Fetched < TimeSpan.FromMinutes(25)) return;
        try
        {
            _usedPlace = PlaceKey(s);
            if (_usedPlace != "auto")
            {
                _where = (s.WeatherLat, s.WeatherLon);
                _whereAt = DateTime.MinValue; // back to automatic: ask Windows again next time
                _city = s.WeatherCity;
            }
            else if (_where == null || DateTime.Now - _whereAt > TimeSpan.FromHours(2))
            {
                await LocateAsync();
            }
            if (_where is not { } w)
            {
                Problem = WeatherProblem.NoLocation;
                Changed?.Invoke();
                return;
            }
            Current = await ForecastAsync(w.lat, w.lon);
            Problem = WeatherProblem.None;
        }
        catch (Exception ex)
        {
            Log.Error(ex);
            if (Current == null) Problem = WeatherProblem.Offline;
        }
        Changed?.Invoke();
    }

    /// <summary>Asks Windows where we are (needs Location on and "let desktop apps access your location").</summary>
    private async Task LocateAsync()
    {
        try
        {
            var access = await Geolocator.RequestAccessAsync();
            if (access != GeolocationAccessStatus.Allowed) return;
            var geo = new Geolocator { DesiredAccuracy = PositionAccuracy.Default };
            var pos = await geo.GetGeopositionAsync(TimeSpan.FromMinutes(30), TimeSpan.FromSeconds(10));
            var p = pos.Coordinate.Point.Position;
            _where = (p.Latitude, p.Longitude);
            _whereAt = DateTime.Now;
            _city = await CityAsync(p.Latitude, p.Longitude);
        }
        catch (Exception ex)
        {
            Log.Error(ex); // location off: keep the last place we knew, if any
        }
    }

    private static async Task<string> CityAsync(double lat, double lon)
    {
        try
        {
            string url = $"https://api.bigdatacloud.net/data/reverse-geocode-client?latitude={F(lat)}&longitude={F(lon)}&localityLanguage=en";
            using var doc = JsonDocument.Parse(await Http.GetStringAsync(url));
            var r = doc.RootElement;
            foreach (var key in new[] { "city", "locality", "principalSubdivision" })
                if (r.TryGetProperty(key, out var v) && v.GetString() is { Length: > 0 } s) return s;
        }
        catch
        {
            // the name is a nicety
        }
        return "";
    }

    private async Task<WeatherNow> ForecastAsync(double lat, double lon)
    {
        string url = "https://api.open-meteo.com/v1/forecast" +
                     $"?latitude={F(lat)}&longitude={F(lon)}" +
                     "&current=temperature_2m,apparent_temperature,weather_code,is_day" +
                     "&hourly=temperature_2m,weather_code,is_day&forecast_hours=12" +
                     "&daily=weather_code,temperature_2m_max,temperature_2m_min&forecast_days=6&timezone=auto";
        using var doc = JsonDocument.Parse(await Http.GetStringAsync(url));
        var root = doc.RootElement;
        var cur = root.GetProperty("current");
        var hourly = root.GetProperty("hourly");
        var daily = root.GetProperty("daily");

        var hours = new List<WeatherHour>();
        var ht = hourly.GetProperty("time");
        for (int i = 0; i < ht.GetArrayLength(); i++)
            hours.Add(new WeatherHour(DateTime.Parse(ht[i].GetString()!, CultureInfo.InvariantCulture),
                hourly.GetProperty("temperature_2m")[i].GetDouble(), SkyOf(hourly.GetProperty("weather_code")[i].GetInt32()),
                hourly.GetProperty("is_day")[i].GetInt32() == 1));

        var days = new List<WeatherDay>();
        var dt = daily.GetProperty("time");
        for (int i = 0; i < dt.GetArrayLength(); i++)
            days.Add(new WeatherDay(DateTime.Parse(dt[i].GetString()!, CultureInfo.InvariantCulture),
                daily.GetProperty("temperature_2m_max")[i].GetDouble(), daily.GetProperty("temperature_2m_min")[i].GetDouble(),
                SkyOf(daily.GetProperty("weather_code")[i].GetInt32())));

        return new WeatherNow(_city, cur.GetProperty("temperature_2m").GetDouble(), cur.GetProperty("apparent_temperature").GetDouble(),
            SkyOf(cur.GetProperty("weather_code").GetInt32()), cur.GetProperty("is_day").GetInt32() == 1,
            days.Count > 0 ? days[0].Max : 0, days.Count > 0 ? days[0].Min : 0, hours, days, DateTime.Now);
    }

    // ---- pure helpers (unit tested) ------------------------------------------

    /// <summary>WMO weather codes (what Open-Meteo returns) → a few kinds of sky.</summary>
    public static Sky SkyOf(int code) => code switch
    {
        0 => Sky.Clear,
        1 or 2 => Sky.PartlyCloudy,
        3 => Sky.Cloudy,
        45 or 48 => Sky.Fog,
        >= 51 and <= 67 or >= 80 and <= 82 => Sky.Rain,
        >= 71 and <= 77 or 85 or 86 => Sky.Snow,
        >= 95 => Sky.Storm,
        _ => Sky.Cloudy
    };

    public static string Glyph(Sky sky, bool day) => sky switch
    {
        Sky.Clear => day ? "☀" : "☾",
        Sky.PartlyCloudy => day ? "⛅" : "☁",
        Sky.Cloudy => "☁",
        Sky.Fog => "🌫",
        Sky.Rain => "🌧",
        Sky.Snow => "❄",
        Sky.Storm => "⛈",
        _ => "☁",
    };

    public static string Label(Sky sky) => sky switch
    {
        Sky.Clear => "Clear",
        Sky.PartlyCloudy => "Partly cloudy",
        Sky.Cloudy => "Cloudy",
        Sky.Fog => "Fog",
        Sky.Rain => "Rain",
        Sky.Snow => "Snow",
        Sky.Storm => "Storm",
        _ => "Cloudy",
    };

    public static string FormatTemp(double temp) => $"{(int)Math.Round(temp)}°";

    private static string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
}
