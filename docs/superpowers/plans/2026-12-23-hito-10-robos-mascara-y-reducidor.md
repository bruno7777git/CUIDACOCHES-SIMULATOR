# Hito 10 — Robo de Autos (Guantera y Radio), Robo a Personas, Máscara y Kiosco Reducidor Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Implementar el loop criminal completo de Fase 2: forzar autos estacionados con ganzúa (`SimpleLockpickMinigame : IVehicleLockpickMinigame`) para saquear su **guantera y radio** desde adentro (sin encender ni manejar), asaltar peatones llevando un **arma equipada obligatoria** (con 3 reacciones: entrega, pelea o fuga), activar el sistema de **Máscara + Estado "Marcado" tipo estrella** con detección estricta por testigos visuales, y conectar el **Kiosco Reducidor** en Barrio Peligroso.

**Architecture:** Toda lógica criminal (`LockpickMinigameLogic`, `CarInteriorLootState`, `PedestrianMuggingResolver`, `WantedRecognitionService`) vive en C# puro dentro de `Cuidacoches.Gameplay.Crime`. Se corrige `CrimeWitnessRouter` de V1 para que solo marque al jugador cuando hay al menos un testigo visual (`notified > 0`), se agrega `PerceptionSensor` a `PedestrianAI`, y se desambigua el input `F` (`ContextCrime`) limpiamente según el ítem activo en `PlayerEquipmentState` (ganzúa -> forzar puerta; sin ganzúa -> rayar; arma + civil no hostil -> asaltar; combate/sin arma -> empujar).

**Tech Stack:** Unity 6 (`6000.7.1f1`), C#, URP `17.7.0`, New Input System `6.7.0`, uGUI `2.7.0`, `com.unity.localization`, NUnit EditMode, `unityMCP`.

**Spec:** `docs/specs/fase2/04-robos-mascara-y-reducidor.md`, `docs/specs/fase2/06-edificios-3d-arquitectura-y-roadmap-fase2.md` (§2).

## Global Constraints

- **Auto robado NUNCA se enciende ni se maneja:** al completar el minijuego de ganzúa, la cámara entra a `CarInteriorLoot` (asiento interior fijo con mirada a guantera y radio) y `ValetDriveController` permanece completamente inactivo.
- **Arma obligatoria para asaltar peatones:** con puños vacíos (`HasWeaponEquipped == false`) no se puede asaltar; cualquier arma melee o de fuego equipada en `PlayerEquipmentState` habilita `[F] Asaltar`.
- **Desambiguación exacta de `F`:**
  - Auto estacionado + `IsLockpickActive == true` -> `Forzar puerta` (bloquea `CarKeyingController`).
  - Auto estacionado + `IsLockpickActive == false` -> mantener `F` sigue rayando autos (V1 intacto).
  - Peatón civil no hostil + `HasWeaponEquipped == true` -> `Asaltar` (suprime empujón de `MeleeCombatController` solo en ese contexto).
- **Testigos reales para "Marcado":** `CrimeWitnessRouter` solo registra en `PlayerRecognitionState` cuando al menos un testigo percibe visualmente al jugador sin máscara; un robo en un auto vacío con 0 testigos y sin alarma NO suma estrellas.
- **Unificación de crímenes:** todos los emisores de crímenes graves de V1 y Fase 2 pasan `PlayerEquipmentState.IsMasked` como `culpritMasked` y consultan `PlayerRecognitionState.WantedStars` (`0..3`).
- **Kiosco Reducidor en Barrio Peligroso:** único local con `AcceptsStolenGoods = true` que compra radios, estéreos, relojes, celulares y billeteras robadas (`TransactionSource.FenceSale`) y vende ganzúas, máscaras y armas baratas.
- **Localización ES/EN** y **commits en español**.

## Review Focus

