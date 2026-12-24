# Hito 11 — Cárcel Jugable Rápida (`Prison_01.unity`) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Reemplazar la multa instantánea de V1 (`QuickFineJailHandler`) por una **cárcel jugable rápida y graciosa (`30–90 s` reales máximo)** en su propia escena compacta `Prison_01.unity` cargada de forma **aditiva**, preservando 100% del estado vivo de la ciudad en memoria y ofreciendo **4 salidas** (pagar fianza/coima, cumplir/acelerar condena en cucheta o actividades cortas, escaparse con minijuego rápido, y botonear/arreglo sucio).

**Architecture:** Toda la máquina de estados y reglas de la cárcel (`PrisonSessionState`, `PrisonExitResolver`) vive en C# puro dentro de `Cuidacoches.Gameplay.Prison`. `PrisonSceneJailHandler` implementa el hook `IJailFlowHandler` de V1 y coordina la carga aditiva (`LoadSceneMode.Additive`) de `Prison_01.unity`, suspendiendo `CityWorldRoot` y pausando `StreetIncomeSimulator` durante la condena. Al salir, descarga `Prison_01.unity`, reactiva `CityWorldRoot` y reposiciona al jugador frente a la Comisaría del Barrio Urbano.

**Tech Stack:** Unity 6 (`6000.7.1f1`), C#, URP `17.7.0`, uGUI `2.7.0`, `com.unity.localization`, NUnit EditMode, `unityMCP`.

**Spec:** `docs/specs/fase2/05-carcel-jugable-y-apuestas.md` (§1), `docs/specs/fase2/06-edificios-3d-arquitectura-y-roadmap-fase2.md` (§2).

## Global Constraints

- **Restricción dura de duración (`30–90 s`):** la cárcel **nunca** debe atrapar al jugador mucho tiempo; la fianza toma ~10 s, dormir en la cucheta permite salir en ~15–30 s con `$0`, botonear toma ~15 s y la fuga ~30–60 s.
- **Carga Aditiva (`LoadSceneMode.Additive`):** al arrestar, `CityWorldRoot.SetActive(false)` preserva toda la ciudad viva en memoria sin recargar `Neighborhood_01.unity`; al salir, se descarga `Prison_01.unity` y se reactiva `CityWorldRoot`.
- **Sin guardado atrapado en cárcel:** entrar a la cárcel **no** sobrescribe el archivo de guardado en disco; dormir y "Guardar y Salir" en la ciudad siguen siendo los únicos puntos de escritura.
- **Pausa de empleados:** mientras el jugador está en la cárcel (y durante el salto de horas al salir), `StreetIncomeSimulator` queda pausado para evitar exploits.
- **Reutilización de `SimpleLockpickMinigame`:** la fuga de la cárcel reutiliza la mecánica rápida de barra/timing de Hito 10 para la rejilla/puerta trasera.
- **Localización ES/EN** y **commits en español**.

## Review Focus

- **Salida garantizada con `$0` (sin softlock económico):** un jugador arrestado con `$0` en bolsillo y `0` ítems debe poder salir siempre en `< 45 s` usando la cucheta (`ServeSentence`) o `Snitch`, nunca quedar encerrado por falta de dinero (pinneado en **Task 2**).
- **Fuga fallida no bloquea al jugador:** si el guardia atrapa al jugador intentando fugarse, le suma un recargo acotado (ej. `+$40` fianza / `+15 s` máx., tope total `90 s`) y lo devuelve a la celda donde igual puede dormir la condena o pagar (pinneado en **Task 2**).
- **Consecuencias exactas de las 4 salidas sobre Estrellas y Reputación:** `Bail` y `ServeSentence` dejan `WantedStars == 0`; `Escape` deja `WantedStars` en `1–2`; `Snitch` deja `WantedStars == 0` pero aplica `-15` reputación en cuadras o `-25` relación con un cuidacoches NPC (pinneado en **Task 2**).
- **Integridad de retorno aditivo a la ciudad:** al cerrar la cárcel, `CityWorldRoot` vuelve a `activeSelf == true`, `StreetIncomeSimulator` se reanuda, el jugador aparece en el spawn de Comisaría (nunca bajo el mapa) y el tiempo avanza las horas exactas de la salida elegida (pinneado en **Task 3**).
- **Confiscación de contrabando ocurre exactamente una vez al arresto:** los ítems ilegales/robados se confiscan al ingresar a la cárcel, no se duplican ni se pierden ítems legales (pinneado en **Task 1**).

