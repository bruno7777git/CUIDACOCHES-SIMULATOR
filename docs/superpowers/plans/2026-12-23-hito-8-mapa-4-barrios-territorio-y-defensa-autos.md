# Hito 8 — Mapa Abierto de 4 Barrios, Territorio Mixto e Invasiones y Defensa de Autos Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Expandir `Neighborhood_01.unity` a una única escena abierta caminable con **4 barrios conectados** (Urbano, Estadio, Peligroso, Ricos — 9 cuadras en total), optimización por distancia (`DistrictActivationManager`), autos estacionados ambientales en todos los barrios (`AmbientParkedCarSpawner`), adquisición mixta de cuadras (líder rival violento + compra con dinero), invasiones/pérdida de cuadras descuidadas (`TerritoryInvasionScheduler`) y la nueva mecánica core de **Defensa de autos cuidados** contra ladrones NPC (`CarTheftDefenseSystem`).

**Architecture:** Toda lógica territorial y de simulación (`NeighborhoodRegistry`, `DistrictActivationEvaluator`, `ZoneAcquisitionService`, `TerritoryInvasionScheduler`, `CarTheftDefenseLogic`, `StadiumEventCalendar`) vive en clases C# puras dentro de `Cuidacoches.Gameplay.World` y `Cuidacoches.Gameplay.AI`. Los datos por barrio viven en `NeighborhoodConfigSO` y `StreetZoneConfigSO` extendido. El mapa mantiene 100% de la escena en `Neighborhood_01.unity` bajo `CityWorldRoot` (preparado para la suspensión aditiva de Hito 11) y reserva el lote caminable + callejón trasero del Garito en Barrio Peligroso (para Hito 12/13).

**Tech Stack:** Unity 6 (`6000.7.1f1`), C#, URP `17.7.0`, `com.unity.ai.navigation`, uGUI `2.7.0`, `com.unity.localization`, NUnit EditMode, `unityMCP`.

**Spec:** `docs/specs/fase2/02-mapa-4-barrios-territorio-y-defensa-autos.md`, `docs/specs/fase2/06-edificios-3d-arquitectura-y-roadmap-fase2.md` (§2).

## Global Constraints

- **Escena única abierta:** los 4 barrios (Urbano, Estadio, Peligroso, Ricos) viven conectados en `Neighborhood_01.unity` bajo un contenedor raíz `CityWorldRoot`, accesibles 100% a pie o en vehículos de pobre sin pantallas de carga.
- **9 cuadras (`StreetZone`):** 3 en Urbano (`cuadra_1..3`), 2 en Estadio (`zone_estadio_01..02`), 2 en Peligroso (`zone_peligroso_01..02`) y 2 en Ricos (`zone_ricos_01..02`).
- **Ventana justa en Defensa de Autos:** el intento de robo de `CarThiefAI` dura **`10–14 s`** con alerta sonora/visual clara, y golpear a un `CarThiefAI` en pleno robo **nunca** emite `CrimeType.CivilianAssault`.
- **Recuperación de cuadra perdida:** si perdés una cuadra que habías comprado con dinero por una invasión rival, recuperarla es **peleando contra el líder invasor** (nunca te obliga a pagar de nuevo el precio de compra).
- **Lote del Garito reservado en Barrio Peligroso:** espacio `~12 m × 10 m` con frente a la vereda y callejón trasero transitable para el interior caminable de Hito 12 y el edificio hueco de Hito 13.
- **Localización ES/EN** para nombres de barrios, cuadras, alertas de robo/invasión y compra de cuadras; **commits en español**.

## Review Focus

