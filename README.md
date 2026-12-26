# haptic.iv

Vibración háptica para mando en GTA IV. *Controller rumble / haptic vibration mod for GTA IV.*

La idea es simple: que el mando vibre cuando pasa algo y se quede tranquilo el resto del tiempo. Cada arma patea distinto, los baches se sienten de un lado o del otro, un choque no se parece a un roce, el motor vibra cuando arranca y a pie sientes los pasos. Todo es ajustable desde un archivo de texto, sin tocar el código.

Funciona como script de IV-SDK .NET. Vale cualquier mando con motor de vibración que Windows reconozca (si no lo reconoce, con DS4Windows, Steam u otro programa similar).

---

## Qué hace y dónde se siente

Una idea general antes del detalle. El mando tiene dos motores y el mod los usa distinto: el **izquierdo** (grave, pesado) lleva lo que tiene masa, como patadas, golpes y el motor del coche; el **derecho** (agudo, fino) lleva lo que es seco o fino, como chasquidos, la textura del suelo y los roces. Además, un golpe que ocurre de un lado va al motor de ese lado, y los golpes muy fuertes llenan los dos para que se sienta que te sacude.

### Armas

- Un golpe por cada disparo, no una vibración continua mientras aprietas el gatillo. Se detecta por la munición del cargador, así que funciona igual con un arma lenta que con una rápida.
- Cada arma tiene su propia forma. La pistola es seca y corta. La Desert Eagle pega más fuerte y deja un segundo golpe suave, el de la corredera. La escopeta de bombeo da una patada fuerte y, medio segundo después, el "chac-chac" del bombeo. La escopeta semiautomática pega fuerte sin ese segundo golpe. La Uzi y la MP5 son rápidas y ligeras, y la AK-47 se nota más pesada que la M4.
- El francotirador semiautomático da una coz con un golpe mecánico corto. El de cerrojo da una coz grande y después se siente el cerrojo. El lanzacohetes pega lo más fuerte y deja el escape un momento después.
- En ráfagas largas el retroceso se acumula un poco, más en las armas automáticas pesadas como la AK-47 que en las ligeras, así que el último tiro de una ráfaga se nota más que el primero.
- Al terminar de recargar hay un clic suave.
- Disparar desde el coche también vibra.

### Conducir: el suelo

- **La fuerza depende del bache.** El mod mide lo brusco que es el movimiento de las ruedas, que cambia con la altura del bache y con la velocidad. Un bache pequeño se nota mucho menos que uno grande, y el mismo bache a más velocidad pega más fuerte. A velocidad alta compensa lo que la suspensión se come, para que un bache no desaparezca solo por ir rápido.
- **Cada coche filtra distinto.** Los coches de suspensión blanda (sedanes de lujo y parecidos) suavizan los baches. Los deportivos y de suspensión dura los notan más. El resto queda en un punto medio. La moto es la que más nota el suelo, un 35 % más que un coche normal.
- **Acera y objetos no son lo mismo que un bache.** Una acera, un bordillo o un objeto bajo las ruedas se siente algo más fuerte y más seco que un bache normal. Aun así, nunca llega a la fuerza de un choque.
- **Subir una sola rueda despacio** a un bordillo se nota como un golpe suave, por la inclinación del coche.
- **De qué lado.** El golpe sale del lado de las ruedas que lo recibieron. Si pasas con la rueda izquierda por un bache, lo sientes a la izquierda. Unos instantes después sale un segundo golpe más flojo, el de la rueda trasera, que llega antes cuanto más rápido vas.
- **Asfalto liso:** casi nada. Las cuestas y subidas largas tampoco vibran.
- **Terreno irregular** (adoquín, tierra, hierba): una vibración fina y continua que va subiendo con la velocidad hasta unos 36 km/h.
- **Cambio de terreno:** cuando pasas de asfalto a algo más rugoso hay un golpecito al cruzar.
- **Curvas:** el coche se inclina al girar, pero eso no cuenta como bache. El mod lo distingue.
- Justo después de un choque, el suelo se calla medio segundo para que el choque no se tape.

### Conducir: acciones

- **Derrape:** vibra según lo que resbala el coche de lado. Un derrape pequeño casi no se nota y uno grande sí.
- **Freno de mano:** vibra, y más cuanto más rápido vas.
- **Frenazo:** solo vibra una frenada fuerte, con pulsos rápidos. Las frenadas normales no. Se mide por lo que frena el coche de verdad, así que funciona igual con el gatillo que con el teclado.
- **Ruedas patinando** al acelerar fuerte.
- **Saltos:** al aterrizar con el coche hay un golpe que depende de lo rápido que caes (empieza a notarse a partir de una caída de unos 4 m/s y llega a su máximo hacia los 12 m/s), y después un rebote de la suspensión.
- **Moto:** nota más el suelo y su motor tiene un carácter más agudo y rápido.
- **Bote:** se sienten los golpes de las olas.
- **Helicóptero:** no hay vibración de conducción.

