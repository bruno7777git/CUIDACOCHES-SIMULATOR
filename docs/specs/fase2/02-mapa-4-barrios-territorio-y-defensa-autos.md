# 02 — Mapa Abierto de 4 Barrios, Adquisición de Territorio y Defensa de Autos

> **Hito asociado:** **Hito 8**
> **Módulos Unity:** `Assets/_Project/Gameplay/World/`, `Assets/_Project/Gameplay/Parking/`, `Assets/_Project/Gameplay/AI/`, `Assets/_Project/Data/World/`, `Assets/_Project/Scenes/Neighborhood_01.unity`

---

## 1. Arquitectura del Mundo Abierto (4 Barrios en Una Sola Escena)

Toda la ciudad de Fase 2 vive en **`Neighborhood_01.unity`** expandida como un mapa continuo **siempre accesible a pie o en vehículos de pobre** (sin pantallas de carga ni menús de viaje entre barrios).

### 1.1 Distribución Espacial de los 4 Barrios `[Propuesta del desarrollador]`
Se organiza la ciudad en una grilla urbana legible de **~320 m × 280 m** (aprox. 2–3 minutos a pie de punta a punta, ~45 s en motito), con avenidas conectoras, veredas continuas y señalización visible de cada barrio:

```text
               [ NORTE: BARRIO DE LOS RICOS ]
               (2 cuadras · mansiones, cafés chetos, mucha policía)
                               |
   [ OESTE: BARRIO DEL ESTADIO ] --- [ CENTRO: BARRIO URBANO (V1) ] --- [ ESTE: BARRIO PELIGROSO ]
   (2 cuadras · Estadio,       )     (3 cuadras · tu base inicial, )    (2 cuadras · boliches 24/7,
    picos masivos días partido )      almacén, cafetería, comisaría)     kiosco reducidor, garito)
```

Total de cuadras controlables (`StreetZone`): **9 cuadras** (3 del Barrio Urbano de V1 + 2 por cada uno de los 3 barrios nuevos).

### 1.2 Identidad y Reglas de Cada Barrio (`NeighborhoodConfigSO`)

Se crea un ScriptableObject `NeighborhoodConfigSO` que agrupa las `StreetZone` de cada barrio y define sus modificadores de simulación:

| Barrio | Cuadras | Tráfico y Economía `[Propuesta]` | Seguridad, Policía y Riesgo | Puntos de Interés |
|---|---|---|---|---|
| **1. Barrio Urbano** *(Inicial)* | 3 (`zone_01` tuya, `zone_02` y `zone_03` rivales) | Tráfico estable `1.0x`, propinas base (`$15–$45`), autos compactos/sedanes. | Policía moderada, ladrones de autos raros (`bajo`), peatones mixtos. | Almacén de Mala Fama, **Cafetería urbana**, Feria, Contacto, Comisaría, tu carpa inicial. |
| **2. Barrio del Estadio** | 2 (`zone_estadio_01`, `zone_estadio_02`) | Calmo días normales (`0.55x`), **explota en Días de Evento del Estadio** (`2.6x` tráfico, propinas `1.5x`, alta oferta de Valet). | Policía fuerte solo en días de partido; hinchas calientes (fáciles de pelear si rayás autos). | **Estadio** (fachada/explanada), puestos callejeros, estacionamientos anchos. |
| **3. Barrio Peligroso** | 2 (`zone_peligroso_01`, `zone_peligroso_02`) | Tráfico nocturno constante (`1.4x` de noche por boliches siempre abiertos), propinas medias (`$25–$60`). | **Alta violencia callejera** (peatones/rivales agresivos), **riesgo muy alto de ladrones de autos**, policía entra poco pero cuando entra va dura. | **Boliches nocturnos siempre abiertos**, **Kiosco Reducidor** (compra lo robado), **Garito de Apuestas** (interior 3D caminable directo con salida trasera al callejón). |
| **4. Barrio de los Ricos** | 2 (`zone_ricos_01`, `zone_ricos_02`) | Autos caros (SUV/deportivos), **propinas muy altas (`2.2x`, `$60–$140`)** y mucho Valet. | **Alta presencia policial** y tolerancia cero: olor/suciedad reduce propinas fuerte, cometer delitos alerta patrullas rápido, autos con **mejor botín en guantera/radio** pero alarmas más frecuentes. | Cafés/locales chetos, mansiones con entradas de garaje estrictas, garitas de seguridad. |

