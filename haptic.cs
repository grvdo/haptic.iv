// ---- Grupos de efectos: si dotnet marca error en uno, comenta su linea con // y recompila ----
#define FEAT_VEHICLE_MOTION   // derrape, baches, bordillos y lado del golpe (usa posicion, rumbo, cabeceo y balanceo del coche)
#define FEAT_FOOT             // pasos al caminar/correr
#define FEAT_PEDHIT           // atropellos y roce del coche con peatones
#define FEAT_WHEELS           // suspension por rueda: aceras, bordillos y objetos, con el lado exacto (requiere FEAT_VEHICLE_MOTION)
#define FEAT_PEDS             // roce al pasar cerca de peatones (requiere FEAT_FOOT)
// ---- Efectos nuevos (cada uno es independiente: si uno no compila, comenta SU linea) ----
#define FEAT_ENGINE           // arranque del motor, ralenti suave y acelerar en parado
#define FEAT_ACCEL            // tiron al acelerar fuerte y ruedas patinando (la patinada requiere FEAT_WHEELS)
#define FEAT_LAND             // aterrizaje del coche tras un salto y caidas a pie
#define FEAT_EXPLOSION        // explosiones cercanas, con fuerza segun la distancia
#define FEAT_HURT             // recibir disparos o golpes (te baja la vida)
#define FEAT_HEART            // latido con poca vida (requiere FEAT_HURT)
#define FEAT_MELEE            // punetazos y golpes cuerpo a cuerpo que conectan
#define FEAT_WEAPONS          // retroceso distinto segun el arma
#define FEAT_RELOAD           // clic de recarga (requiere FEAT_WEAPONS)
#define FEAT_DOORS            // portazo al subir y bajar del vehiculo
#define FEAT_VEHTYPES         // moto, helicoptero y bote, cada uno con su caracter
#define FEAT_VEHCLASS         // baches segun la suspension del coche

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using IVSDKDotNet;
using static IVSDKDotNet.Native.Natives;

namespace HapticIV
{
    /// <summary>
    /// Vibracion haptica para mando Xbox en GTA IV (IV-SDK .NET).
    /// En coche NO vibra todo el tiempo: reacciona a choques, cambios de marcha (simulados por velocidad),
    /// baches, bordillos, objetos, derrapes y frenazos, y segun el lado del golpe.
    /// F10 = cambia la intensidad general (Apagada / Suave / Punto G / Fuerte).
    /// </summary>
    public class Main : Script
    {
        const string ModVersion      = "2.8";
        const int    IniVersionNeeded = 8;      // un .ini con IniVersion menor a este es de una version anterior: se ignora y se avisa en pantalla

        // ======================= AJUSTES =======================
        static uint  ControllerIndex     = 0;      // mando preferido (0 = primero); si no esta conectado usa el primero que encuentre
        static int   DefaultProfile      = 2;      // 0 apagada, 1 suave, 2 Punto G, 3 fuerte

        // Los motores del mando no giran por debajo de cierto nivel. Estos minimos hacen que
        // cualquier valor pequeño ya se note y que luego suba de forma gradual.
        static float MotorMinLeft        = 0.12f;  // motor grave (pesado)
        static float MotorMinRight       = 0.07f;  // motor agudo (ligero)
        static float MasterIntensity     = 1.0f;   // intensidad TOTAL: 0.01 = 1% ... 1.0 = 100% (se suma al perfil de F10)
        static float StereoCross         = 0.35f;  // cuanto llega al lado contrario en un golpe lateral (0 = nada, 1 = igual que el lado del golpe)
        static float RightBoost          = 1.50f;  // el motor derecho es mas flojo; esto lo compensa para que izquierda y derecha se sientan parejas
        static float TerrainStrength     = 1.0f;   // multiplicador de baches, bordillos y texturas del suelo
        static float NoiseFloor          = 0.01f;  // por debajo de esto se considera silencio

        // ---- Motor haptico (hilo propio: la vibracion ya NO depende de los fps del juego) ----
        static float MinPulseMs          = 28f;    // un golpe dura como minimo esto (el motor del mando tarda en arrancar; antes un bache a mucha velocidad duraba 1 solo frame y no se sentia)
        static float DecayPower          = 2.2f;  // forma de la caida de cada golpe: 1 = recta; mayor = cae mas rapido (mas seco)
        static float Overdrive           = 0.4f;   // 0 = apagado. Empujon extra al arrancar el golpe y suelta antes al terminar: golpes mas secos y nitidos
        static float MotorLagLeftMs      = 40f;    // lo que tarda el motor grave en arrancar (solo para el overdrive)
        static float MotorLagRightMs     = 22f;    // lo que tarda el motor agudo
        static float SendIntervalMs      = 8f;     // 8 = hasta 125 envios/seg al mando (sube a 16 si tu mando va por Bluetooth y notas retraso)
        static string ToggleKey          = "F10";  // tecla que cambia la intensidad (nombre de tecla de Windows: F9, F11, Home...)
        static ushort ToggleButtonMask   = 0x0008; // boton del mando que cambia la intensidad MANTENIENDOLO (0x0008 = cruceta derecha). Si es una suma, hay que pulsarlos todos a la vez. 0 = desactivado
        static float ToggleHoldMs        = 1200f;  // cuanto hay que mantenerlo (ms), para que no se active sin querer

        // ---- Baches a mucha velocidad ----
        static float HighSpeedRef        = 28f;    // m/s (~100 km/h): a partir de aqui se aplica la compensacion completa
        static float HighSpeedSens       = 0.6f;   // a mucha velocidad la suspension "se come" el golpe: la sensibilidad sube hasta (1 + esto) veces
        static float HighSpeedPower      = 0.35f;   // y el bache sale mas fuerte hasta (1 + esto) veces (a mas velocidad, mas duro)
        static float PitchSpeedWeight    = 0.25f;   // a mucha velocidad el bache se nota en el cabeceo (la rueda delantera golpea primero)
        static float WheelTexGain        = 1.0f;   // textura continua del suelo medida en las ruedas (0 = apagado)
        static float CornerAccelMin      = 0.6f;    // m/s2 de aceleracion lateral: por encima se supone que es una curva (inclina el coche, no es un bache)
        static float CornerAccelFull     = 2.5f;
        static float RearEcho            = 0.65f;  // el golpe de la rueda trasera (ta-tum) llega un instante despues; 0 = apagado
        static float RearEchoMin         = 0.05f;  // solo se repite el golpe si tiene al menos esta fuerza
        static float WheelBase           = 2.7f;   // metros entre ejes: define cuanto tarda el eco (a mas velocidad, mas pegado)
        static float ShudderStrength     = 0.6f;   // temblor que sigue a un choque fuerte (0 = apagado)
        static float LandRebound         = 0.45f;  // rebote de la suspension tras un aterrizaje (0 = apagado)

        // ---- Escala de intensidad (0..1 = 0..100%) ----
        // textura del suelo < 10% | baches y bordillos: tope TerrainMax | roce 18-40% | golpe leve 30% | medio 50-75% | fuerte 75-100%
        static float TerrainMax          = 0.30f;  // tope de CUALQUIER bache, bordillo o rugosidad: asi un choque siempre destaca. 1 = sin tope
        static float CornerSuppress      = 0.90f;  // cuanto se apagan los baches durante una curva (0 = nada, 1 = por completo)
        static float ImpactTailMs        = 420f;   // cuanto tarda en apagarse un choque FUERTE (los leves duran menos)
        static float ImpactHoldMs        = 0f;    // un choque fuerte se mantiene al maximo este tiempo antes de caer
        static float ImpactQuietMs       = 500f;   // tras un choque el suelo se calla este tiempo para que el choque no se tape
        static float ImpactRetriggerMs   = 300f;   // un mismo choque no se repite dentro de este tiempo (salvo que se haga mas fuerte)
        static float SideSharpness       = 0.60f;  // <1 hace el lado mas decidido (un golpe medio de lado ya se nota de ese lado); 1 = lineal
        static float YawSideMin          = 25f;    // grados/seg de giro brusco del coche tras un golpe para saber de que lado vino (postes, esquinas)
        static float YawSideSign         = 1f;     // pon -1 si los golpes de esquina (postes) los sientes del lado contrario
        static float OverdriveMaxBoost   = 0.30f;  // el empujon del overdrive nunca suma mas que esto (los golpes flojos siguen siendo flojos)

        // ---- Forma del golpe: PUM (empieza al maximo y cae rapido), nunca "sube y se mantiene" ----
        static float ImpactFastMs        = 50f;    // para detectar el choque en el primer instante se mira la caida de velocidad en esta ventana...
        static float ImpactPredict       = 2.0f;   // ...y se proyecta hacia delante (x esto): el golpe sale con su fuerza final de golpe, no creciendo
        static float ImpactEpisodeMs     = 1200f;  // golpes seguidos dentro de este tiempo son del mismo choque...
        static float FollowUpMax         = 0.65f;  // ...y cada uno sale como maximo a esta fraccion del golpe inicial
        static float ScrapeL             = 0.45f;  // roce continuo (rozar una pared): mientras siga el roce vibra constante. Grave
        static float ScrapeR             = 0.90f;  // agudo
        static float ScrapeTau           = 0.35f;  // seg que tarda en apagarse el roce cuando se separa

        // ---- Conduccion tranquila: la suspension se come lo normal ----
        static float BumpBaseline        = 1.0f;   // un bache solo cuenta si supera el movimiento habitual del coche (curvas, frenadas, carretera irregular)
        static float SurfaceJump         = 0.12f;  // cambio de terreno (asfalto a adoquin, a tierra...): cuanto debe subir la rugosidad
        static float SurfacePulse        = 0.10f;  // y el golpecito que se siente al cruzar el cambio

        // ---- Arranque del motor ----
        static float EngineSettleBoost   = 0.5f;   // al encender, el ralenti empieza (1 + esto) veces mas fuerte...
        static float EngineSettleMs      = 900f;  // ...y se asienta hasta el ralenti normal en este tiempo. Con la velocidad se desvanece (IdleFadeSpeed)
        static int   EngineSync          = 1;      // 1 = el arranque se sincroniza con la PUERTA por la que entras (GTA IV no dice si el motor esta encendido, pero si el estado de las puertas). 0 = por tiempo fijo
        static int   EngineIgnitionAt    = 1;      // 1 = el arranque sale cuando la puerta SE CIERRA; 0 = cuando se abre
        static float EngineAfterDoorMs   = 520f;   // ms entre la puerta (cerrada o abierta, segun lo anterior) y el arranque
        static float RpmOnThreshold      = 0.02f;  // RPM del motor (EngineRPM del vehiculo) por encima de esto = el motor esta girando. Es la misma señal que dispara el sonido de arranque
        static float EngineAfterRpmMs    = 0f;     // ms de retraso (o adelanto con 0) entre que las RPM salen de 0 y la vibracion. Sube si te llega antes que el sonido
        static float RpmOffFraction      = 0.6f;   // al apagar: el motor cuenta como apagandose cuando sus RPM caen por debajo de esta fraccion de las que tenia al pulsar bajar
        static float DoorOpenRatio       = 0.25f;  // la puerta cuenta como abierta por encima de este valor (0 cerrada, 1 abierta del todo)
        static float DoorClosedRatio     = 0.06f;  // ...y como cerrada por debajo de este
        static float ExitHoldMs          = 450f;   // al bajar: si mantienes el boton esto o mas (o hasta bajar), el motor se APAGA; si solo lo tocas, sigue encendido
        static float EngineOffL          = 0.14f, EngineOffR   = 0.06f;   // vibracion al apagar el motor (se multiplica por el perfil del coche)
        static float EngineStartDelayMs  = 530f;    // si no se puede leer el estado del motor (o EngineSync = 0): ms desde que te sientas hasta el arranque
        static int   EngineCrankCount    = 2;      // vueltas del motor de arranque antes de que el motor "pille" (0 = solo el golpe de encendido)
        static float EngineCrankGapMs    = 130f;   // ms entre vueltas del motor de arranque

        // Perfil de motor segun el coche: { arranque grave, arranque agudo, ralenti grave, ralenti agudo, ritmo del ralenti, vueltas del arranque } (multiplicadores)
        static readonly float[] EngDefault = { 1.0f, 1.0f, 1.0f, 1.0f, 1.00f, 1.0f };
        static readonly float[] EngSport   = { 1.1f, 1.3f, 1.2f, 1.5f, 1.30f, 0.8f };   // deportivos: motor fino, nervioso y agudo
        static readonly float[] EngMuscle  = { 1.8f, 1.0f, 1.9f, 1.1f, 0.80f, 1.0f };   // V8 americanos: grave, "lumpy", mucho par
        static readonly float[] EngLuxury  = { 0.6f, 0.5f, 0.4f, 0.4f, 1.00f, 0.8f };   // sedanes de lujo: casi no se nota
        static readonly float[] EngCompact = { 0.6f, 0.9f, 0.7f, 1.2f, 1.20f, 1.3f };   // utilitarios: poca fuerza, zumbon, arranca con esfuerzo
        static readonly float[] EngHeavy   = { 2.0f, 0.7f, 2.2f, 0.8f, 0.65f, 1.5f };   // camiones y furgonetas diesel: grave, lento y pesado
        static readonly float[] EngBike    = { 1.6f, 2.6f, 1.5f, 2.8f, 1.90f, 0.8f };   // motos: agudas, rapidas y se notan mucho mas que un coche
        static readonly float[] EngSuv     = { 1.3f, 0.9f, 1.4f, 1.0f, 0.90f, 1.1f };   // todoterrenos y pickups: V8 grande y suave
        static readonly float[][] EngTable = { EngSport, EngMuscle, EngLuxury, EngCompact, EngHeavy, EngSuv };
        static float EngineSignature     = 0.30f;  // cada modelo tiene su propia "firma": fuerza hasta +-esta fraccion y ritmo hasta +-0.6 de ella (dos coches de la misma clase tampoco suenan igual). 0 = solo por clase
        static float IdleThrottleTau     = 0.18f;  // seg que tarda el ralenti en desvanecerse al pisar el acelerador (y en volver al soltarlo)
        static Dictionary<uint, int> engClassOf = new Dictionary<uint, int>();

        // ---- Bajar del coche ----
        static ushort ExitButtonMask     = 0x8000; // boton del mando que baja del coche (Y = 0x8000). El motor empieza a bajar en cuanto lo pulsas
        static string ExitKey            = "F";    // tecla que baja del coche
        static float ExitMaxSpeed        = 3f;     // m/s: solo cuenta como "bajar" si vas casi parado
        static float ExitFadeMs          = 800f;   // el motor se desvanece en este tiempo mientras el personaje baja

        // ---- Choques ----
        static float ImpactStrength      = 1.0f;   // multiplicador general de los choques
        static int   ImpactWindowMs      = 120;    // la caida de velocidad se mide en esta ventana (independiente de los fps)
        static float ImpactMinDrop       = 1.8f;   // m/s perdidos en la ventana para contar como golpe
        static float ImpactFullDrop      = 12.0f;  // m/s perdidos = fuerza maxima
        static float ImpactMinPower      = 0.30f;  // fuerza de un choque leve
        static float ImpactCurve         = 0.8f;    // 1 = la fuerza crece en linea recta con la velocidad del choque; menor = los choques medios ya se notan mas
        static float ImpactMaxPower      = 1.00f;  // fuerza de un choque fuerte
        static float DamageFull          = 150f;   // daño al coche (de 1000) que da fuerza maxima
        static float DamageMinPower      = 0.18f;  // roce / daño leve
        static float DamageMaxPower      = 0.40f;  // daño fuerte (si hay choque, manda el choque)

        // ---- Cambios de marcha (simulados por velocidad, el juego no da la marcha real) ----
        static readonly float[] GearSpeeds = { 7f, 14f, 22f, 31f, 40f };   // m/s en que "cambia" de marcha
        static float GearKickUp          = 0f;  // tiron al subir de marcha acelerando
        static float GearKickDown        = 0f;  // al bajar de marcha
        static float GearHysteresis      = 1.2f;   // evita rebotes cerca del limite