- **Defensa legítima contra `CarThiefAI` sin crimen policial:** golpear o noquear a un ladrón activo sobre un auto tuyo NO debe publicar `CivilianAssault` ni alertar a la policía, mientras que golpear a un civil común sí sigue disparándolo (pinneado en **Task 4**).
- **Pausa de despawn de auto ambiental durante saqueo:** un auto generado por `AmbientParkedCarSpawner` cuyo temporizador de estadía expira mientras `IsBeingLooted == true` NO debe despawnear ni expulsar al jugador hasta finalizar (pinneado en **Task 2**).
- **Cuadra comprada perdida por invasión no cobra dos veces:** si una cuadra `CashPurchase` ya fue comprada (`PurchasedZoneIds.Contains(zoneId)`), luego se pierde por invasión (`OwnerId = "rival_invader"`) y el jugador noquea al invasor, regresa a `"Player"` con costo `$0` (pinneado en **Task 3**).
- **Protección contra softlock en Cuadra 1 (`cuadra_1`):** `TerritoryInvasionScheduler` solo invade cuadras extra (o si ataca `cuadra_1`, siempre permite recuperarla inmediatamente a las piñas sin costo), garantizando que el jugador nunca quede sin lugar para trabajar (pinneado en **Task 3**).
- **Transición de `DistrictActivationManager` en borde de `95 m` (histéresis):** cruzar ida y vuelta el umbral de `95 m` no debe causar *thrashing* (activar/desactivar cada frame); usa banda de histéresis (`<= 95 m` activa, `> 108 m` desactiva) (pinneado en **Task 2**).

---

## File Structure

| Archivo | Responsabilidad única |
|---|---|
| `Assets/_Project/Core/Types/CoreEnums.cs` | Agregar `TransactionSource.ZonePurchase`, `NpcRole.CarThief`, `NpcRole.ZoneLeader`, `ZoneAcquisitionMode` |
| `Assets/_Project/Core/Events/GameEvents.cs` | Agregar `NeighborhoodEnteredEvent`, `CarTheftAttemptStartedEvent`, `CarTheftAttemptResolvedEvent`, `ZonePurchasedEvent`, `TerritoryInvasionStartedEvent`, `TerritoryInvasionResolvedEvent` |
| `Assets/_Project/Data/World/NeighborhoodConfigSO.cs` | Datos de barrio: id, nombre localizado, multiplicadores tráfico/propina/riesgo ladrón/presencia policial, días de estadio |
| `Assets/_Project/Data/World/StreetZoneConfigSO.cs` | Agregar `NeighborhoodId`, `AcquisitionMode`, `PurchasePrice`, `LeaderHealth`, `LeaderDamage` |
| `Assets/_Project/Gameplay/World/DistrictActivationManager.cs` | Activación por distancia (`<= 95 m` / `> 108 m`) de barrios, spawners y evento `NeighborhoodEnteredEvent` |
| `Assets/_Project/Gameplay/Vehicles/AmbientParkedCarSpawner.cs` | Mantiene `2–4` autos estacionados ambientales por barrio sin ocupar slots activos del `CurbSpaceSolver` |
| `Assets/_Project/Gameplay/Vehicles/CarAIController.cs` | Agregar flag `IsBeingLooted` / `IsUnderTheftAttack` que pausa despawn automático |
| `Assets/_Project/Gameplay/World/ZoneAcquisitionService.cs` | Lógica pura de compra de cuadras (`CashPurchase`), registro de `PurchasedZoneIds` y conquista por líder KO |
| `Assets/_Project/Gameplay/World/ZoneBrokerInteractable.cs` | Interactable de calle para comprar una cuadra `CashPurchase` |
| `Assets/_Project/Gameplay/World/TerritoryInvasionScheduler.cs` | Evalúa vulnerabilidad (sin empleado o empleado `Slacking`), lanza alerta al celular y resuelve pérdida/defensa |
| `Assets/_Project/Gameplay/AI/CarThiefAI.cs` | Ladrón NPC que ataca un auto estacionado (`10–14 s`), dispara alarma, cambia a combate al ser golpeado y suelta loot al KO |
| `Assets/_Project/Gameplay/World/CarTheftDefenseSystem.cs` | Programa intentos de robo por riesgo del barrio y resuelve recompensas/penalizaciones |
| `Assets/_Project/Gameplay/World/StadiumEventCalendar.cs` | Activa picos de Estadio en días clave (`day % 7` en `{2, 5, 0}`) y avisa por Celular |
| `Assets/_Project/UI/BurnerPhoneUI.cs` | Actualizar pestaña `Map` para mostrar los 4 barrios, 9 cuadras, estado de propiedad y alertas |
| `Assets/_Project/Scenes/Neighborhood_01.unity` | Expandir mapa a 4 barrios bajo `CityWorldRoot`, 9 `StreetZone`, Cafetería, Estadio, Boliches, Kiosco Reducidor, lote Garito y mansiones |

---

### Task 1: Contratos de Hito 8, `NeighborhoodConfigSO`, `StreetZoneConfigSO` Extendido y `StadiumEventCalendar`