### 1.3 Calendario Semanal del Estadio `[Propuesta del desarrollador]`
- El `TimeOfDaySystem` expone día de la semana (`dayNumber % 7`, o días clave fijos como **Días 2, 5, 7** de cada semana).
- En los días de partido/recital del estadio, el `CityEventSystem` activa el pico masivo en **Barrio del Estadio** y envía un mensaje temprano al **Celular descartable** (`"¡Hoy juega en el Estadio! Se llena de autos"`), premiando al jugador que asignó empleados o se traslada ahí en esos días.

### 1.4 Optimización por Distancia (`DistrictActivationManager`)
Para mantener 60 FPS en una sola escena abierta con 4 barrios:
- **Radio Activo (`<= 95 m` del jugador):** `TrafficSpawner`, `CarAIController`, peatones y empleados contratados corren en simulación física completa (modelos 3D, animaciones, colisiones, estacionamiento real).
- **Radio Remoto (`> 95 m` del jugador):** se pausan los spawners de tráfico físico de ese barrio (despawneando autos sin interacción pendiente) y los cuidacoches contratados de esas cuadras pasan automáticamente a simulación estadística en segundo plano (`IStreetIncomeSimulator`, detallado en Doc 03).
- Al caminar hacia otro barrio, la transición es imperceptible: el barrio entrante reactiva su tráfico y posiciona a tus empleados activos en sus cuadras antes de que queden a la vista (`~85–95 m`).

### 1.5 Autos Estacionados Ambientales (`AmbientParkedCarSpawner`) `[Propuesta del desarrollador]`
Para que el mapa se sienta vivo y siempre existan autos estacionados saqueables en **todos los barrios** (incluso en cuadras todavía no conquistadas/compradas como el Barrio de los Ricos):
- Cada barrio cuenta con slots ambientales dedicados (entradas laterales/dársenas o huecos reservados del cordón que no bloquean los huecos activos del jugador en `CurbSpaceSolver`).
- Cuando el barrio entra en radio activo (`<= 95 m`), `AmbientParkedCarSpawner` mantiene `2–4` autos estacionados acordes al tier del barrio (compactos en Urbano, autos de lujo/SUV en Ricos) con botín de guantera/radio generado.
- El temporizador de despawn de cualquier auto estacionado (ambiental o estacionado por el jugador) se **pausa automáticamente** mientras el jugador lo está forzando o saqueando por dentro.

---

## 2. Adquisición Mixta de Cuadras (Violencia + Compra)

Cada `StreetZoneConfigSO` incorpora su método de adquisición (`ZoneAcquisitionMode`):

### 2.1 Cuadras de Conquista Violenta (`ViolentLeader`)
- **Dónde aplica:** Cuadras 2 y 3 del Barrio Urbano (manteniendo la lógica de V1), ambas cuadras del **Barrio Peligroso** y una cuadra del **Barrio del Estadio** `[Propuesta del desarrollador]`.
- **Mecánica del Líder de Cuadra (`ZoneLeaderNpc`):**
  - Cada cuadra violenta tiene un **Líder rival identificable** (más vida, ropa/color distintivo y barra o bark de presentación: *"Esta cuadra es mía, tomatelas"*), acompañado opcionalmente por 1 secuaz en el Barrio Peligroso.
  - Al derrotar (dejar KO) al líder de la cuadra en combate melee, la propiedad de la `StreetZone` se transfiere al jugador (`StreetZoneOwnerChangedEvent`), la cuadra queda disponible para trabajar o asignar empleados y el rival derrotado abandona el control.

