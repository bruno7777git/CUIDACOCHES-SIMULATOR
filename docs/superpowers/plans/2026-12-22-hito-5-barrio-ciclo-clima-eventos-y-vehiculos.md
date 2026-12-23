# Hito 5 — Barrio V1 Completo, Ciclo Horario, Climas, Eventos, Feria/Contacto y Vehículos de Pobre Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Completar el Barrio V1 vivo del **Doc 04** y **Doc 01 (§7)**: Cuadras 2 y 3 con defensores rivales conquistables, ciclo continuo **Mañana / Tarde / Noche**, **5 climas** con impacto real en supervivencia/frenado/visión, **5 eventos dinámicos** (Boliche, Partido, Recital, Robo en Tienda y Redada), **Feria/Chatarrería + Callejón del Contacto nocturno**, y los **4 vehículos de pobre** (carrito con baúl, patineta, bici y motito 50cc con bidón de nafta) persistidos en Save JSON.

**Architecture:** Toda simulación temporal, climática, de eventos y de vehículos vive en clases C# puras testeadas en EditMode (`TimeOfDayClock`, `WeatherState`, `CityEventScheduler`, `StoreRobberyLogic`, `PoorVehicleState`) dentro de `Cuidacoches.Gameplay`, conectadas por `EventBus` y ScriptableObjects localizados (`TimeConfigSO`, `WeatherProfileSO`, `CityEventSO`, `PlayerVehicleSO`, `StreetZoneConfigSO`). Los `MonoBehaviour` en `Neighborhood_01.unity` aplican iluminación URP, modificadores a `SurvivalRuntime`/`PerceptionSensor`, tiendas nuevas y conducción arcade de vehículos de pobre.

**Tech Stack:** Unity 6 (`6000.7.1f1`), C#, URP `17.7.0`, New Input System `6.7.0`, uGUI `2.7.0`, `com.unity.localization`, NUnit EditMode, `unityMCP` (HTTP local).

**Spec:** `docs/specs/04-mundo-ciclo-clima-y-eventos.md`, `docs/specs/01-core-loop-estacionamiento-y-vehiculos.md` (§7–8), `docs/specs/02-supervivencia-vicios-y-economia.md` (§6–7), `docs/specs/06-arquitectura-unity-y-roadmap-fase2.md` (§1–4, §6–7).

## Global Constraints

- Todo texto visible (climas, eventos, tiendas Feria y Contacto, vehículos de pobre, toasts de horario/clima/evento/nafta) usa `UI_Strings`, `Items_Strings` y `Barks_Strings` en **Español (`es`)** e **Inglés (`en`)**.
- **Automatización 100% por `unityMCP` (HTTP local):** compilación, consola, creación de `.asset`, cableado de `Neighborhood_01.unity`, `PlayerSettings.runInBackground = true` y guardado de escena/assets antes de correr tests.
- **Idioma de commits:** todos los mensajes de `git commit` obligatoriamente en **español**.
- **Hooks de Fase 2 preservados sin implementar en V1:** `GearSlot.FaceMask`, `CrimeCommittedEvent.CulpritMasked`, `IVehicleLockpickMinigame`, `TransactionSource.Gambling`, `StreetZone.AssignedWorkerIds` (más el hook de apuestas en *Día de Partido* sin minijuego implementado en V1).
- **Sin softlock de vehículos ni de tiendas:** los vehículos comprados son propiedad permanente del jugador y se recuperan junto a la carpa/Feria por una moneda simbólica; el Callejón del Contacto atiende de Noche y las tiendas cerradas por pelea reabren al cambiar de bloque horario o día.
- **Retrocompatibilidad de Save JSON (`saveVersion = 1`):** los campos nuevos (`timeBlock`, `currentHour`, `weatherType`, `ownedVehicles`) se agregan como campos/listas con defaults seguros para cargar partidas previas de Hitos 3 y 4 sin errores.

## Review Focus