- **Robo nocturno sin testigos ni alarma:** forzar y saquear un auto sin máscara cuando 0 testigos perciben el evento y no salta alarma debe dejar `WantedStars == 0` (pinneado en **Task 4**).
- **Quitarse la máscara a la vista de un policía:** cometer un delito con máscara y quitársela (`ToggleMask`) estando dentro del campo visual de un policía debe activar `WantedStars >= 1` inmediatamente; quitársela fuera de vista mantiene `WantedStars == 0` (pinneado en **Task 4**).
- **Doble saqueo imposible y 4 combinaciones de interior:** intentar robar la guantera o radio de un auto ya saqueado devuelve `false`; un auto generado con ambos vacíos (`None/None`) no da loot ni crashea (pinneado en **Task 2**).
- **Asalto con puños vacíos bloqueado y desambiguación con Empujón:** sin arma equipada `PedestrianMuggingController` devuelve `false` y deja a `MeleeCombatController` ejecutar Empujón normalmente; con arma equipada frente a un civil en rango, `[F]` ejecuta Asalto sin empujarlo (pinneado en **Task 3**).
- **Confiscación de botín robado al caer preso:** todos los ítems `IsStolenGoods == true` tienen `IsIllegal == true`, por lo que `InventoryBag.RemoveAllIllegalItems()` los confisca si el jugador es arrestado antes de llegar al Kiosco Reducidor (pinneado en **Task 5**).

---

## File Structure

| Archivo | Responsabilidad única |
|---|---|
| `Assets/_Project/Core/Types/CoreEnums.cs` | Agregar `CrimeType.Mugging`, `MuggingOutcome` |
| `Assets/_Project/Core/Events/GameEvents.cs` | Agregar `CarLootedEvent`, `PedestrianMuggedEvent`, `PlayerMarkedStateChangedEvent` |
| `Assets/_Project/Gameplay/Crime/LockpickMinigameLogic.cs` | Lógica pura del minijuego fácil (barra de timing con zona verde, 2–3 pernos, 2 fallos rompen ganzúa y disparan chance de alarma) |
| `Assets/_Project/Gameplay/Crime/SimpleLockpickMinigame.cs` | Implementación `IVehicleLockpickMinigame` + UI compacta HUD Croto + Action Map `LockpickMinigame` |
| `Assets/_Project/Gameplay/Crime/CarInteriorLootState.cs` | Generador determinista/aleatorio de guantera + radio (4 combinaciones: ambos, solo guantera, solo radio, nada) y registro de saqueo |
| `Assets/_Project/Gameplay/Vehicles/VehicleBreakInController.cs` | Coordina `[F] Forzar puerta` con ganzúa, pausa despawn de `CarAIController`, cámara interior (sin encender/manejar) y salida `Esc`/`E` |
| `Assets/_Project/Gameplay/Parking/CarKeyingController.cs` | Ceder prioridad de `[F]` cuando `PlayerEquipmentState.IsLockpickActive == true` |
| `Assets/_Project/Gameplay/Crime/PedestrianMuggingResolver.cs` | Lógica pura de las 3 reacciones (`Surrendered`, `FoughtBack`, `Fled`) ponderadas por barrio y loot otorgado |
| `Assets/_Project/Gameplay/Crime/PedestrianMuggingController.cs` | Controlador 1ra persona `[F] Asaltar` con arma obligatoria + integración con `MeleeCombatController` y `PedestrianAI` |
| `Assets/_Project/Gameplay/Crime/PlayerRecognitionState.cs` | Expandir con `WantedStars` (`0..3`), `OnMaskToggledInView`, enfriamiento por tiempo/sueño/arresto y `PlayerMarkedStateChangedEvent` |
| `Assets/_Project/Gameplay/Crime/CrimeWitnessSystem.cs` | Corregir `CrimeWitnessRouter.EvaluateCrime` para registrar reconocimiento **solo cuando hay testigos visuales** |
| `Assets/_Project/Gameplay/AI/PedestrianAI.cs` | Adjuntar `PerceptionSensor` para que peatones puedan ser testigos visuales y reportar delitos |
| `Assets/_Project/Gameplay/AI/PoliceAI.cs` | Perseguir de vista al jugador si `WantedStars > 0` y sospechar/pedir retiro si usa máscara en público |
| `Assets/_Project/UI/MinimalHudController.cs` | Mostrar indicador de estrellas de Marcado (`1–3`) arriba a la derecha + badge de Máscara |
| `Assets/_Project/ScriptableObjects/Items/` | Crear `Item_Lockpick`, `Item_Mask_Balaclava`, `Item_Mask_Bandana`, `Item_Loot_Radio`, `Item_Loot_StereoPremium`, `Item_Loot_Watch`, `Item_Loot_Phone`, `Item_Loot_Wallet`, `Shop_KioscoReducidor` |

