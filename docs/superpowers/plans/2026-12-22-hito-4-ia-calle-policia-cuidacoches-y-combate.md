# Hito 4 — IA Callejera, Violencia Sandbox, Policía, Cuidacoches y Combate Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Implementar la capa completa de IA callejera, delitos con testigos reales, policía justa con `FriskCheck` y arresto V1 (`IJailFlowHandler`), `CuidacochesAI` unificado (rivales, conquista de cuadras, robo de carpa y amigos), combate cuerpo a cuerpo con armas improvisadas y violencia sandbox sobre todos los NPCs del **Doc 03**.

**Architecture:** La simulación central de cada subsistema (`PerceptionMath`, `CrimeWitnessRouter`, `PlayerRecognitionState`, `PoliceBrainState`, `QuickFineJailHandler`, `CuidacochesBrainState`, `MeleeCombatLogic`, `PlayerKoResolver`, `DamageableState`) vive en clases C# puras testeadas en EditMode dentro de `Cuidacoches.Gameplay`, mientras que los `MonoBehaviour` delgados (`NpcBrain`, `PerceptionSensor`, `CrimeWitnessSystem`, `PoliceAI`, `CuidacochesAI`, `Damageable`, `MeleeCombatController`, `PlayerKoHandler`) conectan física/escena/input con `EventBus` y los ScriptableObjects localizados (`NpcArchetypeSO`, `WeaponSO`, `CrimeDefinitionSO`). La UI (`MinimalHudController` + `WorldBarkBubble`) solo escucha eventos y nunca acopla lógica de gameplay.

**Tech Stack:** Unity 6 (`6000.7.1f1`), C#, URP `17.7.0`, New Input System `6.7.0`, uGUI `2.7.0`, `com.unity.localization`, `com.unity.modules.ai`, NUnit EditMode, `unityMCP`.

**Spec:** `docs/specs/03-ia-calle-policia-y-combate.md`, `docs/specs/00-vision-y-arquitectura.md`, `docs/specs/06-arquitectura-unity-y-roadmap-fase2.md` (§1–4, §6–7).

## Global Constraints

- Todo texto visible (barks de policía/rivales/amigos/peatones, prompts `[E] Compartir`, alertas de `FriskCheck`, arresto, KO, conquista de cuadra, armas nuevas) usa tablas localizadas (`UI_Strings`, `Barks_Strings`, `Items_Strings`) en **Español (`es`)** e **Inglés (`en`)**.
- **Automatización 100% por `unityMCP`:** compilación, consola, creación de SOs, escena `Neighborhood_01.unity`, prefabs, `PlayerSettings.runInBackground = true`, guardado de escena/assets antes de correr tests EditMode.
- **Idioma de commits:** todos los mensajes de `git commit` obligatoriamente en **español**.
- **Hooks de Fase 2 preservados sin implementar en V1:** `GearSlot.FaceMask`, `CrimeCommittedEvent.CulpritMasked` (por defecto `false` en V1), `IVehicleLockpickMinigame`, `TransactionSource.Gambling`, `StreetZone.AssignedWorkerIds`. Además se agrega el contrato pasivo `PlayerRecognitionState` y la interfaz `IJailFlowHandler` (inyectada con `QuickFineJailHandler` en V1).
- **Sin "visión de rayos X":** ningún NPC reacciona a delitos fuera de su cono visual (bloqueado por colliders sólidos) ni fuera de su radio auditivo.
- **Policía justa y no abusiva:** cooldown global de acoso (`>= 480 s` / 8 min reales), nunca acosa recién salido de comisaría ni con salud crítica (`< 25`), y `FriskCheck` siempre otorga una ventana de `3 s` para quedarse quieto o correr.
- **Violencia sandbox con guardrails:** todos los NPCs implementan `Damageable`. Los comerciantes no mueren permanentemente (se defienden o huyen y cierran su tienda temporalmente). El KO contra la policía siempre dispara `QuickFineJailHandler` (nunca robo callejero de rival). El `TentStash` nunca se pierde por KO ni por arresto.
- **Re-uso del Hito 3:** `InventoryBag.GetIllegalItems()` / remoción de ilegales y `WalletSystem.TrySpend(..., TransactionSource.PoliceFine)` se reutilizan en arresto/KO; `SaveDataDTOs` se amplía de forma retrocompatible (`saveVersion = 1` con listas opcionales vacías por defecto) para persistir `RelationshipScore` y dueños de `StreetZone`.