### Choques

Hay una escala que va de un roce a un golpe fuerte, y cada nivel se nota distinto.

- **Roce** (alrededor del 18 al 40 %): vibración continua mientras sigas rozando. Se detecta también cuando rozas de lado sin frenar, por el daño que recibe el coche.
- **Golpe leve** (alrededor del 30 %), **medio** (del 50 al 75 %) y **fuerte** (del 75 al 100 %). Se decide por lo que pierdes de velocidad en un instante.
- Todos empiezan al máximo de su fuerza y caen rápido. Es un golpe seco, no una vibración que sube. Los fuertes duran más y dejan un temblor al final.
- Si sigues golpeando dentro del mismo choque, cada golpe nuevo sale más bajo que el primero.
- **Postes y esquinas:** te dicen de qué lado vino el golpe, aunque el coche no se haya movido de lado. Se deduce del giro brusco que da el coche.
- **Atropellar peatones:** un golpe inicial que va de suave a seco según la velocidad, y si pasas por encima, un segundo golpe aparte.

### Motor

- **Encender:** la vibración sale cuando empieza el sonido de arranque, no antes ni después. El juego no dice si el motor está encendido, así que el mod lee las RPM del motor y espera a que salgan de cero. Hay unas vueltas del motor de arranque y un golpe cuando el motor "pilla".
- **Si el motor ya estaba encendido** al subir (un coche que acabas de robar, o uno que dejaste encendido), no hay arranque.
- **En reposo** queda una vibración muy pequeña con el ritmo de ese motor, que se va apagando al pisar el acelerador y desaparece al coger velocidad. Solo suena si las RPM dicen que el motor gira.
- **Cada vehículo se siente distinto.** Hay perfiles para deportivos, V8 americanos, sedanes de lujo, utilitarios, camiones y furgonetas, todoterrenos y motos. Además, cada modelo tiene su propia firma en fuerza, ritmo y aspereza, así que dos coches de la misma clase tampoco se sienten igual. Los modelos que no están en las listas se clasifican por su tamaño, que se mide con la distancia entre las ruedas.
- **Apagar:** si mantienes el botón de bajar, vibra el apagado cuando el motor empieza a pararse. Si solo lo tocas, el motor sigue encendido y no vibra.

### Subir y bajar del coche

- El golpe de la puerta sale del lado por el que entras o sales.

### A pie

- **Pasos:** muy suaves, pie izquierdo en el motor izquierdo y derecho en el derecho. Van más rápidos y más fuertes cuanto más corres. Caminar es lo más flojo (alrededor del 1.5 %), trotar algo más (2.5 %) y correr un poco más (3.5 %).
- **Saltar:** un toque suave al despegar y otro al aterrizar. Los saltitos y los escalones también tienen su aterrizaje suave.
- **Trepar:** agarres alternos, izquierda y derecha, mientras subes sin saltar (vallas, escaleras, salientes).
- **Chocar contra una pared corriendo:** si pierdes mucha velocidad de golpe, se nota. Soltar el stick no cuenta, porque eso frena de forma gradual.
- **Caídas desde altura:** según la velocidad de caída, siempre suaves.
- **Roce con peatones** al pasar corriendo cerca de ellos.
- **Golpes cuerpo a cuerpo:** cuando le pegas a alguien, de puñetazo suave a golpe fuerte.

### Salud y explosiones

- **Daño recibido:** va de una herida leve a una fuerte según la vida que pierdes. Los rasguños muy pequeños se ignoran.
- **Latido:** cuando te queda poco de vida (por debajo del 35 %) empieza un latido que se acelera conforme empeoras, de unas 70 a unas 120 pulsaciones por minuto en estado crítico.
- **Explosiones:** dependen de la distancia. Muy cerca se sienten casi al máximo, y a unos 90 metros apenas un roce. Primero una onda seca y luego un retumbo grave que dura más.

---

## Requisitos y compatibilidad

| | |
|---|---|
| GTA IV | 1.0.7.0 y 1.0.8.0, que son las versiones que soporta IV-SDK .NET |
| IV-SDK .NET | Obligatorio. Versión con la que lo compilé y probé: 1.9.1 |
| .NET Framework | 4.7.2 |
| Mando | Cualquiera con motor de vibración. Si Windows no lo reconoce, usa DS4Windows, Steam u otro programa que lo haga ver como XInput |
| Sistema | Windows |

**En qué lo he probado.** En GTA IV 1.0.8.0. En GTA IV: Complete Edition todavía no lo he probado, así que ahí no te sé decir cómo va.

**Con otros mods.** Lo he usado con Gilian Pack y va bien, y funciona junto a mods como Liberty Tweaks. Ojo con los mods que sí cambian cosas del juego (manejo, suspensiones, física...): pueden afectar al funcionamiento del mod.

