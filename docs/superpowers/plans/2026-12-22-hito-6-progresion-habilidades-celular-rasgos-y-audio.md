# Hito 6 — Progresión, Árbol de Habilidades, Celular Descartable, Rasgos, Arte Expresivo y Audio Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Completar el ciclo final de V1 del **Doc 05**: progresión por niveles y XP (`100 * level^1.45`), árbol de habilidades de **3 ramas (19 nodos)** con desbloqueo real de **Seña Automática (`Auto-Park`)** en Nivel 3, **Metas/Hitos del Barrio** + **Rasgos de Nueva Partida**, **Celular Descartable (`Tab`)** con 4 apps (Mensajes, Mapa, Habilidades, Barrio/Stats), **Audio táctil + radios diegéticas** y pase visual low-poly expresivo ("modelos medios boludos") en `Neighborhood_01.unity`.

**Architecture:** Toda lógica numérica y de reglas (`ProgressionState`, `SkillTreeState`, `SkillModifiers`, `MilestoneTracker`, `StartingTraitApplier`, `BurnerPhoneState`, `AudioCueRouter`) vive en clases C# puras testeadas en EditMode dentro de `Cuidacoches.Gameplay`, conectadas por `EventBus` y ScriptableObjects localizados (`ProgressionConfigSO`, `SkillNodeSO`, `MilestoneSO`, `StartingTraitSO`). `BurnerPhoneUI` y `MinimalHudController` viven en `Cuidacoches.UI` leyendo solo eventos/interfaces; el pase de arte opera únicamente sobre sub-objetos visuales (`Visuals`) sin modificar lógica.

**Tech Stack:** Unity 6 (`6000.7.1f1`), C#, URP `17.7.0`, New Input System `6.7.0`, uGUI `2.7.0`, `com.unity.localization`, NUnit EditMode, `unityMCP` (HTTP local).

**Spec:** `docs/specs/05-progresion-habilidades-y-ui.md`, `docs/specs/06-arquitectura-unity-y-roadmap-fase2.md` (§1–4, §6–7).

## Global Constraints

- Todo texto visible (nodos de habilidades, descripciones, apps del celular, mensajes de amigos/eventos, hitos, rasgos de nueva partida, toast de subida de nivel) usa `UI_Strings` y `Skills_Strings` en **Español (`es`)** e **Inglés (`en`)**.
- **Automatización 100% por `unityMCP` (HTTP local):** compilación, consola, creación de `.asset`, cableado de `Neighborhood_01.unity`, `PlayerSettings.runInBackground = true` y guardado de escena/assets antes de correr tests.
- **Idioma de commits:** todos los mensajes de `git commit` obligatoriamente en **español**.
- **Hooks de Fase 2 preservados sin implementar en V1:** `GearSlot.FaceMask`, `CrimeCommittedEvent.CulpritMasked`, `IVehicleLockpickMinigame`, `TransactionSource.Gambling`, `StreetZone.AssignedWorkerIds`.
- **Curva de nivel exacta:** `xpNeeded(level) = Mathf.RoundToInt(100f * Mathf.Pow(level, 1.45f))`, `+1` punto de habilidad por nivel, `MaxLevel = 20` configurable en `ProgressionConfigSO`.
- **Desbloqueo clave del Hito 2 conectado:** comprar `skill_auto_park` (**Seña Automática**, Rama A, Nivel mínimo `3`) llama a `ParkingDispatchController.SetAutoParkUnlocked(true)` y persiste en Save JSON.
- **Retrocompatibilidad de Save JSON (`saveVersion = 1`):** los campos nuevos (`level`, `xp`, `skillPoints`, `unlockedSkillIds`, `completedMilestoneIds`, `startingTrait`) usan defaults seguros para cargar partidas previas de Hitos 3–5 sin errores.

## Review Focus