        // ---- Terreno, baches, bordillos y objetos (siempre MUY por debajo de un choque) ----
        // Jerarquia de fuerza: choque > derrape/frenazo > bache > bordillo > textura
        static float TextureLeft         = 0.04f;  // textura continua del suelo (adoquin, tierra, hierba irregular): motor grave
        static float TextureRight        = 0.07f;  // textura continua del suelo: motor agudo
        static float BumpSpeedFloor      = 0.15f;  // fuerza de un bache a muy poca velocidad respecto a uno rapido (menor = a poca velocidad casi no se siente)
        static float TextureFloor        = 0.16f;  // por debajo de esto el asfalto liso no vibra
        static float BumpMin             = 0.05f;  // fuerza minima de un bache (todos los coches)
        static float BumpGainSoft        = 0.08f;  // maximo de bache: suspension buena o de gran recorrido
        static float BumpGainDefault     = 0.14f;  // maximo de bache: coche normal
        static float BumpGainStiff       = 0.20f;  // maximo de bache: suspension dura (deportivos, motos)
        static float BumpThreshold       = 0.30f;  // sensibilidad de los baches: menor = detecta baches mas pequeños
        static float BumpCurve           = 1.6f;   // >1 = baches pequeños mucho mas suaves que los grandes
        static float BumpDeadzone        = 0.08f;  // ruido de fondo que se ignora
        static float ObstacleThreshold   = 0.15f;  // por encima de esto el golpe se trata como bordillo/objeto (se nota mas que un bache)
        static float ObstacleGain        = 0.2f;  // fuerza de bordillos/objetos (sigue siendo menor que un choque)
        // Suspension por rueda (aceras, bordillos, objetos): mira como sube cada rueda respecto a las demas
        static float WheelDead           = 0.5f;   // m/s de diferencia entre ruedas que se ignoran (ruido del suelo)
        static float WheelFull           = 2.5f;   // m/s de diferencia = fuerza maxima
        static float WheelGain           = 0.25f;  // fuerza maxima de una acera/objeto (menor que un choque)
        static bool  LogWheels           = false;   // escribe haptic_wheels.log en la carpeta del juego (para calibrar; ponlo en false cuando todo funcione)
        static float ClimbGain           = 0.12f;  // fuerza maxima al subir UNA rueda a un objeto/bordillo despacio
        static float ClimbMaxSpeed       = 30f;    // m/s: por encima de esto solo cuentan los baches rapidos. (v1 = 8: ahi se apagaba la vibracion al subir un poco la velocidad)
        static float ClimbDeadDeg        = 0.35f;  // grados de inclinacion lateral que se ignoran
        static float ClimbFullDeg        = 2.2f;   // grados que dan la fuerza maxima
        static float RollFullDeg         = 1.5f;   // balanceo rapido (grados) = suelo muy irregular
        static float VertDeadZone        = 0.5f;   // m/s de movimiento vertical que se ignoran (aqui entran las cuestas)
        static float VertFull            = 1.5f;   // m/s de movimiento vertical rapido = suelo muy irregular
        static float TextureSpeedFull    = 10f;    // velocidad desde la que la textura se nota completa
        static float PitchWeight         = 0.0f;   // cuenta la inclinacion adelante/atras (0 = ignorarla, asi las cuestas no vibran)
        static float RollSideSign        = -1f;    // si el LADO de los baches sale invertido, cambialo a 1

        // ---- Derrape y frenazo ----
        static float SkidMinLateral      = 2.0f;
        static float SkidFullLateral     = 8.0f;
        static float SkidLeft            = 0.06f;
        static float SkidRight           = 0.18f;
        // Freno de mano: botones del mando (A = 0x1000, RB = 0x0200, X = 0x4000, B = 0x2000) y barra espaciadora del teclado
        static ushort HandbrakePadMask   = 0x1000 | 0x0200;   // botones del mando = freno de mano (suma: A=0x1000, RB=0x0200, X=0x4000, B=0x2000)
        static float  HandbrakeFullSpeed = 14f;
        static float BrakeHz             = 14f;
        static float BrakeSoftLeft       = 0f;  // frenazo normal: grave
        static float BrakeSoftRight      = 0f;  // frenazo normal: agudo
        static float BrakeStrongLeft     = 0.05f;  // frenazo fuerte: grave
        static float BrakeStrongRight    = 0.18f;  // frenazo fuerte: agudo
        static float BrakeDecelMin       = 4.5f;   // m/s2 de frenada real a partir de los cuales se nota
        static float BrakeDecelFull      = 8.0f;   // m/s2 = frenada a fondo

        // ---- Disparos: ver mas abajo "Retroceso por arma" ----
        static float RecoilStrength      = 1.0f;   // multiplicador de TODOS los retrocesos

        // ---- Pasos (a pie) y roce con peatones ----
        static float StepLeft            = 0.03f;   // (ya no se usa: los pasos usan los valores Foot... de abajo)
        // Pasos a pie: pie izquierdo = motor izquierdo, pie derecho = motor derecho. Cada forma de moverse tiene su fuerza y su duracion.
        static float WalkMaxSpeed        = 3.0f;    // m/s: por debajo = caminar
        static float JogMaxSpeed         = 5.0f;    // m/s: por debajo = trotar; por encima = correr (el log haptic_wheels.log apunta "PASO tipo=.. vel=.." para calibrar)
        static float FootWalk            = 0.015f;      // pasos al caminar - DESACTIVADO (antes 0.01)
        static float FootJog             = 0.025f;      // al trotar - DESACTIVADO (antes 0.02)
        static float FootRun             = 0.035f;      // al correr - DESACTIVADO (antes 0.03)
        static int   FootWalkMs          = 120;     // duracion de cada paso
        static int   FootJogMs           = 95;
        static int   FootRunMs           = 75;
        static float JumpPower           = 0.05f;  // despegue al saltar (muy suave)
        static float JumpMinVz           = 1.8f;   // m/s hacia arriba para que cuente como salto
        static float LandSoftMinVz       = 2.5f;   // m/s de caida desde los que se nota un aterrizaje suave (saltos y escalones)
        static float LandSoftMax         = 0.10f;  // fuerza de ese aterrizaje suave
        static float ClimbAmp            = 0.04f;  // trepar (vallas, escaleras, salientes): agarres alternos izquierda/derecha
        static float ClimbVzMin          = 0.7f;   // m/s subiendo, sin saltar
        static float ClimbStepMs         = 380f;   // ms entre agarres
        static float WallBumpMinDrop     = 3.0f;   // m/s que pierdes de golpe corriendo (choque contra pared, objeto) en ~0.1 s
        static float WallBumpMin         = 0.06f;  // choque a pie suave...
        static float WallBumpMax         = 0.20f;  // ...y el mas fuerte
        static float FootRightBoost      = 1.0f;    // refuerzo del pie derecho (1.0 = igual que el izquierdo; asi todo queda entre 1% y 3%)
        static float StepRight           = 0.09f;
        static float PedRadius           = 1.8f;
        static float PedMinSpeed         = 2.5f;
        static float PedBrushLeft        = 0.03f;
        static float PedBrushRight       = 0.07f;
        static float PedHitStrength      = 1.0f;   // multiplicador general de atropellos
        static float PedHitMin           = 0.08f;  // golpe inicial al atropellar despacio
        static float PedHitMax           = 0.65f;  // golpe inicial al atropellar rapido
        static float PedOverMin          = 0.08f;  // pasar sobre el cuerpo, despacio
        static float PedOverMax          = 0.4f;  // pasar sobre el cuerpo, rapido
        static int   PedSearchFlagA      = 1;
        static int   PedSearchFlagB      = 1;

        // ---- Id de armas (eWeaponType de GTA IV; si alguno no coincide, mira "ARMA id=.." en haptic_wheels.log (LogWheels = true) y cambialo aqui) ----
        static int WidPistol = 7, WidDeagle = 9, WidShotgunA = 10, WidShotgunB = 11, WidSmgA = 12, WidSmgB = 13;
        static int WidRifleA = 14, WidRifleB = 15, WidSniperA = 16, WidSniperB = 17, WidRocket = 18;
        // Armas de otros DLC o ids que no estan arriba: "id:clase,id:clase". Clases: pistola, deagle, escopeta, combate, uzi, mp5, ak47, m4, francotirador, cerrojo, cohete, generica
        static string WeaponMap = "";

        // ---- Retroceso por arma ----
        // Cada arma: { motor grave, motor agudo, cola (ms), intervalo entre tiros (ms), acumulacion en rafaga (0..1),
        //              2o golpe grave, 2o golpe agudo, retraso del 2o golpe (ms) }
        // El 2o golpe es mecanico: corredera, bombeo de la escopeta, cerrojo del francotirador, escape del cohete.
        static readonly float[] GunPistol        = { 0.34f, 0.62f,  75f,  260f, 0.0f, 0.00f, 0.00f,   0f };   // pistola: seco y corto
        static readonly float[] GunDeagle        = { 0.60f, 0.78f, 130f,  480f, 0.0f, 0.12f, 0.22f, 110f };   // Desert Eagle: golpe fuerte + corredera
        static readonly float[] GunShotgunPump   = { 0.90f, 0.68f, 190f,  900f, 0.0f, 0.34f, 0.46f, 470f };   // escopeta de bombeo: patada pesada + "chac-chac"
        static readonly float[] GunShotgunCombat = { 0.80f, 0.62f, 150f,  450f, 0.25f, 0.00f, 0.00f,   0f };   // escopeta semiautomatica
        static readonly float[] GunUzi           = { 0.18f, 0.50f,  46f,   70f, 0.6f, 0.00f, 0.00f,   0f };   // Micro Uzi: muy rapida y ligera
        static readonly float[] GunMp5           = { 0.24f, 0.50f,  54f,   85f, 0.5f, 0.00f, 0.00f,   0f };   // MP5: rafaga controlada
        static readonly float[] GunAk47          = { 0.46f, 0.62f,  66f,  110f, 0.7f, 0.00f, 0.00f,   0f };   // AK-47: pesada, cada tiro se nota
        static readonly float[] GunM4            = { 0.34f, 0.56f,  58f,   95f, 0.6f, 0.00f, 0.00f,   0f };   // M4: mas suave y fina que la AK
        static readonly float[] GunSniperSemi    = { 0.78f, 0.50f, 170f,  430f, 0.0f, 0.10f, 0.18f, 140f };   // francotirador semiautomatico
        static readonly float[] GunSniperBolt    = { 0.95f, 0.55f, 230f, 1200f, 0.0f, 0.30f, 0.40f, 520f };   // francotirador de cerrojo: coz + "clac" del cerrojo
        static readonly float[] GunRocket        = { 1.00f, 0.60f, 380f, 1500f, 0.0f, 0.38f, 0.24f, 150f };   // lanzacohetes: golpe enorme + escape
        static readonly float[] GunGeneric       = { 0.30f, 0.60f,  70f,  220f, 0.3f, 0.00f, 0.00f,   0f };   // cualquier otra arma
        static readonly float[][] GunTable = { GunPistol, GunDeagle, GunShotgunPump, GunShotgunCombat, GunUzi, GunMp5, GunAk47, GunM4, GunSniperSemi, GunSniperBolt, GunRocket, GunGeneric };
        static Dictionary<int, int> weaponMapUser = new Dictionary<int, int>();
        static float ReloadL             = 0.1f, ReloadR       = 0.14f;   // clic al terminar de recargar

        // ---- Motor, aceleracion y vehiculos ----
        static float EngineStartL        = 0.10f, EngineStartR  = 0.05f;   // arranque (primer giro)
        static float EngineStart2L       = 0.06f, EngineStart2R = 0.03f;   // el motor "pilla"
        static int   EngineStart2DelayMs = 380;
        static float IdleL               = 0.012f, IdleR        = 0.03f;   // ralenti en reposo: muy sutil, se desvanece al acelerar
        static float IdleFadeSpeed       = 2.5f;     // m/s: el ralenti se va apagando poco a poco hasta esta velocidad (antes se cortaba de golpe a 3)
        static float IdleHz              = 9f;
        static float RevR                = 0f;                             // acelerar en parado - DESACTIVADO (antes 0.07)
        static float AccelMin            = 3.5f;   // m/s2 de aceleracion a partir de los cuales hay tiron
        static float AccelFull           = 7.0f;
        static float AccelPushL          = 0f,    AccelPushR    = 0f;      // tiron al acelerar fuerte
        static float SpinL               = 0.05f, SpinR         = 0.14f;   // ruedas patinando al acelerar
        static float DoorInL             = 0.14f, DoorInR       = 0.06f;   // portazo al subir
        static float DoorOutL            = 0.1f, DoorOutR      = 0.04f;   // portazo al bajar
        static float BikeBuzzL           = 0f, BikeBuzzR     = 0f;   // moto: zumbido del motor (crece con la velocidad)
        static float BikeHz              = 17f;
        static float BikeTexGain         = 1.35f;  // la moto nota mas el suelo
        static float BoatL               = 0f, BoatSpeedGain = 0f;   // bote: motor grave
        static float BoatHz              = 7f;
        static float BoatChopGain        = 0.18f;  // bote: maximo del golpeteo de las olas
        static float HeliL               = 0f, HeliR         = 0f;   // helicoptero: rotor
        static float HeliSpeedGain       = 0f;
        static float HeliHz              = 11f;
        static float EngineHumL         = 0f, EngineHumR    = 0f;   // rumor del motor al acelerar: sube con las revoluciones (0 = apagado)


        // ---- Saltos, caidas y explosiones ----
        static float LandMinVz           = 4.0f;   // m/s de caida con el coche para notar el aterrizaje
        static float LandFullVz          = 12.0f;
        static float LandMinPower        = 0.1f;  // aterrizaje
        static float LandMaxPower        = 0.55f;  // aterrizaje
        static float FallMinVz           = 6.0f;   // m/s de caida a pie
        static float FallFullVz          = 12.0f;  // caida a pie
        static float FallMinPower        = 0.05f;  // caída a pie
        static float FallMaxPower        = 0.30f;  // caída a pie
        static readonly float[] ExplRadius = { 8f, 16f, 32f, 56f, 90f };          // metros (de cerca a lejos)
        static readonly float[] ExplPower  = { 0.95f, 0.70f, 0.45f, 0.25f, 0.10f }; // fuerza segun la distancia
        static float ExplRightShare      = 0.75f;  // el agudo vibra menos en una explosion
        static float ExplDecay           = 1.3f;   // cuanto dura el retumbo (menor = mas largo)
        static int   ExplCooldownMs      = 1200;   // cooldown

        // ---- Daño recibido, latido y cuerpo a cuerpo ----
        static float HurtMin             = 0.15f;  // herida leve
        static float HurtMax             = 0.7f;  // herida fuerte
        static float HurtDropMin         = 3f;     // vida perdida que se ignora
        static float HurtDropFull        = 50f;    // vida perdida = fuerza maxima
        static float HeartL              = 0.16f, HeartR        = 0.16f;  // latido
        static float HeartLow            = 0.35f;  // el latido empieza por debajo de este % de vida
        static float HeartBpmLow         = 70f;
        static float HeartBpmCrit        = 120f;
        static float MeleeMinL           = 0.18f, MeleeMaxL     = 0.5f;  // motor grave: de punetazo suave a golpe maximo
        static float MeleeMinR           = 0.14f, MeleeMaxR     = 0.4f;  // motor agudo: de punetazo suave a golpe maximo
        static float MeleeRadius         = 2.0f;   // alcance del golpe cuerpo a cuerpo (m)
        static int   MeleeCooldownMs     = 300;    // cooldown

        // Cuanto duran los golpes (mayor = mas cortos)
        static float PulseDecayPerSecond = 4.0f;   // choques, daño, disparos
        static float FastDecayPerSecond  = 9.0f;   // pasos, baches, marchas, roce
        // =======================================================

        // Perfiles: Suave = 10, Punto G = 33 (el punto de partida, con los valores de arriba tal cual), Fuerte = 95.
        // Los valores de arriba son los del Punto G, asi que se multiplican por 10/33, 1 y 95/33.
        static readonly float[]  ProfileScale = { 0.0f, 10f / 33f, 1.0f, 95f / 33f };
        static readonly string[] ProfileName  = { "Apagada", "Suave", "Punto G", "Fuerte" };

        // ---------- XInput ----------
        [StructLayout(LayoutKind.Sequential)]
        struct XINPUT_VIBRATION { public ushort wLeftMotorSpeed; public ushort wRightMotorSpeed; }

        [StructLayout(LayoutKind.Sequential)]
        struct XINPUT_GAMEPAD
        {
            public ushort wButtons;
            public byte bLeftTrigger;
            public byte bRightTrigger;
            public short sThumbLX;
            public short sThumbLY;
            public short sThumbRX;
            public short sThumbRY;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct XINPUT_STATE { public uint dwPacketNumber; public XINPUT_GAMEPAD Gamepad; }

        struct SpeedSample { public long t; public float v; }