### 2.3 Pérdida de Cuadras e Invasiones Rivales (`TerritoryInvasionScheduler`)
La propiedad de las cuadras extra conquistadas o compradas **NO es permanente si las descuidás**:
- **Condición de vulnerabilidad:** si una cuadra tuya queda **sin vigilancia** (sin empleado asignado y con el jugador lejos en otro barrio durante un periodo prolongado) o con un **empleado en estado `Slacking` (vago)**, un grupo rival puede lanzar una **invasión** para sacártela.
- **Resolución y defensa:**
  - Si hay un empleado **`Working`** (especialmente perfil `Tough`), intenta repeler la invasión automáticamente (alta chance de éxito en `Tough`, media en `Reliable`).
  - Si la cuadra está sola o el empleado está **`Slacking`**, llega una **alerta urgente al Celular descartable** (*"¡Te están copando Cuadra X!"*) con una ventana justa (`~60–90 s` `[Propuesta del desarrollador]`) para ir corriendo/en motito a pelear contra el invasor.
  - Si no llegás a tiempo (o perdés la pelea), **`OwnerId` vuelve al rival** (`StreetZoneOwnerChangedEvent`): perdés la recaudación pendiente de esa cuadra y aparece un líder rival defendiéndola.
- **Recuperación:** para recuperarla basta con ir y noquear al líder invasor en combate (si era una cuadra que ya habías comprado con plata, **no tenés que volver a pagarla** — recuperarla siempre es a las piñas `[Propuesta del desarrollador]`). La cuadra inicial (`zone_01`) se protege contra bloqueos suaves o se recupera siempre con pelea rápida.

### 2.2 Cuadras Comprables con Dinero (`CashPurchase`)
- **Dónde aplica:** ambas cuadras del **Barrio de los Ricos** y una cuadra comercial del **Barrio del Estadio** `[Propuesta del desarrollador]`.
- **Mecánica de Compra / Coima (`ZoneBrokerInteractable`):**
  - En cada cuadra comprable hay un **Contacto / Encargado de cuadra / Consorcio** (o se puede comprar también desde la app **Mapa** del Celular descartable una vez que la visitaste a pie `[Propuesta del desarrollador]`).
  - Precio escalado por rentabilidad: ej. `$600` (Estadio comercial), `$1.400` y `$2.200` (Barrio de los Ricos) `[Propuesta del desarrollador]`.
  - Si pagás (`TransactionSource.ZonePurchase`), la cuadra pasa inmediatamente a `OwnerId = "Player"`, habilitando estacionar sin que te echen y asignar tus cuidacoches contratados.
  - *(Alternativa opcional de caos)*: si intentás laburar en una cuadra comprable sin haberla pagado, el encargado llama a la policía rápido para sacarte.

---

## 3. Nueva Mecánica Core: Defensa de Autos Cuidados (`CarTheftDefenseSystem`)

Esta mecánica convierte el "cuidar autos" en una acción real y tensa, especialmente en el **Barrio Peligroso**.

### 3.1 Cómo Ocurre un Intento de Robo
1. **Disparador:** cuando hay autos en estado `Parked` dentro de una cuadra tuya donde estás presente (en radio activo), el `CarTheftDefenseSystem` evalúa periódicamente si aparece un **Ladrón de Autos NPC (`CarThiefAI`)** según el riesgo del barrio:
   - Barrio Urbano: chance baja (~1 intento cada 5–7 min de juego real).
   - Barrio del Estadio: media en días de partido.
   - **Barrio Peligroso: chance alta (~1 intento cada 1.5–2.5 min)** `[Propuesta del desarrollador]`.
   - Barrio de los Ricos: baja-media, pero el botín/penalización es mayor.
2. **Aproximación y Alerta (Ventana justa de reacción):**
   - El `CarThiefAI` camina/trota hasta un auto estacionado en tu cuadra y comienza a forzarlo/intentar robarlo.
   - **Duración del intento:** **`10 a 14 segundos`** (configurable por barrio, nunca instantáneo) `[Propuesta del desarrollador]` para garantizar que el jugador pueda llegar corriendo desde el otro extremo de la cuadra.
   - **Feedback claro e inconfundible:**
     - **Alarma sonora del auto** + luces balizas parpadeando.
     - **Ícono de alerta rojo pulsante** arriba del auto amenazado (visible a través de la cuadra).
     - **Toast / aviso rápido:** *"¡Te están choreando un auto!"* (y pitido en el celular si ocurre en una cuadra cercana tuya).
