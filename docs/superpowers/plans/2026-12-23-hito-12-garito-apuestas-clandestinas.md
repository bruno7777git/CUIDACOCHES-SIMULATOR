# Hito 12 — Garito Clandestino de Apuestas (Blackjack y Tragaperras) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Construir el **Garito Clandestino** con **interior 3D caminable directo** en el Barrio Peligroso (`Neighborhood_01.unity`), implementando **Blackjack** (`BlackjackEngine` + mesa física) y **Tragaperras** (`SlotMachineEngine` + 2–3 máquinas físicas) bajo la interfaz extensible `IGamblingGame`, todo conectado a `WalletSystem` con `TransactionSource.Gambling` más una mini-redada rara con escape por la puerta trasera hacia el callejón.

**Architecture:** Toda lógica de apuestas (`BlackjackEngine`, `SlotMachineEngine`, `GaritoRaidController`) vive en clases C# puras dentro de `Cuidacoches.Gameplay.Gambling`, completamente independientes de la UI para lograr cobertura 100% determinista en EditMode. En escena, el jugador camina directo desde la vereda del Barrio Peligroso al interior del Garito (`~12 m × 10 m`), interactúa `[E]` con la mesa o máquinas (abriendo paneles limpios HUD Croto en `OverlayUI`) y puede correr por la puerta trasera física al callejón si cae la mini-redada.

**Tech Stack:** Unity 6 (`6000.7.1f1`), C#, URP `17.7.0`, New Input System `6.7.0`, uGUI `2.7.0`, `com.unity.localization`, NUnit EditMode, `unityMCP`.

**Spec:** `docs/specs/fase2/05-carcel-jugable-y-apuestas.md` (§2), `docs/specs/fase2/06-edificios-3d-arquitectura-y-roadmap-fase2.md` (§2).

## Global Constraints

- **Interior 3D caminable directo:** el jugador entra caminando desde la calle del Barrio Peligroso (sin teletransporte ni pantalla de carga) al salón del Garito con mesa física, 2–3 tragaperras y **puerta trasera física** al callejón.
- **Solo 2 juegos en Fase 2:** **Blackjack** y **Tragaperras**, implementando `IGamblingGame` para sumar dados/quiniela/partidos en el futuro sin refactor.
- **Economía real:** todas las apuestas y premios usan `WalletSystem` con `TransactionSource.Gambling` y actualizan `totalGamblingNetProfit` en `SaveData v2`.
- **Anti-bloqueo:** nunca se puede apostar más que `wallet.Balance`, nunca se queda bloqueada la UI al cerrar con `Esc` ni durante una mini-redada.
- **Localización ES/EN** y **commits en español**.

## Review Focus

- **Blackjack Ases múltiples y Blackjack natural `3:2`:** manos como `A + A + 9` deben evaluar `21` (no bust `31`); `A + K` en 2 cartas paga `2.5x` (`3:2`), pero `A + 5 + 5` (21 en 3 cartas) paga `2x` (`1:1`), y empate (`Push`) devuelve `1x` exacto sin perder plata (pinneado en **Task 1**).
- **Doblar (`Double`) sin saldo suficiente:** si el jugador tiene `$50`, apuesta `$50` y presiona `Double`, debe devolver `false` sin dejar el saldo negativo ni romper la ronda (pinneado en **Task 1**).
- **Tragaperras apuesta inválida / saldo insuficiente / Jackpot `40x`:** tirar con saldo `< bet` devuelve `false` sin cobrar; `3 × 777 Croto` paga exactamente `40 × bet` con `TransactionSource.Gambling` (pinneado en **Task 2**).
- **Cerrar Blackjack a mitad de mano o durante mini-redada:** salir con `Esc` o ser interrumpido por la mini-redada cierra limpiamente el Action Map `OverlayUI`, libera movimiento del jugador para correr a la puerta trasera y resuelve la apuesta abierta de forma determinista sin colgar el cursor (pinneado en **Task 3**).
- **Escape por puerta trasera durante mini-redada:** salir por la puerta trasera dentro de los `8 s` cancela el cacheo policial limpiamente; quedarse adentro más de `8 s` dispara el cacheo/arresto normal si llevás contrabando o estrellas (pinneado en **Task 3**).

---

## File Structure

