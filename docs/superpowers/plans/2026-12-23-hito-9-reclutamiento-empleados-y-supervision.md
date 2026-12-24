# Hito 9 — Reclutamiento de Indigentes, Empleados Cuidacoches y Supervisión Activa Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Implementar el ciclo completo de empleados callejeros: reclutar **indigentes** en plazas y veredas (algunos aceptan, otros te mandan a cagar), asignarlos a tus cuadras donde estacionan autos físicamente cuando estás cerca y simulan ingresos vía `IStreetIncomeSimulator` cuando estás lejos, y obligar al jugador a **supervisarlos activamente** para detectar vagancia (`Slacking`) y afano de caja (`SkimmedCash`).

**Architecture:** Toda la economía y comportamiento de empleados (`WorkerRecord`, `WorkerRosterState`, `StreetIncomeSimulator : IStreetIncomeSimulator`, `WorkerSupervisionService`, `HomelessRecruitmentEvaluator`) vive en clases C# puras dentro de `Cuidacoches.Gameplay.Empire`. `HomelessRecruitAI` y `HiredWorkerAI` corren sobre `NpcBrain` + `NpcAnimatorBridge` en barrios activos (`<= 95 m`) y se sincronizan con `StreetIncomeSimulator` cuando el barrio pasa a remoto (`> 95 m`), pausando la simulación remota ante saltos de tiempo (dormir o cárcel).

**Tech Stack:** Unity 6 (`6000.7.1f1`), C#, URP `17.7.0`, uGUI `2.7.0`, `com.unity.localization`, NUnit EditMode, `unityMCP`.

**Spec:** `docs/specs/fase2/03-reclutamiento-empleados-y-supervision.md`, `docs/specs/fase2/06-edificios-3d-arquitectura-y-roadmap-fase2.md` (§2).

## Global Constraints

- **Anti-exploit obligatorio:** `StreetIncomeSimulator` corre **estrictamente en tiempo real jugado**; dormir en la carpa y cumplir condena en cárcel **pausan** el simulador para impedir imprimir plata durmiendo en bucle.
- **Reclutamiento con rechazos reales:** entre `40%` y `50%` de los indigentes rechazan trabajar con barks callejeros en ES/EN y quedan en cooldown sin poder insistir inmediatamente.
- **Supervisión física obligatoria:** reasignar o despedir puede hacerse desde la vista Equipo del Celular, pero **cobrar, apurar in fraganti y reclamar plata robada exigen ir físicamente** a hablar con el empleado.
- **Conexión con Invasiones (Hito 8):** un empleado `Working` (y especialmente `Tough`) defiende su cuadra ante invasiones; un empleado `Slacking` la deja expuesta a perderse.
- **Persistencia en `SaveData v2`:** los empleados contratados (`SavedHiredWorker`), su cuadra, personalidad, caja declarada, caja robada y lealtad persisten al guardar y recargar.
- **Localización ES/EN** y **commits en español**.

## Review Focus

- **Exploit de dormir para farmear empleados:** avanzar días con `SleepSpotInteractable` o simular tiempo en cárcel NO debe incrementar `DeclaredCash` ni `ExpectedCars` en `StreetIncomeSimulator` (pinneado en **Task 3**).
- **Acusación falsa vs. robo real en supervisión:** reclamar plata robada cuando `SkimmedCash == 0` no debe regalar dinero fantasma y debe penalizar lealtad (`-25`), pudiendo provocar renuncia si `Loyalty <= 0` (pinneado en **Task 4**).
- **Despedir o reasignar empleado con caja pendiente:** despedir un empleado libera `StreetZone.AssignedWorkerIds` inmediatamente sin dejar referencias huérfanas ni crashear ticks remotos posteriores (pinneado en **Task 2**).
- **Límite de asignación a cuadra no propia:** intentar asignar un empleado a una cuadra con `OwnerId != "Player"` o a una cuadra que ya tiene empleado asignado debe devolver `false` cleanly (pinneado en **Task 2**).
- **Reaparición física coherente al volver al barrio:** si `StreetIncomeSimulator` marcó al empleado como `Slacking` mientras el jugador estaba lejos, al entrar al barrio (`<= 95 m`) `HiredWorkerAI` debe aparecer en estado `Slacking` (`IsHangout = true`) ignorando autos para que el jugador pueda agarrarlo in fraganti (pinneado en **Task 5**).

---

## File Structure

