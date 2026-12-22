# Hito 2 — Auto-Park Rápido, Valet Protagonista, Semáforo Real, Limpieza de Vidrios y Rayado Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Transformar el loop de autos del Hito 1 según el **Pivot 1+3**: convertir el estacionamiento común en un **auto-park táctico de ~3 s** (sin atar al jugador), convertir el **Valet jugable en primera persona** en la mecánica estrella (~50–60% de los autos, con conducción arcade, freno de mano y robo de cenicero), agregar una esquina con **semáforo real** para limpiar parabrisas contrarreloj con el mouse, y sumar el **rayado de autos** como venganza con emisión de delito (`CrimeCommittedEvent`).

**Architecture:** Reutiliza los 5 ensamblados y `EventBus` de Hito 1, añadiendo módulos desacoplados con lógica pura testeable en EditMode (`AutoParkController`, `ValetSession`, `TrafficLightCycle`, `WindshieldDirtGrid`, `CarKeyingProgress`) separados de sus `MonoBehaviour` de escena (`ValetDriveController`, `TrafficLightIntersection`, `WindshieldCleaner`, `CarKeyingInteractable`). Todo texto visible continúa pasando por `LocaleService` (`ES` + `EN`). Los autos mantienen la jerarquía `Root -> Visuals` y exponen ganchos de Fase 2 (`IVehicleLockpickMinigame`, `culpritMasked: false` por defecto).

**Tech Stack:** Unity 6 (`6000.7.1f1`), C#, URP `17.7.0`, New Input System `6.7.0`, uGUI `2.7.0`, `com.unity.localization`, Unity Test Framework (`NUnit`), Unity MCP (`execute_code`, `refresh_unity`, `run_tests`, `read_console`).

**Spec:** `docs/specs/00-vision-y-arquitectura.md`, `docs/specs/01-core-loop-estacionamiento-y-vehiculos.md` (§1–6, §8), `docs/specs/04-mundo-ciclo-clima-y-eventos.md` (`TrafficLightIntersection`), `docs/specs/06-arquitectura-unity-y-roadmap-fase2.md` (§1–3, §6–7).

## Global Constraints

- Todo texto visible usa `UI_Strings`, `Parking_Strings` o `Barks_Strings` en **Español (`es`)** e **Inglés (`en`)** vía `LocaleService`.
- **Pivot 1+3 obligatorio:**
  - Auto-park común dura **~2.5–3.5 s** y **nunca bloquea el movimiento** del jugador.
  - Valet jugable en 1 fase: **~50–60% de autos normales** y **≥ 75%** en conductores VIP/borrachos/apurados (`DriverProfileSO.ValetOfferChance`).
  - Rechazar llaves con **`Q`** despacha al auto en modo **auto-park rápido** (nunca obliga a manejarlo si el jugador está ocupado).
- **Conducción Valet en 1ra persona:** cámara interior limpia, controles `Driving` (`W/S`, `A/D`, `Space` freno de mano, `F` robar cenicero, `E` bajar y devolver llaves); alejarse fuera de `maxValetRadius` del dueño dispara `CrimeCommittedEvent(CrimeType.CarTheft, ...)` y cancela el Valet.
- **Limpieza de vidrios:** requiere mover el mouse sobre el parabrisas (`WindshieldClean` Action Map), limpia una grilla lógica (`>= 80%` completa), cancelable en cualquier momento con `RMB` / `Esc`. En el **semáforo real**, si corta a **Verde**, el auto toca bocina y cancela la limpieza limpiamente (no deja al jugador congelado en la avenida).
- **Rayado de autos:** `[Hold F]` durante `2.5 s` en autos estacionados; aplica decal visual, marca el auto como rayado y emite `CrimeCommittedEvent(CrimeType.Vandalism, pos, "Player", 12f, culpritMasked: false)`.
- **Hooks Fase 2 preservados:** crear interfaz `IVehicleLockpickMinigame` (sin implementar minijuego aún) y dejarla referenciable en el vehículo.
- Regla de repositorio: todos los mensajes de `git commit` en **español**.
- Automatización Unity: usar 100% `unityMCP` (`PlayerSettings.runInBackground = true`, guardar escena y assets antes de correr tests).

## Review Focus