## Review Focus

- **Sin rayos X ni falso positivo detrás de una pared:** un delito cometido dentro del rango radial pero detrás de un collider sólido y fuera del radio auditivo no debe alertar al policía ni a un peatón (pinneado en **Task 2**).
- **Multa y robo nunca dejan dinero negativo ni tocan el `TentStash`:** tanto `QuickFineJailHandler` como `PlayerKoResolver` con efectivo `$0` dejan balance `$0` y `TentStash` intacto (pinneado en **Task 4** y **Task 6**).
- **KO contra policía no dispara robo callejero:** cuando la salud llega a `0` por daño de origen policial, se ejecuta exclusivamente `IJailFlowHandler.HandleArrest(...)` y nunca el robo del 40–60% de `PlayerKoResolver` (pinneado en **Task 6**).
- **Comerciante atacado no bloquea el juego para siempre:** atacar al almacenero cierra su tienda temporalmente y emite `CivilianAssault`, pero al avanzar el bloque horario o el día (`NextDay` / `NextBlock`) la tienda vuelve a abrir (pinneado en **Task 3**).
- **Desescalada y traición en `CuidacochesAI`:** un Amigo (`>= 70`) ayuda en peleas, pero si el jugador lo golpea, su `RelationshipScore` cae por debajo de `0` y pasa a estado `Rival` dejando de ayudar (pinneado en **Task 5**).

---

## File Structure