- **Nivel máximo y multi-level-up con XP grande:** otorgar una ráfaga grande de XP (ej. `+600 XP` de golpe) debe subir varios niveles en orden, otorgar todos los puntos correspondientes y frenar limpiamente en `MaxLevel` sin loop infinito (pinneado en **Task 2**).
- **Árbol de habilidades sin exploits:** intentar desbloquear un nodo sin prerrequisito, sin nivel mínimo (`skill_auto_park` en nivel 2), sin puntos suficientes o ya comprado debe devolver `false` sin descontar puntos ni mutar `AutoParkUnlocked` (pinneado en **Task 3**).
- **Rasgo `"Sin Carpa — Modo Difícil"` sin softlock:** aplicar `StartingTraitId.NoTentHardMode` deja `TentState.None`, pero el cartón de la plaza (`CardboardSleepSpot`) sigue permitiendo dormir y guardar partida (pinneado en **Task 4**).
- **Celular bloqueado durante Valet/Limpieza y cierre limpio con `Esc`:** apretar `Tab` mientras manejás Valet o limpiás vidrios no debe abrir el celular ni dejar el cursor trabado; cerrarlo restaura el estado previo (pinneado en **Task 5**).
- **Persistencia retrocompatible de progresión:** cargar un JSON legacy de Hito 5 sin campos de Hito 6 debe inicializar `level = 1`, `xp = 0`, `skillPoints = 0`, `unlockedSkillIds` vacía y `startingTrait = None` sin excepciones (pinneado en **Task 4**).

---

## File Structure

| Archivo | Responsabilidad única |
|---|---|
| `Assets/_Project/Core/Types/CoreEnums.cs` | Agregar `SkillBranch`, `StartingTraitId`, `PhoneAppTab`, `SfxCueId` |
| `Assets/_Project/Core/Events/GameEvents.cs` | Agregar `XpGainedEvent`, `LevelUpEvent`, `SkillUnlockedEvent`, `MilestoneCompletedEvent`, `PhoneToggledEvent`, `PhoneMessageReceivedEvent`, `PlaySfxEvent` |
| `Assets/_Project/Data/Progression/ProgressionConfigSO.cs` | `maxLevel = 20`, `baseXp = 100f`, `exponent = 1.45f`, tabla de XP por actividad |
| `Assets/_Project/Data/Progression/SkillNodeSO.cs` | `skillId`, `branch`, `requiredLevel`, `prerequisiteSkillId`, `costPoints`, `displayNameKey`, `descriptionKey`, bonos numéricos |
| `Assets/_Project/Data/Progression/MilestoneSO.cs` | `milestoneId`, `titleKey`, `targetValue`, `unlocksTrait` |
| `Assets/_Project/Data/Progression/StartingTraitSO.cs` | `traitId`, `displayNameKey`, `descriptionKey`, modificadores iniciales de run |
| `Assets/_Project/Gameplay/Progression/ProgressionState.cs` | Lógica pura de XP, curva `100 * level^1.45`, multi-level-up y puntos de habilidad |
| `Assets/_Project/Gameplay/Progression/SkillTreeState.cs` | Lógica pura de árbol de 3 ramas, validación de requisitos y cálculo de `SkillModifiers` |
| `Assets/_Project/Gameplay/Progression/MilestoneTracker.cs` | Lógica pura de seguimiento de hitos del barrio y desbloqueo de rasgos |
| `Assets/_Project/Gameplay/Progression/StartingTraitApplier.cs` | Aplica `FunctionalAlcoholic`, `ExBoxer` o `NoTentHardMode` al iniciar una nueva partida |
| `Assets/_Project/Gameplay/Progression/ProgressionRuntime.cs` | `MonoBehaviour` que escucha eventos del juego, otorga XP y sincroniza `SkillTreeState` con `ParkingDispatchController` y `SurvivalRuntime` |
| `Assets/_Project/Gameplay/Progression/BurnerPhoneState.cs` | Lógica pura del celular descartable (4 apps, bandeja de mensajes, unread count, abrir/cerrar) |
| `Assets/_Project/Gameplay/Audio/AudioCueRouter.cs` | Mapeo puro de eventos del juego a `SfxCueId` + generación de tonos procedurales livianos en `AudioManager` |
| `Assets/_Project/Gameplay/Audio/AudioManager.cs` | `MonoBehaviour` que reproduce feedback táctil ante eventos del `EventBus` |
| `Assets/_Project/Gameplay/Audio/DiegeticRadio.cs` | `MonoBehaviour` de radio diegética espacial (Almacén y Boliche) con atenuación 3D |
| `Assets/_Project/UI/BurnerPhoneUI.cs` | Panel diegético limpio (`Tab` / `Esc`) con 4 pestañas: Mensajes, Mapa, Habilidades (botón de desbloqueo), Barrio/Stats |
| `Assets/_Project/UI/MinimalHudController.cs` | Toast de `LevelUpEvent`, `MilestoneCompletedEvent`, indicador discreto de nivel/XP y aviso de mensaje nuevo en celular |
| `Assets/_Project/Gameplay/Save/SaveDataDTOs.cs` | Agregar `level`, `xp`, `skillPoints`, `unlockedSkillIds`, `completedMilestoneIds`, `startingTrait` |
| `Assets/_Project/Gameplay/Core/GameBootstrap.cs` | Cablear `ProgressionRuntime`, guardado/carga de progresión y habilidades |

