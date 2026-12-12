using System.Collections;
using UnityEngine;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif

namespace Retro.ThirdPersonCharacter
{
    /// <summary>
    /// Sustituye a Aiming: en vez de girar hacia la cámara, el personaje mira
    /// siempre al norte usando la brújula del móvil, con un giro suave (Slerp).
    /// Girar no cambia MovementInput, así que si el personaje solo se reorienta
    /// sigue en Idle.
    /// </summary>
    public class Aiming : MonoBehaviour
    {
        [SerializeField, Tooltip("Grados que se suman al rumbo para corregir la orientación LandscapeLeft")]
        private float headingOffset = 90f;
        [SerializeField, Tooltip("Velocidad del Slerp: más alto = gira antes")]
        private float turnspeed = 4f;

        private PlayerInput _playerInput;

        private void Awake()
        {
            Screen.orientation = ScreenOrientation.LandscapeLeft;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            _playerInput = GetComponent<PlayerInput>();
        }

        private IEnumerator Start()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!Permission.HasUserAuthorizedPermission(Permission.FineLocation))
            {
                Permission.RequestUserPermission(Permission.FineLocation);
                float waited = 0f;
                while (!Permission.HasUserAuthorizedPermission(Permission.FineLocation) && waited < 15f)
                {
                    waited += Time.unscaledDeltaTime;
                    yield return null;
                }
            }
#endif
            // trueHeading necesita la ubicación activa (corrige la declinación magnética).
            // PlayerInput también la usa para comprobar la zona GPS.
            Input.location.Start();
            Input.compass.enabled = true;
            yield break;
        }

        private void OnDestroy()
        {
            Input.location.Stop();
            Input.compass.enabled = false;
        }

        private void LateUpdate()
        {
            if (!Input.compass.enabled) return;
            if (_playerInput != null && _playerInput.IsDead) return;

            float heading = Input.location.status == LocationServiceStatus.Running
                ? Input.compass.trueHeading
                : Input.compass.magneticHeading;
            heading += headingOffset;

            // La cámara está fija mirando hacia +Z, que es hacia donde mira el usuario.
            // Si el usuario mira con rumbo H, el norte queda a -H grados de su frente.
            Quaternion target = Quaternion.Euler(0f, -heading, 0f);
            transform.rotation = Quaternion.Slerp(transform.rotation, target, turnspeed * Time.deltaTime);
        }
    }
}