| Archivo | Responsabilidad única |
|---|---|
| `Assets/_Project/Core/Types/CoreEnums.cs` | Agregar `NpcRole`, `NpcBrainState`, `CuidacochesRelationTier`, `CrimeSeverity`, `ArrestReason` |
| `Assets/_Project/Core/Events/GameEvents.cs` | Agregar `PlayerArrestedEvent`, `PlayerKnockedOutEvent`, `StreetZoneOwnerChangedEvent`, `PoliceAlertChangedEvent`, `TentThreatenedEvent`, `NpcDamagedEvent`, `SocialShareEvent` |
| `Assets/_Project/Core/Interfaces/IJailFlowHandler.cs` | Contrato `IJailFlowHandler` + `ArrestContext` (hook de Fase 2 para cárcel jugable) |
| `Assets/_Project/Data/AI/NpcArchetypeSO.cs` | Datos de arquetipo NPC (`id`, `role`, `initialRelationshipScore`, `maxHealth`, `moveSpeed`, `visionRange`, `visionAngle`, `meleeDamage`, `barkTableKeys[]`, `prefab`) |
| `Assets/_Project/Data/Combat/WeaponSO.cs` | `WeaponSO : ItemSO` (`damageLight`, `damageHeavy`, `staminaCost`, `rangeMeters`, `maxDurability`, `knockbackForce`, `isIllegal`, `stunsTargets`, `stunDurationSeconds`) |
| `Assets/_Project/Data/Crime/CrimeDefinitionSO.cs` | Reglas de delito (`crimeType`, `severity`, `fineAmount`, `confiscatesContraband`, `spawnsPoliceReinforcements`, `witnessAlertChance`, `policePursuitDuration`) |
| `Assets/_Project/Gameplay/AI/PerceptionMath.cs` | Lógica pura de cono de visión, modificadores por noche/clima y radio auditivo |
| `Assets/_Project/Gameplay/AI/PerceptionSensor.cs` | `MonoBehaviour` que evalúa visión con `Physics.Linecast` y audición sobre testigos/NPCs |
| `Assets/_Project/Gameplay/Crime/PlayerRecognitionState.cs` | Hook pasivo de Fase 2 (`bool IsRecognized`, `RegisterCrime(CrimeCommittedEvent)`, `Clear()`) sin máscara activa en V1 |
| `Assets/_Project/Gameplay/Crime/CrimeWitnessSystem.cs` | Escucha `CrimeCommittedEvent` y notifica solo a NPCs con línea de visión o dentro de radio auditivo |
| `Assets/_Project/Gameplay/Combat/DamageableState.cs` | Lógica pura de salud, bloqueo (70% reducción), aturdimiento y KO de NPC |
| `Assets/_Project/Gameplay/Combat/Damageable.cs` | `MonoBehaviour` atacable (todos los NPCs + jugador), feedback visual/knockback y cierre temporal si es `Shopkeeper` |
| `Assets/_Project/Gameplay/Combat/MeleeCombatLogic.cs` | Cálculo puro de golpe rápido, golpe cargado, bloqueo (`70%`), empujón, durabilidad de arma y gas pimienta |
| `Assets/_Project/Gameplay/Combat/MeleeCombatController.cs` | Input (`LMB tap/hold`, `RMB hold`, `F` empujón), raycast/cono melee y uso de `WeaponSO` |
| `Assets/_Project/Gameplay/Combat/PlayerKoResolver.cs` | Lógica pura de KO (rival roba 40–60% cash + drogas, despierta con 25% HP y +1 h; policía deriva a `IJailFlowHandler`) |
| `Assets/_Project/Gameplay/Combat/PlayerKoHandler.cs` | `MonoBehaviour` que aplica efectos de KO/arresto sobre `SurvivalRuntime`, `WalletSystem`, `InventoryBag` y posición |
| `Assets/_Project/Gameplay/Crime/QuickFineJailHandler.cs` | Implementación V1 de `IJailFlowHandler` (confisca ilegales, multa proporcional, avanza bloque horario, nunca deja `< $0`) |
| `Assets/_Project/Gameplay/AI/NpcBrain.cs` | FSM liviana compartida (`Idle`, `Patrol`, `WorkStreet`, `ReactToPlayer`, `InvestigateCrime`, `Chase`, `Combat`, `Flee`, `Hangout`, `KnockedOut`) |
| `Assets/_Project/Gameplay/AI/PoliceBrainState.cs` | Lógica pura de acoso con cooldown global, `FriskCheck` (3 s), búsqueda/enfriamiento y escalada por `PoliceAssault` |
| `Assets/_Project/Gameplay/AI/PoliceAI.cs` | `MonoBehaviour` de policía (patrullaje, barks, `FriskCheck`, persecución, refuerzos desde Comisaría y arresto vía `IJailFlowHandler`) |
| `Assets/_Project/Gameplay/AI/CuidacochesBrainState.cs` | Lógica pura de `RelationshipScore` (`-100..+100`), desescalada, traición, conquista de cuadra, `TentRaid` y ayuda aliada (`>= 70`) |
| `Assets/_Project/Gameplay/AI/CuidacochesAI.cs` | `MonoBehaviour` unificado para rivales y amigos (`IInteractable` para `[E] Compartir`, combate, `TentRaid` y conquista) |
| `Assets/_Project/Gameplay/Save/SaveDataDTOs.cs` | Ampliación retrocompatible: `List<SavedNpcRelationship>` y `List<SavedZoneOwner>` |
| `Assets/_Project/Gameplay/Core/GameBootstrap.cs` | Cablear `IJailFlowHandler`, `CrimeWitnessSystem`, `PlayerKoHandler`, guardado/carga de relaciones y dueños de cuadra |
| `Assets/_Project/UI/MinimalHudController.cs` | Toasts de arresto/KO/conquista/tent-raid + micro-indicador discreto de búsqueda policial (`Wanted`) |

---

### Task 1: Contratos Hito 4, ScriptableObjects (`NpcArchetypeSO`, `WeaponSO`, `CrimeDefinitionSO`) y Assets Iniciales