| Archivo | Responsabilidad única |
|---|---|
| `Assets/_Project/Core/Interfaces/IGamblingGame.cs` | Interfaz común para juegos del garito (`GameId`, `IsRoundActive`, `MinBet`, `MaxBet`, `CancelOrAbandonRound`) |
| `Assets/_Project/Core/Events/GameEvents.cs` | Agregar `GamblingRoundResolvedEvent` |
| `Assets/_Project/Data/Gambling/SlotMachineConfigSO.cs` | Símbolos callejeros, pesos y tabla de multiplicadores (`1x`, `1.5x`, `4x–8x`, `15x`, `40x` Jackpot) |
| `Assets/_Project/Gameplay/Gambling/BlackjackEngine.cs` | Motor C# puro de Blackjack (mazo barajado, evaluación suave/dura de Ases, Hit, Stand, Double, dealer `<= 16` pide / `>= 17` planta, pagos `1:1`, `3:2`, `Push`) |
| `Assets/_Project/Gameplay/Gambling/SlotMachineEngine.cs` | Motor C# puro de Tragaperras de 3 rodillos con evaluación de pagos según `SlotMachineConfigSO` |
| `Assets/_Project/Gameplay/Gambling/GaritoRaidController.cs` | Evalúa chance baja (~5% con estrellas o rachas largas) de mini-redada policial con aviso de `8 s` y zona de escape por puerta trasera |
| `Assets/_Project/Gameplay/Gambling/BlackjackTableInteractable.cs` | Mesa física en el Garito (`[E] Jugar Blackjack`) conectada a `BlackjackEngine`, `WalletSystem` y `BlackjackPanelUI` |
| `Assets/_Project/Gameplay/Gambling/SlotMachineInteractable.cs` | Máquina física en el Garito (`[E] Tirar palanca`) conectada a `SlotMachineEngine`, `WalletSystem` y `SlotMachinePanelUI` |
| `Assets/_Project/UI/BlackjackPanelUI.cs` | UI limpia HUD Croto (cartas, puntaje jugador/croupier, botones Apostar/Pedir/Plantarse/Doblar/Salir) |
| `Assets/_Project/UI/SlotMachinePanelUI.cs` | UI compacta de 3 rodillos, selector de apuesta (`$5/$10/$25/$50`), botón Girar y celebración de Jackpot |
| `Assets/_Project/Scenes/Neighborhood_01.unity` | Amueblar interior caminable del Garito en Barrio Peligroso (mesa, 3 tragaperras, croupier, puerta trasera al callejón, `GaritoRaidController`) |

---

### Task 1: Interfaz `IGamblingGame`, Eventos y `BlackjackEngine`

**Files:**
- Create: `Assets/_Project/Core/Interfaces/IGamblingGame.cs`
- Modify: `Assets/_Project/Core/Events/GameEvents.cs`
- Create: `Assets/_Project/Gameplay/Gambling/BlackjackEngine.cs`
- Test: `Assets/_Project/Tests/EditMode/Hito12/BlackjackEngineTests.cs`

**Interfaces:**
- Produces:
  - `BlackjackEngine.StartRound(int bet, WalletSystem wallet) : bool`
  - `BlackjackEngine.Hit() : BlackjackRoundState`
  - `BlackjackEngine.Stand(WalletSystem wallet) : BlackjackRoundResult`
  - `BlackjackEngine.TryDouble(WalletSystem wallet) : bool`
  - `BlackjackEngine.EvaluateHandValue(IReadOnlyList<PlayingCard> cards) : int`