---

### Task 1: Contratos de Hito 10 y `LockpickMinigameLogic` (`IVehicleLockpickMinigame`)

**Files:**
- Modify: `Assets/_Project/Core/Types/CoreEnums.cs`
- Modify: `Assets/_Project/Core/Events/GameEvents.cs`
- Create: `Assets/_Project/Gameplay/Crime/LockpickMinigameLogic.cs`
- Create: `Assets/_Project/Gameplay/Crime/SimpleLockpickMinigame.cs`
- Modify: `Assets/InputSystem_Actions.inputactions` (agregar Action Map `LockpickMinigame`)
- Test: `Assets/_Project/Tests/EditMode/Hito10/LockpickMinigameTests.cs`

**Interfaces:**
- Consumes: `IVehicleLockpickMinigame`
- Produces:
  - `LockpickMinigameLogic(int pinsRequired, float greenZoneWidth01, float speedPerSec)`
  - `LockpickMinigameLogic.Tick(float deltaTime)` / `TryStrikePin() : LockpickStrikeResult`
  - `LockpickMinigameLogic.IsCompleted : bool` / `IsFailed : bool` / `TriggeredAlarm : bool`

- [ ] **Step 1: Write failing tests in `Assets/_Project/Tests/EditMode/Hito10/LockpickMinigameTests.cs`**
  - `Lockpick_HittingGreenZoneTwice_CompletesMinigame`: acertar los `2` pernos en zona verde marca `IsCompleted == true` y dispara callback `onSuccess`.
  - `Lockpick_MissingTwice_FailsConsumesLockpickAndCanTriggerAlarm`: 2 fallos fuera de zona verde marca `IsFailed == true` y dispara `onFail`.
  - `Lockpick_RichBarrioCar_HasNarrowerGreenZoneThanUrban`.
- [ ] **Step 2: Run tests to verify failure.**
- [ ] **Step 3: Implement enums, eventos, `LockpickMinigameLogic.cs`, `SimpleLockpickMinigame.cs` y Action Map `LockpickMinigame`.**
- [ ] **Step 4: Run tests to verify PASS.**
- [ ] **Step 5: Commit**
  - `git commit -m "feat: implementar minijuego de ganzua IVehicleLockpickMinigame"`

---

### Task 2: `CarInteriorLootState` y `VehicleBreakInController` (Guantera y Radio sin Conducir)

**Files:**
- Create: `Assets/_Project/Gameplay/Crime/CarInteriorLootState.cs`
- Create: `Assets/_Project/Gameplay/Vehicles/VehicleBreakInController.cs`
- Modify: `Assets/_Project/Gameplay/Parking/CarKeyingController.cs`
- Test: `Assets/_Project/Tests/EditMode/Hito10/CarInteriorLootTests.cs`

**Interfaces:**
- Consumes: `CarAIController`, `SimpleLockpickMinigame`, `PlayerEquipmentState`, `InventoryBag`, `WalletSystem`
- Produces:
  - `CarInteriorLootState.Generate(string neighborhoodId, float gloveboxRoll, float radioRoll) : CarInteriorLootState`
  - `CarInteriorLootState.TryLootGlovebox(InventoryBag bag, WalletSystem wallet) : InteriorLootResult`
  - `CarInteriorLootState.TryLootRadio(InventoryBag bag) : InteriorLootResult`
  - `VehicleBreakInController.CanStartBreakIn(CarAIController car, PlayerEquipmentState equipment) : bool`