**Files:**
- Modify: `Assets/_Project/Core/Types/CoreEnums.cs`
- Modify: `Assets/_Project/Core/Events/GameEvents.cs`
- Create: `Assets/_Project/Core/Interfaces/IJailFlowHandler.cs`
- Create: `Assets/_Project/Data/AI/NpcArchetypeSO.cs`
- Create: `Assets/_Project/Data/Combat/WeaponSO.cs`
- Create: `Assets/_Project/Data/Crime/CrimeDefinitionSO.cs`
- Test: `Assets/_Project/Tests/EditMode/Hito4/Hito4ContractsTests.cs`

**Interfaces:**
- Produces:
  - `NpcRole` (`Pedestrian`, `Police`, `Cuidacoches`, `Shopkeeper`)
  - `NpcBrainState` (`Idle`, `Patrol`, `WorkStreet`, `ReactToPlayer`, `InvestigateCrime`, `Chase`, `Combat`, `Flee`, `Hangout`, `KnockedOut`)
  - `CuidacochesRelationTier` (`Rival`, `Neutral`, `Friend`)
  - `CrimeSeverity` (`Low`, `Medium`, `High`, `Critical`)
  - `ArrestReason` (`WitnessedCrime`, `FriskContraband`, `FledFrisk`, `PoliceCombatKo`)
  - `ArrestContext` (`string OfficerId`, `ArrestReason Reason`, `CrimeType CrimeType`, `int BaseFine`, `bool ConfiscateContraband`, `bool WasPoliceAssault`)
  - `IJailFlowHandler` (`ArrestResult HandleArrest(ArrestContext context)`)
  - `ArrestResult` (`int FinePaid`, `int ConfiscatedCount`, `int HoursLost`)
  - `PlayerArrestedEvent`, `PlayerKnockedOutEvent`, `StreetZoneOwnerChangedEvent`, `PoliceAlertChangedEvent`, `TentThreatenedEvent`, `NpcDamagedEvent`, `SocialShareEvent`

- [ ] **Step 1: Escribir `Hito4ContractsTests.cs` (RED)**
  - Verificar que existan los hooks Fase 2 intactos (`GearSlot.FaceMask`, `CrimeCommittedEvent.CulpritMasked`, `IVehicleLockpickMinigame`, `TransactionSource.Gambling`, `StreetZone.AssignedWorkerIds`).
  - Verificar enums nuevos, struct `ArrestContext`, interfaz `IJailFlowHandler` y los 7 eventos nuevos en `GameEvents`.
  - Verificar existencia y valores válidos de los assets generados: `Npc_Pedestrian`, `Npc_Police`, `Npc_Rival`, `Npc_Friend`, `Npc_Shopkeeper`, `Weapon_Fists`, `Weapon_Bottle`, `Weapon_Stick`, `Weapon_BikeChain` (`IsIllegal = true`), `Weapon_PepperSpray` (`StunsTargets = true`), y definiciones `Crime_Vandalism`, `Crime_PublicIndecency`, `Crime_IllegalPossession`, `Crime_Assault`, `Crime_CivilianAssault`, `Crime_VehicularAssault`, `Crime_PoliceAssault`, `Crime_CarTheft`.
- [ ] **Step 2: Refrescar Unity vía `unityMCP` y correr tests para confirmar FAIL**
- [ ] **Step 3: Implementar enums, eventos, `IJailFlowHandler`, SOs y generar los `.asset` + claves ES/EN (`UI_Strings`, `Barks_Strings`, `Items_Strings`) vía `unityMCP:execute_code`**
  - Mantener `Weapon_Fists.IsIllegal = false`, `Weapon_BikeChain.IsIllegal = true`, `Weapon_PepperSpray.StunDurationSeconds = 5f` y `MaxDurability = 4`.
- [ ] **Step 4: Guardar assets, refrescar Unity y correr `Hito4ContractsTests` → PASS**
- [ ] **Step 5: Commit en español**
  - `git commit -m "feat: agregar contratos, eventos y ScriptableObjects del Hito 4"`