- [ ] **Step 1: Write failing tests in `Assets/_Project/Tests/EditMode/Hito12/BlackjackEngineTests.cs`**
  - `Blackjack_MultipleAces_DowngradesSoftAcesCorrectly` (Review Focus #1): `A + A + 9 == 21`, `A + 9 + K == 20`.
  - `Blackjack_Natural21Pays3To2_ThreeCard21Pays1To1_PushRefunds` (Review Focus #1): valida todos los pagos exactos en `WalletSystem` con `TransactionSource.Gambling`.
  - `Blackjack_DoubleWithoutSufficientBalance_ReturnsFalseAndPreservesRound` (Review Focus #2).
  - `Blackjack_DealerHitsUntil17AndStandsAt17`.
- [ ] **Step 2: Run tests to verify failure.**
- [ ] **Step 3: Implement `IGamblingGame.cs`, `GamblingRoundResolvedEvent` y `BlackjackEngine.cs`.**
- [ ] **Step 4: Run tests to verify PASS.**
- [ ] **Step 5: Commit**
  - `git commit -m "feat: implementar interfaz IGamblingGame y motor puro de Blackjack"`

---

### Task 2: `SlotMachineConfigSO` y `SlotMachineEngine`

**Files:**
- Create: `Assets/_Project/Data/Gambling/SlotMachineConfigSO.cs`
- Create: `Assets/_Project/Gameplay/Gambling/SlotMachineEngine.cs`
- Test: `Assets/_Project/Tests/EditMode/Hito12/SlotMachineEngineTests.cs`

**Interfaces:**
- Consumes: `IGamblingGame`, `WalletSystem`, `SlotMachineConfigSO`
- Produces:
  - `SlotMachineEngine.TrySpin(int bet, WalletSystem wallet, Func<int, int> rng = null) : SlotSpinResult`
  - `SlotMachineEngine.EvaluatePayoutMultiplier(SlotSymbol r1, SlotSymbol r2, SlotSymbol r3) : float`

- [ ] **Step 1: Write failing tests in `Assets/_Project/Tests/EditMode/Hito12/SlotMachineEngineTests.cs`**
  - `Slots_InsufficientBalance_ReturnsFalseAndDoesNotCharge` (Review Focus #3).
  - `Slots_Three777Croto_Pays40xJackpotWithGamblingSource` (Review Focus #3): apuesta `$25` -> cobra `$25`, paga `$1000` (`TransactionSource.Gambling`) y publica `GamblingRoundResolvedEvent`.
  - `Slots_TwoMatchingMediumSymbols_Pays1xTo15x_AndThreeDifferentPaysZero`.
- [ ] **Step 2: Run tests to verify failure.**
- [ ] **Step 3: Implement `SlotMachineConfigSO.cs`, `SlotMachineEngine.cs` y crear asset `SlotConfig_Garito.asset`.**
- [ ] **Step 4: Run tests to verify PASS.**
- [ ] **Step 5: Commit**
  - `git commit -m "feat: implementar motor y configuracion de maquinas Tragaperras"`

---

### Task 3: `GaritoRaidController`, Interactuables Físicos y Paneles UI (`BlackjackPanelUI` + `SlotMachinePanelUI`)

**Files:**
- Create: `Assets/_Project/Gameplay/Gambling/GaritoRaidController.cs`
- Create: `Assets/_Project/Gameplay/Gambling/BlackjackTableInteractable.cs`
- Create: `Assets/_Project/Gameplay/Gambling/SlotMachineInteractable.cs`
- Create: `Assets/_Project/UI/BlackjackPanelUI.cs`
- Create: `Assets/_Project/UI/SlotMachinePanelUI.cs`
- Test: `Assets/_Project/Tests/EditMode/Hito12/GaritoRaidAndUiTests.cs`

**Interfaces:**
- Consumes: `BlackjackEngine`, `SlotMachineEngine`, `PlayerRecognitionState`, `WalletSystem`, `EventBus`
- Produces:
  - `GaritoRaidController.EvaluateRoundRaidChance(int wantedStars, int consecutiveRounds, float roll01) : bool`
  - `GaritoRaidController.TriggerRaid(float escapeWindowSeconds = 8f)` / `NotifyPlayerExitedBackDoor()`

- [ ] **Step 1: Write failing tests in `Assets/_Project/Tests/EditMode/Hito12/GaritoRaidAndUiTests.cs`**
  - `GaritoRaid_BackDoorEscapeWithin8Seconds_AvoidsPoliceCheck` (Review Focus #5).
  - `GaritoRaid_StayingInsidePast8Seconds_TriggersRaidConsequence` (Review Focus #5).
  - `GaritoUi_InterruptOrEscapeMidHand_RestoresMovementAndUnlocksCleanly` (Review Focus #4).
- [ ] **Step 2: Run tests to verify failure.**
- [ ] **Step 3: Implement `GaritoRaidController.cs`, interactuables físicos y paneles UI HUD Croto + localización ES/EN.**
- [ ] **Step 4: Run tests to verify PASS.**
- [ ] **Step 5: Commit**
  - `git commit -m "feat: agregar interactuables de Blackjack/Tragaperras, UI y mini-redada del garito"`

---

### Task 4: Montaje del Interior Caminable del Garito en `Neighborhood_01.unity`, Save v2 y Verificación Final Hito 12

**Files:**
- Modify: `Assets/_Project/Scenes/Neighborhood_01.unity`
- Modify: `Assets/_Project/Gameplay/Save/SaveDataDTOs.cs` (`totalGamblingNetProfit`)
- Modify: `Assets/_Project/Gameplay/Core/GameBootstrap.cs`
- Modify: `Assets/_Project/Localization/Tables/UI_Strings_es.asset`, `UI_Strings_en.asset`
- Test: suite completa EditMode

- [ ] **Step 1: Montar el salón interior caminable del Garito en el lote reservado del Barrio Peligroso en `Neighborhood_01.unity` vía `unityMCP:execute_code`:**
  - Carcasa caminable temporal limpia (reemplazable al 100% por el modelo FBX hueco de Hito 13 bajo `Visuals`), puerta frontal abierta/interactuable desde la vereda, **puerta trasera hacia el callejón**, mesa física con `BlackjackTableInteractable`, 3 máquinas físicas con `SlotMachineInteractable`, croupier NPC y `GaritoRaidController` con trigger de salida trasera.
  - Conectar `BlackjackPanelUI` y `SlotMachinePanelUI` en el Canvas HUD Croto y persistencia de `totalGamblingNetProfit` en `GameBootstrap`. Guardar escena.
- [ ] **Step 2: Correr suite completa EditMode** vía `unityMCP:run_tests` y verificar 100% PASS + 0 errores de consola.
- [ ] **Step 3: Commit**
  - `git commit -m "feat: completar Hito 12 con Garito caminable, Blackjack y Tragaperras en Barrio Peligroso"`
