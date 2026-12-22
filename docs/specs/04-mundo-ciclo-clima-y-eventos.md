# 04 — Mundo, Mapa V1, Ciclo Horario, Climas y Eventos

> **Módulos Unity:** `Assets/_Project/World/`, `Assets/_Project/Weather/`, `Assets/_Project/Events/`  
> **Dependencias:** `Core` (EventBus), `Parking` (`StreetZone`), `AI` (spawn de tráfico, policía, rivales y ladrones), `UI` (alertas en celular)

---

## 1. Diseño del Barrio V1 (Mapa Vivo y Escalable)

En lugar de una ciudad gigante y vacía desde el día uno, V1 transcurre en **un barrio urbano compacto, denso e interconectado** (~250m × 250m `[Propuesta del desarrollador]`), recorrible a pie o en "vehículos de pobre" en menos de un minuto, con 3 cuadras trabajables bien diferenciadas y callejones que conectan todo para escapar de la policía o esconderse a mear/cagar.

### Zonas del Barrio V1
```
             [Estadio / Anfiteatro Cercano]
                          │
       ┌──────────────────┴──────────────────┐
       │   CUADRA 3: Zona Eventos / Avenida  │  ← Desborde en Partidos y Recitales
       └──────────┬───────────────┬──────────┘
                  │  (Callejón)   │
  [Comisaría] ────┤               ├──── [Feria / Chatarrería]
                  │               │
       ┌──────────┴───────────────┴──────────┐
       │  CUADRA 2: Boliches y Comercios     │  ← Inicialmente de Rivales; Tiendas (robos!), Boliche (noche/VIP)
       └──────────┬───────────────┬──────────┘
                  │  [SEMÁFORO]   │  ← Tránsito pasante: limpiar vidrios contrarreloj en rojo!
  [Almacén de ────┤   (Esquina)   ├──── [Plaza / Baldío]
   Mala Fama]     │               │      (Carpa + Amigos cuidacoches)
       ┌──────────┴───────────────┴──────────┐
       │    CUADRA 1: Tu Cuadra Base         │  ← Tuya desde Día 1; residencial/mixta, tráfico estable
       └─────────────────────────────────────┘
```

### Cada calle es un módulo `StreetZone` (Territorio Conquistable en V1)
Todas las cuadras usan exactamente el mismo componente `StreetZone` (con su `StreetZoneConfigSO` y estado vivo de `ownerId`), permitiendo conquistar el barrio en V1 y escalar a barrios nuevos + empleados NPC en Fase 2:
- **Cuadra 1 — Tu Cuadra Base *(Tuya desde el Día 1)*:** tráfico moderado, pocos policías, garajes sencillos, invasiones ocasionales de rivales. Ideal para arrancar y aprender.
- **Cuadra 2 — Comercial y Boliche *(Controlada inicialmente por Rivales)*:** tenés que ganártela derrotando a los cuidacoches rivales que la defienden. Mañana/tarde de comercios (conductores apurados, tiendas cercanas donde pueden ocurrir robos, más policía) y **noche explosiva de boliche** (borrachos, pedidos de Valet, propinas altas, peleas).
- **Cuadra 3 — Avenida / Acceso a Eventos *(Controlada inicialmente por Rivales más duros)*:** la cuadra más codiciada; ganarla abre la mina de oro caótica de **Día de Partido** y **Recital**.
- **Esquina con Semáforo Real (`TrafficLightIntersection`):** intersección entre Cuadra 1 y Cuadra 2 con ciclo Rojo/Amarillo/Verde real y tránsito pasante que frena en fila, pensada específicamente para correr a limpiar vidrios contrarreloj antes de que corte el rojo.
- **Puntos de interés fijos:**
  - **Almacén de Mala Fama:** abierto Mañana y Tarde (y ventanilla nocturna cara `[Propuesta del desarrollador]`).
  - **Plaza / Baldío y Callejones:** lugares naturales para armar la carpa, juntarse con cuidacoches amigos, buscar colillas/botellas y esconderse de la policía o hacer tus necesidades.
  - **Feria / Chatarrería:** equipo callejero, celular descartable, vehículos de pobre y mejoras de carpa.
  - **Callejón del Contacto:** vendedor nocturno de drogas y armas improvisadas.
  - **Comisaría:** punto de salida de patrullas y donde despertás si te arrestan en V1.

---

## 2. Ciclo Horario: Mañana → Tarde → Noche (`TimeOfDaySystem`)

El día avanza de forma continua por **3 bloques horarios bien marcados** `[Propuesta del desarrollador: ~15–18 minutos reales por día completo, configurable en TimeConfigSO]`:

| Bloque | Horario in-game | Iluminación URP | Ritmo de Calle |
|---|---|---|---|
| **Mañana** | `07:00 – 13:00` | Luz fría/cálida matinal, sombras largas | Tránsito de oficinas y comercios, conductores apurados, policía normal, almacén abierto |
| **Tarde** | `13:00 – 20:00` | Sol alto → atardecer anaranjado | Pico comercial, mayor presencia de rivales disputando cuadras, eventos de partido/tiendas |
| **Noche** | `20:00 – 04:00` | Noche azulada/urbana, faroles, neón del boliche y luces de autos | Boliches y recitales, abundan borrachos y pedidos de Valet, visibilidad reducida (brilla la **linterna**), vendedor de drogas activo, robos y más operativos policiales |

- **Cierre del día:** al llegar a las `04:00` (o cuando tu `Energía` cae a `0`), si no dormiste en tu carpa el personaje cae rendido donde esté (con riesgo de robo callejero). Dormir en la carpa salta limpio a las `07:00` del día siguiente, aplica resacas y guarda la partida.