---

### Task 2: `PerceptionSensor`, `PlayerRecognitionState` y `CrimeWitnessSystem`

**Files:**
- Create: `Assets/_Project/Gameplay/AI/PerceptionMath.cs`
- Create: `Assets/_Project/Gameplay/AI/PerceptionSensor.cs`
- Create: `Assets/_Project/Gameplay/Crime/PlayerRecognitionState.cs`
- Create: `Assets/_Project/Gameplay/Crime/CrimeWitnessSystem.cs`
- Test: `Assets/_Project/Tests/EditMode/AI/PerceptionAndWitnessTests.cs`

**Interfaces:**
- Produces:
  - `PerceptionMath.IsInVisionCone(Vector3 origin, Vector3 forward, Vector3 target, float baseRange, float angleDeg, float visibilityMultiplier)` → `bool`
  - `PerceptionMath.IsWithinHearingRadius(Vector3 origin, Vector3 target, float hearingRadius)` → `bool`
  - `PlayerRecognitionState.RegisterCrime(CrimeCommittedEvent evt)` (si `!evt.CulpritMasked`, marca reconocimiento activo; hook pasivo para Fase 2)
  - `CrimeWitnessSystem.RegisterWitness(IPerceptionWitness witness)` / `UnregisterWitness(...)` / `EvaluateCrime(CrimeCommittedEvent evt)` → `int notifiedCount`