**Files:**
- Modify: `Assets/_Project/Core/Types/CoreEnums.cs`
- Modify: `Assets/_Project/Core/Events/GameEvents.cs`
- Create: `Assets/_Project/Data/World/NeighborhoodConfigSO.cs`
- Modify: `Assets/_Project/Data/World/StreetZoneConfigSO.cs`
- Create: `Assets/_Project/Gameplay/World/StadiumEventCalendar.cs`
- Test: `Assets/_Project/Tests/EditMode/Hito8/NeighborhoodAndStadiumTests.cs`

**Interfaces:**
- Produces:
  - `NeighborhoodConfigSO` (`NeighborhoodId`, `TrafficMultiplier`, `TipMultiplier`, `CarThiefRiskPerMinute`, `PolicePresenceMultiplier`, `HasAlwaysOpenClubs`)
  - `StadiumEventCalendar.IsStadiumMatchDay(int dayNumber) : bool`
  - `StadiumEventCalendar.GetEffectiveTrafficMultiplier(NeighborhoodConfigSO barrio, int dayNumber, TimeBlock block) : float`

- [ ] **Step 1: Write failing tests in `Assets/_Project/Tests/EditMode/Hito8/NeighborhoodAndStadiumTests.cs`**
  - `StadiumCalendar_MatchDays_Apply26xTrafficAnd15xTips`: afirma que en días de partido del Barrio Estadio devuelve `2.6f` tráfico y en días comunes `0.55f`.
  - `BarrioPeligroso_NightTrafficMultiplier_AppliesAlwaysOpenClubs`: afirma `1.4f` de noche.
  - `BarrioRicos_TipMultiplier_Is22x`: afirma `2.2f`.
- [ ] **Step 2: Run tests to verify failure.**
- [ ] **Step 3: Implement enums, events, SOs, `StadiumEventCalendar.cs` y generar vía `unityMCP:execute_code` los 4 `NeighborhoodConfigSO` y 6 nuevos `StreetZoneConfigSO`.**
- [ ] **Step 4: Run tests to verify PASS.**
- [ ] **Step 5: Commit**
  - `git commit -m "feat: agregar configuracion de 4 barrios, 9 cuadras y calendario semanal del estadio"`

---

### Task 2: `DistrictActivationManager` (Histéresis por Distancia) y `AmbientParkedCarSpawner`

**Files:**
- Create: `Assets/_Project/Gameplay/World/DistrictActivationManager.cs`
- Create: `Assets/_Project/Gameplay/Vehicles/AmbientParkedCarSpawner.cs`
- Modify: `Assets/_Project/Gameplay/Vehicles/CarAIController.cs`
- Test: `Assets/_Project/Tests/EditMode/Hito8/DistrictActivationAndAmbientCarsTests.cs`

**Interfaces:**
- Produces:
  - `DistrictActivationEvaluator.ShouldBeActive(bool currentlyActive, float distanceMeters, float activateRadius = 95f, float deactivateRadius = 108f) : bool`
  - `AmbientParkedCarSpawner.CanDespawn(CarAIController car) : bool`
  - `AmbientParkedCarSpawner.TargetAmbientCountForBarrio(string neighborhoodId) : int`