        [DllImport("xinput1_4.dll", EntryPoint = "XInputSetState")]
        static extern uint SetState14(uint index, ref XINPUT_VIBRATION vib);
        [DllImport("xinput9_1_0.dll", EntryPoint = "XInputSetState")]
        static extern uint SetState910(uint index, ref XINPUT_VIBRATION vib);
        [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")]
        static extern uint GetState14(uint index, out XINPUT_STATE state);
        [DllImport("xinput9_1_0.dll", EntryPoint = "XInputGetState")]
        static extern uint GetState910(uint index, out XINPUT_STATE state);

        static bool use910;
        static uint pad = ControllerIndex;                    // mando en uso (se cambia solo si el elegido no esta conectado)
        static int  padNextScan = Environment.TickCount;      // la busqueda de mando se hace como mucho 1 vez por segundo

        static uint GetState(uint index, out XINPUT_STATE st)
        {
            return use910 ? GetState910(index, out st) : GetState14(index, out st);
        }

        // ---------- Estado ----------
        readonly object sync = new object();
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly List<SpeedSample> hist = new List<SpeedSample>();

        long  lastTickMs;
        bool  vibrating;
        Keys  toggleKey = Keys.F10;
        static bool iniOutdated;
        long  lastEchoMs;
        float episodePeak, scrapeAmt, scrapePhase, texBase, roughSlow;
        long  lastSurfMs, engOnMs;
        bool  engWait, engWaitNative;             // esperando a que el motor encienda de verdad
        long  engIgniteAt, engWaitSince, engSettleStart, engPollAt, exitStartMs;
        int   engState = -1;                      // 1 encendido, 0 apagado, -1 no se sabe
        float[] engMul = new float[] { 1f, 1f, 1f, 1f, 1f, 1f };              // perfil de motor del coche actual
        Keys  exitKey = Keys.F;
        bool  doorSeenOpen, doorClosed, exitOffDone, footPosValid, rpmAvail, rpmEdge;
        float rpmAtPress = -1f;
        long  exitHoldStart, lastTapMs;
        int   lastTapCar, doorLog;
        float lastFootX, lastFootY, lastDoorLog = -1f;
        float idleThr, rpmLive, revLiveDummy, engRough, footSpd0; bool rpmLiveOk;
        long  footSpd0T, lastWallMs, nextClimbMs; int climbIdx;
        static System.Reflection.MethodInfo engOnMethod;
        static bool engProbed;
        float lastImpactPower;                    // fuerza del ultimo choque
        float pendShudP, pendShudSide;            // temblor que se lanza al final de la ventana del choque, con la fuerza maxima alcanzada
        long  pendShudAt;
        float lpYaw, yawHint;                     // giro brusco del coche: dice de que lado vino un golpe de esquina
        long  yawHintTime;
        int   profile = DefaultProfile;
        bool  keyWasDown, padHoldFired;
        long  padHoldStart;
        float curLt, curRt;     // gatillos de este frame

        // nuevos efectos
        float lpAccel, prevSpeed;        // aceleracion real del vehiculo (m/s2, suavizada)
        long  lastImpactMs;              // ultimo choque (para no confundirlo con una frenada)
        float bumpGain = BumpGainDefault;// maximo de bache del vehiculo actual
        long  engStart1, engStart2;      // arranque del motor (instantes programados)
        long footStartL, footStartR; float footAmpL, footAmpR; int footDurL, footDurR; int lastGait = -1;
        bool hbWasOn;
        static ushort padButtons;
        float idlePhase, vehPhase;       // ondulacion del ralenti / motor de moto, bote y helicoptero
        bool  wasAir;  float airMinVz;   // salto del coche
        bool  footWasAir, hadFootZ;  float footZ, footMinVz;   // caida a pie
        float explL, explR;              // retumbo de explosion (decae despacio)
        long  explCooldownUntil;
        float prevHp, hpMax;  bool hadHp;                       // vida del jugador
        float heartPhase;  bool heartDub;
        int   meleeTarget;  float meleePrevHp;  long meleeLastMs;

        // vehiculo
        bool  hadCar;
        int   prevCar;
        uint  prevHealth;
        int   gear;
        float phaseBrake;
        float sideHint;         // de que lado vino el ultimo golpe: -1 izquierda, +1 derecha
        long  sideHintTime;
#if FEAT_VEHICLE_MOTION
        float prevX, prevY, prevZ, prevVx, prevVy;
        float lpPitch, lpRoll, lpRollSlow, lpVz;
        float roughSmooth, emaRoll;
        float prevHeading, cornerAmt;   // giro del coche: la inclinacion en curva NO es un bache
#endif
#if FEAT_FOOT
        float stepPhase;
        int   stepIndex;
#endif
#if FEAT_PEDHIT
        readonly Dictionary<int, long> pedTouch = new Dictionary<int, long>();
        long pedPruneMs;
#endif
        int   logLines;
        static readonly string LogPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "haptic_wheels.log");
        void WLog(string msg)
        {
            if (!LogWheels || logLines > 600) return;
            logLines++;
            try { File.AppendAllText(LogPath, DateTime.Now.ToString("HH:mm:ss.fff") + "  " + msg + "\r\n"); } catch { }
        }
#if FEAT_WHEELS
        readonly float[] wH = new float[8], wPrev = new float[8], wRate = new float[8], wSideArr = new float[8];
        bool  wPrevValid, wPrevWorld;
        long  wLastUpdateMs, wheelSideTime, wheelAliveUntil;
        float wheelSide;
        float wheelK, wheelLockSlip;   // calibracion de la velocidad de rueda y bloqueo al frenar
        float wheelSpinAmt;            // ruedas patinando al acelerar (0..1)
        float wheelRough, wheelTex;    // rugosidad del suelo medida en las ruedas (sirve a cualquier velocidad)
#endif

        public Main()
        {
            Initialized  += OnInitialized;
            Tick         += OnTick;
            Uninitialize += OnUninitialize;
        }


        // ======================= MOTOR HAPTICO =======================
        // Corre en su propio hilo (~250 Hz) y NO depende de los fps del juego. El tick del juego solo avisa de
        // eventos (Fx) y de los niveles continuos (layer*). Aqui se les da forma de onda (ataque, caida), se mezclan,
        // se compensa la inercia del motor del mando (overdrive) y se manda a XInput.
        struct Ev { public double t0, atk, hold, dec; public float pl, pr; public bool on; }
        const int MaxEv = 64;
        readonly Ev[] evs = new Ev[MaxEv];
        float layerL, layerR, layerIdleL, layerIdleR;   // niveles continuos (terreno, derrape, frenazo...) que escribe el tick
        System.Threading.Thread hapticThread;
        volatile bool hapticRun;
        bool   threadOk;
        double stepPrevMs;
        float  mdlL, mdlR;                              // modelo de la velocidad de cada motor (overdrive)
        ushort lastSentL, lastSentR;
        double lastSendMs;

        [DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint ms);
        [DllImport("winmm.dll")] static extern uint timeEndPeriod(uint ms);

        double NowMs() { return clock.Elapsed.TotalMilliseconds; }

        void StartHaptics()
        {
            try
            {
                hapticRun = true;
                stepPrevMs = NowMs();
                hapticThread = new System.Threading.Thread(HapticLoop);
                hapticThread.IsBackground = true;
                hapticThread.Name = "haptic.iv";
                hapticThread.Priority = System.Threading.ThreadPriority.AboveNormal;
                hapticThread.Start();
                threadOk = true;
            }
            catch (Exception ex)
            {
                threadOk = false;
                Diag("No se pudo crear el hilo haptico: " + ex.Message);
            }
        }

        void StopHaptics()
        {
            hapticRun = false;
            try { if (hapticThread != null && hapticThread.IsAlive) hapticThread.Join(300); } catch { }
            Send(0, 0);
        }

        void HapticLoop()
        {
            bool timerRaised = false;
            try { timeBeginPeriod(1); timerRaised = true; } catch { }   // Sleep() preciso (sin esto dormir dura ~15 ms)
            while (hapticRun)
            {
                try { HapticStep(); }
                catch (Exception ex)
                {
                    Diag("ERROR en el motor haptico: " + ex.GetType().Name + ": " + ex.Message);
                    System.Threading.Thread.Sleep(50);
                }
                System.Threading.Thread.Sleep(3);
            }
            if (timerRaised) { try { timeEndPeriod(1); } catch { } }
        }

        /// <summary>Un golpe con forma de onda: sube en atkMs, se mantiene holdMs y cae en decMs. delayMs = lo programa para mas tarde.</summary>
        void Fx(float pl, float pr, float atkMs, float holdMs, float decMs, float delayMs)
        {
            if (pl <= 0.0005f && pr <= 0.0005f) return;
            if (pl > 1f) pl = 1f;
            if (pr > 1f) pr = 1f;
            if (atkMs < 1f) atkMs = 1f;
            if (decMs < 1f) decMs = 1f;
            float total = atkMs + holdMs + decMs;
            if (total < MinPulseMs) decMs += MinPulseMs - total;   // el motor necesita tiempo: ningun golpe dura menos que esto
            double t0 = NowMs() + delayMs;
            lock (sync)
            {
                int slot = 0;
                float worst = float.MaxValue;
                for (int i = 0; i < MaxEv; i++)
                {
                    if (!evs[i].on) { slot = i; break; }
                    float sc = Math.Max(evs[i].pl, evs[i].pr);
                    if (sc < worst) { worst = sc; slot = i; }
                }
                evs[slot].t0 = t0;
                evs[slot].atk = atkMs;
                evs[slot].hold = holdMs;
                evs[slot].dec = decMs;
                evs[slot].pl = pl;
                evs[slot].pr = pr;
                evs[slot].on = true;
            }
        }

        /// <summary>Calcula lo que deben hacer los dos motores AHORA y lo manda al mando. Se llama ~250 veces por segundo.</summary>
        void HapticStep()
        {
            double now = NowMs();
            ushort sendL = 0, sendR = 0;
            bool doSend = false;

            lock (sync)
            {
                double dtMs = now - stepPrevMs;
                stepPrevMs = now;
                if (dtMs < 0.5) dtMs = 0.5;
                if (dtMs > 60.0) dtMs = 60.0;

                // Si el juego no manda ticks (pausa, menu, cargando) se silencia todo
                if (now - lastTickMs > 150.0)
                {
                    for (int i = 0; i < MaxEv; i++) evs[i].on = false;
                    layerL = layerR = layerIdleL = layerIdleR = 0f;
                }

                // Golpes: cada uno con su envolvente; entre varios gana el mas fuerte (igual que en la v1)
                float eL = 0f, eR = 0f;
                for (int i = 0; i < MaxEv; i++)
                {
                    if (!evs[i].on) continue;
                    double age = now - evs[i].t0;
                    if (age < 0.0) continue;                                  // programado para mas tarde
                    double total = evs[i].atk + evs[i].hold + evs[i].dec;
                    if (age >= total) { evs[i].on = false; continue; }
                    float e;
                    if (age < evs[i].atk) e = (float)(age / evs[i].atk);
                    else if (age < evs[i].atk + evs[i].hold) e = 1f;
                    else
                    {
                        float x = (float)((age - evs[i].atk - evs[i].hold) / evs[i].dec);
                        e = (float)Math.Pow(1.0 - x, DecayPower);
                    }
                    float a = evs[i].pl * e;
                    float b = evs[i].pr * e;
                    if (a > eL) eL = a;
                    if (b > eR) eR = b;
                }

                // Si hay un golpe fuerte en curso, los efectos continuos se atenuan para que el golpe destaque
                float duck = 1f - Clamp01(Math.Max(eL, eR));
                float scale = ProfileScale[profile] * MasterIntensity;
                float dL = Shape(Clamp01((layerL * duck + eL) * scale), MotorMinLeft);
                float dR = Shape(Clamp01((layerR * duck + eR) * scale), MotorMinRight);
                dL = Math.Max(dL, Clamp01(layerIdleL * duck * scale));
                dR = Math.Max(dR, Clamp01(layerIdleR * duck * scale));
                long nowL = (long)now;
                dL = Math.Max(dL, FootEnv(footStartL, footAmpL, footDurL, nowL, scale, MotorMinLeft));
                dR = Math.Max(dR, FootEnv(footStartR, footAmpR, footDurR, nowL, scale, MotorMinRight));

                // Overdrive: compensa la inercia del motor para que los golpes sean secos
                float cL = dL, cR = dR;
                if (Overdrive > 0.001f)
                {
                    cL = Lead(dL, ref mdlL, MotorLagLeftMs, (float)dtMs);
                    cR = Lead(dR, ref mdlR, MotorLagRightMs, (float)dtMs);
                }
                else { mdlL = dL; mdlR = dR; }

                // El mando real trabaja a 8 bits: solo se manda cuando cambia algo de verdad
                ushort tL = (ushort)(Math.Round(Clamp01(cL) * 255.0) * 257.0);
                ushort tR = (ushort)(Math.Round(Clamp01(cR) * 255.0) * 257.0);
                if (tL != 0 || tR != 0)
                {
                    if ((tL != lastSentL || tR != lastSentR) && now - lastSendMs >= SendIntervalMs)
                    {
                        doSend = true; sendL = tL; sendR = tR;
                        lastSentL = tL; lastSentR = tR; lastSendMs = now;
                        vibrating = true;
                    }
                }
                else if (vibrating)
                {
                    // Solo apagamos cuando nosotros estabamos vibrando, para no pisar la vibracion nativa del juego.
                    doSend = true; sendL = 0; sendR = 0;
                    lastSentL = 0; lastSentR = 0; lastSendMs = now;
                    vibrating = false;
                }
            }

            if (doSend) Send(sendL, sendR);   // fuera del lock: XInput puede tardar unos ms y no debe frenar al juego
        }

        /// <summary>Overdrive: si el motor va por detras de lo pedido, manda mas potencia un momento; si va por delante, suelta.</summary>
        static float Lead(float d, ref float m, float tauMs, float dtMs)
        {
            if (tauMs < 1f) { m = d; return d; }
            float diff = d - m;
            float ad = Math.Abs(diff) - 0.03f;          // zona muerta: las variaciones pequeñas no se amplifican
            float cmd = d;
            if (ad > 0f)
            {
                float k = Overdrive * (tauMs / dtMs - 1f);
                float boost = ad * k;
                if (boost > OverdriveMaxBoost) boost = OverdriveMaxBoost;
                if (k > 0f) cmd = d + (diff > 0f ? 1f : -1f) * boost;
            }
            if (cmd > 1f) cmd = 1f; else if (cmd < 0f) cmd = 0f;
            m += (cmd - m) * (1f - (float)Math.Exp(-dtMs / tauMs));
            return cmd;
        }

        /// <summary>Reparte un golpe entre izquierda y derecha segun side (-1 izq, 0 centro, +1 der) y lo manda con su forma de onda.</summary>
        void HitFx(float power, float side, float cross, float atkMs, float holdMs, float decMs, float delayMs)
        {
            cross *= StereoCross;
            side = SharpenSide(side);
            float wl = Clamp01(1f - Math.Max(0f, side));
            float wr = Clamp01(1f + Math.Min(0f, side));
            Fx(power * (cross + (1f - cross) * wl), power * (cross + (1f - cross) * wr) * RightBoost, atkMs, holdMs, decMs, delayMs);
        }

        // ======================= MOTOR DEL COCHE =======================
        // GTA IV no tiene una nativa que diga si el motor esta encendido, pero SI las tiene de puertas. Se llaman por
        // reflexion: si tu version del SDK no trae alguna, simplemente no hay dato y el arranque cae al tiempo fijo.
        sealed class NatInfo { public System.Reflection.MethodInfo mi; public bool tout; }
        static Dictionary<string, NatInfo> natCache = new Dictionary<string, NatInfo>();

        static object NatArg(object v, Type t)
        {
            if (t.IsEnum) return Enum.ToObject(t, Convert.ToInt32(v));
            return Convert.ChangeType(v, t);
        }

