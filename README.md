# Práctica de sensores en Unity (Android)

- [Parte 1: valores de los sensores en la UI](#parte-1-valores-de-los-sensores-en-la-ui)
- [Parte 2: personaje controlado con brújula, acelerómetro y GPS](#parte-2-personaje-controlado-con-brújula-acelerómetro-y-gps)

# Parte 1: valores de los sensores en la UI

Aplicación Android hecha en Unity que muestra en pantalla, en tiempo real, los valores de todos los sensores que tiene el móvil, además del GPS y la brújula.

Script: [`SensorDisplay.cs`](Scripts/SensorManager.cs)

## Cómo funciona

El script `SensorDisplay.cs` no programa cada sensor por separado. Recorre `InputSystem.devices`, activa cada dispositivo de tipo `Sensor` (vienen desactivados para ahorrar batería) y escribe todos sus controles de forma genérica. Así, cualquier sensor que tenga el móvil aparece en la UI sin cambiar el código. También se suscribe a `InputSystem.onDeviceChange` por si algún sensor se registra más tarde.

El GPS y la brújula no forman parte del Input System, así que se leen con la API clásica (`Input.location`, `Input.compass`).

Al final de la pantalla aparece la lista de sensores que el Input System conoce pero que **este** móvil no tiene.

| Sensor (Input System) | Valor | Unidad |
|---|---|---|
| Accelerometer | aceleración (incluye la gravedad) | g |
| Gyroscope | velocidad angular | rad/s |
| GravitySensor | vector gravedad | g |
| AttitudeSensor | orientación (cuaternión) | — |
| LinearAccelerationSensor | aceleración sin la gravedad | g |
| MagneticFieldSensor | campo magnético | µT |
| LightSensor | iluminancia | lx |
| PressureSensor | presión atmosférica | hPa |
| ProximitySensor | distancia (en muchos móviles solo 0 o el máximo) | cm |
| HumiditySensor | humedad relativa | % |
| AmbientTemperatureSensor | temperatura ambiente | °C |
| StepCounter | pasos desde el último reinicio | pasos |
| GPS (`Input.location`) | latitud, longitud, altitud, precisión | °, m |
| Brújula (`Input.compass`) | rumbo magnético y verdadero, vector bruto | °, µT |

> En Android, el Input System convierte la aceleración a **g** y cambia su signo para que coincida con iOS. En reposo y boca arriba deberías ver z ≈ -1.

## Configuración del proyecto

1. **Package Manager** → instalar *Input System* y *TextMeshPro*.
2. **Player Settings → Other Settings → Active Input Handling** = `Both` (`Input.location` y `Input.compass` pertenecen al sistema antiguo).
3. **Build Settings** → plataforma Android.
4. **Podómetro (Android 10 o superior)**: activar *Publishing Settings → Custom Main Manifest* y añadir dentro de `<manifest>`:
   ```xml
   <uses-permission android:name="android.permission.ACTIVITY_RECOGNITION" />
   ```
   Unity añade el permiso de ubicación él solo, porque el script usa `Input.location`.

## Escena

```
Canvas (Screen Space - Overlay, Canvas Scaler: Scale With Screen Size)
└── Scroll View
    └── Viewport
        └── Content (Vertical Layout Group + Content Size Fitter: Preferred)
            └── SensorText (TextMeshPro - Text, Rich Text activado)
Button "Copiar"  → OnClick: SensorDisplay.CopySnapshot()
SensorManager (GameObject vacío) → SensorDisplay.cs, campo Output = SensorText
```

El botón **Copiar** pone la lectura actual en el portapapeles como texto plano. Así puedes pegarla directamente en este README.

## Medidas

Dispositivo: **Xiaomi 25080RABDG** (Android)

Sensores que detecta la app en este móvil: acelerómetro, magnetómetro, giroscopio, luz, gravedad, aceleración lineal, *rotation vector*, *game rotation vector*, podómetro, proximidad y GPS. **No tiene** barómetro, sensor de humedad ni de temperatura ambiente.

> *Rotation vector* calcula la orientación con acelerómetro, giroscopio y magnetómetro, así que tiene referencia al norte. *Game rotation vector* no usa el magnetómetro: no le afectan las interferencias magnéticas, pero deriva con el tiempo en el eje vertical.

### Prueba previa en interiores (domicilio, 12/12/2026 17:31)

Primera prueba de que la app funciona. **No es una de las dos medidas que pide el enunciado.** El móvil estaba en vertical, no boca arriba.

| Magnitud | Valor |
|---|---|
| Aceleración (g) | (-0.024, -0.899, -0.373) |
| Velocidad angular (rad/s) | (0.309, -0.094, 0.021) |
| Gravedad (g) | (0.029, -0.889, -0.452) |
| Aceleración lineal (g) | (0.010, 0.028, -0.044) |
| Campo magnético (µT) | (-13.988, 25.069, -3.263) · módulo ≈ 28.9 |
| Rotation vector (euler °) | (355, 291, 269) |
| Game rotation vector (euler °) | (334, 294, 260) |
| Luz (lx) | 1 |
| Proximidad (cm) | 5 (valor máximo: no hay nada delante) |
| Pasos | 0 |
| GPS | Running |

En una captura tomada 19 s antes, el módulo del campo magnético era ≈ 34.1 µT. Una variación tan grande en tan poco tiempo apunta a interferencias del entorno: aparatos y estructura metálica de la casa.

<img width="2772" height="1280" alt="Screenshot_2026-12-12-17-31-34-404_com UnityTechnologies com unity template urpblank" src="https://github.com/user-attachments/assets/03c40405-8ee2-47fd-a238-9c19950b4ee3" />

<img width="2772" height="1280" alt="Screenshot_2026-12-12-17-31-15-953_com UnityTechnologies com unity template urpblank" src="https://github.com/user-attachments/assets/76a42a63-fd89-494a-86bf-837e4967b50d" />

# Parte 2: personaje controlado con brújula, acelerómetro y GPS

APK en la que el personaje *Female Warrior Assassin*:

- mira siempre al norte, aunque el usuario gire sobre sí mismo;
- se desplaza con una velocidad proporcional a la inclinación del móvil;
- se detiene si el móvil sale de una zona GPS y muere si sigue fuera más de X segundos;
- ataca al tocar la pantalla y salta con un golpe vertical del móvil.

## Vídeo



https://github.com/user-attachments/assets/945a9600-0200-44f1-b874-c7ed5a6531ac



## Cómo está planteado

El paquete del personaje trae su propio controlador en tercera persona, con responsabilidades bien separadas:

| Script | Función | ¿Modificado? |
|---|---|---|
| [`PlayerInput.cs`](Scripts/PlayerInput.cs) | Traduce la entrada en `MovementInput`, `AttackInput` y `JumpInput` | **Sí**: lee sensores en vez de teclado y ratón |
| [`Aiming.cs`](Scripts/Aiming.cs) | Gira al personaje | **Sí**: mira al norte en vez de hacia la cámara |
| [`Movement.cs`](Scripts/Movement.cs) | Mueve con `CharacterController` (gravedad, salto) y actualiza `InputX`, `InputY` e `IsInAir` en el Animator | No |
| [`Combat.cs`](Scripts/Combat.cs) | Lanza el trigger `Attack` y frena el movimiento durante el ataque | No |
| [`AimingController.cs`](Scripts/AimingController.cs) | Controlador de apuntado de la escena demo | Quitado del personaje (daba `NullReferenceException`) |

`Movement` y `Combat` solo leen las propiedades públicas de `PlayerInput`. Por eso basta con cambiar **de dónde salen las entradas** (los sensores en vez del teclado) y **hacia dónde gira el personaje** (el norte en vez de la cámara). El resto del controlador y el Animator del paquete se reutilizan sin tocarlos.

### `Aiming.cs`: mirar al norte

- Al arrancar pide el permiso de ubicación y activa `Input.location.Start()` e `Input.compass.enabled = true`. La ubicación hace falta para `trueHeading`, que corrige la declinación magnética.
- Fija la pantalla en `ScreenOrientation.LandscapeLeft`.
- Cada frame calcula el rumbo con `Input.compass.trueHeading + headingOffset`. El `headingOffset` (90° por defecto) corrige la orientación horizontal: el rumbo de la brújula se mide respecto a la parte de arriba del móvil en vertical.
- La cámara está fija y representa hacia dónde mira el usuario. Si el usuario mira con rumbo *H*, el norte queda a *−H* grados, así que la rotación objetivo es `Quaternion.Euler(0, -H, 0)`.
- El giro se suaviza con `Quaternion.Slerp`. Girar no cambia la entrada de movimiento, así que mientras solo se reorienta el personaje sigue en **Idle**.

### `PlayerInput.cs`: sensores como entrada

Mantiene la misma interfaz pública que el original (`MovementInput`, `AttackInput`, `JumpInput`…). Usa `[DefaultExecutionOrder(-100)]` para ejecutarse antes que `Movement` y `Combat`, y así ambos leen las entradas del mismo frame.

**Movimiento (acelerómetro):**
- La lectura pasa por un **filtro paso bajo**. Lo que queda es la parte lenta: la gravedad más la inclinación. Así se eliminan vibraciones y golpes.
- Eje x → desplazamiento lateral. Eje z **invertido** → adelante y atrás, porque el sensor mide desde el punto de vista del móvil y no del personaje.
- **Zona muerta** de 0,1 g: por debajo, la entrada es 0 (Idle). Por encima, la entrada crece de forma proporcional hasta 1 al llegar a `fullTilt`. `Movement` la multiplica por `MaxSpeed`, así que la velocidad es proporcional a la inclinación.
- `Movement` aplica el desplazamiento respecto al frente del personaje (`TransformDirection`). Por eso se mueve en lateral sin dejar de mirar al norte.
- El móvil se sujeta en horizontal y de pie, como una cámara. En esa postura z ≈ 0, que es la posición de reposo.

**Animaciones:** el Animator del paquete elige la animación con `InputX` / `InputY`:

| Inclinación | Entrada (x, z) | Animación |
|---|---|---|
| En reposo, dentro de la zona muerta | (0, 0) | Idle |
| Hacia delante | (0, +) | RunForward |
| Hacia atrás | (0, −) | RunBackward |
| Hacia la izquierda | (−, 0) | RunLeft |
| Hacia la derecha | (+, 0) | RunRight |
| Adelante + izquierda | (−, +) | RunForwardLeft |
| Adelante + derecha | (+, +) | RunForwardRight |

**Salto:** a la lectura del acelerómetro se le resta la parte filtrada. Lo que queda son los movimientos bruscos, que se proyectan sobre la dirección de la gravedad. Si superan `jumpThreshold` (configurable, 0,8 g por defecto), `JumpInput` se activa durante un frame y `Movement` hace el salto. Un tiempo de espera (`jumpCooldown`) evita que un mismo golpe dispare varios saltos.

**Ataque:** un toque en pantalla (`Touchscreen.current.primaryTouch.press.wasPressedThisFrame`) activa `AttackInput` y `Combat` lanza el trigger `Attack`. Al terminar, el Animator vuelve al estado de movimiento.

**Zona GPS:**
- Se configura con latitud y longitud mínimas y máximas en el Inspector. La posición sale de `Input.location.lastData`.
- **Fuera de la zona:** se ignora el acelerómetro, la entrada de movimiento es 0 y el personaje pasa a Idle.
- **Fuera más de `deathDelay` segundos:** `IsDead = true` y se reproduce **Death**.
- **Al volver a la zona:** `IsDead = false` y el personaje se reinicia en Idle.

## Cambios en el Animator (`RFA_Animator`)

- Parámetro nuevo: `IsDead` (bool).
- *Any State* → **Death** con `IsDead = true` (*Can Transition To Self* desactivado).
- **Death** → locomoción con `IsDead = false`.

## Configuración

- *Active Input Handling* = **Both**: el acelerómetro y el toque usan el Input System; `Input.compass` e `Input.location` son de la API antigua.
- Escena: cámara fija, personaje con `Animator`, `CharacterController`, `PlayerInput`, `Aiming`, `Movement` y `Combat`, y un suelo con collider.

| Parámetro (Inspector) | Script | Valor por defecto |
|---|---|---|
| `headingOffset` | Aiming | 90° |
| `turnspeed` | Aiming | 4 |
| `deadZone` | PlayerInput | 0,1 g |
| `fullTilt` | PlayerInput | 0,5 g |
| `jumpThreshold` | PlayerInput | 0,8 g |
| `min/max Latitude`, `min/max Longitude` | PlayerInput | sin limitar mientras mín ≥ máx |
| `deathDelay` | PlayerInput | 5 s |
| `MaxSpeed` | Movement | 5 |
