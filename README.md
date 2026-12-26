# haptic.iv

Vibración háptica para mando en GTA IV. *Controller rumble / haptic vibration mod for GTA IV.*

La idea es simple: que el mando vibre cuando pasa algo y se quede tranquilo el resto del tiempo. Cada arma patea distinto, los baches se sienten de un lado o del otro, un choque no se parece a un roce, el motor vibra cuando arranca y a pie sientes los pasos. Todo es ajustable desde un archivo de texto, sin tocar el código.

Funciona como script de IV-SDK .NET. Solo trabaja con mandos XInput (Xbox y compatibles).

---

## Qué hace y dónde se siente

| Situación | Qué sientes |
|---|---|
| Disparar | Un golpe por cada tiro, distinto en cada arma. La pistola es seca y corta, la escopeta de bombeo da una patada fuerte y luego el "chac-chac" del bombeo, las subametralladoras son rápidas y ligeras, el fusil de cerrojo da una coz y después el cerrojo, el lanzacohetes pega fuerte y deja el escape. En ráfagas largas el retroceso se acumula un poco. Al terminar de recargar hay un clic suave |
| Conducir en asfalto liso | Casi nada. La suspensión se come lo normal y el mando se queda quieto |
| Baches, bordillos, objetos, cambios de terreno | Un golpe corto del lado donde ocurre, y un segundo golpe más flojo un instante después (la rueda trasera). También a velocidad alta |
| Curvas | No cuentan como bache, aunque el coche se incline |
| Derrapes, frenazos, ruedas patinando, freno de mano | Una vibración que dura lo que dura la acción |
| Aterrizar un salto con el coche | Golpe y un pequeño rebote de la suspensión |
| Choques | Cuatro niveles: roce (vibración continua mientras sigas rozando), golpe leve, medio y fuerte. Todos empiezan al máximo de su fuerza y caen rápido. Si sigues golpeando en el mismo choque, cada golpe sale más bajo que el primero. Postes y esquinas te dicen de qué lado vino el golpe |
| Encender el motor | La vibración sale cuando empieza el sonido de arranque, no antes ni después. Lee las RPM reales del motor |
| Motor en reposo | Una vibración muy pequeña a 0 km/h que se va apagando en cuanto aceleras. Cada coche y cada moto tiene su carácter: un V8 no se siente como un utilitario |
| Apagar el motor | Si mantienes el botón de bajar del coche, vibra el apagado. Si solo lo tocas, el motor sigue encendido y no vibra |
| Subir y bajar del coche | El golpe de puerta sale del lado por el que entras o sales |
| A pie | Pasos muy suaves, pie izquierdo en el motor izquierdo y derecho en el derecho. Caminar es lo más flojo (alrededor de 1.5 %), trotar algo más (2.5 %) y correr un poco más (3.5 %) |
| A pie, otras acciones | Saltar, aterrizar, trepar, rozar peatones, chocar contra una pared corriendo, caídas desde altura y explosiones, todo suave |

---

## Requisitos y compatibilidad

| | |
|---|---|
| GTA IV | 1.0.7.0 y 1.0.8.0, que son las versiones que soporta IV-SDK .NET |
| IV-SDK .NET | Obligatorio. Versión con la que lo compilé y probé: 1.9.1 |
| .NET Framework | 4.7.2 |
| Mando | XInput: Xbox 360, Xbox One, Series o compatibles. Los mandos DirectInput puros no funcionan |
| Sistema | Windows |

La vibración de los gatillos de los mandos Xbox One y Series no está soportada, porque XInput no la expone.

Conecta el mando antes de abrir el juego. Si lo conectas después, puede que no lo detecte hasta reiniciar.

---

## Instalación

Hay tres formas. Elige la que te quede más cómoda.

### Opción 1: el zip listo