        static NatInfo FindNative(string name, int argc)
        {
            NatInfo ni = new NatInfo();
            try
            {
                Type nat = typeof(Script).Assembly.GetType("IVSDKDotNet.Native.Natives");
                if (nat == null) return ni;
                System.Reflection.MethodInfo[] all = nat.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i].Name != name) continue;
                    System.Reflection.ParameterInfo[] ps = all[i].GetParameters();
                    if (ps.Length == argc && all[i].ReturnType != typeof(void)) { ni.mi = all[i]; ni.tout = false; return ni; }
                    if (ps.Length == argc + 1 && ps[argc].ParameterType.IsByRef) { ni.mi = all[i]; ni.tout = true; }
                }
            }
            catch { ni.mi = null; }
            return ni;
        }

        static bool CallNative(string name, object[] args, out object ret)
        {
            ret = null;
            try
            {
                string key = name + "/" + args.Length;
                NatInfo ni;
                if (!natCache.TryGetValue(key, out ni)) { ni = FindNative(name, args.Length); natCache[key] = ni; }
                if (ni.mi == null) return false;
                System.Reflection.ParameterInfo[] ps = ni.mi.GetParameters();
                object[] full = new object[ps.Length];
                try
                {
                    for (int i = 0; i < args.Length; i++) full[i] = NatArg(args[i], ps[i].ParameterType);
                    if (ni.tout) full[args.Length] = Activator.CreateInstance(ps[args.Length].ParameterType.GetElementType());
                    object r = ni.mi.Invoke(null, full);
                    ret = ni.tout ? full[args.Length] : r;
                    return true;
                }
                catch { ni.mi = null; return false; }   // esta nativa no sirve: no se vuelve a intentar
            }
            catch { return false; }
        }

        /// <summary>Apertura maxima de las puertas 0..3 (0 cerrada, 1 abierta del todo). -1 = el juego no da el dato.</summary>
        static float DoorRatioMax(int car)
        {
            float best = -1f;
            for (int d = 0; d < 4; d++)
            {
                object r;
                try
                {
                    if (CallNative("GET_DOOR_ANGLE_RATIO", new object[] { car, d }, out r) && r != null)
                    {
                        float v = Convert.ToSingle(r);
                        if (v > best) best = v;
                    }
                    else if (CallNative("IS_CAR_DOOR_FULLY_OPEN", new object[] { car, d }, out r) && r != null)
                    {
                        float v = Convert.ToBoolean(r) ? 1f : 0f;
                        if (v > best) best = v;
                    }
                }
                catch { }
            }
            return best;
        }

        static System.Reflection.PropertyInfo rpmProp, revsProp;
        static bool rpmProbed;

        /// <summary>
        /// RPM del motor del vehiculo (IVVehicle.EngineRPM = CVehicle + 0x688). El sonido de arranque se genera a partir de estas RPM:
        /// salen de 0 en el mismo instante en que empieza el "ra-ra" del motor de arranque. Se lee por reflexion: si no existe, false.
        /// </summary>
        static bool ReadRpm(int car, out float rpm, out float revs)
        {
            rpm = 0f; revs = 0f;
            try
            {
                UIntPtr ptr = IVPools.GetVehiclePool().GetAt((uint)car);
                if (ptr == UIntPtr.Zero) return false;
                IVVehicle veh = IVVehicle.FromUIntPtr(ptr);
                if (!rpmProbed)
                {
                    rpmProbed = true;
                    Type t = veh.GetType();
                    rpmProp = t.GetProperty("EngineRPM") ?? t.GetProperty("EngineRpm");
                    revsProp = t.GetProperty("EngineRevs");
                    Diag("Lectura de RPM del motor: EngineRPM=" + (rpmProp != null) + " EngineRevs=" + (revsProp != null));
                }
                if (rpmProp == null) return false;
                rpm = Convert.ToSingle(rpmProp.GetValue(veh, null));
                if (revsProp != null) revs = Convert.ToSingle(revsProp.GetValue(veh, null));
                return true;
            }
            catch { rpmProp = null; return false; }
        }

        /// <summary>-1 = izquierda del coche, +1 = derecha, segun donde esta el personaje respecto al coche. Sirve para saber por que puerta se entra o sale.</summary>
        static float DoorSideFor(int car, float px, float py)
        {
            try
            {
                float cx, cy, cz, hd;
                GET_CAR_COORDINATES(car, out cx, out cy, out cz);
                GET_CAR_HEADING(car, out hd);
                float r = hd * 0.0174533f;
                float d = (px - cx) * (float)Math.Cos(r) + (py - cy) * (float)Math.Sin(r);   // derecha del coche = (cos, sin)
                float a = Math.Min(1f, Math.Abs(d) / 1.0f);
                return d < 0f ? -a : a;
            }
            catch { return 0f; }
        }

        /// <summary>Distancia maxima entre ruedas (aprox. la diagonal del coche): sirve para estimar el tamaño de un modelo que no esta en las listas.</summary>
        static bool WheelDiag(int car, out float diag)
        {
            diag = 0f;
            try
            {
                UIntPtr ptr = IVPools.GetVehiclePool().GetAt((uint)car);
                if (ptr == UIntPtr.Zero) return false;
                IVVehicle veh = IVVehicle.FromUIntPtr(ptr);
                IVVehicleWheel[] w = veh.Wheels;
                if (w == null || w.Length < 4) return false;
                for (int i = 0; i < 4; i++)
                    for (int j = i + 1; j < 4; j++)
                    {
                        var pa = w[i].Position; var pb = w[j].Position;
                        float dx = pa.X - pb.X, dy = pa.Y - pb.Y;
                        float d = (float)Math.Sqrt(dx * dx + dy * dy);
                        if (d > diag) diag = d;
                    }
                return diag > 0.5f;
            }
            catch { return false; }
        }

        /// <summary>
        /// Perfil de motor del coche actual: la clase (deportivo, muscle, lujo, compacto, pesado, todoterreno, moto) y ademas una
        /// "firma" propia de cada modelo, para que dos coches distintos no se sientan igual. Modelo desconocido: se estima por su tamaño.
        /// </summary>
        void SetEngineProfile(int car, int kind)
        {
            float[] bm = EngDefault;
            uint h = 0;
            string cls = "normal";
            if (kind == 1) { bm = EngBike; cls = "moto"; }
            else
            {
                bool known = false;
                try
                {
                    GET_CAR_MODEL(car, out var m);
                    h = unchecked((uint)Convert.ToInt64(m));
                    int c;
                    if (engClassOf.TryGetValue(h, out c)) { bm = EngTable[c]; known = true; cls = "lista " + c; }
                }
                catch { }
                if (!known)
                {
                    float diag;
                    if (WheelDiag(car, out diag))
                    {
                        if (diag < 2.9f) { bm = EngCompact; cls = "tamaño pequeño"; }
                        else if (diag < 3.45f) { bm = EngDefault; cls = "tamaño medio"; }
                        else if (diag < 3.95f) { bm = EngSuv; cls = "tamaño grande"; }
                        else { bm = EngHeavy; cls = "tamaño muy grande"; }
                    }
                }
            }
            float a = (((h >> 3) & 255u) / 127.5f) - 1f;
            float b = (((h >> 11) & 255u) / 127.5f) - 1f;
            float pw = kind == 1 ? 1f : 1f + EngineSignature * a;
            float hz = kind == 1 ? 1f : 1f + 0.6f * EngineSignature * b;
            for (int i = 0; i < 6; i++) engMul[i] = bm[i];
            engMul[0] *= pw; engMul[1] *= pw; engMul[2] *= pw; engMul[3] *= pw; engMul[4] *= hz;
            engRough = kind == 1 ? 0.2f : (((h >> 19) & 255u) / 255f);
            if (LogWheels) WLog("MOTOR modelo=0x" + h.ToString("X8") + " " + cls + " fuerza x" + pw.ToString("0.00") + " ritmo x" + engMul[4].ToString("0.00") + " aspereza " + engRough.ToString("0.00"));
        }

#if FEAT_VEHCLASS
        static void BuildEngClasses()
        {
            engClassOf.Clear();
            string[][] lists =
            {
                new string[] { "infernus", "comet", "turismo", "banshee", "supergt", "bullet", "coquette", "feltzer", "sultanrs", "sultan", "sentinel", "buffalo", "police", "police2", "policew", "fbi", "noose" },
                new string[] { "dukes", "sabregt", "stallion", "vigero", "ruiner", "voodoo" },
                new string[] { "admiral", "washington", "schafter", "emperor", "merit", "stretch", "presidente", "oracle", "cognoscenti", "solair", "premier", "primo", "pmp600", "vincent", "willard", "esperanto", "stratum", "intruder", "lokus", "fortune", "taxi", "taxi2", "cabby" },
                new string[] { "futo", "blista", "dilettante", "uranus", "perennial", "pinnacle", "minivan", "moonbeam", "marbella", "manana", "hakumai", "idaho" },
                new string[] { "mule", "benson", "biff", "packer", "phantom", "pony", "steed", "burrito", "speedo", "boxville", "bus", "e109", "ambulance", "firetruk", "stockade", "trashmaster", "yankee" },
                new string[] { "landstalker", "huntley", "patriot", "serrano", "rancher", "cavalcade", "contender", "bobcat" }
            };
            for (int c = 0; c < lists.Length; c++)
                for (int i = 0; i < lists[c].Length; i++)
                    engClassOf[NameHash(lists[c][i])] = c;
        }