---

## Instalación

Hay tres formas. Elige la que te quede más cómoda.

### Opción 1: el zip listo

1. Instala [IV-SDK .NET](https://github.com/ClonkAndre/IV-SDK-DotNet) y comprueba que funciona con otro script.
2. En la sección Releases baja `haptic.iv_v1.3.zip` y extráelo.
3. Copia `haptic.ivsdk.dll` y `haptic.ini` a esta carpeta:

```
<carpeta de GTA IV>\IVSDKDotNet\scripts\
```

La carpeta de GTA IV es la que tiene `GTAIV.exe`. Si `scripts` no existe, créala.

### Opción 2: archivos sueltos

En Releases también están `haptic.ivsdk.dll` y `haptic.ini` por separado. Bájalos y cópialos a la misma carpeta de arriba.

### Opción 3: compilarlo tú

Baja `haptic.iv_codigo_v1.3.zip` de Releases (o clona el repositorio), instala el [.NET SDK](https://dotnet.microsoft.com/download) y ejecuta `COMPILAR.bat`. Te pide la carpeta de tu GTA IV una sola vez, compila, lo instala en el juego y deja los archivos de publicación en `Release_v1.3`.

### Después de instalar

Abre el juego. Debería salir el mensaje "haptic.iv v1.3 activo". El archivo tiene que llamarse exactamente `haptic.ivsdk.dll`, con un punto entre `haptic` e `ivsdk`.

### Actualizar

Reemplaza la DLL y el `.ini`. Si dejas un `.ini` de una versión muy antigua, el mod lo ignora y te avisa en pantalla.

### Desinstalar

Borra `haptic.ivsdk.dll` y `haptic.ini` de `IVSDKDotNet\scripts\`. Si quieres dejar todo limpio, borra también `haptic.cfg` y los archivos `.log` de la carpeta del juego.

---

## Cómo se usa

**Cambiar la intensidad.** Hay cuatro niveles: Apagada, Suave, Punto G y Fuerte. Puedes cambiarlos de dos formas:

- Con el teclado, pulsando F10.
- Con el mando, manteniendo pulsado un botón durante 1 segundo y algo. Por defecto es la flecha derecha de la cruceta. Lo hice de mantener para que no se active sin querer. Si prefieres otro botón poco usado, por ejemplo Back o el que cambia de arma, ponlo en `ToggleButtonMask` del `.ini` (ahí están los valores de cada botón).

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

## Si algo no va

**No vibra nada.** Asegúrate de que el mando esté conectado y que Windows lo vea. Comprueba que el archivo se llame `haptic.ivsdk.dll` y esté en `IVSDKDotNet\scripts\`. Mira que el nivel no esté en Apagada (F10 o el botón del mando).

**Mira el log.** En la carpeta del juego, junto a `GTAIV.exe`, el mod crea `haptic_diag.log`. Ahí aparece si arrancó y si pudo leer las RPM del motor (debe decir `EngineRPM=True`).

**Reportar un fallo.** Pon `LogWheels = true` en el `.ini`, repite el problema y adjunta `haptic_wheels.log` en un issue, junto con tu versión de IV-SDK .NET.

**Dos mods a la vez.** Si venías de una versión anterior con otro nombre de archivo, borra la DLL vieja de `scripts`. Si quedan dos, vibra el doble.

---

## Límites conocidos

- Los mandos que no aparecen como XInput en Windows necesitan DS4Windows, Steam o un programa similar.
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

haptic.iv is an IV-SDK .NET script that adds subtle, realistic controller rumble to GTA IV: per-weapon recoil (one kick per shot), bumps and curbs with left/right direction, a crash scale from scrape to heavy hit, engine ignition synced to the real engine RPM, a quiet idle that fades as you accelerate, per-vehicle engine character, and very light on-foot haptics. Requires GTA IV 1.0.7.0/1.0.8.0 and IV-SDK .NET, with any rumble controller (non-XInput pads work through DS4Windows, Steam or similar). Copy `haptic.ivsdk.dll` and `haptic.ini` to `<GTA IV>\IVSDKDotNet\scripts\`. Intensity: F10, or hold the D-pad right button. Everything is configurable in `haptic.ini`.

---

## Créditos y contacto

- [IV-SDK .NET](https://github.com/ClonkAndre/IV-SDK-DotNet), de ClonkAndre. Es el framework sobre el que funciona este mod.
- Mod por [grvdo](https://github.com/grvdo).

Redes y contacto:

- Instagram: [www.instagram.com/grv.do](https://www.instagram.com/grv.do)

Para errores y sugerencias, usa los issues de este repositorio.

## Licencia

Publicado bajo la [licencia MIT](LICENSE): puedes usarlo, copiarlo, modificarlo y compartirlo, también en tus propios mods, siempre que mantengas el aviso de copyright.