- **Doble reserva o bloqueo al aceptar/rechazar Valet:** si el jugador acepta llaves (`E`) de un auto mientras aún tiene otro auto de Valet activo, o rechaza (`Q`) un auto cuando no hay hueco disponible, el sistema debe impedir dos sesiones de Valet simultáneas y no filtrar reservas en `CurbSpaceSolver` (pinneado en **Task 2** y **Task 3**).
- **Cierre abrupto al cambiar semáforo a verde durante limpieza:** si el jugador está en plena limpieza de parabrisas en un auto parado en rojo y la luz cambia a verde (o el auto se destruye), `WindshieldCleaner` debe salir del Action Map `WindshieldClean` y devolver control FPS al instante sin quedar atrapado (pinneado en **Task 4** y **Task 5**).
- **Robo de cenicero con auto ya entregado o robado:** si el jugador intenta robar del cenicero (`F`) dos veces en el mismo auto o tras haberse bajado, `AshtrayLoot` solo permite un saqueo por vehículo y nunca duplica efectivo (pinneado en **Task 3**).
- **Rayado cancelado a mitad de progreso:** si el jugador suelta `F` antes de `2.5 s` o se aleja del auto, el progreso se reinicia sin marcar el auto como rayado ni emitir `CrimeCommittedEvent(Vandalism)` (pinneado en **Task 6**).
- **Salir del mapa o alejarse con un auto de Valet:** cruzar el radio permitido (`maxValetRadius`) del dueño debe cancelar el Valet, devolver control a pie si el dueño recupera alerta, marcar el auto como robado y emitir `CrimeCommittedEvent(CarTheft)` una sola vez (pinneado en **Task 3**).

---

## File Structure

| Archivo | Responsabilidad única |
|---|---|
| `Assets/_Project/Core/Events/GameEvents.cs` | Agregar `ValetStartedEvent`, `ValetCompletedEvent`, `WindshieldCleanedEvent`, `CarScratchedEvent`, `TrafficLightChangedEvent` |
| `Assets/_Project/Core/Types/CoreEnums.cs` | Agregar `TrafficLightPhase { Red, Yellow, Green }` |
| `Assets/_Project/Core/Interfaces/IVehicleLockpickMinigame.cs` | Hook de Fase 2 para futuro minijuego de robo de autos |
| `Assets/_Project/Gameplay/Vehicles/CarAIController.cs` | Modo `AutoParking` (~3 s sin bloquear al jugador) + estado `ValetActive` + `IsScratched` + `AshtrayLooted` + `ValetOffered` |
| `Assets/_Project/Gameplay/Parking/ParkingDispatchController.cs` | Reemplaza el cuello de botella manual: apuntar hueco → **`[E]`** auto-park rápido, o aceptar **`[E]`** / rechazar **`[Q]`** llaves de Valet (mantiene `ParkingGuideController` opcional apagado por defecto) |
| `Assets/_Project/Gameplay/Vehicles/ValetSession.cs` | Lógica pura de Valet en 1 fase (saqueo único de cenicero, detección de robo fuera de radio, cálculo de propina por daño/precisión) |
| `Assets/_Project/Gameplay/Vehicles/ValetDriveController.cs` | Conducción arcade en 1ra persona (`Driving` map), freno de mano `Space`, cámara interior, `F` cenicero, `E` devolver llaves |
| `Assets/_Project/Gameplay/World/TrafficLightCycle.cs` | Máquina de estados pura `Red → Green → Yellow → Red` con duraciones configurables |
| `Assets/_Project/Gameplay/World/TrafficLightIntersection.cs` | Semáforo 3D real en la esquina de `Neighborhood_01` + cola de tránsito pasante que frena en rojo |
| `Assets/_Project/Gameplay/Parking/WindshieldDirtGrid.cs` | Grilla pura de suciedad (8×4) con borrado por radio normalizado y porcentaje limpio `>= 80%` |
| `Assets/_Project/Gameplay/Parking/WindshieldCleaner.cs` | Interacción `WindshieldClean` (`Mouse Delta`), cancelación con `RMB`/`Esc` o luz verde, feedback visual en vidrio |
| `Assets/_Project/Gameplay/Parking/CarKeyingProgress.cs` | Lógica pura de hold `2.5 s` con reset limpio al soltar/alejarse |
| `Assets/_Project/Gameplay/Parking/CarKeyingInteractable.cs` | `[Hold F]` en autos estacionados → decal visual de rayón + `CrimeCommittedEvent(Vandalism)` |
| `Assets/_Project/Data/Parking/DriverProfileSO.cs` | Ajustar `ValetOfferChance` en los 6 assets para reflejar Pivot 1+3 (~50–60% promedio, 75%+ VIP/borracho/apurado) |
| `Assets/_Project/Scenes/Neighborhood_01.unity` | Actualizar escena con `ParkingDispatchController`, `ValetDriveController`, esquina `TrafficLightIntersection`, vidrios limpiables y decals de rayado |

---

### Task 1: Nuevos Eventos, Claves ES/EN, Hook Fase 2 y Action Maps (`Driving` / `WindshieldClean`)