- **Cierre de día a las `04:00` y salto limpio al dormir:** llegar a las `04:00` dispara el fin de jornada sin loop infinito ni horas negativas; dormir en la carpa/cartón siempre resetea la hora a `07:00` (`Morning`) del día siguiente (pinneado en **Task 2**).
- **Modificadores climáticos con abrigo y lluvia:** `Heatwave` duplica drenaje de Sed (`2.0x`), `Cold`/`Snow` aumentan drenaje de Energía pero se mitigan con `Item_Coat`, y `Rain` reduce `npcVisionMult` y limpia props de caca (pinneado en **Task 3**).
- **Robo en tienda sin guion rígido:** ignorar el robo no penaliza, levantar el botín con testigo policial emite delito, y golpear al ladrón otorga descuento temporal en el almacén (pinneado en **Task 4**).
- **Motito 50cc sin nafta y recarga con bidón:** si `fuel01 <= 0` la motito no avanza (sin NaN ni excepción); usar `Item_FuelCan` la recarga y descuenta el ítem correctamente; el carrito persiste su baúl sin perder ítems (pinneado en **Task 5**).
- **Contacto nocturno y Cuadras 2–3 de rivales:** `Shop_Contacto` rechaza compras fuera de `TimeBlock.Night`; Cuadra 2 y Cuadra 3 arrancan con `OwnerId != "Player"` y pasan a `"Player"` al noquear a sus defensores (pinneado en **Task 6**).

---

## File Structure

| Archivo | Responsabilidad única |
|---|---|
| `Assets/_Project/Core/Types/CoreEnums.cs` | Agregar `WeatherType`, `CityEventKind`, `PoorVehicleType` |
| `Assets/_Project/Core/Events/GameEvents.cs` | Agregar `TimeBlockChangedEvent`, `WeatherChangedEvent`, `CityEventStartedEvent`, `CityEventEndedEvent`, `StoreRobberyResolvedEvent`, `PoorVehicleStateEvent` |
| `Assets/_Project/Data/World/TimeConfigSO.cs` | Duración del día real, horas de inicio (`7`, `13`, `20`, `28`/`04:00`) |
| `Assets/_Project/Data/World/WeatherProfileSO.cs` | Multiplicadores por clima (`thirstDrainMult`, `energyDrainMult`, `carBrakeDistanceMult`, `windshieldDirtRate`, `npcVisionMult`, `tipMultiplier`) |
| `Assets/_Project/Data/World/CityEventSO.cs` | Definición de evento (`eventId`, `eventKind`, `targetZoneId`, `validTimeBlocks`, `trafficMultiplier`, `tipMultiplier`, `valetChanceBonus`, `durationGameHours`) |
| `Assets/_Project/Data/Vehicles/PlayerVehicleSO.cs` | Datos de vehículo de pobre (`id`, `vehicleType`, `price`, `maxSpeed`, `storageSlots`, `noiseRadius`, `failStartChance`, `usesFuel`, `fuelBurnPerSecond`) |
| `Assets/_Project/Gameplay/World/TimeOfDayClock.cs` | Lógica pura de reloj continuo (`07:00 → 04:00`), transiciones de `TimeBlock` y salto de sueño |
| `Assets/_Project/Gameplay/World/TimeOfDaySystem.cs` | `MonoBehaviour` que tickea `TimeOfDayClock`, ajusta luz URP y reabre tiendas cerradas temporalmente |
| `Assets/_Project/Gameplay/World/WeatherState.cs` | Lógica pura de selección/transición de clima y multiplicadores efectivos (con mitigación de abrigo) |
| `Assets/_Project/Gameplay/World/WeatherSystem.cs` | `MonoBehaviour` que aplica clima a `SurvivalRuntime`, `PerceptionSensor` y limpia props en lluvia |
| `Assets/_Project/Gameplay/World/CityEventScheduler.cs` | Lógica pura de eventos programados (Boliche, Partido, Recital) y emergentes (Robo en tienda, Redada) + agregación de multiplicadores |
| `Assets/_Project/Gameplay/World/StoreRobberyLogic.cs` | Lógica pura de las 3 ramas emergentes del Robo en tienda (ignorar / agarrar botín / golpear ladrón) |
| `Assets/_Project/Gameplay/World/CityEventSystem.cs` | `MonoBehaviour` que coordina eventos activos en escena y publica eventos en `EventBus` |
| `Assets/_Project/Gameplay/Vehicles/PoorVehicleState.cs` | Lógica pura de vehículos de pobre (velocidad, deriva de carrito, baúl móvil, tropiezo de patineta, arranque a patada y nafta de motito + recarga con `Item_FuelCan`) |
| `Assets/_Project/Gameplay/Vehicles/PlayerPoorVehicleController.cs` | `MonoBehaviour` interactuable (`IInteractable`) para montar/desmontar, manejar y recuperar vehículos de pobre |
| `Assets/_Project/Gameplay/Economy/ShopInteractable.cs` | Soporte opcional de horario nocturno (`NightOnly`) y descuento temporal por ayudar al comerciante |
| `Assets/_Project/Gameplay/Save/SaveDataDTOs.cs` | Agregar `currentHour`, `timeBlock`, `weatherType`, `List<SavedPoorVehicle>` (retrocompatible) |
| `Assets/_Project/Gameplay/Core/GameBootstrap.cs` | Cablear `TimeOfDaySystem`, `WeatherSystem`, `CityEventSystem`, guardado/carga de hora/clima/vehículos |
| `Assets/_Project/UI/MinimalHudController.cs` | Actualizar `dayBlockText` con `TimeBlockChangedEvent`, mostrar clima y toasts de eventos/vehículos |