1. Instala [IV-SDK .NET](https://github.com/ClonkAndre/IV-SDK-DotNet) y comprueba que funciona con otro script.
2. En la sección Releases baja `haptic.iv_vX.Y.zip` y extráelo.
3. Copia `haptic.ivsdk.dll` y `haptic.ini` a esta carpeta:

```
<carpeta de GTA IV>\IVSDKDotNet\scripts\
```

La carpeta de GTA IV es la que tiene `GTAIV.exe`. Si `scripts` no existe, créala.

### Opción 2: archivos sueltos

En Releases también están `haptic.ivsdk.dll` y `haptic.ini` por separado. Bájalos y cópialos a la misma carpeta de arriba.

### Opción 3: compilarlo tú

Baja `haptic.iv_codigo_vX.Y.zip` de Releases (o clona el repositorio), instala el [.NET SDK](https://dotnet.microsoft.com/download) y ejecuta `COMPILAR.bat`. Te pide la carpeta de tu GTA IV una sola vez, compila, lo instala en el juego y deja los archivos de publicación en `Paquete_Listo`.

### Después de instalar

Abre el juego. Debería salir el mensaje "haptic.iv vX.Y activo". El archivo tiene que llamarse exactamente `haptic.ivsdk.dll`, con un punto entre `haptic` e `ivsdk`.

### Actualizar

Reemplaza la DLL y el `.ini`. Si dejas un `.ini` de una versión muy antigua, el mod lo ignora y te avisa en pantalla.

### Desinstalar

Borra `haptic.ivsdk.dll` y `haptic.ini` de `IVSDKDotNet\scripts\`. Si quieres dejar todo limpio, borra también `haptic.cfg` y los archivos `.log` de la carpeta del juego.

---

## Cómo se usa

**Cambiar la intensidad.** Hay cuatro niveles: Apagada, Suave, Punto G y Fuerte. Puedes cambiarlos de dos formas:

- Con el teclado, pulsando F10.
- Con el mando, manteniendo pulsado un botón durante 1 segundo y algo. Por defecto es el botón Back (Select). Lo hice de mantener para que no se active sin querer. Si prefieres otro botón poco usado, por ejemplo el que cambia de arma, ponlo en `ToggleButtonMask` del `.ini` (ahí están los valores de cada botón).

El nivel se guarda y se recuerda la próxima vez que abras el juego. Al cambiarlo sale un mensaje y el mando da un toque corto para que notes el nuevo nivel.

**Bajar del coche.** Tocar el botón de bajar deja el motor encendido. Mantenerlo apaga el motor, y ahí vibra el apagado. Es lo que ya hace el juego, el mod solo lo acompaña.

---

## Configuración

Todo está en `haptic.ini`, con comentarios en cada línea. Cambias un valor, guardas y reinicias el juego. El decimal va con punto.

| Quiero | Ajuste |
|---|---|
| Más o menos vibración en general | `MasterIntensity` |
| Retroceso de armas más fuerte o más suave | `RecoilStrength`, y las líneas `Gun...` para cada arma |
| Baches más o menos notorios | `TerrainStrength` y `TerrainMax` |
| Choques más o menos fuertes | `ImpactStrength` |
| Golpes menos secos, más redondos | `Overdrive = 0` |
| Quitar la vibración del motor en reposo | `IdleL = 0` y `IdleR = 0` |
| Pasos a pie más o menos notorios | `FootWalk`, `FootJog`, `FootRun` |
| Cambiar la tecla o el botón de intensidad | `ToggleKey`, `ToggleButtonMask`, `ToggleHoldMs` |
| Baches o postes sentidos del lado contrario | `RollSideSign` o `YawSideSign` en `-1` |
| Armas de TLAD o TBoGT con retroceso genérico | `WeaponMap = id:clase,id:clase` |

---

## Delay y latencia

Esto es lo que sé y lo que no.

**Lo que hace el mod.** La vibración sale de un hilo propio, separado del juego, que calcula y manda órdenes al mando hasta 125 veces por segundo, es decir, cada 8 ms como mucho. Eso no depende de los fps del juego. Para que un golpe corto se note aunque dure poco, ningún golpe dura menos de unos 28 ms, y hay una compensación (`Overdrive`) que le da un empujón extra al empezar.

**Lo que no controla el mod.** Los motores del mando tardan entre 30 y 60 ms en coger velocidad, y eso es físico. Por Bluetooth se suma el retraso de la conexión, que cambia según el mando y el adaptador. No medí la latencia total de punta a punta, así que no te doy un número.

**Si algo llega tarde o temprano:**

- Mando por Bluetooth que va con retraso: sube `SendIntervalMs` a 16.
- El golpe del arranque del motor llega antes o después del sonido: ajusta `EngineAfterRpmMs`. Solo admite retrasos, no adelantos. Si no se pueden leer las RPM, el arranque sale por tiempo fijo y se ajusta con `EngineStartDelayMs`.
- Golpes que sientes demasiado secos o duros: `Overdrive = 0`.
- Si vas con cable, normalmente no hace falta tocar nada.

---

## Pruebas con mandos

Esta tabla es para anotar qué mandos se probaron y cómo fue. Si pruebas uno, abre un issue con tus datos y lo añado.

| Mando | Resultado | Notas |
|---|---|---|
| GameSir Nova Lite 2 | Bien | |
| Redragon Juno 818 | Bien | |
| Mando de PS4 | Bien | Con DS4Windows o Steam, que lo hacen ver como XInput |

Los tres se probaron por cable, Bluetooth y 2.4G.

Probado con estos mods y herramientas:

| Mod | Resultado | Notas |
|---|---|---|
| IV-SDK .NET 1.9.1 | Bien | |

---

## Si algo no va

**No vibra nada.** Conecta el mando antes de abrir el juego. Comprueba que el archivo se llame `haptic.ivsdk.dll` y esté en `IVSDKDotNet\scripts\`. Mira que el nivel no esté en Apagada (F10 o el botón del mando).

**Mira el log.** En la carpeta del juego, junto a `GTAIV.exe`, el mod crea `haptic_diag.log`. Ahí aparece si arrancó y si pudo leer las RPM del motor (debe decir `EngineRPM=True`).

**Reportar un fallo.** Pon `LogWheels = true` en el `.ini`, repite el problema y adjunta `haptic_wheels.log` en un issue, junto con tu versión de IV-SDK .NET.

**Dos mods a la vez.** Si venías de una versión anterior con otro nombre de archivo, borra la DLL vieja de `scripts`. Si quedan dos, vibra el doble.

---

## Límites conocidos

- Solo mandos XInput, y sin vibración de gatillos.
- Los IDs de armas de los episodios TLAD y TBoGT pueden no estar reconocidos. Se arreglan con `WeaponMap`.
- Trepar y el choque contra pared a pie se detectan por movimiento, no por una señal exacta del juego. Puede fallar en casos raros, por ejemplo subiendo escaleras largas.
- El carácter de motor se asigna por modelo de vehículo. Los que no están en las listas se clasifican por tamaño.
- El juego no dice si el motor está encendido. El mod lo deduce de las RPM.

---

## Qué hay en este repositorio

| Archivo | Para qué sirve |
|---|---|
| `haptic.cs` | Todo el código del mod |
| `haptic.csproj` | Proyecto para compilarlo |
| `haptic.ini` | Configuración |
| `COMPILAR.bat` | Compila, instala en tu juego y prepara los archivos de la release |
| `haptic.ivsdk.dll` | El mod ya compilado |
| `README.md` | Esta explicación |

---

## English summary

haptic.iv is an IV-SDK .NET script that adds subtle, realistic controller rumble to GTA IV: per-weapon recoil (one kick per shot), bumps and curbs with left/right direction, a crash scale from scrape to heavy hit, engine ignition synced to the real engine RPM, a quiet idle that fades as you accelerate, per-vehicle engine character, and very light on-foot haptics. Requires GTA IV 1.0.7.0/1.0.8.0 and IV-SDK .NET, with an XInput controller. Copy `haptic.ivsdk.dll` and `haptic.ini` to `<GTA IV>\IVSDKDotNet\scripts\`. Intensity: F10, or hold a controller button (Back by default). Everything is configurable in `haptic.ini`.

---

## Historial

- **2.8** Botón del mando para cambiar la intensidad (mantener pulsado).
- **2.7** Carácter de motor por vehículo, motos más presentes, motor en reposo, vibraciones a pie.
- **2.6** Arranque detectado con las RPM reales del motor.
- **2.5 a 2.3** Ajustes del arranque, apagado al mantener el botón, lado de la puerta, perfiles de motor.
- **2.2** Forma de golpe seco, roce continuo, conducción tranquila.
- **2.1** Escala de choques, curvas que no cuentan como baches, mejor dirección izquierda y derecha.
- **2.0** Hilo háptico propio, retroceso por arma, baches a alta velocidad.

---

## Créditos y contacto

- [IV-SDK .NET](https://github.com/ClonkAndre/IV-SDK-DotNet), de ClonkAndre. Es el framework sobre el que funciona este mod.
- Mod por [grvdo](https://github.com/grvdo).

Redes y contacto:

- Instagram: [www.instagram.com/grv.do](https://www.instagram.com/grv.do)

Para errores y sugerencias, usa los issues de este repositorio.

## Licencia

Publicado bajo la [licencia MIT](LICENSE): puedes usarlo, copiarlo, modificarlo y compartirlo, también en tus propios mods, siempre que mantengas el aviso de copyright.