#endif

        /// <summary>Apagar el motor: el golpe de corte y una ultima sacudida mas floja. Segun el motor del coche.</summary>
        void EngineOffFx()
        {
            float[] m = engMul;
            Fx(Clamp01(EngineOffL * m[0]), Clamp01(EngineOffR * m[1]), 1f, 0f, 240f, 0f);
            Fx(Clamp01(EngineOffL * m[0] * 0.4f), Clamp01(EngineOffR * m[1] * 0.4f), 1f, 0f, 140f, 120f * m[5]);
            if (LogWheels) WLog("MOTOR APAGADO");
        }

        /// <summary>
        /// Encendido: vueltas del motor de arranque (ra-ra) y el golpe cuando el motor "pilla". Mas fuerte o debil, y mas o menos
        /// largo, segun el motor del coche. Despues entra el ralenti, que empieza algo mas fuerte y se asienta.
        /// </summary>
        void IgnitionFx()
        {
            float[] m = engMul;
            int n = (int)Math.Round(EngineCrankCount * m[5]);
            float gap = EngineCrankGapMs * m[5];
            for (int i = 0; i < n; i++)
                Fx(Clamp01(EngineStartL * m[0] * 0.6f), Clamp01(EngineStartR * m[1] * 0.6f), 1f, 0f, 60f, i * gap);
            float tCatch = n * gap;
            Fx(Clamp01(EngineStart2L * m[0] * 1.8f), Clamp01(EngineStart2R * m[1] * 1.8f), 1f, 0f, 150f, tCatch);
            engSettleStart = clock.ElapsedMilliseconds + (long)tCatch;
            if (LogWheels) WLog("ARRANQUE motor x" + m[0].ToString("0.0") + "/" + m[1].ToString("0.0") + " vueltas=" + n);
        }

        /// <summary>El golpe de la rueda trasera: llega WheelBase/velocidad segundos despues del delantero (el "ta-tum" de un bache o bordillo).</summary>
        void BumpEcho(float power, float side, float speed, long now)
        {
            if (RearEcho <= 0f || power < RearEchoMin || speed < 3f) return;
            if (now - lastEchoMs < 90) return;
            float delay = WheelBase / speed * 1000f;
            if (delay > 380f) return;
            if (delay < 30f) delay = 30f;
            lastEchoMs = now;
            HitFx(power * RearEcho, side, 0.10f, 1f, 0f, 35f, delay);
        }

        /// <summary>Hace el lado mas decidido: 0.3 de lado pasa a ~0.49 con SideSharpness 0.6.</summary>
        static float SharpenSide(float side)
        {
            float a = Math.Abs(side);
            if (a < 0.001f) return 0f;
            float r = (float)Math.Pow(Clamp01(a), SideSharpness);
            return side < 0f ? -r : r;
        }

        /// <summary>
        /// Choque: la fuerza dicta TODO. Leve = corto y de ese lado; medio = mas largo; fuerte = se mantiene al maximo,
        /// cae despacio y llena todo el mando (los dos motores), aunque conserva el lado.
        /// </summary>
        void ImpactFx(float power, float side)
        {
            float hold = ImpactHoldMs * Clamp01((power - 0.3f) / 0.7f);
            float dec = ImpactTailMs * (0.20f + 0.80f * power);
            float fill = 0.7f * Clamp01((power - 0.55f) / 0.45f);
            float c0 = 0.45f * StereoCross;
            float cross = Clamp01(c0 + (1f - c0) * fill);
            float sd = SharpenSide(side);
            float wl = Clamp01(1f - Math.Max(0f, sd));
            float wr = Clamp01(1f + Math.Min(0f, sd));
            Fx(power * (cross + (1f - cross) * wl), power * (cross + (1f - cross) * wr) * RightBoost, 1f, hold, dec, 0f);
        }

        /// <summary>Temblor que sigue a un choque fuerte: dos sacudidas que se apagan.</summary>
        void ImpactShudder(float power, float side)
        {
            if (ShudderStrength <= 0f || power < 0.25f) return;
            float p = power * ShudderStrength;
            HitFx(p, side, 0.50f, 1f, 0f, 120f, 95f);
            HitFx(p * 0.4f, side, 0.50f, 1f, 0f, 90f, 200f);
        }

        // ---------- Configuracion por .ini (haptic.ini) ----------
        // Se busca junto al juego o en IVSDKDotNet\scripts. Cada linea "Nombre = valor" cambia el ajuste con ese nombre.
        static void LoadIni()
        {
            try
            {
                string b = AppDomain.CurrentDomain.BaseDirectory;
                string[] cand = {
                    Path.Combine(b, "IVSDKDotNet", "scripts", "haptic.ini"),
                    Path.Combine(b, "haptic.ini") };
                string path = null;
                for (int i = 0; i < cand.Length; i++) if (File.Exists(cand[i])) { path = cand[i]; break; }
                if (path == null) return;

                var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (string raw in File.ReadAllLines(path))
                {
                    string ln = raw;
                    int c = ln.IndexOf(';');
                    if (c >= 0) ln = ln.Substring(0, c);
                    ln = ln.Trim();
                    if (ln.Length == 0 || ln[0] == '[') continue;
                    int eq = ln.IndexOf('=');
                    if (eq <= 0) continue;
                    map[ln.Substring(0, eq).Trim()] = ln.Substring(eq + 1).Trim();
                }

                // .ini de la v1: tiene valores que apagan los arreglos nuevos (p.ej. ClimbMaxSpeed = 8). Se ignora y se avisa.
                int iniVer = 0;
                string ivs;
                if (map.TryGetValue("IniVersion", out ivs)) { try { iniVer = (int)IniLong(ivs); } catch { } }
                if (iniVer < IniVersionNeeded) { iniOutdated = true; return; }

                FieldInfo[] fields = typeof(Main).GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                for (int i = 0; i < fields.Length; i++)
                {
                    FieldInfo f = fields[i];
                    string v;
                    if (!map.TryGetValue(f.Name, out v) || v.Length == 0) continue;
                    try
                    {
                        Type t = f.FieldType;
                        if (t == typeof(float[]))
                        {
                            float[] arr = (float[])f.GetValue(null);
                            string[] parts = v.Split(',');
                            for (int k = 0; k < arr.Length && k < parts.Length; k++) arr[k] = IniFloat(parts[k]);
                        }
                        else if (f.IsInitOnly) continue;
                        else if (t == typeof(float)) f.SetValue(null, IniFloat(v));
                        else if (t == typeof(int))   f.SetValue(null, (int)IniLong(v));
                        else if (t == typeof(uint))  f.SetValue(null, (uint)IniLong(v));
                        else if (t == typeof(ushort)) f.SetValue(null, (ushort)IniLong(v));
                        else if (t == typeof(bool))
                        {
                            string s = v.ToLowerInvariant();
                            f.SetValue(null, s == "true" || s == "1" || s == "si" || s == "on" || s == "yes");
                        }
                        else if (t == typeof(string)) f.SetValue(null, v);
                    }
                    catch { }
                }
                pad = ControllerIndex;
            }
            catch { }
        }

        static float IniFloat(string s)
        {
            return float.Parse(s.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        static long IniLong(string s)
        {
            s = s.Trim();
            if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) return Convert.ToInt64(s.Substring(2), 16);
            return long.Parse(s, CultureInfo.InvariantCulture);
        }

        static readonly string CfgPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "haptic.cfg");

        void LoadProfile()
        {
            try
            {
                if (!File.Exists(CfgPath)) return;
                int p;
                if (int.TryParse(File.ReadAllText(CfgPath).Trim(), out p) && p >= 0 && p < ProfileScale.Length)
                    profile = p;
            }
            catch { }
        }

        void SaveProfile()
        {
            try { File.WriteAllText(CfgPath, profile.ToString()); } catch { }
        }

        void OnInitialized(object sender, EventArgs e)
        {
            Diag("OnInitialized llamado (v" + ModVersion + ")");
            LoadIni();
            profile = Math.Max(0, Math.Min(ProfileScale.Length - 1, DefaultProfile));
            try { toggleKey = (Keys)Enum.Parse(typeof(Keys), ToggleKey, true); } catch { toggleKey = Keys.F10; }
            try { exitKey = (Keys)Enum.Parse(typeof(Keys), ExitKey, true); } catch { exitKey = Keys.F; }
            Diag("Arranque: " + (EngineSync > 0 ? "sincronizado con la puerta (si el juego da el dato), si no por tiempo fijo" : "por tiempo fijo"));
#if FEAT_WEAPONS
            ParseWeaponMap();
#endif
#if FEAT_VEHCLASS
            SuspGain = BuildSuspGain();
            BuildEngClasses();
#endif
            LoadProfile();
            StartHaptics();
            Diag("Motor haptico: " + (threadOk ? "hilo propio" : "dentro del tick (sin hilo)") + " | ini: " + (iniOutdated ? "ANTIGUO (ignorado)" : "ok"));
            // Respaldo: si no se pudo crear el hilo, este vigilante apaga el mando cuando el juego se pausa
            if (!threadOk) StartNewTimer(100, Watchdog);
        }

        void OnUninitialize(object sender, EventArgs e)
        {
            StopHaptics();
        }

        void Watchdog()
        {
            HapticStep();   // detecta ticks parados (pausa, menu) y apaga el mando
        }

        static int GearFor(float speed)
        {
            int g = 0;
            while (g < GearSpeeds.Length && speed > GearSpeeds[g]) g++;
            return g;
        }

        static readonly string DiagPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "haptic_diag.log");
        static int diagLines;
        static void Diag(string msg)
        {
            if (diagLines > 200) return;
            diagLines++;
            try { File.AppendAllText(DiagPath, DateTime.Now.ToString("HH:mm:ss.fff") + "  " + msg + "\r\n"); } catch { }
        }

        bool firstTickDone;

        void OnTick(object sender, EventArgs e)
        {
            if (!firstTickDone)
            {
                firstTickDone = true;
                Diag("Script cargado y recibiendo ticks. Perfil=" + ProfileName[profile]);
                try { ShowSubtitleMessage(iniOutdated ? "haptic.iv: tu .ini es antiguo, reemplazalo por el de la v2.8" : "haptic.iv v" + ModVersion + " activo - " + ToggleKey + " cambia la intensidad"); } catch { }
            }
            try { TickInner(); }
            catch (Exception ex)
            {
                Diag("ERROR en el tick: " + ex.GetType().Name + ": " + ex.Message + "\r\n" + ex.StackTrace);
            }
            if (!threadOk) { try { HapticStep(); } catch { } }   // sin hilo propio, el motor haptico corre aqui
        }

        void TickInner()
        {
            long now = clock.ElapsedMilliseconds;
            float dt = (now - lastTickMs) / 1000f;
            if (dt < 0.001f) dt = 0.001f;
            if (dt > 0.1f)   dt = 0.1f;

            // Cambiar intensidad con F10 (se guarda para la proxima vez que abras el juego)
            bool keyDown = IsKeyPressed(toggleKey);
            if (keyDown && !keyWasDown)
            {
                profile = (profile + 1) % ProfileScale.Length;
                SaveProfile();
                ShowSubtitleMessage("Vibracion: " + ProfileName[profile]);
            }
            keyWasDown = keyDown;

            float lt, rt;
            ReadTriggers(out lt, out rt);
            curLt = lt; curRt = rt;

            // Cambiar intensidad con el mando: mantener el boton ToggleHoldMs (una sola vez por pulsacion)
            if (ToggleButtonMask != 0 && (padButtons & ToggleButtonMask) == ToggleButtonMask)
            {
                long nowT = clock.ElapsedMilliseconds;
                if (padHoldStart == 0) padHoldStart = nowT;
                else if (!padHoldFired && nowT - padHoldStart >= (long)ToggleHoldMs)
                {
                    padHoldFired = true;
                    profile = (profile + 1) % ProfileScale.Length;
                    SaveProfile();
                    ShowSubtitleMessage("Vibracion: " + ProfileName[profile]);
                    HitFx(0.25f, 0f, 0.5f, 1f, 0f, 90f, 0f);    // toque corto para sentir el nuevo nivel
                }
            }
            else { padHoldStart = 0; padHoldFired = false; }

            int player;
            GET_PLAYER_CHAR(CONVERT_INT_TO_PLAYERINDEX(GET_PLAYER_ID()), out player);

            float baseL = 0f, baseR = 0f;   // efectos continuos (frenazo, derrape, terreno, motor...)
            float idleDL = 0f, idleDR = 0f; // ralenti y acelerar en parado: van directos, sin el suelo de ruido, para que puedan ser muy suaves

            // Tipo de vehiculo: 0 coche, 1 moto, 2 bote, 3 helicoptero
            bool inHeli = false, inBoat = false, onBike = false;
#if FEAT_VEHTYPES
            inHeli = IS_CHAR_IN_ANY_HELI(player);
            inBoat = IS_CHAR_IN_ANY_BOAT(player);
            onBike = IS_CHAR_ON_ANY_BIKE(player);
#endif
            bool inVehicle = IS_CHAR_IN_ANY_CAR(player) || inHeli || inBoat || onBike;
            int kind = inHeli ? 3 : (inBoat ? 2 : (onBike ? 1 : 0));

            if (inVehicle)
            {
                int car;
                GET_CAR_CHAR_IS_USING(player, out car);

                float speed;
                GET_CAR_SPEED(car, out speed);

                uint health;
                GET_CAR_HEALTH(car, out health);

                bool same = hadCar && car == prevCar;

                if (!same)
                {
                    hist.Clear();
                    gear = GearFor(speed);
                    lpAccel = 0f; prevSpeed = speed; wasAir = false; airMinVz = 0f; scrapeAmt = 0f;
                    hadFootZ = false; footWasAir = false; footMinVz = 0f;
                    bumpGain = BumpGainFor(car, kind);
#if FEAT_DOORS
                    if (!hadCar) HitFx(Math.Max(DoorInL, DoorInR), footPosValid ? DoorSideFor(car, lastFootX, lastFootY) : 0f, 0.2f, 1f, 0f, 90f, 0f);   // portazo al subir, del lado por el que entras
#endif
#if FEAT_ENGINE
                    SetEngineProfile(car, kind);
                    exitHoldStart = 0; exitOffDone = false;
                    if (!hadCar && kind != 3)                          // arranque del motor
                    {
                        // Con RPM: si el motor ya gira al subir (coche de un NPC, o lo dejaste encendido) no hay arranque; si no, se espera a que las RPM
                        // salgan de 0 = el mismo instante del sonido de arranque. Sin RPM: tiempo fijo o puerta.
                        float rpm0 = 0f, rev0 = 0f;
                        bool rpmOk = (EngineSync > 0) && ReadRpm(car, out rpm0, out rev0);
                        rpmAvail = rpmOk; rpmEdge = false;
                        bool running = rpmOk && rpm0 > RpmOnThreshold;
                        bool already = speed > 2f || running || (!rpmOk && car == lastTapCar && now - lastTapMs < 600000);
                        engWait = !already; engIgniteAt = rpmOk ? long.MaxValue : now + (long)EngineStartDelayMs; engWaitSince = now; engSettleStart = 0;
                        doorSeenOpen = false; doorClosed = false; doorLog = 0; lastDoorLog = -1f;
                        if (LogWheels) WLog("ENTRAR coche: rpm=" + rpm0.ToString("0.000") + " revs=" + rev0.ToString("0.000") + " " + (already ? "motor ya encendido, sin arranque" : (rpmOk ? "esperando RPM" : "esperando puerta / tiempo fijo")));
                    }
#endif
                }

                // ---- Historial de velocidad para medir golpes sin depender de los fps ----
                hist.Add(new SpeedSample { t = now, v = speed });
                while (hist.Count > 0 && now - hist[0].t > ImpactWindowMs) hist.RemoveAt(0);

                // Aceleracion real en m/s2 (suavizada): vale para frenar y acelerar sin importar con que se controle
                lpAccel += ((speed - prevSpeed) / dt - lpAccel) * Math.Min(1f, dt / 0.15f);
                prevSpeed = speed;

#if FEAT_VEHICLE_MOTION
                float x, y, z, heading, pitch, roll;
                GET_CAR_COORDINATES(car, out x, out y, out z);
                GET_CAR_HEADING(car, out heading);
                GET_CAR_PITCH(car, out pitch);
                GET_CAR_ROLL(car, out roll);

                float vx = 0f, vy = 0f, vz = 0f;
                float rad = heading * 0.0174533f;
                float fx = -(float)Math.Sin(rad);   // hacia adelante
                float fy =  (float)Math.Cos(rad);
                float rx =  fy;                     // hacia la derecha del coche
                float ry = -fx;
                bool motionOk = false;

                if (same)
                {
                    vx = (x - prevX) / dt;
                    vy = (y - prevY) / dt;
                    vz = (z - prevZ) / dt;
                    float hdist = (float)Math.Sqrt((x - prevX) * (x - prevX) + (y - prevY) * (y - prevY));
                    motionOk = hdist < 20f;   // ignora teletransportes

                    if (motionOk)
                    {
                        // De que lado vino un golpe: cambio brusco de velocidad respecto al eje lateral del coche
                        float dvx = vx - prevVx, dvy = vy - prevVy;
                        float dvMag = (float)Math.Sqrt(dvx * dvx + dvy * dvy);
                        if (dvMag > 1.2f)
                        {
                            float dvRight = dvx * rx + dvy * ry;   // >0: el coche fue empujado a la derecha = golpe por la izquierda
                            float share = Math.Abs(dvRight) / (dvMag + 0.001f);
                            sideHint = share > 0.4f ? -Math.Sign(dvRight) * Clamp01((share - 0.4f) / 0.4f) : 0f;
                            sideHintTime = now;
                        }

                        // Golpe de esquina (poste, pared): empuja la nariz del coche y lo hace girar de golpe.
                        // Giro horario (heading baja) = golpe por la izquierda.
                        float yawDh = heading - prevHeading;
                        if (yawDh > 180f) yawDh -= 360f; else if (yawDh < -180f) yawDh += 360f;
                        float yawRate = yawDh / dt;                       // grados/seg
                        float yawImp = yawRate - lpYaw;
                        lpYaw += (yawRate - lpYaw) * Math.Min(1f, dt / 0.15f);
                        if (Math.Abs(yawImp) > YawSideMin)
                        {
                            yawHint = Math.Sign(yawImp) * YawSideSign * Clamp01((Math.Abs(yawImp) - YawSideMin) / 65f);
                            yawHintTime = now;
                        }
                    }
                }
#endif
                float side = (now - sideHintTime < 250) ? sideHint : 0f;
                if (Math.Abs(side) < 0.2f && now - yawHintTime < 250) side = yawHint;   // sin empuje lateral claro: lado por el giro

                if (same)
                {
                    // ---- Choque / objeto: caida de velocidad dentro de la ventana de tiempo ----
                    float maxV = 0f;
                    for (int i = 0; i < hist.Count; i++) if (hist[i].v > maxV) maxV = hist[i].v;
                    float drop = maxV - speed;
                    // Caida en los ultimos ms, proyectada hacia delante: asi el golpe sale ya con su fuerza (PUM) y no va creciendo frame a frame
                    float dropFast = 0f;
                    for (int i = 0; i < hist.Count; i++)
                        if (now - hist[i].t <= ImpactFastMs && hist[i].v - speed > dropFast) dropFast = hist[i].v - speed;
                    float dropEff = Math.Max(drop, Math.Min(dropFast * ImpactPredict, ImpactFullDrop));
                    if (dropEff > ImpactMinDrop)
                    {
                        float k = Clamp01((dropEff - ImpactMinDrop) / (ImpactFullDrop - ImpactMinDrop));
                        float power = Clamp01((ImpactMinPower + (ImpactMaxPower - ImpactMinPower) * (float)Math.Pow(k, ImpactCurve)) * ImpactStrength);
                        // Un mismo choque dura varios frames: solo se relanza si se hace mas fuerte
                        bool newHit = now - lastImpactMs >= ImpactRetriggerMs;
                        if (newHit || power > lastImpactPower * 1.25f + 0.05f)
                        {
                            // Si sigue golpeando dentro del mismo choque, cada golpe sale mas bajo que el inicial
                            if (newHit && now - lastImpactMs < ImpactEpisodeMs) power = Math.Min(power, episodePeak * FollowUpMax);
                            else episodePeak = Math.Max(newHit ? 0f : episodePeak, power);
                            ImpactFx(power, side);
                            if (pendShudAt == 0) pendShudAt = now + ImpactWindowMs;
                            if (power > pendShudP) { pendShudP = power; pendShudSide = side; }
                            lastImpactMs = now;
                            lastImpactPower = power;
                        }
                    }
                    if (pendShudAt != 0 && now >= pendShudAt)
                    {
                        ImpactShudder(pendShudP, pendShudSide);   // el temblor sale una sola vez, con la fuerza final del choque
                        pendShudAt = 0; pendShudP = 0f;
                    }

                    // ---- Daño al vehiculo (tambien detecta roces laterales que no frenan) ----
                    if (prevHealth > health)
                    {
                        float k = Clamp01((prevHealth - health) / DamageFull);
                        // Roce: primer contacto = golpecito corto; mientras siga rozando, vibracion constante (si acaba de haber un choque, manda el choque)
                        float dp = Clamp01((DamageMinPower + (DamageMaxPower - DamageMinPower) * (float)Math.Pow(k, 0.8f)) * ImpactStrength);
                        if (now - lastImpactMs > 250)
                        {
                            if (scrapeAmt < 0.05f) HitFx(dp, side, 0.15f, 1f, 0f, 90f, 0f);
                            if (dp > scrapeAmt) scrapeAmt = dp;
                        }
                    }
                    if (scrapeAmt > 0.001f)
                    {
                        scrapePhase = (scrapePhase + 24f * dt) % 1f;
                        float rasp = 0.8f + 0.2f * (float)Math.Sin(scrapePhase * 6.2832f);
                        baseL += scrapeAmt * ScrapeL * rasp;
                        baseR += scrapeAmt * ScrapeR * rasp;
                        scrapeAmt -= scrapeAmt * Math.Min(1f, dt / ScrapeTau);
                    }

                    // ---- Cambios de marcha (simulados; solo coche y moto) ----
                    if (kind <= 1)
                    {
                        int g = gear;
                        while (g < GearSpeeds.Length && speed > GearSpeeds[g]) g++;
                        while (g > 0 && speed < GearSpeeds[g - 1] - GearHysteresis) g--;
                        if (g > gear && rt > 0.35f)
                            Hit(GearKickUp, 0f, true);
                        else if (g < gear && speed > 3f)
                            Hit(GearKickDown, 0f, true);
                        gear = g;
                    }
                }

                float skidAmt = 0f;   // cuanto derrapa el coche (0..1); lo calcula el bloque de movimiento
                float texGain = (kind == 1) ? BikeTexGain : 1f;   // la moto nota mas el suelo

#if FEAT_VEHICLE_MOTION
                if (same && motionOk && kind != 3)
                {
                    // ---- Giro: en una curva el coche se inclina; eso no es un bache ----
                    float dh = heading - prevHeading;
                    if (dh > 180f) dh -= 360f; else if (dh < -180f) dh += 360f;
                    float latAcc = Math.Abs(dh * 0.0174533f / dt) * speed;   // aceleracion lateral aproximada (m/s2)
                    float cornerNow = Clamp01((latAcc - CornerAccelMin) / Math.Max(0.1f, CornerAccelFull - CornerAccelMin));
                    cornerAmt += (cornerNow - cornerAmt) * Math.Min(1f, dt * 8f);

                    // ---- Derrape (coche y moto) ----
                    if (speed > 4f && kind <= 1)
                    {
                        float lateral = Math.Abs(vx * rx + vy * ry);
                        float skid = Clamp01((lateral - SkidMinLateral) / (SkidFullLateral - SkidMinLateral));
                        skidAmt = skid;
                        baseL += SkidLeft  * skid;
                        baseR += SkidRight * skid;
                    }

#if FEAT_WHEELS
                    bool wheelsOk = false;
                    if (kind <= 1)
                    {
                        try { wheelsOk = WheelEvents(car, x, y, rx, ry, speed, dt, now); }
                        catch (Exception ex) { WLog("ERROR ruedas: " + ex.Message); }
                    }
                    bool wheelsAlive = wheelsOk && now < wheelAliveUntil;
#else
                    bool wheelsAlive = false;
#endif
#if FEAT_ACCEL
                    // ---- Aceleracion fuerte: tiron, y ruedas patinando ----
                    if (kind <= 1)
                    {
                        if (lpAccel > AccelMin && speed > 0.5f)
                        {
                            float acc = Clamp01((lpAccel - AccelMin) / (AccelFull - AccelMin));
                            baseL += AccelPushL * acc;
                            baseR += AccelPushR * acc;
                        }
#if FEAT_WHEELS
                        if (wheelsAlive && wheelSpinAmt > 0.02f)
                        {
                            baseL += SpinL * wheelSpinAmt;
                            baseR += SpinR * wheelSpinAmt;
                        }
#endif
                    }
#endif
#if FEAT_LAND
                    // ---- Aterrizaje tras un salto ----
                    bool airborne = IS_CAR_IN_AIR_PROPER(car);
                    if (airborne)
                    {
                        if (vz < airMinVz) airMinVz = vz;
                    }
                    else if (wasAir)
                    {
                        float down = -airMinVz;
                        if (down > LandMinVz)
                        {
                            float lk = Clamp01((down - LandMinVz) / (LandFullVz - LandMinVz));
                            float landP = LandMinPower + (LandMaxPower - LandMinPower) * lk;
                            Hit(landP, 0f, false, 0.60f);
                            if (LandRebound > 0f) HitFx(landP * LandRebound, 0f, 0.60f, 1f, 0f, 110f, 150f);   // la suspension rebota
                            WLog("ATERRIZAJE caida=" + down.ToString("0.0") + " fuerza=" + landP.ToString("0.00"));
                        }
                        airMinVz = 0f;
                    }
                    wasAir = airborne;
#endif
                    // ---- Terreno, baches, bordillos, objetos bajo las ruedas ----
                    // Filtro muy rapido: solo pasan cambios bruscos (texturas y golpes). Las cuestas son cambios lentos y se descartan.
                    float aFast = Math.Min(0.9f, dt / 0.025f);
                    float aSlow = Math.Min(0.9f, dt / 0.30f);
                    float rollHP  = roll - lpRoll;                 // balanceo rapido
                    float rollHPs = roll - lpRollSlow;             // balanceo lento (una rueda subiendo despacio)
                    float pitchHP = pitch - lpPitch;
                    float vzHP    = Math.Max(0f, Math.Abs(vz - lpVz) - VertDeadZone);

                    float spdF  = Clamp01(speed / TextureSpeedFull);
                    // A mucha velocidad la suspension filtra el golpe y el cuerpo del coche se mueve menos: se compensa subiendo
                    // la sensibilidad con la velocidad (antes un bache que se notaba a 20 km/h desaparecia a 60).
                    float spdHi = Clamp01(speed / HighSpeedRef);
                    float sens  = 1f + HighSpeedSens * spdHi;
                    float texRaw = ((Math.Abs(rollHP) / RollFullDeg) * 0.5f + (vzHP / VertFull) * 0.5f
                                   + (Math.Abs(pitchHP) / RollFullDeg) * (PitchWeight + PitchSpeedWeight * spdHi)) * sens;
                    float bumpRaw = Math.Max(0f, texRaw - BumpDeadzone - texBase * BumpBaseline);   // solo lo que supera el movimiento habitual
                    // En una curva el coche se inclina y eso NO es un bache; justo despues de un choque el suelo se calla para que el choque destaque
                    float cornerGate = 1f - CornerSuppress * cornerAmt;
                    bool terrainQuiet = now - lastImpactMs < (long)(ImpactQuietMs * (0.5f + lastImpactPower));
                    bumpRaw *= cornerGate;
                    if (terrainQuiet) bumpRaw = 0f;

                    // Lado: el balanceo rapido dice de que lado esta el golpe (casi siempre es todo o nada)
                    float bsideRaw = Math.Min(1f, Math.Abs(rollHP) / 0.8f);
                    float bside = Math.Sign(rollHP) * RollSideSign * bsideRaw;

                    // (1) Bache brusco: golpe corto, graduado, siempre suave
                    if (speed > 0.8f && bumpRaw > BumpThreshold)
                    {
                        float power = BumpMin + (bumpGain - BumpMin) * (float)Math.Pow(Clamp01(bumpRaw), BumpCurve) * (BumpSpeedFloor + (1f - BumpSpeedFloor) * spdF);
                        float spdPow = 1f + HighSpeedPower * spdHi;     // a mas velocidad, el mismo bache pega mas fuerte
                        power *= spdPow;
#if FEAT_WHEELS
                        if (wheelsAlive && now - wheelSideTime < 150) bside = wheelSide;
#endif
                        if (bumpRaw > ObstacleThreshold)
                        {
                            // Bordillo u objeto bajo la rueda: escalon por encima del bache normal
                            float o = ObstacleGain * (0.6f + 0.4f * Clamp01((bumpRaw - ObstacleThreshold) / 0.4f)) * (0.5f + 0.5f * spdF) * spdPow;
                            if (o > power) power = o;
                        }
                        power = Math.Min(Clamp01(power * TerrainStrength), TerrainMax);
                        Hit(power, bside, true, 0.10f);
                        BumpEcho(power, bside, speed, now);
                        if (LogWheels) WLog("BACHE vel=" + speed.ToString("0.0") + " raw=" + bumpRaw.ToString("0.00") + " fuerza=" + power.ToString("0.00"));
                    }

                    // (2) Una rueda sube despacio a un objeto o bordillo (a poca velocidad): vibra solo ese lado
                    if (!wheelsAlive && speed > 0.6f && speed < ClimbMaxSpeed)
                    {
                        float climb = Clamp01((Math.Abs(rollHPs) - ClimbDeadDeg) / (ClimbFullDeg - ClimbDeadDeg));
                        climb *= cornerGate;         // en una curva el coche se inclina: no cuenta
                        if (terrainQuiet) climb = 0f;
                        if (climb > 0.02f)
                        {
                            float cside = Math.Sign(rollHPs) * RollSideSign;
                            Hit(Math.Min(ClimbGain * (float)Math.Pow(climb, 1.2f) * TerrainStrength, TerrainMax), cside, true, 0.10f);
                        }
                    }

                    // (3) Textura del suelo: adoquin, hierba, tierra... crece con la irregularidad real; asfalto liso = silencio
                    float texIn = Clamp01(texRaw);
#if FEAT_WHEELS
                    // Rugosidad medida en las ruedas: no la filtra la suspension, asi que sirve igual a 30 que a 150 km/h
                    wheelRough -= wheelRough * Math.Min(1f, dt * 2f);
                    if (wheelsAlive && WheelTexGain > 0f)
                    {
                        wheelTex = Clamp01((wheelRough - WheelDead * 0.8f) / Math.Max(0.1f, WheelFull - WheelDead * 0.8f)) * WheelTexGain;
                        texIn = Math.Max(texIn, Clamp01(wheelTex));
                    }
#endif
                    texIn *= cornerGate;
                    if (terrainQuiet) texIn = 0f;
                    roughSmooth += (texIn * spdF - roughSmooth) * Math.Min(1f, dt * 6f);
                    // Cambio de terreno (asfalto a adoquin, tierra...): un golpecito al cruzarlo
                    float surfJump = roughSmooth - roughSlow;
                    roughSlow += (roughSmooth - roughSlow) * Math.Min(1f, dt * 1.5f);
                    if (surfJump > SurfaceJump && speed > 2f && !terrainQuiet && now - lastSurfMs > 500)
                    {
                        lastSurfMs = now;
                        Hit(Math.Min(SurfacePulse * (0.5f + surfJump) * TerrainStrength, TerrainMax), 0f, true, 0.5f);
                    }
                    emaRoll     += (rollHP - emaRoll) * Math.Min(1f, dt / 0.2f);
                    float hum = Clamp01((roughSmooth - TextureFloor) / (1f - TextureFloor));
                    hum = hum * hum;   // curva: suave al principio, mas marcada cuando el terreno es muy irregular
                    float humSide = Math.Max(-1f, Math.Min(1f, emaRoll * RollSideSign / 0.5f));
                    float hwl = Clamp01(1f - Math.Max(0f, humSide));
                    float hwr = Clamp01(1f + Math.Min(0f, humSide));
                    baseL += TextureLeft  * texGain * hum * (0.2f + 0.8f * hwl) * TerrainStrength;
                    baseR += TextureRight * texGain * hum * (0.2f + 0.8f * hwr) * TerrainStrength;

                    texBase    += (texRaw - texBase)   * Math.Min(1f, dt * 1.2f);
                    lpPitch    += (pitch - lpPitch)    * aFast;
                    lpRoll     += (roll  - lpRoll)     * aFast;
                    lpRollSlow += (roll  - lpRollSlow) * aSlow;
                    lpVz       += (vz    - lpVz)       * aFast;
                }
                else if (!same)
                {
                    lpPitch = pitch; lpRoll = roll; lpRollSlow = roll; lpVz = 0f; roughSmooth = 0f; emaRoll = 0f;
#if FEAT_WHEELS
                    // coche nuevo: las alturas de rueda del coche anterior no valen y la calibracion de giro es distinta
                    wPrevValid = false; wheelK = 0f; wheelLockSlip = 0f; wheelAliveUntil = 0;
#endif
                }
                else
                {
#if FEAT_WHEELS
                    wPrevValid = false;   // teletransporte: no comparar alturas de rueda de antes y despues
#endif
                }
#if FEAT_PEDHIT
                if (same && motionOk && kind <= 1)
                {
                    try { PedHits(car, player, x, y, z, fx, fy, rx, ry, speed, now); }
                    catch (Exception ex) { WLog("ERROR peatones: " + ex.Message); }
                }
#endif
                prevX = x; prevY = y; prevZ = z; prevVx = vx; prevVy = vy; prevHeading = heading;
#endif

                // ---- Frenazo: se detecta por la frenada REAL del vehiculo, asi vale con gatillo, teclado,
                //      freno de mano o marcha atras. Suave normalmente; fuerte (tipo ABS) si derrapa,
                //      se bloquean las ruedas o la frenada es a fondo. ----
                if (kind <= 1 && speed > 3f)
                {
#if FEAT_WHEELS
                    float lockAmt = (now < wheelAliveUntil) ? wheelLockSlip : 0f;
#else
                    float lockAmt = 0f;
#endif
                    float decelAmt = (now - lastImpactMs > 350)
                        ? Clamp01((-lpAccel - BrakeDecelMin) / (BrakeDecelFull - BrakeDecelMin)) : 0f;
                    float pedal = lt > 0.25f ? lt : 0f;
                    // Freno de mano: boton del mando o barra espaciadora. Da derrape aunque el coche no se deslice de lado.
                    bool handbrake = (padButtons & HandbrakePadMask) != 0 || IsKeyPressed(Keys.Space);
                    if (handbrake && !hbWasOn) WLog("FRENO MANO botones=0x" + padButtons.ToString("X4") + " vel=" + speed.ToString("0.0"));
                    hbWasOn = handbrake;
                    float hbAmt = handbrake ? Clamp01(speed / HandbrakeFullSpeed) : 0f;
                    if (hbAmt > 0f)
                    {
                        float extra = Math.Max(0f, hbAmt - skidAmt);
                        baseL += SkidLeft * extra;
                        baseR += SkidRight * extra;
                        skidAmt = Math.Max(skidAmt, hbAmt);
                    }
                    float brakeIn = Math.Max(Math.Max(pedal, decelAmt), hbAmt);
                    if (brakeIn > 0.02f)
                    {
                        float strong = Math.Max(Math.Max(skidAmt, lockAmt), decelAmt * 0.6f);
                        float bl = BrakeSoftLeft  + (BrakeStrongLeft  - BrakeSoftLeft)  * strong;
                        float br = BrakeSoftRight + (BrakeStrongRight - BrakeSoftRight) * strong;
                        float ab = brakeIn * Clamp01(speed / 20f);
                        phaseBrake = (phaseBrake + BrakeHz * dt) % 1f;
                        float pw = phaseBrake < 0.5f ? 1f : 0.3f;
                        baseL += bl * ab * pw;
                        baseR += br * ab * pw;
                    }
                }

#if FEAT_ENGINE
                // ---- Motor: ralenti suave cuando esta parado, y mas fuerte si aceleras en parado ----
                if (kind != 3)
                {
                    // ---- Arranque: cuando se cierra la puerta por la que entraste (o por tiempo fijo si el juego no da la puerta) ----
                    if (engWait)
                    {
                        if (rpmAvail)
                        {
                            if (!rpmEdge)
                            {
                                float rpmNow, revNow;
                                if (ReadRpm(car, out rpmNow, out revNow))
                                {
                                    if (rpmNow > RpmOnThreshold)
                                    {
                                        rpmEdge = true;
                                        engIgniteAt = now + (long)EngineAfterRpmMs;
                                        if (LogWheels) WLog("RPM sale de 0 a los " + (now - engWaitSince) + " ms: rpm=" + rpmNow.ToString("0.000") + " revs=" + revNow.ToString("0.000"));
                                    }
                                    else if (now - engWaitSince > 6000) engWait = false;           // el motor nunca arranco
                                }
                                else { rpmAvail = false; engIgniteAt = now + (long)EngineStartDelayMs; }   // ya no se puede leer: tiempo fijo
                            }
                        }
                        else
                        {
                            float dr = (EngineSync > 0) ? DoorRatioMax(car) : -1f;
                            if (dr >= 0f)
                            {
                                if (!doorSeenOpen && dr > DoorOpenRatio)
                                {
                                    doorSeenOpen = true;
                                    engIgniteAt = EngineIgnitionAt == 0 ? now + (long)EngineAfterDoorMs : now + 6000;
                                }
                                else if (doorSeenOpen && !doorClosed && dr < DoorClosedRatio)
                                {
                                    doorClosed = true;
                                    if (EngineIgnitionAt != 0) engIgniteAt = now + (long)EngineAfterDoorMs;
                                }
                            }
                        }
                        if (engWait && now >= engIgniteAt) { engWait = false; IgnitionFx(); }
                    }

                    // ---- Bajar: tocar el boton = el motor sigue encendido; mantenerlo = se apaga ----
                    bool exitPress = (padButtons & ExitButtonMask) != 0 || IsKeyPressed(exitKey);
                    if (exitPress && speed < ExitMaxSpeed)
                    {
                        if (exitHoldStart == 0) { exitHoldStart = now; exitOffDone = false; rpmAtPress = -1f; }
                        if (!exitOffDone)
                        {
                            float rpmX, revX;
                            if (EngineSync > 0 && ReadRpm(car, out rpmX, out revX))
                            {
                                // con RPM: el apagado se siente cuando el motor realmente empieza a pararse (tocar el boton no lo apaga)
                                if (rpmAtPress < 0f) rpmAtPress = rpmX;
                                else if (rpmAtPress > RpmOnThreshold && rpmX < rpmAtPress * RpmOffFraction) { exitOffDone = true; lastTapCar = 0; EngineOffFx(); }
                            }
                            else if (now - exitHoldStart >= (long)ExitHoldMs) { exitOffDone = true; lastTapCar = 0; EngineOffFx(); }
                        }
                    }
                    else if (exitHoldStart != 0)
                    {
                        if (!exitOffDone) { lastTapCar = car; lastTapMs = now; }   // soltado a tiempo: toque corto, el motor sigue encendido
                        exitHoldStart = 0; exitOffDone = false;
                    }
                }

                if (kind != 3 && health > 50)
                {
                    float exitF = 1f;
                    // RPM reales del motor: dicen si esta girando (el ralenti solo suena con el motor en marcha)
                    rpmLiveOk = EngineSync > 0 && ReadRpm(car, out rpmLive, out revLiveDummy);
                    bool engSilent = engWait || (rpmLiveOk && rpmLive <= RpmOnThreshold);
                    // Acelerador: el ralenti se va apagando en muy poco tiempo y vuelve al soltarlo
                    idleThr += (Clamp01(rt * 2.5f) - idleThr) * Math.Min(1f, dt / Math.Max(0.02f, IdleThrottleTau));
                    float thrF = (1f - idleThr) * (1f - idleThr);

                    float sp = Clamp01(speed / IdleFadeSpeed);
                    float still = 1f - sp * sp * (3f - 2f * sp);   // bajada suave (smoothstep) al empezar a acelerar
                    if (still > 0.002f)
                    {
                        idlePhase = (idlePhase + IdleHz * engMul[4] * dt) % 1f;
                        // ritmo del ralenti con la aspereza propia de cada motor (un 4 cilindros fino no suena como un V8)
                        float ph = idlePhase * 6.2832f;
                        float ro = 0.6f * engRough;
                        float io = Clamp01(0.55f + 0.45f * ((1f - ro) * (float)Math.Sin(ph) + ro * (float)Math.Sin(ph * 2.37f + 1.3f)));
                        // al encender: entra tras el arranque y empieza mas fuerte; se asienta poco a poco al ralenti normal
                        float ign = engSilent ? 0f : 1f, settle = 1f;
                        if (engSettleStart != 0 && !engSilent)
                        {
                            float since = now - engSettleStart;
                            ign = Clamp01(since / 250f);
                            settle = 1f + EngineSettleBoost * (float)Math.Exp(-Math.Max(0f, since) / Math.Max(1f, EngineSettleMs));
                        }
                        idleDL += IdleL * engMul[2] * io * still * thrF * ign * settle * exitF;
                        idleDR += (IdleR * engMul[3] * io * thrF * ign * settle * exitF + RevR * rt * exitF) * still;   // acelerar en parado: se apaga poco a poco al arrancar
                    }

                    // Rumor del motor: sube con las revoluciones de la marcha actual (simuladas) y con el acelerador; cae al cambiar
                    if (kind <= 1 && speed > 0.5f && (EngineHumL > 0f || EngineHumR > 0f))
                    {
                        int gi = Math.Max(0, Math.Min(gear, GearSpeeds.Length));
                        float lo = gi <= 0 ? 0f : GearSpeeds[gi - 1];
                        float hi = gi < GearSpeeds.Length ? GearSpeeds[gi] : lo + 12f;
                        float rpm = Clamp01((speed - lo) / Math.Max(1f, hi - lo));
                        float thr = 0.25f + 0.75f * Clamp01(rt);
                        float he = (0.25f + 0.75f * rpm) * thr * Clamp01(speed / 3f);
                        idleDL += EngineHumL * he * exitF;
                        idleDR += EngineHumR * he * exitF;
                    }
                }
#endif
#if FEAT_VEHTYPES
                // ---- Caracter de cada vehiculo ----
                if (kind == 1)            // moto: zumbido agudo que crece con la velocidad
                {
                    vehPhase = (vehPhase + BikeHz * dt) % 1f;
                    float bo = 0.6f + 0.4f * (float)Math.Sin(vehPhase * 6.2832f);
                    float bs = 0.3f + 0.7f * Clamp01(speed / 25f);
                    baseL += BikeBuzzL * bs * bo;
                    baseR += BikeBuzzR * bs * bo;
                }
                else if (kind == 2)       // bote: motor grave (el golpeteo de las olas sale en los baches)
                {
                    vehPhase = (vehPhase + BoatHz * dt) % 1f;
                    float wo = 0.6f + 0.4f * (float)Math.Sin(vehPhase * 6.2832f);
                    baseL += (BoatL + BoatSpeedGain * Clamp01(speed / 20f)) * wo;
                }
                else if (kind == 3)       // helicoptero: rotor grave y constante
                {
                    vehPhase = (vehPhase + HeliHz * dt) % 1f;
                    float ro = 0.6f + 0.4f * (float)Math.Sin(vehPhase * 6.2832f);
                    float rq = 0.6f + 0.4f * (float)Math.Sin(vehPhase * 6.2832f + 1.7f);
                    float hs = Clamp01(speed / 30f);
                    baseL += (HeliL + HeliSpeedGain * hs) * ro;
                    baseR += (HeliR + HeliSpeedGain * 0.5f * hs) * rq;
                }
#endif

                hadCar = true;
                prevCar = car;
                prevHealth = health;
            }
            else
            {
#if FEAT_DOORS
                if (hadCar)
                {
                    float fcx, fcy, fcz;
                    GET_CHAR_COORDINATES(player, out fcx, out fcy, out fcz);
                    HitFx(Math.Max(DoorOutL, DoorOutR), DoorSideFor(prevCar, fcx, fcy), 0.2f, 1f, 0f, 80f, 0f);   // portazo al bajar, del lado de la puerta
                }
#endif
                hadCar = false;
                hist.Clear();
                // Bajar: si el boton sigue pulsado al salir, el motor se apaga; si ya lo soltaste, el motor sigue encendido
                if (exitHoldStart != 0)
                {
                    bool stillHeld = (padButtons & ExitButtonMask) != 0 || IsKeyPressed(exitKey);
                    if (exitOffDone) { }
                    else if (stillHeld) { EngineOffFx(); lastTapCar = 0; }
                    else { lastTapCar = prevCar; lastTapMs = now; }
                    exitHoldStart = 0; exitOffDone = false;
                }
                engWait = false; engIgniteAt = 0; engSettleStart = 0;
                {
                    float fpx, fpy, fpz;                               // donde esta el personaje a pie: dice por que puerta va a entrar
                    GET_CHAR_COORDINATES(player, out fpx, out fpy, out fpz);
                    lastFootX = fpx; lastFootY = fpy; footPosValid = true;
                }
                wasAir = false;

#if FEAT_LAND || FEAT_MELEE
                float px0, py0, pz0;
                GET_CHAR_COORDINATES(player, out px0, out py0, out pz0);
#endif
#if FEAT_LAND
                // ---- Caida a pie: golpe al aterrizar, segun la velocidad de caida ----
                bool inAir = IS_CHAR_IN_AIR(player);
                float fvz = 0f;
                if (hadFootZ && Math.Abs(pz0 - footZ) < 3f) fvz = (pz0 - footZ) / dt;
                footZ = pz0; hadFootZ = true;
                if (inAir && !footWasAir && fvz > JumpMinVz)
                    HitFx(JumpPower, 0f, 0.6f, 1f, 0f, 60f, 0f);          // despegue al saltar, muy suave
                if (inAir)
                {
                    if (fvz < footMinVz) footMinVz = fvz;
                }
                else if (footWasAir)
                {
                    float fdown = -footMinVz;
                    if (fdown > FallMinVz)
                    {
                        float fk = Clamp01((fdown - FallMinVz) / (FallFullVz - FallMinVz));
                        float fp = FallMinPower + (FallMaxPower - FallMinPower) * fk;
                        Hit(fp, 0f, false, 0.70f);
                        WLog("CAIDA a pie vz=" + fdown.ToString("0.0") + " fuerza=" + fp.ToString("0.00"));
                    }
                    else if (fdown > LandSoftMinVz)
                    {
                        // saltito o escalon: aterrizaje suave
                        float lk = Clamp01((fdown - LandSoftMinVz) / Math.Max(0.1f, FallMinVz - LandSoftMinVz));
                        HitFx(LandSoftMax * (0.35f + 0.65f * lk), 0f, 0.6f, 1f, 0f, 70f, 0f);
                    }
                    footMinVz = 0f;
                }
                footWasAir = inAir;
#endif
#if FEAT_MELEE
                MeleeTick(player, px0, py0, pz0, now);
#endif

#if FEAT_FOOT
                float s;
                GET_CHAR_SPEED(player, out s);

                // ---- Choque contra una pared u objeto corriendo: pierdes mucha velocidad de golpe (soltar el stick es gradual y no cuenta) ----
                if (now - footSpd0T >= 60)
                {
                    float spdDrop = footSpd0 - s;
                    if (footSpd0 > 3.5f && spdDrop > WallBumpMinDrop && now - lastWallMs > 400)
                    {
                        float wk = Clamp01((spdDrop - WallBumpMinDrop) / 4f);
                        HitFx(WallBumpMin + (WallBumpMax - WallBumpMin) * wk, 0f, 0.6f, 1f, 0f, 90f, 0f);
                        lastWallMs = now;
                    }
                    footSpd0 = s; footSpd0T = now;
                }
#if FEAT_LAND
                // ---- Trepar: subir sin saltar (vallas, escaleras, salientes): agarres alternos muy suaves ----
                if (!inAir && fvz > ClimbVzMin && s < 2.8f && now >= nextClimbMs)
                {
                    nextClimbMs = now + (long)ClimbStepMs; climbIdx++;
                    lock (sync)
                    {
                        if ((climbIdx & 1) == 0) { footStartL = now; footAmpL = ClimbAmp; footDurL = 90; }
                        else                     { footStartR = now; footAmpR = ClimbAmp; footDurR = 90; }
                    }
                }
#endif

                // ---- Pasos: alternan motor grave/agudo, mas rapidos y fuertes al correr ----
                if (s > 1.0f)
                {
                    float freq = Math.Min(3.8f, 1.4f + 0.42f * s);
                    float amp  = 0.4f + 0.6f * Clamp01((s - 0.8f) / 5f);   // andando ya se nota algo; corriendo, el maximo
                    stepPhase += freq * dt;
                    if (stepPhase >= 1f)
                    {
                        stepPhase -= 1f;
                        stepIndex++;
                        int gait = s < WalkMaxSpeed ? 0 : (s < JogMaxSpeed ? 1 : 2);
                        float fa = gait == 0 ? FootWalk : (gait == 1 ? FootJog : FootRun);
                        int   fd = gait == 0 ? FootWalkMs : (gait == 1 ? FootJogMs : FootRunMs);
                        if (gait != lastGait)
                        {
                            lastGait = gait;
                            WLog("PASO tipo=" + (gait == 0 ? "caminar" : (gait == 1 ? "trotar" : "correr")) + " vel=" + s.ToString("0.0"));
                        }
                        lock (sync)
                        {
                            if ((stepIndex & 1) == 0) { footStartL = now; footAmpL = fa; footDurL = fd; }                                  // pie izquierdo
                            else                      { footStartR = now; footAmpR = Math.Min(1f, fa * FootRightBoost); footDurR = fd; }   // pie derecho
                        }
                    }
                }
                else
                {
                    stepPhase = 0f;
                }

#if FEAT_PEDS
                // ---- Roce con peatones al pasar cerca corriendo ----
                if (s > PedMinSpeed)
                {
                    float ppx, ppy, ppz;
                    GET_CHAR_COORDINATES(player, out ppx, out ppy, out ppz);
                    int other;
                    if (GET_CLOSEST_CHAR(ppx, ppy, ppz, PedRadius, PedSearchFlagA, PedSearchFlagB, out other) && other != 0 && other != player)
                    {
                        float ox, oy, oz;
                        GET_CHAR_COORDINATES(other, out ox, out oy, out oz);
                        float dx = ox - ppx, dy = oy - ppy;
                        float dist = (float)Math.Sqrt(dx * dx + dy * dy);
                        float closeness = Clamp01(1f - dist / PedRadius);
                        float k = closeness * Clamp01(s / 7f);
                        AddFast(PedBrushLeft * k, PedBrushRight * k);
                    }
                }
#endif
#endif
            }

            // ---- Disparos: un retroceso por CADA tiro, distinto en cada arma (y clic al terminar de recargar) ----
#if FEAT_WEAPONS
            WeaponTick(player, inVehicle, now);
#else
            if (IS_CHAR_SHOOTING(player)) AddPulse(0.28f, 0.7f);
#endif

#if FEAT_EXPLOSION
            try { Explosions(player, now); }
            catch (Exception exx) { WLog("ERROR explosiones: " + exx.Message); }
#endif
#if FEAT_HURT
            try { HealthTick(player, dt); }
            catch (Exception exh) { WLog("ERROR vida: " + exh.Message); }
#endif

            // retumbo de explosion (decae despacio)
            baseL += explL; baseR += explR;
            explL = Math.Max(0f, explL - ExplDecay * dt);
            explR = Math.Max(0f, explR - ExplDecay * dt);

            // Entrega los niveles continuos al motor haptico (hilo propio). Los golpes ya fueron enviados con Fx().
            lock (sync)
            {
                lastTickMs = now;
                layerL = baseL;
                layerR = baseR;
                layerIdleL = idleDL;
                layerIdleR = idleDR;
            }
        }