- [ ] **Step 1: Write failing tests in `Assets/_Project/Tests/EditMode/Hito8/DistrictActivationAndAmbientCarsTests.cs`**
  - `DistrictActivation_UsesHysteresisBand_PreventingThrashing` (Review Focus #5): inactivo a `94 m` activa (`true`); activo a `100 m` sigue activo (`true`); activo a `109 m` desactiva (`false`).
  - `AmbientParkedCar_PausedWhenBeingLootedOrAttacked` (Review Focus #2): `CanDespawn` devuelve `false` si `car.IsBeingLooted || car.IsUnderTheftAttack`.
  - `AmbientParkedCar_DoesNotConsumeActiveCurbSlots`: verifica que los autos ambientales usan sus transform slots propios y no reservan el `CurbSpaceSolver` del jugador.
- [ ] **Step 2: Run tests to verify failure.**
- [ ] **Step 3: Implement `DistrictActivationManager.cs`, `AmbientParkedCarSpawner.cs` y flags en `CarAIController.cs`.**
- [ ] **Step 4: Run tests to verify PASS.**
- [ ] **Step 5: Commit**
  - `git commit -m "feat: agregar activacion por distancia de barrios y autos estacionados ambientales"`

---

### Task 3: Adquisición Mixta (`ZoneAcquisitionService` + `ZoneBrokerInteractable`) e Invasiones (`TerritoryInvasionScheduler`)

**Files:**
- Create: `Assets/_Project/Gameplay/World/ZoneAcquisitionService.cs`
- Create: `Assets/_Project/Gameplay/World/ZoneBrokerInteractable.cs`
- Create: `Assets/_Project/Gameplay/World/TerritoryInvasionScheduler.cs`
- Modify: `Assets/_Project/Gameplay/Save/SaveDataDTOs.cs`
- Test: `Assets/_Project/Tests/EditMode/Hito8/TerritoryAcquisitionAndInvasionTests.cs`

**Interfaces:**
- Consumes: `StreetZone`, `StreetZoneConfigSO`, `WalletSystem`, `EventBus`
- Produces:
  - `ZoneAcquisitionService.TryPurchaseZone(StreetZone zone, WalletSystem wallet) : bool`
  - `ZoneAcquisitionService.ConquerZoneByLeaderKo(StreetZone zone) : bool`
  - `ZoneAcquisitionService.HasPurchasedBefore(string zoneId) : bool`
  - `TerritoryInvasionScheduler.IsZoneVulnerable(StreetZone zone, bool playerInBarrio, bool hasWorkingWorker, bool hasToughWorker) : bool`
  - `TerritoryInvasionScheduler.Tick(float deltaTime)` / `ResolvePlayerDefense(string zoneId, bool playerWon)`

- [ ] **Step 1: Write failing tests in `Assets/_Project/Tests/EditMode/Hito8/TerritoryAcquisitionAndInvasionTests.cs`**
  - `ZoneAcquisition_CashPurchase_DeductsMoneyAndTransfersOwner`: paga `$600` y transfiere `OwnerId == "Player"` publicando `ZonePurchasedEvent`.
  - `TerritoryInvasion_VulnerableZoneExpired_FlipsOwnerBackToRival`: tras expirar ventana de defensa (`60 s`) sin jugador ni trabajador activo, `OwnerId` cambia a rival y emite `TerritoryInvasionResolvedEvent(defended: false)`.
  - `TerritoryInvasion_PurchasedZoneLost_ReclaimedByFightingFree` (Review Focus #3): afirma que una cuadra comprada y luego perdida por invasión se recupera con `ConquerZoneByLeaderKo` sin gastar plata nuevamente.
  - `TerritoryInvasion_HomeZoneNeverSoftlocks` (Review Focus #4): afirma que `cuadra_1` queda excluida de pérdida remota irreversible.
  - `TerritoryInvasion_ToughWorkingEmployee_AutoRepels`: afirma que un trabajador `Working` + `Tough` repele la invasión sin flip de dueño.
- [ ] **Step 2: Run tests to verify failure.**
- [ ] **Step 3: Implement `ZoneAcquisitionService.cs`, `ZoneBrokerInteractable.cs`, `TerritoryInvasionScheduler.cs` y agregar `purchasedZoneIds` en `GameSaveData`.**
- [ ] **Step 4: Run tests to verify PASS.**
- [ ] **Step 5: Commit**
  - `git commit -m "feat: implementar adquisicion mixta de cuadras e invasiones rivales en territorios descuidados"`

---

### Task 4: Defensa de Autos Cuidados (`CarThiefAI` y `CarTheftDefenseSystem`)

**Files:**
- Create: `Assets/_Project/Gameplay/AI/CarThiefAI.cs`
- Create: `Assets/_Project/Gameplay/World/CarTheftDefenseSystem.cs`
- Modify: `Assets/_Project/Gameplay/Combat/MeleeCombatController.cs`
- Test: `Assets/_Project/Tests/EditMode/Hito8/CarTheftDefenseTests.cs`

**Interfaces:**
- Consumes: `CarAIController`, `StreetZone`, `Damageable`, `WalletSystem`, `EventBus`
- Produces:
  - `CarTheftDefenseSession` (`CarId`, `ZoneId`, `DurationSeconds` entre `10f` y `14f`, `ElapsedSeconds`, `IsActive`)
  - `CarTheftDefenseSystem.StartTheftAttempt(CarAIController car, StreetZone zone, float durationSeconds) : bool`
  - `CarTheftDefenseSystem.InterruptByPlayer(string carId, WalletSystem wallet)`
  - `CarTheftDefenseSystem.IsLegitimateDefenseTarget(NpcBrain npc) : bool`

- [ ] **Step 1: Write failing tests in `Assets/_Project/Tests/EditMode/Hito8/CarTheftDefenseTests.cs`**
  - `CarTheft_WindowRespects10To14Seconds_AndPenalizesOnExpire`: expirar los `12 s` baja reputación de cuadra `-15` y emite `CarTheftAttemptResolvedEvent(false, false)`.
  - `CarTheft_InterruptedByPlayer_AwardsBonusTipAndReputation`: interrumpir antes de expirar paga bonus `+$30..$80`, sube reputación y emite `CarTheftAttemptResolvedEvent(true, false)`.
  - `CarTheft_HittingActiveCarThief_DoesNotPublishCivilianAssault` (Review Focus #1): golpear un `NpcRole.CarThief` activo en robo NO publica `CrimeCommittedEvent(CivilianAssault)`.
- [ ] **Step 2: Run tests to verify failure.**
- [ ] **Step 3: Implement `CarThiefAI.cs`, `CarTheftDefenseSystem.cs` y excepción de defensa legítima en `MeleeCombatController.cs`.**
- [ ] **Step 4: Run tests to verify PASS.**
- [ ] **Step 5: Commit**
  - `git commit -m "feat: agregar defensa fisica de autos cuidados contra ladrones NPC"`

---

### Task 5: Construcción del Mapa Abierto de 4 Barrios en `Neighborhood_01.unity`, Mapa del Celular y Verificación Final Hito 8

**Files:**
- Modify: `Assets/_Project/UI/BurnerPhoneUI.cs`
- Modify: `Assets/_Project/Scenes/Neighborhood_01.unity`
- Modify: `Assets/_Project/Localization/Tables/UI_Strings_es.asset`, `UI_Strings_en.asset`, `Barks_Strings_es.asset`, `Barks_Strings_en.asset`
- Test: `Assets/_Project/Tests/EditMode/Hito8/WorldMapAndPhoneTests.cs` + suite completa EditMode

**Interfaces:**
- Consumes: `NeighborhoodConfigSO`, `StreetZone`, `ZoneAcquisitionService`, `TerritoryInvasionScheduler`
- Produces:
  - `BurnerPhoneUI.RefreshNeighborhoodMap(IReadOnlyList<StreetZone> zones, int currentDay)`

- [ ] **Step 1: Write failing tests in `Assets/_Project/Tests/EditMode/Hito8/WorldMapAndPhoneTests.cs`**
  - Verifica que el resumen de la app Mapa lista los 4 barrios, las 9 cuadras con su estado (`Tuya` / `Líder` / `$Precio`) y señala Día de Estadio.
- [ ] **Step 2: Run tests to verify failure.**
- [ ] **Step 3: Actualizar `BurnerPhoneUI.cs` y localización ES/EN.**
- [ ] **Step 4: Construir en `Neighborhood_01.unity` vía `unityMCP:execute_code`:**
  - Agrupar toda la ciudad bajo `CityWorldRoot`.
  - Extender calles/veredas continuas hacia Oeste (**Barrio del Estadio** con explanada/bloque de estadio + 2 `StreetZone`), Este (**Barrio Peligroso** con 2 boliches, lote de Kiosco Reducidor, **lote hueco reservado del Garito + callejón trasero** y 2 `StreetZone`) y Norte (**Barrio de los Ricos** con mansiones/café cheto y 2 `StreetZone`), además de la **Cafetería urbana** en Barrio Urbano.
  - Colocar líderes rivales en cuadras `ViolentLeader`, `ZoneBrokerInteractable` en cuadras `CashPurchase`, `DistrictActivationManager`, `AmbientParkedCarSpawner`, `CarTheftDefenseSystem` y `TerritoryInvasionScheduler`.
  - Verificar todos los carteles `Sign_*` con `StreetSignBoard` mirando a la calle y guardar escena.
- [ ] **Step 5: Correr suite completa EditMode** vía `unityMCP:run_tests` y verificar 100% PASS + 0 errores de consola.
- [ ] **Step 6: Commit**
  - `git commit -m "feat: completar Hito 8 con mapa abierto de 4 barrios, territorio y defensa de autos"`