| Archivo | Responsabilidad única |
|---|---|
| `Assets/_Project/Core/Types/CoreEnums.cs` | Agregar `TransactionSource.WorkerIncome`, `NpcRole.Homeless`, `WorkerPersonality`, `WorkerWorkState` |
| `Assets/_Project/Core/Interfaces/IStreetIncomeSimulator.cs` | Contrato oficial de Fase 2 para simulación remota de cuadras con empleados |
| `Assets/_Project/Core/Events/GameEvents.cs` | Agregar `WorkerHiredEvent`, `WorkerFiredEvent`, `WorkerCollectedEvent`, `WorkerSlackDetectedEvent` |
| `Assets/_Project/Gameplay/Empire/WorkerRecord.cs` | Estado de un empleado: id, personalidad, cuadra, caja declarada, caja afanada, autos esperados/estacionados, lealtad, estado actual |
| `Assets/_Project/Gameplay/Empire/WorkerRosterState.cs` | Gestión de contratación, asignación a `StreetZone.AssignedWorkerIds`, reasignación y despido |
| `Assets/_Project/Gameplay/Empire/HomelessRecruitmentEvaluator.cs` | Evalúa aceptación/rechazo (~45% te manda a cagar), cooldown y asignación de personalidad oculta |
| `Assets/_Project/Gameplay/Empire/StreetIncomeSimulator.cs` | Implementación pura de `IStreetIncomeSimulator` (ticks solo tiempo real, pausa por tiempo discreto, vagancia y desvíos `Skimmer`) |
| `Assets/_Project/Gameplay/Empire/WorkerSupervisionService.cs` | Acciones: Cobrar, Apurar (`Scold`), Reclamar afano (`ConfrontSkimming`) y Despedir |
| `Assets/_Project/Gameplay/AI/HomelessRecruitAI.cs` | `MonoBehaviour` interactuable (`[E] Ofrecer laburo`) en parques y veredas |
| `Assets/_Project/Gameplay/AI/HiredWorkerAI.cs` | `MonoBehaviour` físico del empleado en su cuadra: estaciona autos reales en `Working`, boludea en `Slacking`, defiende en `Tough` |
| `Assets/_Project/UI/WorkerSupervisionPanelUI.cs` | Panel compacto de 4 acciones al interactuar `[E]` con tu empleado (muestra caja declarada vs tráfico real esperado) |
| `Assets/_Project/UI/BurnerPhoneUI.cs` | Vista/sección **Equipo (`Crew`)** con estado de empleados, tráfico vs caja, reasignar y despedir |
| `Assets/_Project/Gameplay/Save/SaveDataDTOs.cs` | Agregar `SavedHiredWorker` y persistencia en `GameBootstrap` |

---

### Task 1: Contratos de Imperio (`IStreetIncomeSimulator`, Enums, Eventos) y `HomelessRecruitmentEvaluator`

**Files:**
- Modify: `Assets/_Project/Core/Types/CoreEnums.cs`
- Create: `Assets/_Project/Core/Interfaces/IStreetIncomeSimulator.cs`
- Modify: `Assets/_Project/Core/Events/GameEvents.cs`
- Create: `Assets/_Project/Gameplay/Empire/WorkerRecord.cs`
- Create: `Assets/_Project/Gameplay/Empire/HomelessRecruitmentEvaluator.cs`
- Test: `Assets/_Project/Tests/EditMode/Hito9/HomelessRecruitmentTests.cs`

**Interfaces:**
- Produces:
  - `IStreetIncomeSimulator.TickRemoteSimulation(float realTimeDeltaSeconds, bool isPausedForTimeSkip)`
  - `HomelessRecruitmentEvaluator.EvaluateOffer(string npcId, float roll01, float currentGameTime) : RecruitmentOfferResult`

- [ ] **Step 1: Write failing tests in `Assets/_Project/Tests/EditMode/Hito9/HomelessRecruitmentTests.cs`**
  - `Recruitment_RefusalRoll_ReturnsRefusedBarkAndSetsCooldown`: un roll `< 0.45f` rechaza con bark localizado y bloquea reintento inmediato durante el cooldown.
  - `Recruitment_AcceptRoll_CreatesWorkerRecordWithPersonalityAndCut`: un roll `>= 0.45f` crea `WorkerRecord` con comisión `0.35f` (jugador cobra `65%`) y personalidad asignada.
- [ ] **Step 2: Run tests to verify failure.**
- [ ] **Step 3: Implement enums, `IStreetIncomeSimulator.cs`, eventos, `WorkerRecord.cs` y `HomelessRecruitmentEvaluator.cs`.**
- [ ] **Step 4: Run tests to verify PASS.**
- [ ] **Step 5: Commit**
  - `git commit -m "feat: agregar contratos de empleados e interfaz IStreetIncomeSimulator y reclutamiento de indigentes"`

---

### Task 2: `WorkerRosterState` (Asignación, Reasignación, Despido y Validación de Propiedad)

**Files:**
- Create: `Assets/_Project/Gameplay/Empire/WorkerRosterState.cs`
- Modify: `Assets/_Project/Gameplay/World/TerritoryInvasionScheduler.cs`
- Test: `Assets/_Project/Tests/EditMode/Hito9/WorkerRosterTests.cs`

