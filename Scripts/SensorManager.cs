using System;
using System.Collections;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif
// Evita la ambigüedad con UnityEngine.Gyroscope (Input Manager antiguo)
using Gyroscope = UnityEngine.InputSystem.Gyroscope;

/// <summary>
/// Muestra en la UI los valores de TODOS los sensores que el Input System
/// detecta en el dispositivo, además de GPS y brújula (API Input clásica).
///
/// Idea de diseño: en vez de programar a mano un bloque por sensor,
/// se recorre InputSystem.devices, se activa cada Sensor encontrado y se
/// imprimen sus controles de forma genérica. Así aparece cualquier sensor
/// que tenga el móvil, sin tocar el código.
/// </summary>
public class SensorDisplay : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI output;
    [SerializeField, Tooltip("Segundos entre refrescos de la UI")]
    private float refreshInterval = 0.2f;
    [SerializeField, Tooltip("Frecuencia de muestreo pedida a cada sensor (Hz)")]
    private float samplingFrequency = 30f;

    private const string ActivityRecognition = "android.permission.ACTIVITY_RECOGNITION";

    // Sensores que el Input System sabe manejar: sirve para listar los que faltan.
    private static readonly (string name, Func<InputDevice> current)[] KnownSensors =
    {
        ("Accelerometer",            () => Accelerometer.current),
        ("Gyroscope",                () => Gyroscope.current),
        ("GravitySensor",            () => GravitySensor.current),
        ("AttitudeSensor",           () => AttitudeSensor.current),
        ("LinearAccelerationSensor", () => LinearAccelerationSensor.current),
        ("MagneticFieldSensor",      () => MagneticFieldSensor.current),
        ("LightSensor",              () => LightSensor.current),
        ("PressureSensor",           () => PressureSensor.current),
        ("ProximitySensor",          () => ProximitySensor.current),
        ("HumiditySensor",           () => HumiditySensor.current),
        ("AmbientTemperatureSensor", () => AmbientTemperatureSensor.current),
        ("StepCounter",              () => StepCounter.current),
    };

    private readonly StringBuilder sb = new StringBuilder();
    private float timer;
    private string locationStatus = "Iniciando…";

    private IEnumerator Start()
    {
        Screen.sleepTimeout = SleepTimeout.NeverSleep;

#if UNITY_ANDROID && !UNITY_EDITOR
        // Ubicación para el GPS; ACTIVITY_RECOGNITION para el podómetro (Android 10+).
        Permission.RequestUserPermissions(new[] { Permission.FineLocation, ActivityRecognition });
        float waited = 0f;
        while (!Permission.HasUserAuthorizedPermission(Permission.FineLocation) && waited < 15f)
        {
            waited += Time.unscaledDeltaTime;
            yield return null;
        }
#endif
        EnableAllSensors();
        InputSystem.onDeviceChange += OnDeviceChange;
        yield return StartLocation();
    }

    private void OnDestroy()
    {
        InputSystem.onDeviceChange -= OnDeviceChange;
        Input.location.Stop();
        Input.compass.enabled = false;
        foreach (var device in InputSystem.devices)
            if (device is Sensor s && s.enabled) InputSystem.DisableDevice(s);
    }

    // ---------- Activación ----------

    private void EnableAllSensors()
    {
        foreach (var device in InputSystem.devices)
            if (device is Sensor s) EnableSensor(s);
    }

    private void OnDeviceChange(InputDevice device, InputDeviceChange change)
    {
        if (change == InputDeviceChange.Added && device is Sensor s) EnableSensor(s);
    }

    private void EnableSensor(Sensor s)
    {
        // Los sensores vienen desactivados por defecto para ahorrar batería.
        if (!s.enabled) InputSystem.EnableDevice(s);
        try { s.samplingFrequency = samplingFrequency; }
        catch (Exception) { /* algunos sensores no admiten cambiar la frecuencia */ }
    }

    private IEnumerator StartLocation()
    {
        if (!Input.location.isEnabledByUser)
        {
            locationStatus = "Ubicación desactivada en el móvil o permiso denegado";
            yield break;
        }

        Input.compass.enabled = true;
        Input.location.Start(1f, 0.5f); // precisión deseada y distancia mínima de actualización (m)

        int timeout = 20;
        while (Input.location.status == LocationServiceStatus.Initializing && timeout-- > 0)
            yield return new WaitForSeconds(1f);

        locationStatus = Input.location.status.ToString();
    }

    // ---------- UI ----------

    private void Update()
    {
        timer += Time.unscaledDeltaTime;
        if (timer < refreshInterval || output == null) return;
        timer = 0f;

        sb.Clear();
        sb.Append("<b>").Append(SystemInfo.deviceModel).Append("</b>  ")
          .Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")).Append("\n\n");

        AppendInputSystemSensors();
        AppendLocationAndCompass();
        AppendMissingSensors();

        output.text = sb.ToString();
    }

    private void AppendInputSystemSensors()
    {
        foreach (var device in InputSystem.devices)
        {
            if (device is not Sensor s) continue;

            sb.Append("<b><color=#4FC3F7>").Append(s.GetType().Name).Append("</color></b>\n");
            foreach (var control in s.children)
            {
                sb.Append("  ").Append(control.name).Append(": ")
                  .Append(Format(control.ReadValueAsObject()))
                  .Append(' ').Append(UnitFor(control.name)).Append('\n');
            }
        }
    }

    private void AppendLocationAndCompass()
    {
        sb.Append("\n<b><color=#81C784>GPS</color></b> (").Append(locationStatus).Append(")\n");
        if (Input.location.status == LocationServiceStatus.Running)
        {
            var d = Input.location.lastData;
            sb.Append("  latitud: ").Append(F(d.latitude, 6)).Append(" °\n")
              .Append("  longitud: ").Append(F(d.longitude, 6)).Append(" °\n")
              .Append("  altitud: ").Append(F(d.altitude, 1)).Append(" m\n")
              .Append("  precisión horizontal: ").Append(F(d.horizontalAccuracy, 1)).Append(" m\n")
              .Append("  precisión vertical: ").Append(F(d.verticalAccuracy, 1)).Append(" m\n");
        }

        sb.Append("\n<b><color=#81C784>Brújula</color></b>\n");
        if (Input.compass.enabled)
        {
            sb.Append("  rumbo magnético: ").Append(F(Input.compass.magneticHeading, 1)).Append(" °\n")
              .Append("  rumbo verdadero: ").Append(F(Input.compass.trueHeading, 1)).Append(" °\n")
              .Append("  vector bruto: ").Append(Format(Input.compass.rawVector)).Append(" µT\n");
        }
    }

    private void AppendMissingSensors()
    {
        sb.Append("\n<b><color=#E57373>No disponibles</color></b>\n  ");
        bool any = false;
        foreach (var (name, current) in KnownSensors)
        {
            if (current() != null) continue;
            sb.Append(any ? ", " : "").Append(name);
            any = true;
        }
        if (!any) sb.Append("ninguno");
        sb.Append('\n');
    }

    /// <summary>
    /// Copia la lectura actual al portapapeles (texto plano) para pegarla en el README.
    /// Enlázalo al OnClick de un botón.
    /// </summary>
    public void CopySnapshot()
    {
        GUIUtility.systemCopyBuffer = Regex.Replace(output.text, "<.*?>", string.Empty);
    }

    // ---------- Formato ----------

    private static string F(float v, int decimals = 3) =>
        v.ToString("F" + decimals, CultureInfo.InvariantCulture);

    private static string F(double v, int decimals) =>
        v.ToString("F" + decimals, CultureInfo.InvariantCulture);

    private static string Format(object value) => value switch
    {
        float f      => F(f),
        int i        => i.ToString(CultureInfo.InvariantCulture),
        Vector3 v    => $"({F(v.x)}, {F(v.y)}, {F(v.z)})",
        Quaternion q => $"({F(q.x)}, {F(q.y)}, {F(q.z)}, {F(q.w)})  euler ({F(q.eulerAngles.x, 0)}, {F(q.eulerAngles.y, 0)}, {F(q.eulerAngles.z, 0)})",
        null         => "—",
        _            => value.ToString()
    };

    private static string UnitFor(string controlName) => controlName switch
    {
        "acceleration"        => "g",
        "gravity"             => "g",
        "angularVelocity"     => "rad/s",
        "magneticField"       => "µT",
        "lightLevel"          => "lx",
        "atmosphericPressure" => "hPa",
        "distance"            => "cm",
        "relativeHumidity"    => "%",
        "ambientTemperature"  => "°C",
        "stepCounter"         => "pasos",
        _                     => ""
    };
}