---

### Task 1: Contratos Hito 6, ScriptableObjects (`ProgressionConfigSO`, `SkillNodeSO`, `MilestoneSO`, `StartingTraitSO`) y Assets Iniciales

**Files:**
- Modify: `Assets/_Project/Core/Types/CoreEnums.cs`
- Modify: `Assets/_Project/Core/Events/GameEvents.cs`
- Create: `Assets/_Project/Data/Progression/ProgressionConfigSO.cs`
- Create: `Assets/_Project/Data/Progression/SkillNodeSO.cs`
- Create: `Assets/_Project/Data/Progression/MilestoneSO.cs`
- Create: `Assets/_Project/Data/Progression/StartingTraitSO.cs`
- Test: `Assets/_Project/Tests/EditMode/Hito6/Hito6ContractsTests.cs`

- [ ] **Step 1:** Crear enums, eventos, SOs y `Hito6ContractsTests.cs`.
- [ ] **Step 2:** Generar vía `unityMCP:execute_code` los `.asset`: `ProgressionConfig`, los **19 `SkillNodeSO`** (7 Rama A incl. `skill_auto_park` Nivel 3, 6 Rama B, 6 Rama C), **4 `MilestoneSO`**, **3 `StartingTraitSO`**, tabla `Skills_Strings` y claves ES/EN en `UI_Strings`.
- [ ] **Step 3:** Compilar y verificar `Hito6ContractsTests` PASS en EditMode.
- [ ] **Step 4:** Commit en español.

---

### Task 2: `ProgressionState` y `ProgressionRuntime` (Niveles, Curva `100 * level^1.45` y Fuentes de XP)

**Files:**
- Create: `Assets/_Project/Gameplay/Progression/ProgressionState.cs`
- Create: `Assets/_Project/Gameplay/Progression/ProgressionRuntime.cs`
- Test: `Assets/_Project/Tests/EditMode/Progression/ProgressionAndXpTests.cs`