**Files:**
- Modify: `Assets/_Project/Core/Types/CoreEnums.cs`
- Modify: `Assets/_Project/Core/Events/GameEvents.cs`
- Create: `Assets/_Project/Core/Interfaces/IVehicleLockpickMinigame.cs`
- Modify: `Assets/InputSystem_Actions.inputactions` (agregar Action Maps `Driving` y `WindshieldClean`, y acciones `RejectOffer (Q)` y `ContextCrime (F)` en `OnFoot`)
- Modify: `Assets/_Project/Localization/Tables/*` (claves ES/EN para Valet, auto-park rápido, semáforo, limpieza de vidrios y rayado)
- Modify: `Assets/_Project/ScriptableObjects/Drivers/Driver_*.asset` (`ValetOfferChance` actualizado al Pivot 1+3)
- Test: `Assets/_Project/Tests/EditMode/Hito2/Hito2ContractsTests.cs`

- [ ] **Step 1: Escribir tests que fallan en `Hito2ContractsTests.cs`**
  - Verifica existencia de `TrafficLightPhase`, `ValetStartedEvent`, `ValetCompletedEvent`, `WindshieldCleanedEvent`, `CarScratchedEvent`, `IVehicleLockpickMinigame`.
  - Verifica que todas las nuevas claves existan en `UI_Strings` y `Barks_Strings` (`es` y `en`).
  - Verifica que el promedio de `ValetOfferChance` en los 6 `DriverProfileSO` sea `>= 0.50f`.
- [ ] **Step 2: Refrescar y confirmar FAIL en Unity EditMode.**
- [ ] **Step 3: Implementar enums, eventos, interfaz `IVehicleLockpickMinigame`, Action Maps, claves ES/EN y actualizar `Driver_*.asset`.**
- [ ] **Step 4: Refrescar y correr tests EditMode → PASS.**
- [ ] **Step 5: Commit en español:** `"feat: agregar contratos, eventos, controles y localización del Hito 2"`.

---

### Task 2: Auto-Park Táctico Rápido (~3 s) y `ParkingDispatchController`

**Files:**
- Modify: `Assets/_Project/Gameplay/Vehicles/CarAIController.cs` (agregar estado `AutoParking`, movimiento suave directo al hueco en ~3 s, y resolución automática de propina + `ParkingCompletedEvent` + `DriverBarkEvent`)
- Create: `Assets/_Project/Gameplay/Parking/ParkingDispatchController.cs`
- Test: `Assets/_Project/Tests/EditMode/Parking/FastAutoParkTests.cs`

**Interfaces:**
- Consumes: `StreetZone`, `CurbSpaceSolver`, `ParkingEvaluator`, `WalletSystem`, `EventBus`.
- Produces:
  - `CarState.AutoParking`, `CarState.ValetActive`
  - `CarAIController.StartAutoPark(CurbSpotQueryResult spot)`
  - `ParkingDispatchController`: permite llamar autos al hueco apuntado con **`[E]`** (auto-park rápido en ~3 s sin atar al jugador) y enruta ofertas de Valet (`[E]` aceptar / `[Q]` rechazar y despachar en auto-park).