---

## File Structure

| Archivo | Responsabilidad única |
|---|---|
| `Assets/_Project/Core/Types/CoreEnums.cs` | Agregar `TransactionSource.PrisonBail`, `NpcRole.PrisonGuard`, `NpcRole.Inmate`, `PrisonExitMethod` |
| `Assets/_Project/Core/Events/GameEvents.cs` | Agregar `PrisonEnteredEvent`, `PrisonExitedEvent` |
| `Assets/_Project/Gameplay/Prison/PrisonSessionState.cs` | Lógica pura de la sesión carcelaria: cálculo de fianza, temporizador de condena (`<= 90 s`), obtención de herramienta de fuga, descuento por actividades (pesas/trapear) |
| `Assets/_Project/Gameplay/Prison/PrisonExitResolver.cs` | Aplica efectos exactos de las 4 salidas (`Bail`, `ServeSentence`, `Escape`, `Snitch`) sobre `WalletSystem`, `PlayerRecognitionState`, reputación y reloj |
| `Assets/_Project/Gameplay/Prison/PrisonSceneJailHandler.cs` | Implementa `IJailFlowHandler`: confisca contrabando, suspende `CityWorldRoot`, pausa `StreetIncomeSimulator`, carga `Prison_01.unity` aditiva y coordina retorno |
| `Assets/_Project/Gameplay/Prison/PrisonInteractables.cs` | Interactuables de la escena: `PrisonGuardDesk` (Fianza / Botonear), `PrisonBunkBed` (Dormir condena), `PrisonActivityProp` (Pesas `+15 XP` / Trapear), `PrisonInmateNpc` (Conseguir alambre), `PrisonEscapeVent` (Minijuego fuga) |
| `Assets/_Project/UI/PrisonHudOverlay.cs` | Mini indicador limpio arriba con tiempo restante de condena, fianza y estado de herramienta de fuga |
| `Assets/_Project/Scenes/Prison_01.unity` | Escena compacta (`15 m × 12 m`) low-poly estilo *Schedule I*: celda, cucheta, escritorio guardia, patio chico con pesas, preso charlatán y rejilla de fuga |
| `ProjectSettings/EditorBuildSettings.asset` | Incluir `Assets/_Project/Scenes/Prison_01.unity` en Build Settings |

---

### Task 1: Contratos de Cárcel y `PrisonSessionState` (Tope `30–90 s`, Actividades y Herramienta de Fuga)

**Files:**
- Modify: `Assets/_Project/Core/Types/CoreEnums.cs`
- Modify: `Assets/_Project/Core/Events/GameEvents.cs`
- Create: `Assets/_Project/Gameplay/Prison/PrisonSessionState.cs`
- Test: `Assets/_Project/Tests/EditMode/Hito11/PrisonSessionTests.cs`

**Interfaces:**
- Consumes: `ArrestContext` (`IJailFlowHandler.cs`), `InventoryBag`
- Produces:
  - `PrisonSessionState(ArrestContext context, int confiscatedCount)`
  - `PrisonSessionState.BailCost : int` (`80..350`)
  - `PrisonSessionState.RemainingSentenceSeconds : float` (`30f..90f`, nunca `> 90f`)
  - `PrisonSessionState.HasEscapeTool : bool`
  - `PrisonSessionState.PerformActivity(float reductionSeconds, int xpReward) : int`
  - `PrisonSessionState.SleepOnBunk() : bool` (acelera el reloj a `0 s` al instante)
  - `PrisonSessionState.OnEscapeCaught()` (suma recargo acotado respetando techo `90 s`)