- [ ] **Step 1: Escribir `PerceptionAndWitnessTests.cs` (RED)**
  - `VisionCone_DetectsTargetInsideAngleAndRange()`
  - `VisionCone_RejectsTargetBehindObserverOrOutsideRange()`
  - `VisionCone_ReducedByNightAndWeatherMultiplier()`
  - `WitnessSystem_DoesNotAlertNpcBlockedByWallAndOutsideHearing()` *(Review Focus #1)*
  - `WitnessSystem_AlertsNpcWithinHearingRadiusEvenIfFacingAway()`
  - `WitnessSystem_PreservesCulpritMaskedFlagInRecognitionHook()`
- [ ] **Step 2: Correr tests y confirmar FAIL**
- [ ] **Step 3: Implementar `PerceptionMath`, `PerceptionSensor`, `PlayerRecognitionState` y `CrimeWitnessSystem`**
  - `CrimeWitnessSystem` se suscribe a `CrimeCommittedEvent` en `EventBus` y notifica únicamente a testigos que pasen visión (con `Physics.Linecast` en runtime) o audición.
- [ ] **Step 4: Correr tests → PASS**
- [ ] **Step 5: Commit en español**
  - `git commit -m "feat: implementar percepción sin rayos X y sistema de testigos de delitos"`

---

### Task 3: `Damageable`, Violencia Sandbox, `MeleeCombatController` y Armas Improvisadas

**Files:**
- Create: `Assets/_Project/Gameplay/Combat/DamageableState.cs`
- Create: `Assets/_Project/Gameplay/Combat/Damageable.cs`
- Create: `Assets/_Project/Gameplay/Combat/MeleeCombatLogic.cs`
- Create: `Assets/_Project/Gameplay/Combat/MeleeCombatController.cs`
- Modify: `Assets/_Project/Gameplay/Economy/ShopInteractable.cs` (permitir cierre temporal si atacan al almacenero y reapertura al cambiar bloque/día)
- Test: `Assets/_Project/Tests/EditMode/Combat/MeleeCombatAndDamageableTests.cs`

**Interfaces:**
- Produces:
  - `DamageableState(float maxHealth)` con `ApplyDamage(float amount, bool isBlocking, out float applied)`, `ApplyStun(float seconds)`, `Tick(float dt)`, `ResetHealth(float ratio = 1f)`, `IsKnockedOut`, `IsStunned`, `Health`
  - `MeleeCombatLogic.ComputeHit(WeaponSO weapon, bool isHeavy, bool targetBlocking, int currentDurability)` → `MeleeHitResult` (`Damage`, `Knockback`, `NextDurability`, `WeaponBroken`, `StunSeconds`)
  - `ShopInteractable.CloseTemporarily()` / `ReopenShop()` / `IsTemporarilyClosed`

- [ ] **Step 1: Escribir `MeleeCombatAndDamageableTests.cs` (RED)**
  - `Blocking_ReducesIncomingDamageBy70Percent()`
  - `HeavyAttack_DealsMoreDamageAndBreaksGuardHigher()`
  - `Bottle_BreaksAfterConfiguredDurability()`
  - `PepperSpray_Applies5SecondStunWithZeroDamage()`
  - `ShopkeeperAttack_ClosesShopTemporarilyAndReopensNextBlock()` *(Review Focus #4)*
- [ ] **Step 2: Correr tests y confirmar FAIL**
- [ ] **Step 3: Implementar `DamageableState`, `Damageable`, `MeleeCombatLogic`, `MeleeCombatController` y el hook de cierre temporal en `ShopInteractable`**
  - `MeleeCombatController` respeta `LMB tap` (golpe rápido), `LMB hold` (golpe cargado), `RMB hold` (bloqueo 70%), `F` (empujón/patada) y no se activa si el jugador está manejando Valet, limpiando vidrios o pausado.
  - Atacar a un `Pedestrian` emite `CrimeCommittedEvent(CrimeType.CivilianAssault, ...)`, a un `Shopkeeper` emite `CivilianAssault` + cierre temporal, y a un `Police` emite `PoliceAssault`.
- [ ] **Step 4: Correr tests → PASS**
- [ ] **Step 5: Commit en español**
  - `git commit -m "feat: implementar combate melee, armas improvisadas y Damageable sandbox"`

---

### Task 4: `PoliceAI`, Acoso Regulado, `FriskCheck` y `QuickFineJailHandler`

**Files:**
- Create: `Assets/_Project/Gameplay/AI/PoliceBrainState.cs`
- Create: `Assets/_Project/Gameplay/AI/PoliceAI.cs`
- Create: `Assets/_Project/Gameplay/Crime/QuickFineJailHandler.cs`
- Test: `Assets/_Project/Tests/EditMode/AI/PoliceAndJailTests.cs`

**Interfaces:**
- Consumes: `IJailFlowHandler`, `ArrestContext`, `WalletSystem`, `InventoryBag`, `CrimeDefinitionSO`
- Produces:
  - `PoliceBrainState` con `TryTriggerHarass(float nowSeconds, float playerHealth, bool justReleasedFromJail, bool triggerFrisk)` (`HarassCooldownSeconds = 480f` mínimo), `TickFrisk(float dt, bool playerStayedStill, bool hasContraband)` → `FriskOutcome`, `RegisterCrime(CrimeType type, float pursuitDuration)`, `TickSearch(float dt, bool hasLineOfSight)` (`20–30 s` para perder alerta)
  - `QuickFineJailHandler : IJailFlowHandler` (confisca ítems con `IsIllegal == true`, multa proporcional nunca `< $0`, avanza bloque horario, nunca toca `TentStash`, emite `PlayerArrestedEvent`)

- [ ] **Step 1: Escribir `PoliceAndJailTests.cs` (RED)**
  - `Harass_RespectsGlobalCooldownAndSkipsLowHealthOrRecentRelease()`
  - `FriskCheck_CleanPlayerGetsReleasedAfter3Seconds()`
  - `FriskCheck_WithIllegalItemTriggersArrest()`
  - `FriskCheck_FleeingTriggersChase()`
  - `SearchState_ClearsAlertAfterLosingLineOfSightFor25Seconds()`
  - `PoliceAssault_RequestsReinforcements()`
  - `QuickFineJailHandler_WithZeroCashNeverGoesNegativeAndKeepsTentStash()` *(Review Focus #2)*
- [ ] **Step 2: Correr tests y confirmar FAIL**
- [ ] **Step 3: Implementar `PoliceBrainState`, `QuickFineJailHandler` y `PoliceAI`**
- [ ] **Step 4: Correr tests → PASS**
- [ ] **Step 5: Commit en español**
  - `git commit -m "feat: implementar PoliceAI con FriskCheck, refuerzos y arresto V1"`

---

### Task 5: `CuidacochesAI` Unificado (Rivales, Conquista de Cuadras, `TentRaid` y Amigos)

**Files:**
- Create: `Assets/_Project/Gameplay/AI/CuidacochesBrainState.cs`
- Create: `Assets/_Project/Gameplay/AI/CuidacochesAI.cs`
- Test: `Assets/_Project/Tests/EditMode/AI/CuidacochesAITests.cs`

**Interfaces:**
- Consumes: `StreetZone`, `TentStash`, `NpcArchetypeSO`
- Produces:
  - `CuidacochesBrainState(string npcId, int initialScore)` con `RelationTier` (`< 0` Rival, `0..24` Neutral, `>= 25` Friend), `ChangeRelationship(int delta)`, `ShouldAssistPlayerInFight()` (`>= 70`), `OnPlayerAttacked()` (caída fuerte de relación → `Rival`), `TryShareVice()` (sube relación), `ResolveZoneDefeat(StreetZone zone, string newOwnerId)`
  - `CuidacochesAI` (`IInteractable` para `[E] Compartir` cuando `Neutral`/`Friend`; combate y `TentRaid` cuando `Rival`)

- [ ] **Step 1: Escribir `CuidacochesAITests.cs` (RED)**
  - `RelationshipScore_MapsToRivalNeutralAndFriendTiers()`
  - `SharingVice_RaisesScoreAndDeescalatesRivalOutsideCombat()`
  - `AttackingHighFriend_DropsScoreToRivalAndStopsAssisting()` *(Review Focus #5)*
  - `DefeatingZoneDefenders_TransfersStreetZoneOwnershipToPlayer()`
  - `TentRaid_StealsFromTentStashOnlyWhenUnprotectedAndEmitsEvent()`
- [ ] **Step 2: Correr tests y confirmar FAIL**
- [ ] **Step 3: Implementar `CuidacochesBrainState` y `CuidacochesAI`**
- [ ] **Step 4: Correr tests → PASS**
- [ ] **Step 5: Commit en español**
  - `git commit -m "feat: implementar CuidacochesAI unificado, conquista de cuadras y robo de carpa"`

---

### Task 6: `PlayerKoResolver`, `PlayerKoHandler` y Persistencia de Relaciones / Cuadras

**Files:**
- Create: `Assets/_Project/Gameplay/Combat/PlayerKoResolver.cs`
- Create: `Assets/_Project/Gameplay/Combat/PlayerKoHandler.cs`
- Modify: `Assets/_Project/Gameplay/Save/SaveDataDTOs.cs`
- Modify: `Assets/_Project/Gameplay/Core/GameBootstrap.cs`
- Test: `Assets/_Project/Tests/EditMode/Combat/PlayerKoAndSaveTests.cs`

**Interfaces:**
- Consumes: `IJailFlowHandler`, `WalletSystem`, `InventoryBag`, `TentStash`, `SurvivalRuntime`, `SaveDataDTOs`
- Produces:
  - `PlayerKoResolver.ResolveKo(bool causedByPolice, int currentCash, float stealPercent01, IJailFlowHandler jailHandler, ArrestContext policeContext)` → `KoOutcome`
  - `SavedNpcRelationship` (`npcId`, `relationshipScore`) y `SavedZoneOwner` (`zoneId`, `ownerId`) en `GameSaveData` (retrocompatible con JSON de Hito 3)

- [ ] **Step 1: Escribir `PlayerKoAndSaveTests.cs` (RED)**
  - `RivalKo_StealsBetween40And60PercentCashAndKeepsTentStash()`
  - `RivalKo_WithZeroCashLeavesZeroAndWakesAt25PercentHealth()`
  - `PoliceKo_CallsJailHandlerAndNeverAppliesRivalSteal()` *(Review Focus #3)*
  - `SaveRoundTrip_PreservesNpcRelationshipsAndZoneOwners()`
  - `LegacyHito3Json_LoadsCleanlyWithEmptyNewLists()`
- [ ] **Step 2: Correr tests y confirmar FAIL**
- [ ] **Step 3: Implementar `PlayerKoResolver`, `PlayerKoHandler` y actualizar `SaveDataDTOs` / `GameBootstrap`**
- [ ] **Step 4: Correr tests → PASS**
- [ ] **Step 5: Commit en español**
  - `git commit -m "feat: implementar resolución de KO, arresto policial y persistencia de relaciones"`

---

### Task 7: Integración en `Neighborhood_01.unity`, HUD de Búsqueda/Combate y Verificación Final

**Files:**
- Modify: `Assets/_Project/UI/MinimalHudController.cs` (toasts de arresto/KO/conquista/tent-raid + micro-indicador discreto de búsqueda policial)
- Modify: `Assets/_Project/Scenes/Neighborhood_01.unity` (agregar `CrimeWitnessSystem`, `PlayerKoHandler`, `MeleeCombatController` en Player, 1 policía patrullando, 1 peatón, 1 cuidacoches amigo en la plaza/almacén, 1 cuidacoches rival patrullando borde de cuadra y `Damageable` en el almacenero)
- Modify: `Assets/_Project/Localization/Tables/*` (claves ES/EN para barks y toasts de Hito 4)
- Test: Suite completa EditMode en Unity + smoke test PlayMode breve por `unityMCP`

- [ ] **Step 1: Actualizar `MinimalHudController` con eventos `PlayerArrestedEvent`, `PlayerKnockedOutEvent`, `PoliceAlertChangedEvent`, `StreetZoneOwnerChangedEvent`, `TentThreatenedEvent`**
- [ ] **Step 2: Cablear `Neighborhood_01.unity` vía `unityMCP:execute_code` y guardar escena y assets (`runInBackground = true`)**
- [ ] **Step 3: Correr toda la suite EditMode por `unityMCP` y verificar 0 errores en consola y 100% PASS**
- [ ] **Step 4: Smoke test PlayMode corto vía `unityMCP` (verificar que la escena carga sin excepciones, NPCs inicializan y eventos fluyen)**
- [ ] **Step 5: Commit en español**
  - `git commit -m "feat: integrar IA callejera, policía, cuidacoches y combate en Neighborhood_01"`

---

## Self-Review Check

1. **Cobertura del Doc 03:**
   - §1 Arquitectura compartida (`NpcBrain`, `PerceptionSensor`, `CrimeWitnessSystem` con `CulpritMasked`) → Tasks 1, 2, 4, 5.
   - §2 Peatones y conductores testigos / atacables → Tasks 2, 3, 7.
   - §3 `PoliceAI` (patrulla, acoso regulado, `FriskCheck`, persecución, búsqueda, refuerzos, arresto V1 vía `IJailFlowHandler`) → Task 4.
   - §4 `CuidacochesAI` unificado (rivales, conquista de cuadras, invasiones, `TentRaid`, amigos, compartir vicios, ayuda `>= 70`) → Task 5.
   - §5 Combate melee, violencia sandbox total, armas improvisadas (incl. gas pimienta), guardrails de comerciante/peatón/policía y KO/robo → Tasks 3, 6.
   - §6 Contratos `NpcArchetypeSO`, `WeaponSO`, `CrimeDefinitionSO` → Task 1.
2. **Hooks de Fase 2 respetados sin implementar en V1:** `GearSlot.FaceMask`, `CrimeCommittedEvent.CulpritMasked`, `IVehicleLockpickMinigame`, `TransactionSource.Gambling`, `StreetZone.AssignedWorkerIds`.
3. **Consistencia de tipos:** `ArrestContext`, `IJailFlowHandler`, `PoliceBrainState`, `CuidacochesBrainState`, `DamageableState`, `SavedNpcRelationship` y `SavedZoneOwner` coinciden entre tareas.