- [ ] **Step 1: Escribir tests que fallan (`FastAutoParkTests.cs` — incluye Review Focus #1)**
  - Auto en `AutoParking` completa el estacionamiento en `~3.0 s`, confirma intervalo en `CurbSpaceSolver`, paga propina y emite `ParkingCompletedEvent`.
  - Rechazar Valet con `RejectValetOffer(car)` cuando hay hueco despacha al auto en `AutoParking` sin filtrar reserva; si no hay hueco, libera estado y no asigna doble reserva.
  - Jugador queda libre para llamar un segundo auto mientras el primero aún está en `AutoParking`.
- [ ] **Step 2: Confirmar FAIL en EditMode.**
- [ ] **Step 3: Implementar `AutoParking` en `CarAIController` y `ParkingDispatchController`.**
- [ ] **Step 4: Confirmar PASS en EditMode.**
- [ ] **Step 5: Commit en español:** `"feat: implementar estacionamiento rápido auto-park de 3 segundos y despacho de valet"`.

---

### Task 3: Valet Jugable Protagonista (`ValetSession` + `ValetDriveController`)

**Files:**
- Create: `Assets/_Project/Gameplay/Vehicles/ValetSession.cs`
- Create: `Assets/_Project/Gameplay/Vehicles/ValetDriveController.cs`
- Test: `Assets/_Project/Tests/EditMode/Vehicles/ValetSessionTests.cs`

**Interfaces:**
- Consumes: `WalletSystem`, `StreetZone`, `EventBus`, `Driving` Action Map.
- Produces:
  - `ValetSession(Vector3 ownerPos, float maxRadiusMeters, int baseValetTip, bool hasAshtrayLoot, int ashtrayCash)` con:
    - `bool TryLootAshtray(bool ownerHasLineOfSight, out int stolenCash, out bool caught)` (solo 1 saqueo por vehículo — Review Focus #3)
    - `bool EvaluateDistanceAndTriggerTheft(Vector3 carPos)` (dispara robo una sola vez si supera `maxRadiusMeters` — Review Focus #5)
    - `int ComputeDeliveryTip(ParkingGrade grade, float damageRatio, bool caughtStealing)`
  - `ValetDriveController : MonoBehaviour`: física arcade ágil en 1ra persona (`Rigidbody` cinemático/arcade estable con freno de mano `Space`), transición de cámara a cabina, `F` cenicero, `E` bajar y devolver llaves, bloqueo de doble Valet simultáneo (Review Focus #1).

- [ ] **Step 1: Escribir tests que fallan (`ValetSessionTests.cs` — Review Focus #1, #3, #5)**
  - `TryLootAshtray` devuelve dinero la primera vez y `false` + `0` en cualquier intento posterior.
  - Si `ownerHasLineOfSight == true`, `caught == true` y `ComputeDeliveryTip` devuelve `0`.
  - Superar `maxRadiusMeters` devuelve `true` una sola vez (`CarTheft` no se spamea en cada frame).
  - Propina de Valet intacto milimétrico supera ampliamente al auto-park normal; chocar reduce la propina según daño.
- [ ] **Step 2: Confirmar FAIL en EditMode.**
- [ ] **Step 3: Implementar `ValetSession` y `ValetDriveController`.**
- [ ] **Step 4: Confirmar PASS en EditMode.**
- [ ] **Step 5: Commit en español:** `"feat: implementar conducción Valet en primera persona, freno de mano y robo de cenicero"`.

---

### Task 4: Semáforo Real y Tránsito Pasante (`TrafficLightCycle` + `TrafficLightIntersection`)

**Files:**
- Create: `Assets/_Project/Gameplay/World/TrafficLightCycle.cs`
- Create: `Assets/_Project/Gameplay/World/TrafficLightIntersection.cs`
- Test: `Assets/_Project/Tests/EditMode/World/TrafficLightCycleTests.cs`

**Interfaces:**
- Consumes: `TrafficLightPhase`, `TrafficLightChangedEvent`, `EventBus`.
- Produces:
  - `TrafficLightCycle(float redSeconds = 13f, float greenSeconds = 10f, float yellowSeconds = 3f)`: `Phase`, `RemainingSeconds`, `Tick(float dt)` (emite transición ordenada `Red → Green → Yellow → Red`).
  - `TrafficLightIntersection : MonoBehaviour`: actualiza luces 3D (Rojo/Amarillo/Verde), emite `TrafficLightChangedEvent` y gestiona una cola de autos pasantes que frenan en rojo y arrancan en verde.

- [ ] **Step 1: Escribir tests que fallan (`TrafficLightCycleTests.cs`)**
  - Verifica transiciones exactas `Red (13s) → Green (10s) → Yellow (3s) → Red`.
  - Verifica `dt` grandes que cruzan una transición sin desincronizar `RemainingSeconds`.
- [ ] **Step 2: Confirmar FAIL en EditMode.**
- [ ] **Step 3: Implementar `TrafficLightCycle` y `TrafficLightIntersection`.**
- [ ] **Step 4: Confirmar PASS en EditMode.**
- [ ] **Step 5: Commit en español:** `"feat: implementar ciclo de semáforo real y cola de tránsito pasante"`.

---

### Task 5: Limpieza Interactiva de Vidrios (`WindshieldDirtGrid` + `WindshieldCleaner`)

**Files:**
- Create: `Assets/_Project/Gameplay/Parking/WindshieldDirtGrid.cs`
- Create: `Assets/_Project/Gameplay/Parking/WindshieldCleaner.cs`
- Test: `Assets/_Project/Tests/EditMode/Parking/WindshieldDirtGridTests.cs`

**Interfaces:**
- Consumes: `WindshieldClean` Action Map, `TrafficLightChangedEvent`, `WalletSystem`, `EventBus`.
- Produces:
  - `WindshieldDirtGrid(int cols = 8, int rows = 4, float initialDirt = 1f)`: `CleanAt(float u, float v, float radius, float strength)`, `CleanRatio`, `IsCleanComplete` (`>= 0.80f`).
  - `WindshieldCleaner : MonoBehaviour`: `[E]` en parabrisas abre limpieza (mouse delta borra suciedad + overlay simple visible), cancela limpiamente con `RMB`/`Esc`, si el semáforo corta a `Green` o si el auto se destruye (Review Focus #2), devolviendo control FPS sin bloqueos.

- [ ] **Step 1: Escribir tests que fallan (`WindshieldDirtGridTests.cs` — Review Focus #2)**
  - Borrar celdas en `WindshieldDirtGrid` incrementa `CleanRatio` y marca `IsCleanComplete` al llegar a `>= 0.80f`.
  - Al recibir `TrafficLightChangedEvent(Green)` sobre un auto en semáforo o al destruirse el auto, `WindshieldCleaner.ForceCancel()` sale del estado de limpieza y restaura control FPS.
- [ ] **Step 2: Confirmar FAIL en EditMode.**
- [ ] **Step 3: Implementar `WindshieldDirtGrid` y `WindshieldCleaner`.**
- [ ] **Step 4: Confirmar PASS en EditMode.**
- [ ] **Step 5: Commit en español:** `"feat: implementar limpieza interactiva de vidrios en cuadra y semáforo"`.

---

### Task 6: Rayado de Autos (`CarKeyingProgress` + `CarKeyingInteractable`)

**Files:**
- Create: `Assets/_Project/Gameplay/Parking/CarKeyingProgress.cs`
- Create: `Assets/_Project/Gameplay/Parking/CarKeyingInteractable.cs`
- Test: `Assets/_Project/Tests/EditMode/Parking/CarKeyingProgressTests.cs`

**Interfaces:**
- Consumes: `CrimeCommittedEvent`, `CarScratchedEvent`, `EventBus`, `CarAIController`.
- Produces:
  - `CarKeyingProgress(float requiredHoldSeconds = 2.5f)`: `Progress01`, `IsComplete`, `Tick(bool held, float dt)` (soltar reinicia a `0f` sin completar — Review Focus #4).
  - `CarKeyingInteractable : MonoBehaviour`: `[Hold F]` durante `2.5 s` en autos estacionados no rayados → activa decal visual de rayón en la puerta, marca `car.MarkScratched()`, emite `CarScratchedEvent` y `CrimeCommittedEvent(CrimeType.Vandalism, pos, "Player", 12f, culpritMasked: false)`.

- [ ] **Step 1: Escribir tests que fallan (`CarKeyingProgressTests.cs` — Review Focus #4)**
  - Mantener `2.4 s` y soltar reinicia `Progress01 == 0f` y `IsComplete == false` (sin delito).
  - Mantener `2.5 s` continuos completa el rayado y marca `IsComplete == true`.
- [ ] **Step 2: Confirmar FAIL en EditMode.**
- [ ] **Step 3: Implementar `CarKeyingProgress` y `CarKeyingInteractable`.**
- [ ] **Step 4: Confirmar PASS en EditMode.**
- [ ] **Step 5: Commit en español:** `"feat: implementar rayado de autos con hold de 2.5s, decal y evento de delito"`.

---

### Task 7: Integración en `Neighborhood_01.unity`, Orden de Build y Verificación Final

**Files:**
- Modify: `Assets/_Project/Prefabs/Vehicles/Car_*.prefab` (sumar `WindshieldCleaner` / `WindshieldZone`, `CarKeyingInteractable` + decal hijo oculto, luces de giro/freno básicas)
- Modify: `Assets/_Project/Scenes/Neighborhood_01.unity` (reemplazar guía manual por `ParkingDispatchController`, sumar `ValetDriveController`, esquina `TrafficLightIntersection` con autos pasantes en rojo)
- Modify: `ProjectSettings/EditorBuildSettings.asset` (poner `Neighborhood_01.unity` en índice `0`)
- Test: Suite completa `Cuidacoches.Tests.EditMode` + `unityMCP:read_console` (0 errores).

- [ ] **Step 1: Actualizar prefabs de vehículos con zona de parabrisas, decal de rayón y luces de giro/freno.**
- [ ] **Step 2: Cablear `ParkingDispatchController`, `ValetDriveController` y `TrafficLightIntersection` en `Neighborhood_01.unity` vía `unityMCP:execute_code` y ponerla como escena índice 0 en Build Settings.**
- [ ] **Step 3: Correr `refresh_unity`, `read_console` (0 errores) y la suite completa `Cuidacoches.Tests.EditMode` (100% verde).**
- [ ] **Step 4: Commit en español:** `"feat: integrar auto-park rápido, valet, semáforo, vidrios y rayado en Cuadra 1"`.