---

### Task 1: Contratos Hito 5, ScriptableObjects (`TimeConfigSO`, `WeatherProfileSO`, `CityEventSO`, `PlayerVehicleSO`) y Assets Iniciales

**Files:**
- Modify: `Assets/_Project/Core/Types/CoreEnums.cs`
- Modify: `Assets/_Project/Core/Events/GameEvents.cs`
- Create: `Assets/_Project/Data/World/TimeConfigSO.cs`
- Create: `Assets/_Project/Data/World/WeatherProfileSO.cs`
- Create: `Assets/_Project/Data/World/CityEventSO.cs`
- Create: `Assets/_Project/Data/Vehicles/PlayerVehicleSO.cs`
- Test: `Assets/_Project/Tests/EditMode/Hito5/Hito5ContractsTests.cs`

- [ ] **Step 1:** Crear enums, eventos, SOs y `Hito5ContractsTests.cs`.
- [ ] **Step 2:** Generar vía `unityMCP:execute_code` los `.asset`: `TimeConfig`, 5 `Weather_*`, 5 `Event_*`, 4 `PoorVehicle_*`, `Zone_Cuadra_02`, `Zone_Cuadra_03`, `Shop_Feria`, `Shop_Contacto`, más las claves ES/EN.
- [ ] **Step 3:** Refrescar, compilar y verificar `Hito5ContractsTests` PASS en EditMode.
- [ ] **Step 4:** Commit en español.

---

### Task 2: Ciclo Mañana / Tarde / Noche (`TimeOfDayClock` y `TimeOfDaySystem`)

**Files:**
- Create: `Assets/_Project/Gameplay/World/TimeOfDayClock.cs`
- Create: `Assets/_Project/Gameplay/World/TimeOfDaySystem.cs`
- Test: `Assets/_Project/Tests/EditMode/World/TimeOfDayTests.cs`