#if FEAT_WHEELS
        /// <summary>
        /// Suspension por rueda: compara como sube cada rueda respecto al resto.
        /// Una cuesta mueve todas las ruedas igual y se cancela; una acera u objeto sube solo una rueda o un lado.
        /// Devuelve false si no se pudo leer la suspension (entonces se usa el metodo por balanceo).
        /// </summary>
        bool WheelEvents(int car, float cx, float cy, float rx, float ry, float speed, float dt, long now)
        {
            UIntPtr ptr = IVPools.GetVehiclePool().GetAt((uint)car);
            if (ptr == UIntPtr.Zero) return false;
            IVVehicle veh = IVVehicle.FromUIntPtr(ptr);
            IVVehicleWheel[] wheels = veh.Wheels;
            if (wheels == null || wheels.Length < 2) return false;
            int n = Math.Min(wheels.Length, 8);

            // Posicion de la rueda: puede ser mundial o relativa al coche; se detecta sola
            var p0 = wheels[0].Position;
            float d0 = (float)Math.Sqrt((p0.X - cx) * (p0.X - cx) + (p0.Y - cy) * (p0.Y - cy));
            bool world = d0 < 6f;

            for (int i = 0; i < n; i++)
            {
                var p = wheels[i].Position;
                wH[i] = p.Z;
                wSideArr[i] = world ? (p.X - cx) * rx + (p.Y - cy) * ry : p.X;   // >0 = lado derecho
            }

            // Bloqueo de ruedas al frenar: velocidad de giro de las ruedas frente a la velocidad del coche.
            // La relacion se calibra sola cuando el coche rueda libre (sin acelerar ni frenar).
            float ws = 0f;
            for (int i = 0; i < n; i++) ws += Math.Abs(wheels[i].Speed);
            ws /= n;
            if (speed > 8f && curLt < 0.05f && curRt < 0.05f && ws > 0.01f)
            {
                float kNow = ws / speed;
                wheelK = wheelK <= 0f ? kNow : wheelK + (kNow - wheelK) * Math.Min(1f, dt * 0.8f);
            }
            if (wheelK > 0f && speed > 3f)
            {
                float expected = wheelK * speed;
                float lockNow = Clamp01((1f - ws / expected - 0.15f) / 0.5f);
                wheelLockSlip += (lockNow - wheelLockSlip) * Math.Min(1f, dt * 20f);
            }
            else wheelLockSlip = 0f;

            // Patinada al acelerar: las ruedas giran mas rapido de lo que avanza el coche
            if (wheelK > 0f && speed > 1.5f && curRt > 0.5f)
            {
                float spinNow = Clamp01((ws / (wheelK * speed) - 1f - 0.20f) / 0.6f);
                wheelSpinAmt += (spinNow - wheelSpinAmt) * Math.Min(1f, dt * 20f);
            }
            else wheelSpinAmt += (0f - wheelSpinAmt) * Math.Min(1f, dt * 10f);

            if (!wPrevValid || wPrevWorld != world)
            {
                for (int i = 0; i < n; i++) wPrev[i] = wH[i];
                wPrevValid = true; wPrevWorld = world; wLastUpdateMs = now;
                WLog("coche " + car + ": ruedas=" + n + " modo=" + (world ? "mundial" : "relativo") + " d0=" + d0.ToString("0.00"));
                return true;
            }

            // Las posiciones pueden actualizarse menos veces que los fps: solo se mide cuando cambian
            float maxDelta = 0f;
            for (int i = 0; i < n; i++) maxDelta = Math.Max(maxDelta, Math.Abs(wH[i] - wPrev[i]));
            if (maxDelta < 0.0001f) return true;

            float el = (now - wLastUpdateMs) / 1000f;
            if (el < 0.004f) el = 0.004f;
            if (el > 0.1f) el = 0.1f;
            wLastUpdateMs = now;

            float mean = 0f;
            for (int i = 0; i < n; i++) { wRate[i] = (wH[i] - wPrev[i]) / el; wPrev[i] = wH[i]; mean += wRate[i]; }
            mean /= n;

            float magL = 0f, magR = 0f, maxAbs = 0f;
            for (int i = 0; i < n; i++)
            {
                float d = Math.Abs(wRate[i] - mean);
                if (d > maxAbs) maxAbs = d;
                if (wSideArr[i] >= 0f) { if (d > magR) magR = d; }
                else                   { if (d > magL) magL = d; }
            }
            if (maxAbs > 0.3f) wheelAliveUntil = now + 2000;   // la señal de ruedas esta viva
            wheelRough += (maxAbs - wheelRough) * Math.Min(1f, el * 8f);

            float mag = Math.Max(magL, magR);
            if (speed > 0.6f && mag > WheelDead)
            {
                float strength = Clamp01((mag - WheelDead) / (WheelFull - WheelDead));
                float power = WheelGain * (float)Math.Pow(strength, 0.8f);
                float side = (magR - magL) / (magR + magL + 0.001f);
                wheelSide = side;
                wheelSideTime = now;
                float tp = Math.Min(power * TerrainStrength * (1f - CornerSuppress * cornerAmt), TerrainMax);
                if (now - lastImpactMs >= (long)(ImpactQuietMs * (0.5f + lastImpactPower)))
                {
                    Hit(tp, side, true, 0.10f);
                    BumpEcho(tp, side, speed, now);
                }
                WLog("EVENTO mag=" + mag.ToString("0.00") + " izq=" + magL.ToString("0.00") + " der=" + magR.ToString("0.00")
                     + " fuerza=" + power.ToString("0.00") + " lado=" + side.ToString("0.00") + " vel=" + speed.ToString("0.0"));
            }
            return true;
        }