- [ ] **Step 1: Write failing tests in `Assets/_Project/Tests/EditMode/Hito10/CarInteriorLootTests.cs`**
  - `CarInterior_SupportsAllFourLootCombinations_AndBlocksDoubleLoot` (Review Focus #3): prueba `(ambos, solo guantera, solo radio, ninguno)` y verifica que el segundo intento sobre un compartimiento ya saqueado devuelve `false`.
  - `CarBreakIn_RequiresLockpickSelected_AndNeverActivatesDriving`: afirma `CanStartBreakIn == false` sin ganzúa seleccionada, pausa `car.IsBeingLooted = true` al entrar, y nunca activa `ValetDriveController`.
  - `CarKeying_YieldsToLockpickWhenSelected`: afirma que `CarKeyingController` no raya si `equipment.IsLockpickActive == true`.
- [ ] **Step 2: Run tests to verify failure.**
- [ ] **Step 3: Implement `CarInteriorLootState.cs`, `VehicleBreakInController.cs` y el guard de `CarKeyingController.cs`.**
- [ ] **Step 4: Run tests to verify PASS.**
- [ ] **Step 5: Commit**
  - `git commit -m "feat: implementar saqueo interior de autos (guantera y radio) sin conduccion"`

---

### Task 3: Asalto a Peatones (`PedestrianMuggingResolver` y `PedestrianMuggingController`)

**Files:**
- Create: `Assets/_Project/Gameplay/Crime/PedestrianMuggingResolver.cs`
- Create: `Assets/_Project/Gameplay/Crime/PedestrianMuggingController.cs`
- Modify: `Assets/_Project/Gameplay/Combat/MeleeCombatController.cs`
- Test: `Assets/_Project/Tests/EditMode/Hito10/PedestrianMuggingTests.cs`

**Interfaces:**
- Consumes: `PlayerEquipmentState`, `PedestrianAI`, `InventoryBag`, `WalletSystem`, `EventBus`
- Produces:
  - `PedestrianMuggingResolver.Resolve(string neighborhoodId, float reactionRoll01, bool playerHasWeapon) : MuggingResolution`
  - `PedestrianMuggingController.TryMug(PedestrianAI target) : bool`

- [ ] **Step 1: Write failing tests in `Assets/_Project/Tests/EditMode/Hito10/PedestrianMuggingTests.cs`**
  - `Mugging_WithoutEquippedWeapon_IsBlockedAndAllowsMeleeShove` (Review Focus #4): sin arma devuelve `false`; con arma frente a civil no hostil ejecuta asalto y suprime empujón.
  - `Mugging_AllThreeOutcomes_ProduceExpectedState`: verifica `Surrendered` (entrega plata/objeto robado), `FoughtBack` (cambia peatón a `NpcBrainState.Combat`, mayor prob. en Barrio Peligroso) y `Fled` (cambia a `NpcBrainState.Flee` con radio de alerta `22 m`).
  - `Mugging_PublishesCrimeEventWithCurrentMaskFlag`.
- [ ] **Step 2: Run tests to verify failure.**
- [ ] **Step 3: Implement `PedestrianMuggingResolver.cs`, `PedestrianMuggingController.cs` y desambiguación en `MeleeCombatController.cs`.**
- [ ] **Step 4: Run tests to verify PASS.**
- [ ] **Step 5: Commit**
  - `git commit -m "feat: implementar asalto a peatones con arma obligatoria y 3 reacciones"`

---

### Task 4: Sistema de Máscara, Testigos Visuales y Estado "Marcado" Unificado (`PlayerRecognitionState`)

**Files:**
- Modify: `Assets/_Project/Gameplay/Crime/PlayerRecognitionState.cs`
- Modify: `Assets/_Project/Gameplay/Crime/CrimeWitnessSystem.cs`
- Modify: `Assets/_Project/Gameplay/AI/PedestrianAI.cs`
- Modify: `Assets/_Project/Gameplay/AI/PoliceAI.cs`
- Modify: `Assets/_Project/Gameplay/Save/SaveDataDTOs.cs`
- Modify: `Assets/_Project/UI/MinimalHudController.cs`
- Test: `Assets/_Project/Tests/EditMode/Hito10/MaskAndWantedStarsTests.cs`

**Interfaces:**
- Produces:
  - `PlayerRecognitionState.WantedStars : int` (`0..3`)
  - `PlayerRecognitionState.RegisterWitnessedCrime(CrimeCommittedEvent evt, int witnessCount)`
  - `PlayerRecognitionState.OnMaskToggled(bool nowMasked, bool seenByWitness)`
  - `PlayerRecognitionState.DecayOnBlockOrSleep(int starsToRemove)` / `ClearOnLegalRelease()`

- [ ] **Step 1: Write failing tests in `Assets/_Project/Tests/EditMode/Hito10/MaskAndWantedStarsTests.cs`**
  - `WitnessRouter_ZeroWitnesses_UnmaskedBreakIn_LeavesWantedStarsZero` (Review Focus #1): con 0 testigos perceptores, `WantedStars` permanece en `0`.
  - `Recognition_MaskedCrimeAndUnmaskOutOfSight_KeepsWantedStarsZero` (Review Focus #2): delito con `CulpritMasked == true` + `OnMaskToggled(false, seenByWitness: false)` mantiene `WantedStars == 0`.
  - `Recognition_UnmaskInPoliceSight_TriggersWantedStar` (Review Focus #2): `OnMaskToggled(false, seenByWitness: true)` tras delito reciente sube `WantedStars >= 1` y publica `PlayerMarkedStateChangedEvent`.
  - `PoliceAI_RecognizesMarkedPlayerOnSight_EvenWithoutActiveCrime`: con `WantedStars >= 1`, el policía en línea de visión pasa a persecución.
- [ ] **Step 2: Run tests to verify failure.**
- [ ] **Step 3: Actualizar `PlayerRecognitionState`, `CrimeWitnessRouter` (testigos visuales), `PedestrianAI` (`PerceptionSensor`), `PoliceAI`, emisores de crimen de V1 (pasando `IsMasked`), `SaveDataDTOs` (`wantedStars`) y estrellas en `MinimalHudController`.**
- [ ] **Step 4: Run tests to verify PASS.**
- [ ] **Step 5: Commit**
  - `git commit -m "feat: implementar mascara, testigos visuales y estado Marcado tipo estrella"`

---

### Task 5: Kiosco Reducidor en Barrio Peligroso, Assets de Botín/Herramientas y Verificación Final Hito 10

**Files:**
- Create ScriptableObjects: `Item_Lockpick`, `Item_Mask_Balaclava`, `Item_Mask_Bandana`, `Item_Loot_Radio`, `Item_Loot_StereoPremium`, `Item_Loot_Watch`, `Item_Loot_Phone`, `Item_Loot_Wallet`, `Shop_KioscoReducidor`
- Modify: `Assets/_Project/Scenes/Neighborhood_01.unity`
- Modify: `Assets/_Project/Localization/Tables/UI_Strings_es.asset`, `UI_Strings_en.asset`, `Barks_Strings_es.asset`, `Barks_Strings_en.asset`
- Test: `Assets/_Project/Tests/EditMode/Hito10/FenceShopAndContrabandTests.cs` + suite completa EditMode

- [ ] **Step 1: Write failing tests in `Assets/_Project/Tests/EditMode/Hito10/FenceShopAndContrabandTests.cs`**
  - `StolenLoot_IsMarkedIllegal_AndConfiscatedOnArrest` (Review Focus #5): afirma que todos los ítems de botín robado tienen `IsStolenGoods == true && IsIllegal == true` y son removidos por `InventoryBag.RemoveAllIllegalItems()`.
  - `FenceShop_BuysStolenLootAndSellsLockpicksAndMasks`: afirma compra/venta completa en `Shop_KioscoReducidor`.
- [ ] **Step 2: Crear los ScriptableObjects, claves ES/EN y cablear el Kiosco Reducidor + controladores (`VehicleBreakInController`, `PedestrianMuggingController`, `SimpleLockpickMinigame`, UI de estrellas) en `Neighborhood_01.unity` vía `unityMCP:execute_code`. Guardar escena y assets.**
- [ ] **Step 3: Correr suite completa EditMode** vía `unityMCP:run_tests` y verificar 100% PASS + 0 errores de consola.
- [ ] **Step 4: Commit**
  - `git commit -m "feat: completar Hito 10 con robos de autos y peatones, mascara y Kiosco Reducidor"`