**Interfaces:**
- Consumes: `StreetZone`, `WorkerRecord`, `EventBus`
- Produces:
  - `WorkerRosterState.TryHireAndAssign(WorkerRecord worker, StreetZone zone) : bool`
  - `WorkerRosterState.TryReassign(string workerId, StreetZone oldZone, StreetZone newZone) : bool`
  - `WorkerRosterState.FireWorker(string workerId, StreetZone currentZone) : bool`
  - `WorkerRosterState.GetWorkerForZone(string zoneId) : WorkerRecord`

- [ ] **Step 1: Write failing tests in `Assets/_Project/Tests/EditMode/Hito9/WorkerRosterTests.cs`**
  - `Roster_CannotAssignToUnownedOrOccupiedZone` (Review Focus #4): devuelve `false` si `zone.OwnerId != "Player"` o `zone.AssignedWorkerIds.Count > 0`.
  - `Roster_FireWorker_CleansZoneAssignmentAndRoster` (Review Focus #3): al despedir, `zone.AssignedWorkerIds` queda vacío, `GetWorkerForZone` es `null` y emite `WorkerFiredEvent`.
  - `Roster_Reassign_MovesWorkerBetweenOwnedZonesCleanly`.
- [ ] **Step 2: Run tests to verify failure.**
- [ ] **Step 3: Implement `WorkerRosterState.cs` y conectar `TerritoryInvasionScheduler` para consultar el `WorkerWorkState` y `WorkerPersonality` real del empleado asignado.**
- [ ] **Step 4: Run tests to verify PASS.**
- [ ] **Step 5: Commit**
  - `git commit -m "feat: implementar WorkerRosterState y conexion con defensa territorial de cuadras"`

---

### Task 3: `StreetIncomeSimulator` (Simulación Remota, Vagancia, Afano y Regla Anti-Exploit)

**Files:**
- Create: `Assets/_Project/Gameplay/Empire/StreetIncomeSimulator.cs`
- Test: `Assets/_Project/Tests/EditMode/Hito9/StreetIncomeSimulatorTests.cs`

**Interfaces:**
- Consumes: `IStreetIncomeSimulator`, `WorkerRosterState`, `NeighborhoodConfigSO`, `StadiumEventCalendar`
- Produces:
  - `StreetIncomeSimulator.TickRemoteSimulation(float realTimeDeltaSeconds, bool isPausedForTimeSkip)`
  - `StreetIncomeSimulator.SimulateWorkerStep(WorkerRecord worker, float trafficMult, float tipMult, float slackRoll01)`

- [ ] **Step 1: Write failing tests in `Assets/_Project/Tests/EditMode/Hito9/StreetIncomeSimulatorTests.cs`**
  - `Simulator_PausedDuringSleepOrPrison_GeneratesZeroIncome` (Review Focus #1): con `isPausedForTimeSkip == true`, `DeclaredCash`, `SkimmedCash` y `ExpectedCarsToday` no cambian en `0`.
  - `Simulator_SlackerProfile_DropsParkedCarsAndEntersSlackingState`: un `Slacker` entra en `WorkerWorkState.Slacking`, estaciona muy pocos autos frente a `ExpectedCarsToday` y publica `WorkerSlackDetectedEvent`.
  - `Simulator_SkimmerProfile_Hides25To50PercentInSkimmedCash`: un `Skimmer` estaciona autos normal pero desvía entre `25%` y `50%` a `SkimmedCash`, dejando `DeclaredCash` visiblemente por debajo del tráfico esperado.
  - `Simulator_ReliableProfile_ReportsFullExpectedShare`.
- [ ] **Step 2: Run tests to verify failure.**
- [ ] **Step 3: Implement `StreetIncomeSimulator.cs`.**
- [ ] **Step 4: Run tests to verify PASS.**
- [ ] **Step 5: Commit**
  - `git commit -m "feat: implementar StreetIncomeSimulator remoto con vagancia, afano y proteccion anti-exploit"`

---

### Task 4: `WorkerSupervisionService` (Cobrar, Apurar, Reclamar Plata Robada y Moral)

**Files:**
- Create: `Assets/_Project/Gameplay/Empire/WorkerSupervisionService.cs`
- Test: `Assets/_Project/Tests/EditMode/Hito9/WorkerSupervisionTests.cs`

**Interfaces:**
- Consumes: `WorkerRecord`, `WalletSystem`, `EventBus`
- Produces:
  - `WorkerSupervisionService.CollectDeclaredCash(WorkerRecord worker, WalletSystem wallet) : int`
  - `WorkerSupervisionService.ScoldWorker(WorkerRecord worker, float currentHour) : bool`
  - `WorkerSupervisionService.ConfrontSkimming(WorkerRecord worker, WalletSystem wallet, float fightBackRoll01) : SkimmingConfrontationResult`

- [ ] **Step 1: Write failing tests in `Assets/_Project/Tests/EditMode/Hito9/WorkerSupervisionTests.cs`**
  - `Supervision_CollectDeclared_PaysPlayerAndResetsDeclaredCash`: suma `TransactionSource.WorkerIncome` y deja `DeclaredCash == 0` sin tocar `SkimmedCash`.
  - `Supervision_ScoldSlacker_RestoresWorkingAndSuppressesSlacking`: saca al empleado de `Slacking` a `Working` y fija `SlackingSuppressedUntilHour`.
  - `Supervision_ConfrontSkimmer_RecoversSkimmedOrStartsFight`: con `SkimmedCash > 0` devuelve la plata robada (o dispara pelea si `fightBackRoll01` supera umbral).
  - `Supervision_FalseAccusation_PenalizesLoyaltyAndCanQuit` (Review Focus #2): con `SkimmedCash == 0`, devuelve `0`, baja `Loyalty -= 25` y marca renuncia si `Loyalty <= 0`.
- [ ] **Step 2: Run tests to verify failure.**
- [ ] **Step 3: Implement `WorkerSupervisionService.cs`.**
- [ ] **Step 4: Run tests to verify PASS.**
- [ ] **Step 5: Commit**
  - `git commit -m "feat: implementar servicio de supervision activa de empleados (cobro, apuro y reclamo de afano)"`

---

### Task 5: `HomelessRecruitAI`, `HiredWorkerAI` (Trabajo Físico), UI de Supervisión, Celular, Save v2 y Escena

**Files:**
- Create: `Assets/_Project/Gameplay/AI/HomelessRecruitAI.cs`
- Create: `Assets/_Project/Gameplay/AI/HiredWorkerAI.cs`
- Create: `Assets/_Project/UI/WorkerSupervisionPanelUI.cs`
- Modify: `Assets/_Project/UI/BurnerPhoneUI.cs`
- Modify: `Assets/_Project/Gameplay/Save/SaveDataDTOs.cs`
- Modify: `Assets/_Project/Gameplay/Core/GameBootstrap.cs`
- Modify: `Assets/_Project/Scenes/Neighborhood_01.unity`
- Test: `Assets/_Project/Tests/EditMode/Hito9/HiredWorkerAndPersistenceTests.cs` + suite completa EditMode

**Interfaces:**
- Consumes: `WorkerRosterState`, `StreetIncomeSimulator`, `WorkerSupervisionService`, `CarAIController`, `NpcBrain`
- Produces:
  - `HiredWorkerAI.SyncFromRecord(WorkerRecord record)` (refleja `Slacking` al reentrar al barrio)
  - `HiredWorkerAI.TryServiceWaitingCar(CarAIController car) : bool`

- [ ] **Step 1: Write failing tests in `Assets/_Project/Tests/EditMode/Hito9/HiredWorkerAndPersistenceTests.cs`**
  - `HiredWorkerAI_ReenteringBarrio_ReflectsRemoteSlackingState` (Review Focus #5): si `record.WorkState == Slacking`, `SyncFromRecord` configura `NpcBrainState.Hangout` e impide estacionar autos (`TryServiceWaitingCar == false`).
  - `HiredWorkerAI_WorkingState_ParksWaitingCarAndAddsToLedger`: en `Working`, estaciona un `CarAIController` en `WaitingForSpot` y registra el cobro en `record`.
  - `SaveV2_RoundTrip_PreservesHiredWorkersAndLedgers`: guarda y recarga `SavedHiredWorker` completo.
- [ ] **Step 2: Run tests to verify failure.**
- [ ] **Step 3: Implement `HomelessRecruitAI.cs`, `HiredWorkerAI.cs`, `WorkerSupervisionPanelUI.cs`, pestaña Equipo en `BurnerPhoneUI.cs`, persistencia en `SaveDataDTOs`/`GameBootstrap` y localización ES/EN.**
- [ ] **Step 4: Poblar `Neighborhood_01.unity` vía `unityMCP:execute_code`** con indigentes reclutables en plazas/esquinas de los 4 barrios, el `EmpireRuntime` (`WorkerRosterState` + `StreetIncomeSimulator`), y `WorkerSupervisionPanelUI` en el Canvas HUD Croto. Guardar escena.
- [ ] **Step 5: Correr suite completa EditMode** vía `unityMCP:run_tests` y verificar 100% PASS + 0 errores de consola.
- [ ] **Step 6: Commit**
  - `git commit -m "feat: completar Hito 9 con indigentes reclutables, empleados fisicos y supervision activa"`