#endif

#if FEAT_PEDHIT
        /// <summary>
        /// Atropellos: busca peatones a pie pegados al coche y, si lo tocan, da un golpe (mas fuerte cuanto mas rapido)
        /// y un retumbo suave mientras el coche pasa sobre el cuerpo. El lado sale de donde esta el peaton.
        /// </summary>
        void PedHits(int car, int player, float cx, float cy, float cz, float fx, float fy, float rx, float ry, float speed, long now)
        {
            if (speed < 1.0f) return;

            IVPool pool = IVPools.GetPedPool();
            int slots = (int)Math.Min(512u, Math.Max(pool.Count, (uint)Math.Max(0, pool.Top)));

            for (int slot = 0; slot < slots; slot++)
            {
                if (!pool.IsValid(slot)) continue;
                UIntPtr ptr = pool.Get(slot);
                if (ptr == UIntPtr.Zero) continue;
                int ped = (int)pool.GetIndex(ptr);
                if (ped == player || ped == 0) continue;

                float px, py, pz;
                GET_CHAR_COORDINATES(ped, out px, out py, out pz);
                float dx = px - cx, dy = py - cy;
                float along  = dx * fx + dy * fy;
                float across = dx * rx + dy * ry;
                if (Math.Abs(along) > 3.4f || Math.Abs(across) > 2.0f || Math.Abs(pz - cz) > 2.5f) continue;
                if (IS_CHAR_IN_ANY_CAR(ped)) continue;               // ocupantes de coches no cuentan
                if (!IS_CHAR_TOUCHING_VEHICLE(ped, car)) continue;

                long last;
                bool fresh = !pedTouch.TryGetValue(ped, out last) || now - last > 500;
                pedTouch[ped] = now;

                float side = Math.Max(-1f, Math.Min(1f, across / 1.0f));
                float sp = Clamp01(speed / 18f);
                if (fresh)
                {
                    Hit(Clamp01((PedHitMin + (PedHitMax - PedHitMin) * sp) * PedHitStrength), side, false, 0.30f);   // golpe inicial
                    WLog("ATROPELLO ped=" + ped + " vel=" + speed.ToString("0.0") + " lado=" + side.ToString("0.00"));
                }
                else
                {
                    Hit(Clamp01((PedOverMin + (PedOverMax - PedOverMin) * sp) * PedHitStrength), side, true, 0.30f);    // pasando sobre el cuerpo
                }
            }

            if (now - pedPruneMs > 5000)
            {
                pedPruneMs = now;
                var old = new List<int>();
                foreach (var kv in pedTouch) if (now - kv.Value > 3000) old.Add(kv.Key);
                for (int i = 0; i < old.Count; i++) pedTouch.Remove(old[i]);
            }
        }