- [ ] **Step 1:** Implementar `ProgressionState` (curva exacta, multi-level-up, tope en `MaxLevel`, gasto de puntos) y `ProgressionRuntime` (suscripto a `ParkingCompletedEvent`, `ValetCompletedEvent`, `WindshieldCleanedEvent`, `CarScratchedEvent`, `NpcDamagedEvent` KO rival, `CityEventEndedEvent`).
- [ ] **Step 2:** Escribir `ProgressionAndXpTests.cs` (incluyendo Review Focus #1).
- [ ] **Step 3:** Correr EditMode y verificar PASS.
- [ ] **Step 4:** Commit en español.

---

### Task 3: `SkillTreeState` (3 Ramas, 19 Nodos y Desbloqueo de Auto-Park)

**Files:**
- Create: `Assets/_Project/Gameplay/Progression/SkillTreeState.cs`
- Test: `Assets/_Project/Tests/EditMode/Progression/SkillTreeTests.cs`

- [ ] **Step 1:** Implementar `SkillTreeState` y `SkillModifiers` (validación de prerrequisitos, nivel mínimo, puntos disponibles, agregación de bonos de propina, daño melee, salud máx, velocidad, sigilo, reducción de pérdida en KO/arresto y flag `AutoParkUnlocked`).
- [ ] **Step 2:** Conectar en `ProgressionRuntime` el desbloqueo de `skill_auto_park` con `ParkingDispatchController.SetAutoParkUnlocked(true)`.
- [ ] **Step 3:** Escribir `SkillTreeTests.cs` (incluyendo Review Focus #2).
- [ ] **Step 4:** Correr EditMode y verificar PASS.
- [ ] **Step 5:** Commit en español.

---

### Task 4: `MilestoneTracker`, `StartingTraitApplier` y Persistencia Retrocompatible en Save JSON

**Files:**
- Create: `Assets/_Project/Gameplay/Progression/MilestoneTracker.cs`
- Create: `Assets/_Project/Gameplay/Progression/StartingTraitApplier.cs`
- Modify: `Assets/_Project/Gameplay/Save/SaveDataDTOs.cs`
- Modify: `Assets/_Project/Gameplay/Core/GameBootstrap.cs`
- Test: `Assets/_Project/Tests/EditMode/Progression/MilestonesTraitsAndSaveTests.cs`

- [ ] **Step 1:** Implementar `MilestoneTracker` (4 metas del barrio), `StartingTraitApplier` (`FunctionalAlcoholic`, `ExBoxer`, `NoTentHardMode`) y ampliar `SaveDataDTOs` + `GameBootstrap`.
- [ ] **Step 2:** Escribir `MilestonesTraitsAndSaveTests.cs` (incluyendo Review Focus #3 y #5).
- [ ] **Step 3:** Correr EditMode y verificar PASS.
- [ ] **Step 4:** Commit en español.

---

### Task 5: Celular Descartable (`BurnerPhoneState` + `BurnerPhoneUI`) y HUD de Nivel/Alertas

**Files:**
- Create: `Assets/_Project/Gameplay/Progression/BurnerPhoneState.cs`
- Create: `Assets/_Project/UI/BurnerPhoneUI.cs`
- Modify: `Assets/_Project/UI/MinimalHudController.cs`
- Test: `Assets/_Project/Tests/EditMode/UI/BurnerPhoneTests.cs`

- [ ] **Step 1:** Implementar `BurnerPhoneState` (4 pestañas, bandeja de mensajes, unread count, bloqueo seguro durante Valet/Limpieza) y `BurnerPhoneUI` (`Tab` / `Esc`).
- [ ] **Step 2:** Actualizar `MinimalHudController` con toasts de `LevelUpEvent` y `MilestoneCompletedEvent`.
- [ ] **Step 3:** Escribir `BurnerPhoneTests.cs` (incluyendo Review Focus #4).
- [ ] **Step 4:** Correr EditMode y verificar PASS.
- [ ] **Step 5:** Commit en español.

---

### Task 6: Audio Táctil (`AudioManager`, `DiegeticRadio`), Pase Visual "Medios Boludos" en `Neighborhood_01.unity` y Verificación Final

**Files:**
- Create: `Assets/_Project/Gameplay/Audio/AudioCueRouter.cs`
- Create: `Assets/_Project/Gameplay/Audio/AudioManager.cs`
- Create: `Assets/_Project/Gameplay/Audio/DiegeticRadio.cs`
- Modify: `Assets/_Project/Scenes/Neighborhood_01.unity` (agregar `ProgressionRuntime`, `AudioManager`, `DiegeticRadio` en Almacén y Boliche, `BurnerPhoneUI` en Canvas, y pase visual "modelos medios boludos" en hijos `Visuals` de NPCs + acentos chillones: chaleco flúor, balizas policía, neón del boliche)
- Test: `Assets/_Project/Tests/EditMode/Audio/AudioCueRouterTests.cs` + suite completa EditMode

- [ ] **Step 1:** Implementar `AudioCueRouter`, `AudioManager` (con síntesis procedural liviana para feedback táctil sin depender de archivos `.wav` faltantes), `DiegeticRadio` y `AudioCueRouterTests.cs`.
- [ ] **Step 2:** Cablear `Neighborhood_01.unity` y aplicar el pase visual expresivo vía `unityMCP:execute_code`, guardar escena y assets (`runInBackground = true`).
- [ ] **Step 3:** Correr toda la suite EditMode vía `unityMCP:run_tests` y verificar 100% PASS + 0 errores de compilación.
- [ ] **Step 4:** Actualizar `docs/superpowers/plans/2026-12-21-roadmap-planes.md` y commitear en español.