- [ ] **Step 1:** Implementar `TimeOfDayClock` (`07:00–13:00` Morning, `13:00–20:00` Afternoon, `20:00–04:00` Night, fin de jornada a las `04:00`, `AdvanceToNextMorning()` → `07:00`) y `TimeOfDaySystem` (luz URP + reapertura de tiendas cerradas al cambiar bloque).
- [ ] **Step 2:** Escribir `TimeOfDayTests.cs` (incluyendo Review Focus #1).
- [ ] **Step 3:** Correr EditMode y verificar PASS.
- [ ] **Step 4:** Commit en español.

---

### Task 3: Sistema de 5 Climas (`WeatherState` y `WeatherSystem`)

**Files:**
- Create: `Assets/_Project/Gameplay/World/WeatherState.cs`
- Create: `Assets/_Project/Gameplay/World/WeatherSystem.cs`
- Test: `Assets/_Project/Tests/EditMode/World/WeatherSystemTests.cs`

- [ ] **Step 1:** Implementar `WeatherState` y `WeatherSystem` (aplicando multiplicadores de Sed, Energía con mitigación por `Item_Coat`, frenado, suciedad de parabrisas, visión NPC y limpieza de caca con `Rain`).
- [ ] **Step 2:** Escribir `WeatherSystemTests.cs` (incluyendo Review Focus #2).
- [ ] **Step 3:** Correr EditMode y verificar PASS.
- [ ] **Step 4:** Commit en español.

---

### Task 4: Eventos Dinámicos (`CityEventScheduler`, `StoreRobberyLogic`, `CityEventSystem`)

**Files:**
- Create: `Assets/_Project/Gameplay/World/CityEventScheduler.cs`
- Create: `Assets/_Project/Gameplay/World/StoreRobberyLogic.cs`
- Create: `Assets/_Project/Gameplay/World/CityEventSystem.cs`
- Test: `Assets/_Project/Tests/EditMode/World/CityEventsTests.cs`

- [ ] **Step 1:** Implementar `CityEventScheduler` (Boliche en Cuadra 2 Noche, Partido en Cuadra 3 Tarde, Recital en Cuadra 3 Noche, Robo en Tienda Cuadra 2, Redada policial) y `StoreRobberyLogic` (3 ramas emergentes).
- [ ] **Step 2:** Escribir `CityEventsTests.cs` (incluyendo Review Focus #3).
- [ ] **Step 3:** Correr EditMode y verificar PASS.
- [ ] **Step 4:** Commit en español.

---

### Task 5: Vehículos de Pobre (`PoorVehicleState`, `PlayerPoorVehicleController`) y Persistencia

**Files:**
- Create: `Assets/_Project/Gameplay/Vehicles/PoorVehicleState.cs`
- Create: `Assets/_Project/Gameplay/Vehicles/PlayerPoorVehicleController.cs`
- Modify: `Assets/_Project/Gameplay/Save/SaveDataDTOs.cs`
- Modify: `Assets/_Project/Gameplay/Core/GameBootstrap.cs`
- Test: `Assets/_Project/Tests/EditMode/Vehicles/PoorVehiclesAndSaveTests.cs`

- [ ] **Step 1:** Implementar `PoorVehicleState` (baúl móvil del carrito, tropiezo de patineta, bici sin nafta, motito 50cc con arranque a patada y consumo/recarga con `Item_FuelCan`) y `PlayerPoorVehicleController`.
- [ ] **Step 2:** Ampliar `SaveDataDTOs` y `GameBootstrap` de forma retrocompatible.
- [ ] **Step 3:** Escribir `PoorVehiclesAndSaveTests.cs` (incluyendo Review Focus #4).
- [ ] **Step 4:** Correr EditMode y verificar PASS.
- [ ] **Step 5:** Commit en español.

---

### Task 6: Barrio V1 Completo (`Neighborhood_01.unity`: Cuadras 2 y 3, Feria, Contacto Nocturno, Comisaría), HUD y Verificación Final

**Files:**
- Modify: `Assets/_Project/Gameplay/Economy/ShopInteractable.cs` (soporte `nightOnly` y descuento temporal)
- Modify: `Assets/_Project/UI/MinimalHudController.cs` (escuchar `TimeBlockChangedEvent`, `WeatherChangedEvent`, `CityEventStartedEvent`)
- Modify: `Assets/_Project/Scenes/Neighborhood_01.unity` (Cuadra 2 + defensores rivales, Cuadra 3 + defensores rivales, Feria/Chatarrería, Callejón del Contacto, Comisaría, `TimeOfDaySystem`, `WeatherSystem`, `CityEventSystem`, y vehículos de pobre en la Feria)
- Test: `Assets/_Project/Tests/EditMode/World/ShopsAndZonesHito5Tests.cs` + suite completa EditMode

- [ ] **Step 1:** Actualizar `ShopInteractable` (incluyendo Review Focus #5) y `MinimalHudController`.
- [ ] **Step 2:** Cablear `Neighborhood_01.unity` vía `unityMCP:execute_code` y guardar escena y assets (`runInBackground = true`).
- [ ] **Step 3:** Correr toda la suite EditMode vía `unityMCP:run_tests` y verificar 100% PASS + 0 errores de compilación.
- [ ] **Step 4:** Actualizar `docs/superpowers/plans/2026-12-21-roadmap-planes.md` y commitear en español.