#endif

        // ================== Efectos nuevos ==================

        /// <summary>
        /// Maximo de bache segun el vehiculo: suspension buena o de gran recorrido = poco (BumpGainSoft),
        /// dura = mucho (BumpGainStiff). Los coches que no estan en la lista usan el valor normal.
        /// </summary>
        float BumpGainFor(int car, int kind)
        {
            if (kind == 1) return BumpGainStiff;
            if (kind == 2) return BoatChopGain;
            float g = BumpGainDefault;
#if FEAT_VEHCLASS
            try
            {
                GET_CAR_MODEL(car, out var m);
                uint h = unchecked((uint)Convert.ToInt64(m));
                float v;
                if (SuspGain.TryGetValue(h, out v)) g = v;
                WLog("VEHICULO modelo=0x" + h.ToString("X8") + " baches hasta " + g.ToString("0.00") + (SuspGain.ContainsKey(h) ? "" : " (no esta en la lista: valor normal)"));
            }
            catch (Exception ex) { WLog("ERROR modelo: " + ex.Message); }
#endif
            return g;
        }

#if FEAT_VEHCLASS
        static uint NameHash(string name)
        {
            uint h = 0;
            string t = name.ToLowerInvariant();
            unchecked
            {
                for (int i = 0; i < t.Length; i++) { h += t[i]; h += h << 10; h ^= h >> 6; }
                h += h << 3; h ^= h >> 11; h += h << 15;
            }
            return h;
        }

        static Dictionary<uint, float> SuspGain = new Dictionary<uint, float>();

        static Dictionary<uint, float> BuildSuspGain()
        {
            var d = new Dictionary<uint, float>();
            // Suspension blanda o de gran recorrido: se nota poco
            string[] soft = { "admiral", "washington", "schafter", "emperor", "merit", "stretch", "presidente", "oracle", "cognoscenti",
                              "landstalker", "huntley", "patriot", "serrano", "moonbeam", "minivan", "perennial", "pinnacle", "dilettante",
                              "mule", "benson", "biff", "packer", "phantom", "pony", "steed", "burrito", "speedo", "boxville", "bobcat",
                              "bus", "e109", "ambulance", "firetruk", "stockade", "trashmaster", "yankee", "cabby", "taxi", "taxi2" };
            // Suspension dura: se nota mas
            string[] stiff = { "infernus", "comet", "turismo", "banshee", "supergt", "bullet", "coquette", "feltzer", "sultanrs", "sentinel",
                               "dukes", "sabregt", "stallion", "vigero", "futo", "blista", "uranus", "buffalo", "police", "police2", "policew", "fbi", "noose" };
            for (int i = 0; i < soft.Length; i++)  d[NameHash(soft[i])]  = BumpGainSoft;
            for (int i = 0; i < stiff.Length; i++) d[NameHash(stiff[i])] = BumpGainStiff;
            return d;
        }
#endif

#if FEAT_EXPLOSION
        /// <summary>Explosion cerca del jugador: retumbo grave que decae despacio; mas fuerte cuanto mas cerca.</summary>
        void Explosions(int player, long now)
        {
            if (now < explCooldownUntil) return;
            float ex, ey, ez;
            GET_CHAR_COORDINATES(player, out ex, out ey, out ez);
            int last = ExplRadius.Length - 1;
            if (!IS_EXPLOSION_IN_SPHERE(-1, ex, ey, ez, ExplRadius[last])) return;

            int band = last;
            for (int i = 0; i < last; i++)
                if (IS_EXPLOSION_IN_SPHERE(-1, ex, ey, ez, ExplRadius[i])) { band = i; break; }

            float ep = ExplPower[band];
            if (ep > explL) explL = ep;
            float er = ep * ExplRightShare;
            if (er > explR) explR = er;
            Fx(ep, er, 1f, 0f, 260f, 0f);   // onda de choque seca; despues sigue el retumbo grave
            explCooldownUntil = now + ExplCooldownMs;
            WLog("EXPLOSION a menos de " + ExplRadius[band].ToString("0") + " m, fuerza=" + ep.ToString("0.00"));
        }
#endif

#if FEAT_HURT || FEAT_MELEE
        float ReadHealth(int ped)
        {
            GET_CHAR_HEALTH(ped, out var h);
            return (float)Convert.ToDouble(h);
        }
#endif

#if FEAT_HURT
        /// <summary>Si el jugador pierde vida (bala, golpe, caida...) da un golpe seco; con poca vida, late el corazon.</summary>
        void HealthTick(int player, float dt)
        {
            float hp = ReadHealth(player);
            if (hp > hpMax) hpMax = hp;

            if (hadHp)
            {
                float drop = prevHp - hp;
                if (drop > HurtDropMin && drop < 250f)
                {
                    float hk = Clamp01((drop - HurtDropMin) / (HurtDropFull - HurtDropMin));
                    float hpw = HurtMin + (HurtMax - HurtMin) * hk;
                    AddPulse(hpw * 0.65f, hpw);
                    WLog("HERIDA vida " + prevHp.ToString("0") + " -> " + hp.ToString("0") + " fuerza=" + hpw.ToString("0.00"));
                }
            }
            prevHp = hp; hadHp = true;

#if FEAT_HEART
            // En GTA IV la vida parece ir de 100 (muerto) a 200 (llena); si el maximo visto es menor, se toma de 0
            float off  = hpMax >= 150f ? 100f : 0f;
            float span = (off > 0f ? Math.Max(hpMax, 200f) : Math.Max(hpMax, 1f)) - off;
            float hr   = (hp - off) / span;
            if (hr > 0.01f && hr < HeartLow)
            {
                float sev = 1f - hr / HeartLow;
                float bpm = HeartBpmLow + (HeartBpmCrit - HeartBpmLow) * sev;
                float hsc = 0.6f + 0.4f * sev;
                heartPhase += dt * bpm / 60f;
                if (heartPhase >= 1f)
                {
                    heartPhase -= 1f; heartDub = false;
                    AddPulse(HeartL * hsc, HeartR * hsc);                 // "lub"
                }
                else if (!heartDub && heartPhase >= 0.30f)
                {
                    heartDub = true;
                    AddPulse(HeartL * 0.7f * hsc, HeartR * 0.7f * hsc);   // "dub"
                }
            }
            else heartPhase = 0f;
#endif
        }
#endif

#if FEAT_MELEE
        /// <summary>Golpe cuerpo a cuerpo que conecta: el peatón mas cercano pierde vida mientras no estas disparando.</summary>
        void MeleeTick(int player, float px, float py, float pz, long now)
        {
            if (IS_CHAR_SHOOTING(player)) { meleeTarget = 0; return; }

            int tgt;
            if (GET_CLOSEST_CHAR(px, py, pz, MeleeRadius, PedSearchFlagA, PedSearchFlagB, out tgt) && tgt != 0 && tgt != player)
            {
                float th = ReadHealth(tgt);
                if (tgt == meleeTarget && meleePrevHp - th > 1f && now - meleeLastMs > MeleeCooldownMs)
                {
                    float mk = Clamp01((meleePrevHp - th) / 40f);
                    float mpL = MeleeMinL + (MeleeMaxL - MeleeMinL) * mk;
                    float mpR = MeleeMinR + (MeleeMaxR - MeleeMinR) * mk;
                    float mp = mpL;
                    AddPulse(mpL, mpR);
                    meleeLastMs = now;
                    WLog("GOLPE cuerpo a cuerpo dano=" + (meleePrevHp - th).ToString("0") + " fuerza=" + mp.ToString("0.00"));
                }
                meleeTarget = tgt; meleePrevHp = th;
            }
            else meleeTarget = 0;
        }
#endif

#if FEAT_WEAPONS
        int  wpnId = -999, wpnClip = -1, wpnBurst;
        long wpnLastShot = -100000;
        int  lastWeaponLogged = -999;

        /// <summary>
        /// Retroceso: un golpe por cada tiro. El tiro se detecta porque baja la municion del cargador (exacto, sirve a cualquier
        /// cadencia). Si el juego no da la municion, se cuenta por el tiempo entre tiros propio de cada arma.
        /// </summary>
        void WeaponTick(int player, bool inVehicle, long now)
        {
            bool shooting = IS_CHAR_SHOOTING(player);
            int id = -999, clip = -1;
            try
            {
                GET_CURRENT_CHAR_WEAPON(player, out var w);
                id = Convert.ToInt32(w);
                GET_AMMO_IN_CLIP(player, w, out var c);
                clip = Convert.ToInt32(c);
            }
            catch { }

            bool sameWeapon = (id == wpnId);
            bool clipFired = sameWeapon && wpnClip >= 0 && clip >= 0 && clip < wpnClip;
#if FEAT_RELOAD
            // clic cuando termina una recarga (el cargador sube sin que estes disparando)
            if (!inVehicle && sameWeapon && wpnClip >= 0 && clip > wpnClip && !shooting)
                AddPulse(ReloadL, ReloadR);
#endif
            wpnId = id; wpnClip = clip;
            if (id <= 0) return;                                  // sin arma

            float[] g = GunFor(id);
            float interval = g[3];
            // respaldo si no hay datos de municion: tiempo entre tiros de esta arma (clip == 0: sin cargador = cuerpo a cuerpo)
            bool timedFire = shooting && !clipFired && clip != 0 && (now - wpnLastShot) >= (long)(interval * 1.35f);
            if (!clipFired && !timedFire) return;

            // rafaga: si el tiro anterior fue hace poco, se acumula retroceso
            if (now - wpnLastShot < (long)(interval * 1.8f + 80f)) { if (wpnBurst < 40) wpnBurst++; }
            else wpnBurst = 0;
            wpnLastShot = now;

            float bf = g[4] * Clamp01(wpnBurst / 12f);
            float kl = Clamp01(g[0] * RecoilStrength * (1f + 0.30f * bf));   // motor grave: la patada
            float kr = Clamp01(g[1] * RecoilStrength * (1f + 0.15f * bf));   // motor agudo: el chasquido
            float dec = g[2];
            if (interval < 160f) dec = Math.Min(dec, interval * 0.85f);      // armas rapidas: la cola no tapa el siguiente tiro
            Fx(kl, kr, 1f, 0f, dec, 0f);

            // segundo golpe mecanico (corredera, bombeo, cerrojo, escape del cohete)
            if (g[5] > 0f || g[6] > 0f)
                Fx(Clamp01(g[5] * RecoilStrength), Clamp01(g[6] * RecoilStrength), 1f, 0f, 55f, g[7]);

            if (id != lastWeaponLogged)
            {
                lastWeaponLogged = id;
                WLog("ARMA id=" + id + " -> grave " + kl.ToString("0.00") + " agudo " + kr.ToString("0.00") + " intervalo " + interval.ToString("0") + " ms" + (clipFired ? " (tiro por municion)" : " (tiro por tiempo)"));
            }
        }

        /// <summary>Que perfil de retroceso le toca a cada arma.</summary>
        static float[] GunFor(int id)
        {
            int cls;
            if (!weaponMapUser.TryGetValue(id, out cls))
            {
                if      (id == WidPistol)                  cls = 0;
                else if (id == WidDeagle)                  cls = 1;
                else if (id == WidShotgunA)                cls = 2;
                else if (id == WidShotgunB)                cls = 3;
                else if (id == WidSmgA)                    cls = 4;
                else if (id == WidSmgB)                    cls = 5;
                else if (id == WidRifleA)                  cls = 6;
                else if (id == WidRifleB)                  cls = 7;
                else if (id == WidSniperA)                 cls = 8;
                else if (id == WidSniperB)                 cls = 9;
                else if (id == WidRocket)                  cls = 10;
                else                                       cls = 11;
            }
            return GunTable[cls];
        }

        static int ClassByName(string n)
        {
            switch (n)
            {
                case "pistola": case "pistol":                          return 0;
                case "deagle":                                          return 1;
                case "escopeta": case "shotgun": case "pump":           return 2;
                case "combate": case "combat":                          return 3;
                case "uzi": case "smg": case "subfusil":                return 4;
                case "mp5":                                             return 5;
                case "ak47": case "ak": case "fusil": case "rifle":     return 6;
                case "m4":                                              return 7;
                case "francotirador": case "sniper":                    return 8;
                case "cerrojo": case "bolt":                            return 9;
                case "cohete": case "rocket": case "rpg":               return 10;
                case "generica": case "generic":                        return 11;
            }
            return -1;
        }

        static void ParseWeaponMap()
        {
            weaponMapUser.Clear();
            if (string.IsNullOrEmpty(WeaponMap)) return;
            string[] items = WeaponMap.Split(',');
            for (int i = 0; i < items.Length; i++)
            {
                string[] kv = items[i].Split(':');
                if (kv.Length != 2) continue;
                int wid;
                if (!int.TryParse(kv[0].Trim(), out wid)) continue;
                int cls = ClassByName(kv[1].Trim().ToLowerInvariant());
                if (cls >= 0) weaponMapUser[wid] = cls;
            }
        }
#endif

        /// <summary>
        /// Golpe con direccion. side: -1 = izquierda, 0 = centro/frontal, +1 = derecha.
        /// Izquierda carga el motor grave (izquierdo del mando); derecha carga el agudo (derecho, mas debil, por eso se refuerza).
        /// </summary>
        void Hit(float power, float side, bool fast, float cross = 0.25f)
        {
            // cross = cuanto llega al motor del lado contrario (0.10 = casi nada, 1 = igual)
            cross *= StereoCross;
            side = SharpenSide(side);
            float wl = Clamp01(1f - Math.Max(0f, side));
            float wr = Clamp01(1f + Math.Min(0f, side));
            float l = power * (cross + (1f - cross) * wl);
            float r = power * (cross + (1f - cross) * wr) * RightBoost;
            if (fast) AddFast(l, r); else AddPulse(l, r);
        }

        // Golpe largo (choques, daño, disparos): cae despacio. Dura segun su fuerza (PulseDecayPerSecond).
        void AddPulse(float left, float right)
        {
            float p = Math.Max(left, right);
            Fx(left, right, 1f, 0f, p / PulseDecayPerSecond * 1000f, 0f);
        }

        // Golpe corto (baches, pasos, marchas, roce). Antes duraba 1 frame; ahora MinPulseMs como minimo.
        void AddFast(float left, float right)
        {
            float p = Math.Max(left, right);
            Fx(left, right, 1f, 0f, p / FastDecayPerSecond * 1000f, 0f);
        }

        // Convierte 0..1 a un valor que el motor del mando realmente note, de forma gradual
        static float Shape(float v, float motorMin)
        {
            if (v < NoiseFloor) return 0f;
            return motorMin + v * (1f - motorMin);
        }

        // Un paso: fuerza constante durante su duracion (asi el 3% no se corta por el suelo de ruido); cada pie solo mueve su motor
        static float FootEnv(long start, float amp, int dur, long now, float scale, float motorMin)
        {
            if (amp <= 0f || dur <= 0) return 0f;
            long age = now - start;
            if (age < 0 || age >= dur) return 0f;
            float v = Clamp01(amp * scale);
            return v <= 0f ? 0f : motorMin + v * (1f - motorMin);   // sin suelo de ruido: asi el 1% tambien se nota
        }

        static float Clamp01(float v)
        {
            return v < 0f ? 0f : (v > 1f ? 1f : v);
        }

        static void ReadTriggers(out float lt, out float rt)
        {
            lt = 0f; rt = 0f;
            try
            {
                XINPUT_STATE st;
                uint r = GetState(pad, out st);
                if (r != 0)
                {
                    int t = Environment.TickCount;
                    if (t - padNextScan >= 0)
                    {
                        padNextScan = t + 1000;
                        for (uint i = 0; i < 4; i++)
                        {
                            if (GetState(i, out st) == 0) { pad = i; r = 0; break; }
                        }
                    }
                }
                if (r == 0)
                {
                    lt = st.Gamepad.bLeftTrigger / 255f;
                    rt = st.Gamepad.bRightTrigger / 255f;
                    padButtons = st.Gamepad.wButtons;
                }
            }
            catch (DllNotFoundException) { use910 = true; }
            catch (EntryPointNotFoundException) { use910 = true; }
        }

        static void Send(ushort left, ushort right)
        {
            var vib = new XINPUT_VIBRATION { wLeftMotorSpeed = left, wRightMotorSpeed = right };
            try
            {
                if (!use910) SetState14(pad, ref vib);
                else         SetState910(pad, ref vib);
            }
            catch (DllNotFoundException)
            {
                use910 = true;
                try { SetState910(pad, ref vib); } catch { }
            }
            catch (EntryPointNotFoundException)
            {
                use910 = true;
                try { SetState910(pad, ref vib); } catch { }
            }
        }
    }
}