3. **Resolución:**
   - **El jugador llega y golpea/pelea al ladrón:** el ladrón interrumpe inmediatamente el robo y pasa a combate (pelea contra vos o intenta huir si queda bajo de vida). Si lo noqueás o lo ahuyentás antes de que termine el temporizador:
     - **Auto salvado:** el dueño (al volver o al instante si es evento) te paga **bonus de propina** (`+$30 a +$80` según barrio), ganás **+Reputación de cuadra** y **+XP**.
     - El ladrón noqueado puede soltar algo de efectivo o una ganzúa `[Propuesta del desarrollador]`.
     - **Importante (legítima defensa):** golpear a un `CarThiefAI` sorprendido robando un auto **no** cuenta como `CivilianAssault` ante la policía (no te arrestan por defender el auto).
   - **El jugador NO llega a tiempo:**
     - El ladrón completa el saqueo/robo y huye corriendo con el botín (el auto queda con vidrio/puerta dañada).
     - **Penalización:** perdés la propina de ese auto, baja tu `StreetReputation` en esa cuadra (`-15`) y el dueño te putea al volver.
4. **Interacción con Empleados (conectado con Doc 03):**
   - Si el robo ocurre en una cuadra controlada por un **empleado tuyo**, un empleado laburador intenta frenar al ladrón automáticamente; un empleado vago **no hace nada** y te llega alerta al celular para que vayas a resolverlo (o perdés plata y reputación de esa cuadra).

---

## 4. Actualización de la App Mapa en el Celular Descartable

La pestaña `Map` de `BurnerPhoneUI` evoluciona para reflejar los **4 barrios y 9 cuadras**:
- Muestra los 4 barrios, el estado de cada cuadra (`Tuya`, `Rival — Líder`, `En venta ($X)`), qué empleado está asignado, alertas activas (ladrón en cuadra, empleado vago sospechoso) y si hoy hay **Día de Estadio**.
- Mantiene la estética cruda/simple del celular descartable roto.

---

## 5. Eventos y Tests Esperados del Módulo

- **Eventos nuevos en `GameEvents.cs`:**
  - `NeighborhoodEnteredEvent(string neighborhoodId)`
  - `CarTheftAttemptStartedEvent(string carId, string zoneId, Vector3 position, float durationSeconds)`
  - `CarTheftAttemptResolvedEvent(string carId, string zoneId, bool preventedByPlayer, bool preventedByWorker)`
  - `ZonePurchasedEvent(string zoneId, int pricePaid)`
  - `TerritoryInvasionStartedEvent(string zoneId, string invaderId, float defenseWindowSeconds)`
  - `TerritoryInvasionResolvedEvent(string zoneId, bool defended, string newOwnerId)`
- **Criterios de verificación (EditMode Tests):**
  - Las 9 cuadras se agrupan correctamente en los 4 barrios y aplican sus multiplicadores de tráfico, propinas y riesgo.
  - `AmbientParkedCarSpawner` puebla autos estacionados en barrios no propios sin bloquear `CurbSpaceSolver` y pausa el despawn durante saqueo.
  - Cuadras `ViolentLeader` cambian a `"Player"` solo al noquear al líder; cuadras `CashPurchase` cambian al pagar el precio exacto.
  - `TerritoryInvasionScheduler` revierte `OwnerId` al rival si una cuadra vulnerable no es defendida a tiempo, y la protege si un empleado `Working`/`Tough` o el jugador la defienden.
  - `CarTheftDefenseSystem` respeta el temporizador de `10–14 s`, otorga recompensa si se interrumpe a tiempo, penaliza si expira y no dispara crimen `CivilianAssault` al golpear al ladrón activo.
  - `DistrictActivationManager` activa/desactiva barrios según distancia al jugador sin perder el estado de propiedad ni los ingresos acumulados.