---

## 3. Sistema de Clima (`WeatherSystem` + `WeatherProfileSO`)

Cada día (y con posibilidad de transición a mitad del día) se selecciona un perfil climático que afecta **visuales, audio, autos, NPCs y supervivencia**:

| Clima | Visual / Audio (URP + Partículas) | Impacto Real en Gameplay |
|---|---|---|
| **Despejado / Templado** | Cielo claro, luz vibrante | Valores estándar; excelente visibilidad |
| **Calor Extremo** | Tinte cálido/vibración sutil, sol fuerte | La **Sed** baja 2x más rápido; conductores más impacientes y malhumorados; agua y cerveza rinden más |
| **Frío** | Tinte azulado, vaho/viento | Baja la **Energía** más rápido y genera temblor leve si no tenés **Abrigo** o **Alcohol** encima |
| **Lluvia** | Partículas de lluvia, asfalto mojado/reflejos, truenos | Los autos llegan con **parabrisas muy sucios** (oportunidad de oro para limpiar vidrios), distancia de frenado `+25%`, policía tiene menor rango de visión, lava "regalitos" de la calle |
| **Nieve** | Copos cayendo, suelo blanquecino, cielo gris claro | Frío intenso, autos derrapan más (`+50%` distancia de frenado en *"dale… ¡PARÁ!"*), menor tránsito común pero propinas más altas |

---

## 4. Eventos Dinámicos de Ciudad (`CityEventSystem` + `CityEventSO`)

Los eventos rompen la rutina y son uno de los motores principales para mantener al jugador enganchado durante muchas horas.

### 4.1 Eventos Programados (Anunciados en el Celular Descartable / por Amigos)
1. **Noche de Boliche** *(frecuente fines de semana in-game, Cuadra 2, Noche)*:
   - +100% tráfico nocturno, mayoría de conductores **Borrachos** y **VIPs**.
   - Se triplica la probabilidad de **Valet con llaves** y propinas altas.
   - Mayor probabilidad de peleas con otros cuidacoches y aparición de colillas/botellas tiradas en la vereda.
2. **Día de Partido de Fútbol** *(1–2 veces por semana in-game, Cuadra 3 + desborde a Cuadras 1 y 2, Tarde)*:
   - Aluvión masivo de autos durante una ventana de 2 horas in-game antes del partido → prueba máxima de **Tetris de cuadra** (espacios apretados, doble fila tentadora).
   - Conductores eufóricos o agresivos; propinas muy grandes si los acomodás rápido.
   - *(Gancho Fase 2: aquí se engancharán las **apuestas clandestinas** del resultado del partido).*
3. **Recital / Show Nocturno** *(semanal, Cuadra 3, Noche)*:
   - Gran cola de autos buscando lugar rápido bajo presión de tiempo; muchos autos con vidrios sucios y clientes dispuestos a pagar extra.
   - Fuerte presencia policial controlando la avenida.

### 4.2 Eventos Emergentes Callejeros (Ocurren en tiempo real)
4. **Robo en Tienda Cercana** *(Cuadra 2, Tarde o Noche)*:
   - Suena la alarma de una tienda, un NPC ladrón sale corriendo con una bolsa y a los pocos segundos aparece la policía persiguiéndolo.
   - **Opciones emergentes del jugador (sin guion rígido):**
     - **Ignorarlo** y seguir laburando mientras la policía está distraída (oportunidad perfecta para rayar un auto o hacer doble fila sin que te miren).
     - **Recoger el botín caído** (a veces al ladrón se le cae efectivo o un ítem al correr — si te ve la policía levantándolo, te culpan a vos!).
     - **Trabar / golpear al ladrón** para hacerle tirar algo o quedar bien con el comerciante (descuento temporal en tienda).
5. **Redada / Operativo Policial** *(aleatorio si hubo muchos delitos en el barrio)*:
   - Dos patrullas recorren las cuadras durante 1–2 horas in-game; tus amigos cuidacoches te avisan por el celular para que escondas drogas/armas en la carpa y trabajes "derecho".

---

## 5. Contratos de Datos (ScriptableObjects Clave)

> Textos visibles localizados vía `LocalizedString` (`Unity Localization`, Español + Inglés).

- `StreetZoneConfigSO`: `zoneId`, `displayName (LocalizedString)`, `defaultOwnerId` (`Player` en Cuadra 1, `RivalCrew_*` en Cuadras 2 y 3), `initialRivalDefenders[]`, `baseTrafficRateByBlock[3]`, `policePresenceLevel`, `rivalInvasionChance`, `driverProfileWeights[]`.
- `TrafficLightConfigSO`: `redDurationSeconds`, `yellowDurationSeconds`, `greenDurationSeconds`, `throughTrafficSpawnRate`, `maxQueueLength`.
- `TimeConfigSO`: `realSecondsPerGameDay`, `morningStartHour`, `afternoonStartHour`, `nightStartHour`, `dayEndHour`, `lightGradients`.
- `WeatherProfileSO`: `weatherType`, `displayName (LocalizedString)`, `thirstDrainMult`, `energyDrainMult`, `carBrakeDistanceMult`, `windshieldDirtRate`, `npcVisionMult`, `particlePrefab`, `postProcessProfile`, `ambientAudioClip`.
- `CityEventSO`: `eventId`, `displayName (LocalizedString)`, `eventKind` (`Scheduled`, `Emergent`), `targetZoneId`, `validTimeBlocks`, `trafficMultiplier`, `tipMultiplier`, `valetChanceBonus`, `phoneAnnouncementText (LocalizedString)`, `eventBehaviourPrefab`.