- [ ] **Step 1: Write failing tests in `Assets/_Project/Tests/EditMode/Hito11/PrisonSessionTests.cs`**
  - `PrisonSession_DurationClampedBetween30And90Seconds_EvenAfterFailedEscape` (Review Focus #2): afirma que incluso fallando la fuga, `RemainingSentenceSeconds <= 90f`.
  - `PrisonSession_ActivitiesReduceSentenceAndAwardXp`: hacer pesas reduce tiempo y otorga `+15 XP`.
  - `PrisonSession_ContrabandConfiscatedOnceLeavingLegalItemsIntact` (Review Focus #5): afirma que solo se remueven ítems `IsIllegal` al entrar.
- [ ] **Step 2: Run tests to verify failure.**
- [ ] **Step 3: Implement enums, eventos y `PrisonSessionState.cs`.**
- [ ] **Step 4: Run tests to verify PASS.**
- [ ] **Step 5: Commit**
  - `git commit -m "feat: implementar contratos de carcel y PrisonSessionState con tope de 30 a 90 segundos"`

---

### Task 2: `PrisonExitResolver` (Las 4 Salidas: Fianza, Condena/Cucheta, Fuga y Botonear)

**Files:**
- Create: `Assets/_Project/Gameplay/Prison/PrisonExitResolver.cs`
- Test: `Assets/_Project/Tests/EditMode/Hito11/PrisonExitResolverTests.cs`

**Interfaces:**
- Consumes: `PrisonSessionState`, `WalletSystem`, `PlayerRecognitionState`, `EventBus`
- Produces:
  - `PrisonExitResolver.TryExitByBail(PrisonSessionState session, WalletSystem wallet, PlayerRecognitionState recognition) : PrisonExitOutcome`
  - `PrisonExitResolver.ExitByServeSentence(PrisonSessionState session, PlayerRecognitionState recognition) : PrisonExitOutcome`
  - `PrisonExitResolver.TryExitByEscape(PrisonSessionState session, bool minigameSucceeded, PlayerRecognitionState recognition) : PrisonExitOutcome`
  - `PrisonExitResolver.ExitBySnitch(PrisonSessionState session, PlayerRecognitionState recognition, Action<int> applyReputationPenalty) : PrisonExitOutcome`

- [ ] **Step 1: Write failing tests in `Assets/_Project/Tests/EditMode/Hito11/PrisonExitResolverTests.cs`**
  - `PrisonExit_BrokePlayer_CanAlwaysServeSentenceWithZeroCash` (Review Focus #1): con `$0`, `TryExitByBail` devuelve `false`, pero `ExitByServeSentence` libera con `PaidAmount == 0`, `WantedStars == 0` y `HoursLost == 4`.
  - `PrisonExit_Bail_PaysFineClearsStarsAndLoses2Hours` (Review Focus #3): descuenta `TransactionSource.PrisonBail`, deja `WantedStars == 0` y `HoursLost == 2`.
  - `PrisonExit_EscapeSuccess_CostsZeroAndSets1To2WantedStars` (Review Focus #3): con `HasEscapeTool && minigameSucceeded`, cuesta `$0`, pierde `0` horas y deja `WantedStars` en `1` o `2`.
  - `PrisonExit_Snitch_ClearsStarsAndAppliesStreetReputationPenalty` (Review Focus #3): cuesta `$0`, deja `WantedStars == 0` y aplica penalización `-15` de reputación.
- [ ] **Step 2: Run tests to verify failure.**
- [ ] **Step 3: Implement `PrisonExitResolver.cs`.**
- [ ] **Step 4: Run tests to verify PASS.**
- [ ] **Step 5: Commit**
  - `git commit -m "feat: implementar PrisonExitResolver con las 4 salidas de la carcel"`

---

### Task 3: `PrisonSceneJailHandler` (Carga Aditiva) y `PrisonInteractables`

**Files:**
- Create: `Assets/_Project/Gameplay/Prison/PrisonSceneJailHandler.cs`
- Create: `Assets/_Project/Gameplay/Prison/PrisonInteractables.cs`
- Create: `Assets/_Project/UI/PrisonHudOverlay.cs`
- Modify: `Assets/_Project/Gameplay/Core/GameBootstrap.cs` (inyectar `PrisonSceneJailHandler` en `PlayerKoHandler`)
- Test: `Assets/_Project/Tests/EditMode/Hito11/PrisonAdditiveTransitionTests.cs`

**Interfaces:**
- Consumes: `IJailFlowHandler`, `PrisonSessionState`, `PrisonExitResolver`, `SimpleLockpickMinigame`, `StreetIncomeSimulator`
- Produces:
  - `PrisonSceneJailHandler.HandleArrest(ArrestContext context) : ArrestResult`
  - `PrisonSceneJailHandler.CompletePrisonExit(PrisonExitOutcome outcome)` (descarga `Prison_01`, reactiva `CityWorldRoot`, reanuda `StreetIncomeSimulator` y posiciona al jugador en `ComisariaExitSpawn`)

- [ ] **Step 1: Write failing tests in `Assets/_Project/Tests/EditMode/Hito11/PrisonAdditiveTransitionTests.cs`**
  - `PrisonTransition_SuspendsCityAndPausesIncomeSimulator_ThenRestoresCleanly` (Review Focus #4): verifica suspensión/reactivación de `CityWorldRoot`, pausa/reanudación de `StreetIncomeSimulator`, reposicionamiento en spawn de Comisaría y cero escritura de save en disco al arrestar.
- [ ] **Step 2: Run tests to verify failure.**
- [ ] **Step 3: Implement `PrisonSceneJailHandler.cs`, `PrisonInteractables.cs`, `PrisonHudOverlay.cs` y cableado en `GameBootstrap.cs`.**
- [ ] **Step 4: Run tests to verify PASS.**
- [ ] **Step 5: Commit**
  - `git commit -m "feat: implementar carga aditiva de carcel e interactuables de celda, patio y fuga"`

---

### Task 4: Escena `Prison_01.unity`, Build Settings, Localización ES/EN y Verificación Final Hito 11

**Files:**
- Create: `Assets/_Project/Scenes/Prison_01.unity`
- Modify: `ProjectSettings/EditorBuildSettings.asset`
- Modify: `Assets/_Project/Scenes/Neighborhood_01.unity` (agregar `ComisariaExitSpawn` y componente `PrisonSceneJailHandler`)
- Modify: `Assets/_Project/Localization/Tables/UI_Strings_es.asset`, `UI_Strings_en.asset`, `Barks_Strings_es.asset`, `Barks_Strings_en.asset`
- Test: suite completa EditMode

- [ ] **Step 1: Crear `Assets/_Project/Scenes/Prison_01.unity` vía `unityMCP:execute_code`:**
  - Layout compacto `15 m × 12 m` en offset `(0, -200, 0)` para cero solapamiento físico con `Neighborhood_01.unity`.
  - Celda con `PrisonBunkBed`, pasillo con `PrisonGuardDesk` (guardia con `NPC_Policia`), patio chico con `PrisonActivityProp` (pesas + trapeador) y `PrisonInmateNpc`, más `PrisonEscapeVent` con patrulla simple del guardia.
  - Agregar `Prison_01.unity` a `EditorBuildSettings.scenes`.
- [ ] **Step 2: Agregar claves ES/EN en `UI_Strings` y `Barks_Strings` y vincular `PrisonSceneJailHandler` + `ComisariaExitSpawn` en `Neighborhood_01.unity`. Guardar escenas.**
- [ ] **Step 3: Correr suite completa EditMode** vía `unityMCP:run_tests` y verificar 100% PASS + 0 errores de consola.
- [ ] **Step 4: Commit**
  - `git commit -m "feat: completar Hito 11 con escena Prison_01.unity y las 4 salidas jugables"`
