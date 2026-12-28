# Salida Guiada ("Dale, Dale") y Cobro Manual en Ventanilla Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Reemplazar el cobro automático al estacionar por un ciclo completo donde baja el NPC dueño del auto, vuelve al terminar su estancia, el jugador lo guía para salir al carril (*"va, va, dale, dale"*) con peligro real de choque contra el tránsito, y cobra manualmente acercándose a la ventanilla del conductor antes de que pierda la paciencia.

**Architecture:** `CarAIController` amplía `CarState` (`Parked` → `OwnerReturning` → `WaitingForExitGuide` → `GuidedExiting` → `OfferingPayment` → `Leaving`), almacena la evaluación pendiente al estacionar y posee `CarExitSession` (curva 2D hacia el carril reusable tanto para guía manual como salida autónoma). `CarDriverNpcController` gestiona la bajada/regreso del dueño con `NpcBrain` + `Damageable` (atacable, no robable, con despeje automático ante KO), `CarExitGuideController` controla la señal de *"dale, dale"* con detección real de colisión vía `VehicleHitboxUtility`, y `DriverWindowPaymentInteractable` (`IInteractable`) habilita el cobro físico en la ventanilla izquierda.

**Tech Stack:** Unity 6 (`6000.7.1f1`), C#, `UnityEngine.InputSystem`, `UnityEngine.AI` (`NavMeshAgent` / `NpcBrain`), `com.unity.localization`, NUnit EditMode & PlayMode.

**Spec:** `docs/superpowers/specs/2026-12-28-salida-guiada-y-cobro-manual-design.md`

## Global Constraints

- **Estacionamiento POV intacto:** `ExternalFirstPersonParkController` mantiene controles, cámara y alineación actuales; solo difiere el cobro hasta la salida.
- **Sin cobro automático al estacionar:** ningún flujo estándar (`ExternalFirstPersonParkController`, `ParkingGuideController`, `AutoPark`, `CarTheftDefenseSystem.InterruptByPlayer`) acredita dinero directo en `WalletSystem` antes del cobro en ventanilla.
- **Valet deshabilitado en gameplay:** `ValetDriveController` permanece compilando en el repo sin eliminarse, pero las ofertas de valet quedan desactivadas en el flujo normal de la cuadra.
- **Riesgo real de choque al salir:** durante `GuidedExiting`, `CarExitSession` valida cada paso con `VehicleHitboxUtility.IsMoveBlockedByWorld` y `RoadTrafficAgent` no frena preventivamente mientras el auto recién asoma desde el cordón.
- **Cero lugares bloqueados para siempre:** timeout anti-bloqueo al regreso del dueño (`12 s`), paciencia en `WaitingForExitGuide` (`15 s`), paciencia en `OfferingPayment` (`10–12 s`), y despeje automático (`15–20 s`) si el dueño queda KO o huye.
- **Idioma de commits:** todos los mensajes de commit deben redactarse en **español**.
- **Calidad:** 0 errores de compilación, 0 warnings nuevos, tests EditMode y PlayMode en verde.

## Review Focus

- **Dueño noqueado o ahuyentado no bloquea el cordón:** si el jugador noquea al NPC dueño en la vereda, `CarAIController` activa el despeje automático (`15–20 s`), ejecuta la salida autónoma 2D y libera `CurbSpaceSolver` (pinneado en **Task 3**).
- **Tránsito vs. `GuidedExiting` y `OfferingPayment`:** `RoadTrafficAgent.IsManeuveringState` devuelve `false` para `GuidedExiting` (preservando riesgo real de choque al asomar) y `true` para `OfferingPayment` (el tránsito frena detrás mientras cobrás en la ventanilla) (pinneado en **Task 2**).
- **Cancelación o choque a mitad de salida restaura al jugador:** presionar `Esc`/`RMB` o chocar durante `GuidedExiting` limpia prompts y restaura estados de control sin dejar bloqueado `FirstPersonController` ni `ParkingDispatchController` (pinneado en **Task 4**).
- **Doble cobro imposible en la ventanilla:** invocar `Interact` dos veces seguidas sobre `DriverWindowPaymentInteractable` (o justo al expirar la paciencia) solo suma dinero una vez en `WalletSystem` (pinneado en **Task 4**).
- **Choque al estacionar y pausa por robo activo:** un auto con `ParkingGrade.Crashed` al estacionar saltea el ciclo de dueño y pasa directo a `Leaving`; un auto en `Parked` con `SuppressAutoDespawn == true` (robo o saqueo en curso) no dispara `OwnerReturning` hasta que termine (pinneado en **Task 1** y **Task 2**).

---

## File Structure

| Archivo | Responsabilidad única |
|---|---|
| `Assets/_Project/Core/Events/GameEvents.cs` | Agregar `ParkingTipCollectedEvent` y `CarExitCompletedEvent` |
| `Assets/_Project/Gameplay/Parking/ExitPaymentEvaluator.cs` | Lógica pura de evaluación final de pago (estacionamiento + cuidado/defensa/rayado/ataque al dueño + choque en salida + `RefusePayChance`) |
| `Assets/_Project/Gameplay/Parking/CarExitSession.cs` | Curva 2D de salida del cordón al carril, avance por *"dale, dale"*, frenado con `brakeDelaySeconds` y chequeo de colisión |
| `Assets/_Project/Gameplay/Vehicles/CarAIController.cs` | Ampliar `CarState`, guardar `PendingParkingData`, poseer `CarExitSession`, controlar paciencia, salida autónoma y despeje por KO |
| `Assets/_Project/Gameplay/Vehicles/RoadTrafficAgent.cs` | Incluir `OfferingPayment` en `IsManeuveringState` y mantener `GuidedExiting` fuera |
| `Assets/_Project/Gameplay/AI/CarDriverNpcController.cs` | Spawn/bajada del dueño, caminata por vereda, regreso al auto, `Damageable` sin mugging, y fallback anti-bloqueo |
| `Assets/_Project/Gameplay/Parking/CarExitInteractable.cs` | `IInteractable` sobre el auto en `WaitingForExitGuide` para iniciar la guía con `E` |
| `Assets/_Project/Gameplay/Parking/DriverWindowPaymentInteractable.cs` | `IInteractable` + prop visual en la ventanilla izquierda durante `OfferingPayment` para cobrar con `E` |
| `Assets/_Project/Gameplay/Parking/CarExitGuideController.cs` | Controlador en el `Player` para la señal *"dale, dale"* (`LMB`), freno al soltar, colisión vía `VehicleHitboxUtility` y HUD de guía |
| `Assets/_Project/Gameplay/Parking/ExternalFirstPersonParkController.cs` | Diferir cobro a `CarAIController.SetPendingParkingEvaluation`, enviar `Crashed` a `Leaving`, bloquear inicio si `CarExitGuideController.IsGuiding` |
| `Assets/_Project/Gameplay/Parking/ParkingGuideController.cs` | Diferir cobro a `CarAIController.SetPendingParkingEvaluation`, publicar `TipAmount = 0` |
| `Assets/_Project/Gameplay/Parking/ParkingDispatchController.cs` | Deshabilitar ofertas Valet (`enableValetOffers = false`) y bloquear dispatch mientras `CarExitGuideController.IsGuiding` |
| `Assets/_Project/Gameplay/World/CarTheftDefenseSystem.cs` | Diferir bonus de defensa a `car.MarkDefendedByPlayer()` y registrar robo exitoso con `car.MarkTheftSucceeded()` |
| `Assets/_Project/Gameplay/Audio/AudioCueRouter.cs` & `AudioManager.cs` | Mover `SfxCueId.Coin` / `CashRegister` al nuevo `ParkingTipCollectedEvent` cuando `ParkingCompletedEvent.TipAmount == 0` |
| `Assets/_Project/UI/MinimalHudController.cs` | Suscribir `ParkingTipCollectedEvent` para mostrar toast `+$XX` al cobrar en ventanilla |
| `Assets/_Project/Gameplay/Core/GameBootstrap.cs` | Registrar/inyectar `CarExitGuideController` en `Player` y cablearlo con `ParkingDispatchController` y `ExternalFirstPersonParkController` |
| `Assets/_Project/Gameplay/Combat/MeleeCombatController.cs` & `Assets/_Project/Gameplay/Survival/ExcretionController.cs` | Bloquear acciones mientras `CarExitGuideController.IsGuiding` |

---

### Task 1: Eventos, `ExitPaymentEvaluator` y Fin del Cobro Automático al Estacionar

**Files:**
- Modify: `Assets/_Project/Core/Events/GameEvents.cs`
- Create: `Assets/_Project/Gameplay/Parking/ExitPaymentEvaluator.cs`
- Modify: `Assets/_Project/Gameplay/Vehicles/CarAIController.cs`
- Modify: `Assets/_Project/Gameplay/Parking/ExternalFirstPersonParkController.cs`
- Modify: `Assets/_Project/Gameplay/Parking/ParkingGuideController.cs`
- Modify: `Assets/_Project/Gameplay/Parking/ParkingDispatchController.cs`
- Modify: `Assets/_Project/Gameplay/World/CarTheftDefenseSystem.cs`
- Modify: `Assets/_Project/Gameplay/Audio/AudioCueRouter.cs`
- Modify: `Assets/_Project/Gameplay/Audio/AudioManager.cs`
- Modify: `Assets/_Project/UI/MinimalHudController.cs`
- Test: `Assets/_Project/Tests/EditMode/Parking/DeferredPaymentAndEvaluatorTests.cs`
- Modify Tests: `Assets/_Project/Tests/EditMode/Parking/ExternalFirstPersonParkTests.cs`, `Assets/_Project/Tests/EditMode/Parking/FastAutoParkTests.cs`, `Assets/_Project/Tests/EditMode/Hito8/CarTheftDefenseTests.cs`, `Assets/_Project/Tests/EditMode/Audio/AudioCueRouterTests.cs`

**Interfaces:**
- Produces:
  - `ParkingTipCollectedEvent(string zoneId, string carId, int tipAmount, bool wasDefended)` en `Cuidacoches.Core.Events`
  - `CarExitCompletedEvent(string zoneId, string carId, bool crashed, bool offeredPayment)` en `Cuidacoches.Core.Events`
  - `PendingParkingData` struct en `Cuidacoches.Gameplay.Parking` (`BaseEvaluation`, `WasDefendedByPlayer`, `DefenseBonusAmount`, `OwnerAttacked`, `TheftSucceeded`, `IsScratched`)
  - `ExitPaymentDecision` struct (`WillPay`, `FinalTipAmount`, `BarkKey`)
  - `ExitPaymentEvaluator.Evaluate(PendingParkingData data, float refusePayChance, bool crashedOnExit, float rngRoll01Pay) : ExitPaymentDecision`
  - En `CarAIController`: `PendingParkingData PendingPayment`, `SetPendingParkingEvaluation(ParkingEvaluationResult eval)`, `MarkDefendedByPlayer(int bonusAmount)`, `MarkOwnerAttacked()`, `MarkTheftSucceeded()`

- [ ] **Step 1: Escribir tests fallidos en `Assets/_Project/Tests/EditMode/Parking/DeferredPaymentAndEvaluatorTests.cs`**

```csharp
[Test]
public void ExitPaymentEvaluator_GoodPark_NoIssues_OffersTipWhenRngAboveRefuseChance()
{
    var baseEval = new ParkingEvaluationResult(ParkingGrade.Good, 0.4f, false, 40, 12, false, false);
    var data = new PendingParkingData(baseEval);
    var decision = ExitPaymentEvaluator.Evaluate(data, refusePayChance: 0.1f, crashedOnExit: false, rngRoll01Pay: 0.5f);
    Assert.IsTrue(decision.WillPay);
    Assert.AreEqual(40, decision.FinalTipAmount);
}

[Test]
public void ExitPaymentEvaluator_CrashedOnExit_OrScratched_OrOwnerAttacked_OrTheftSucceeded_RefusesPayment()
{
    var baseEval = new ParkingEvaluationResult(ParkingGrade.Millimetric, 0.2f, false, 60, 25, false, false);
    Assert.IsFalse(ExitPaymentEvaluator.Evaluate(new PendingParkingData(baseEval), 0f, crashedOnExit: true, 0.99f).WillPay);
    Assert.IsFalse(ExitPaymentEvaluator.Evaluate(new PendingParkingData(baseEval) { IsScratched = true }, 0f, false, 0.99f).WillPay);
    Assert.IsFalse(ExitPaymentEvaluator.Evaluate(new PendingParkingData(baseEval) { OwnerAttacked = true }, 0f, false, 0.99f).WillPay);
    Assert.IsFalse(ExitPaymentEvaluator.Evaluate(new PendingParkingData(baseEval) { TheftSucceeded = true }, 0f, false, 0.99f).WillPay);
}

[Test]
public void ExitPaymentEvaluator_DefendedByPlayer_AddsDefenseBonusAndHalvesRefuseChance()
{
    var baseEval = new ParkingEvaluationResult(ParkingGrade.Good, 0.4f, false, 40, 12, false, false);
    var data = new PendingParkingData(baseEval) { WasDefendedByPlayer = true, DefenseBonusAmount = 35 };
    var decision = ExitPaymentEvaluator.Evaluate(data, refusePayChance: 0.4f, crashedOnExit: false, rngRoll01Pay: 0.25f);
    Assert.IsTrue(decision.WillPay);
    Assert.AreEqual(75, decision.FinalTipAmount);
}

[Test]
public void AutoPark_And_ExternalPark_DoNotAddMoneyToWalletOnPark_AndCrashedSkipsParked()
{
    // Verifica que Wallet.Balance sigue en 0 tras estacionar, PendingPayment guarda TipAmount > 0,
    // ParkingCompletedEvent se publica con TipAmount == 0, y ParkingGrade.Crashed pasa directo a CarState.Leaving.
}

[Test]
public void ValetOffers_DisabledByDefault_InCarInitializeAndDispatch()
{
    // Verifica que car.IsValetOffered == false cuando enableValetOffers está desactivado.
}
```

- [ ] **Step 2: Correr los tests EditMode para confirmar que fallan (tipos/métodos no existen).**
  - Ejecutar tests de `DeferredPaymentAndEvaluatorTests` vía Unity Test Runner / `unityMCP` y verificar FAIL.

- [ ] **Step 3: Implementar eventos, `ExitPaymentEvaluator` y diferimiento de pago.**
  - Agregar `ParkingTipCollectedEvent` y `CarExitCompletedEvent` en `Assets/_Project/Core/Events/GameEvents.cs`.
  - Crear `Assets/_Project/Gameplay/Parking/ExitPaymentEvaluator.cs` con `PendingParkingData`, `ExitPaymentDecision` y `ExitPaymentEvaluator.Evaluate(...)`.
  - En `CarAIController.cs`: agregar `PendingPayment`, métodos `SetPendingParkingEvaluation` / `MarkDefendedByPlayer` / `MarkOwnerAttacked` / `MarkTheftSucceeded`; agregar `[SerializeField] private bool enableValetOffers = false;` para desactivar ofertas Valet por defecto; en `FinishAutoPark`, `CompleteParking` y `CompleteExternalFirstPersonPark` si `result.Grade == ParkingGrade.Crashed` llamar `CancelAndDepart()` en vez de entrar en `Parked`, y cuando no chocó guardar evaluación pendiente sin acreditar en `WalletSystem` y publicar `ParkingCompletedEvent` con `tipAmount: 0`.
  - En `ExternalFirstPersonParkController.cs` y `ParkingGuideController.cs`: pasar `refusePayChance: 0f` al evaluar en el estacionamiento (el roll de rechazo se difiere a la salida), quitar `_wallet.AddMoney(...)`, guardar evaluación en `car.SetPendingParkingEvaluation(eval)` y publicar `ParkingCompletedEvent` con `tipAmount: 0`.
  - En `ParkingDispatchController.cs`: agregar `[SerializeField] private bool enableValetOffers = false;` y omitir rama de oferta Valet cuando es `false`.
  - En `CarTheftDefenseSystem.cs`: en `InterruptByPlayer` calcular `bonus` y llamar `car.MarkDefendedByPlayer(bonus)` en lugar de `wallet.AddMoney(...)`; en `ResolveExpired` llamar `car.MarkTheftSucceeded()`.
  - En `AudioCueRouter.cs` y `AudioManager.cs`: en `ParkingCompletedEvent` devolver `SfxCueId.Coin` solo si `parking.TipAmount > 0`, y agregar manejo de `ParkingTipCollectedEvent` (`>= 50` → `CashRegister`, `> 0` → `Coin`).
  - En `MinimalHudController.cs`: suscribir `ParkingTipCollectedEvent` para mostrar `+$XX` al cobrar en ventanilla.
  - Actualizar assertions de pago inmediato en `ExternalFirstPersonParkTests`, `FastAutoParkTests`, `CarTheftDefenseTests` y agregar caso `TipAmount == 0` en `AudioCueRouterTests`.

- [ ] **Step 4: Correr EditMode tests y verificar que pasen todos en verde.**
  - Verificar PASS en `DeferredPaymentAndEvaluatorTests` y toda la suite EditMode existente.

- [ ] **Step 5: Commit**
  - `git add ... && git commit -m "feat: diferir cobro de propinas a la salida y deshabilitar ofertas valet"`

---

### Task 2: Curva de Salida 2D (`CarExitSession`), Estados de Salida en `CarAIController` y Ajuste de `RoadTrafficAgent`

**Files:**
- Create: `Assets/_Project/Gameplay/Parking/CarExitSession.cs`
- Modify: `Assets/_Project/Gameplay/Vehicles/CarAIController.cs`
- Modify: `Assets/_Project/Gameplay/Vehicles/RoadTrafficAgent.cs`
- Test: `Assets/_Project/Tests/EditMode/Parking/CarExitSessionAndStateTests.cs`

**Interfaces:**
- Consumes: `ExitPaymentEvaluator.Evaluate(...)`, `PendingParkingData`, `CarExitCompletedEvent` (Task 1)
- Produces:
  - `CarState`: nuevos valores `OwnerReturning`, `WaitingForExitGuide`, `GuidedExiting`, `OfferingPayment`
  - `CarExitSession` en `Cuidacoches.Gameplay.Parking`:
    - Constructor `(Vector3 startPos, Quaternion startRot, Vector3 targetLanePos, Quaternion targetLaneRot, float exitSpeedMetersPerSec, float brakeDelaySeconds, float curveLengthMeters)`
    - `Tick(float deltaTime, bool beckoning, Func<Vector3, Quaternion, Vector3, Quaternion, bool> isMoveBlocked)`
    - Propiedades: `Progress01`, `CurrentPosition`, `CurrentRotation`, `IsCompleted`, `Collided`, `IsMoving`
  - En `CarAIController`:
    - `BeginOwnerReturn()`, `NotifyOwnerBoarded()`, `StartGuidedExit()`, `CancelGuidedExit()`, `TickGuidedExit(float deltaTime, bool beckoning, Func<Vector3, Quaternion, Vector3, Quaternion, bool> isMoveBlocked)`, `TryCollectWindowPayment(WalletSystem wallet, out int paidAmount)`
    - Propiedades: `ExitSession`, `ExitWaitRemainingRatio01`, `PaymentOfferRemainingRatio01`, `PendingOfferedTipAmount`

- [ ] **Step 1: Escribir tests fallidos en `Assets/_Project/Tests/EditMode/Parking/CarExitSessionAndStateTests.cs`**

```csharp
[Test]
public void CarExitSession_AdvancesOnlyWhileBeckoning_AndCompletesInLane()
{
    var session = new CarExitSession(Vector3.zero, Quaternion.identity, new Vector3(2.6f, 0f, 5f), Quaternion.identity, 2.5f, 0.1f);
    session.Tick(0.5f, beckoning: false, isMoveBlocked: null);
    Assert.AreEqual(0f, session.Progress01, 0.001f);
    for (int i = 0; i < 40 && !session.IsCompleted; i++)
        session.Tick(0.1f, beckoning: true, isMoveBlocked: null);
    Assert.IsTrue(session.IsCompleted);
    Assert.AreEqual(2.6f, session.CurrentPosition.x, 0.15f);
}

[Test]
public void CarExitSession_WhenMoveBlocked_MarksCollidedAndStops()
{
    var session = new CarExitSession(Vector3.zero, Quaternion.identity, new Vector3(2.6f, 0f, 5f), Quaternion.identity, 2.5f, 0f);
    session.Tick(0.2f, beckoning: true, isMoveBlocked: (_, __, ___, ____) => true);
    Assert.IsTrue(session.Collided);
    Assert.IsFalse(session.IsCompleted);
}

[Test]
public void CarAIController_ParkedWithSuppressAutoDespawn_DoesNotTriggerOwnerReturning()
{
    // Verifica que con IsUnderTheftAttack = true o IsBeingLooted = true,
    // TickMovement no transiciona a OwnerReturning aunque exceda parkedStaySeconds.
}

[Test]
public void CarAIController_WaitingForExitGuide_Timeout_RunsAutonomousExitToLeaving_AndReleasesCurb()
{
    // Verifica que tras ~15s sin guía, el auto ejecuta salida autónoma por CarExitSession,
    // pasa a Leaving y libera su slot en CurbSpaceSolver.
}

[Test]
public void CarAIController_OfferingPayment_Timeout_DepartsWithoutPaying()
{
    // Verifica que tras ~11s en OfferingPayment sin cobrar, pasa a Leaving con Wallet sin cambios.
}

[Test]
public void RoadTrafficAgent_ManeuveringState_IncludesOfferingPayment_ExcludesGuidedExiting()
{
    Assert.IsTrue(RoadTrafficAgent.IsManeuveringState(CarState.OfferingPayment));
    Assert.IsFalse(RoadTrafficAgent.IsManeuveringState(CarState.GuidedExiting));
}
```

- [ ] **Step 2: Correr los tests EditMode para confirmar que fallan.**

- [ ] **Step 3: Implementar `CarExitSession`, nuevos estados en `CarAIController` y ajuste en `RoadTrafficAgent`.**
  - Crear `Assets/_Project/Gameplay/Parking/CarExitSession.cs` con curva cúbica Hermite/Bezier desde el cordón hacia `(LaneOffsetX, curbZ + forwardRunway)`, aceleración/desaceleración suave con `brakeDelaySeconds`, y chequeo `isMoveBlocked(prevPos, prevRot, nextPos, nextRot)`.
  - En `CarAIController.cs`:
    - Agregar `OwnerReturning`, `WaitingForExitGuide`, `GuidedExiting`, `OfferingPayment` a `CarState`.
    - Configurar `[SerializeField] private float exitWaitPatienceSeconds = 15f;`, `paymentOfferPatienceSeconds = 11f;`, `ownerReturnLeadSeconds = 6f;`.
    - En `Parked`: cuando `!SuppressAutoDespawn && !IsAmbient` y `_stayTimer >= Mathf.Max(4f, parkedStaySeconds - ownerReturnLeadSeconds)`, transicionar a `OwnerReturning` (o directo a `WaitingForExitGuide` si no hay `CarDriverNpcController` asignado).
    - En `WaitingForExitGuide`: contar paciencia; si vence, iniciar salida autónoma usando `CarExitSession` hasta alcanzar el carril y luego pasar a `Leaving`.
    - Al completar `GuidedExiting` sin choque: liberar reserva de `CurbSpaceSolver`, evaluar `ExitPaymentEvaluator.Evaluate(...)`, publicar `CarExitCompletedEvent`, y entrar a `OfferingPayment` si `WillPay` (o `Leaving` con bark de rechazo si `!WillPay`).
    - En `OfferingPayment`: esperar `paymentOfferPatienceSeconds`; si expira, pasar a `Leaving` sin pagar.
  - En `RoadTrafficAgent.cs`: hacer `internal static bool IsManeuveringState(CarState state)` (para testear directo), agregar `CarState.OfferingPayment`, y mantener `CarState.GuidedExiting` excluido.

- [ ] **Step 4: Correr EditMode tests y verificar PASS en `CarExitSessionAndStateTests` y toda la suite.**

- [ ] **Step 5: Commit**
  - `git add ... && git commit -m "feat: agregar curva de salida 2D, estados de salida y regla de transito"`

---

### Task 3: NPC Dueño del Vehículo (`CarDriverNpcController`) — Bajada, Regreso, Combate y Anti-Bloqueo

**Files:**
- Create: `Assets/_Project/Gameplay/AI/CarDriverNpcController.cs`
- Modify: `Assets/_Project/Gameplay/Vehicles/CarAIController.cs`
- Test: `Assets/_Project/Tests/EditMode/Parking/CarDriverNpcLifecycleTests.cs`

**Interfaces:**
- Consumes: `CarAIController.NotifyOwnerBoarded()`, `CarAIController.MarkOwnerAttacked()`, `CarAIController.BeginAutonomousClearAfterOwnerKo()` (Task 2), `NpcBrain`, `Damageable`
- Produces:
  - `CarDriverNpcController` en `Cuidacoches.Gameplay.AI`:
    - `SpawnAndWalkAway(CarAIController car, StreetZone zone)`
    - `BeginReturnToCar()`
    - `TickOwner(float deltaTime)`
    - Propiedades: `OwnerNpcObject`, `IsAway`, `IsReturning`, `IsOwnerKnockedOut`, `KoClearTimerRemaining`

- [ ] **Step 1: Escribir tests fallidos en `Assets/_Project/Tests/EditMode/Parking/CarDriverNpcLifecycleTests.cs`**

```csharp
[Test]
public void CarDriverNpc_SpawnsWithoutMugging_WithDamageable_AndWalksAwayOnPark()
{
    // Verifica que al estacionar se crea el NPC dueño con NpcBrain y Damageable,
    // sin PedestrianMuggingController, y se aleja hacia un punto en la vereda.
}

[Test]
public void CarDriverNpc_WhenAttacked_MarksCarOwnerAttacked_AndRefusesPayment()
{
    // Aplica daño al Damageable del dueño y verifica car.PendingPayment.OwnerAttacked == true.
}

[Test]
public void CarDriverNpc_WhenKnockedOut_TriggersAutonomousCarClearWithin20Seconds()
{
    // Noquea al dueño (HP -> 0), avanza 20s en ticks y verifica que el auto
    // sale autónomamente a Leaving y libera el lugar en CurbSpaceSolver.
}

[Test]
public void CarDriverNpc_ReturnTimeout_TeleportsAndBoardsSoSpotNeverLocks()
{
    // Simula un dueño bloqueado durante > 12s en OwnerReturning y verifica que
    // sube automáticamente y el auto pasa a WaitingForExitGuide.
}
```

- [ ] **Step 2: Correr los tests EditMode para confirmar que fallan.**

- [ ] **Step 3: Implementar `CarDriverNpcController` e integrarlo en `CarAIController`.**
  - Crear `Assets/_Project/Gameplay/AI/CarDriverNpcController.cs`:
    - Calcula punto de puerta del conductor (lado vereda o lado conductor despejado) y destino en la vereda (`10–18 m` sobre el eje del cordón desplazado hacia la vereda).
    - Instancia/reutiliza un NPC liviano con `NpcBrain`, `Damageable` (HP ~50, atacable) y `NpcOutfitApplier` si hay outfits disponibles; **no** agrega componentes de robo/mugging.
    - Al llegar al punto de destino en la vereda, desactiva el `GameObject` del NPC (`IsAway = true`).
    - En `BeginReturnToCar()`, reactiva el NPC en el punto de la vereda y lo mueve con `NpcBrain.MoveTowards` hacia la puerta; si tarda más de `returnAntiStuckTimeoutSeconds` (`12 s`), lo sube automáticamente y llama `car.NotifyOwnerBoarded()`.
    - Se suscribe a `Damageable.OnDamaged`: marca `car.MarkOwnerAttacked()`; si `Damageable.State.IsKnockedOut` (o el NPC huye), inicia temporizador de despeje (`koClearDelaySeconds = 18f`) tras el cual llama `car.BeginAutonomousClearAfterOwnerKo()` y destruye el NPC al despawnear el auto.
  - En `CarAIController.cs`: enganchar `CarDriverNpcController` al confirmar `Parked` (si `!IsAmbient`), en `OwnerReturning`, y limpiar el NPC en `OnDestroy`.

- [ ] **Step 4: Correr EditMode tests y verificar PASS en `CarDriverNpcLifecycleTests` y toda la suite.**

- [ ] **Step 5: Commit**
  - `git add ... && git commit -m "feat: agregar NPC dueno que baja al estacionar, vuelve y despeja ante KO"`

---

### Task 4: Guía de Salida *"Dale, Dale"* (`CarExitGuideController`), Interactables de Salida/Ventanilla y Cableado Global

**Files:**
- Create: `Assets/_Project/Gameplay/Parking/CarExitInteractable.cs`
- Create: `Assets/_Project/Gameplay/Parking/DriverWindowPaymentInteractable.cs`
- Create: `Assets/_Project/Gameplay/Parking/CarExitGuideController.cs`
- Modify: `Assets/_Project/Gameplay/Parking/ParkingDispatchController.cs`
- Modify: `Assets/_Project/Gameplay/Parking/ExternalFirstPersonParkController.cs`
- Modify: `Assets/_Project/Gameplay/Core/GameBootstrap.cs`
- Modify: `Assets/_Project/Gameplay/Combat/MeleeCombatController.cs`
- Modify: `Assets/_Project/Gameplay/Survival/ExcretionController.cs`
- Modify: `Assets/_Project/Gameplay/Vehicles/CarAIController.cs` (montar `CarExitInteractable` y `DriverWindowPaymentInteractable` en la ventanilla izquierda + prop visual)
- Modify: tablas de localización ES/EN (`UI_Strings`, `Barks_Strings`)
- Test: `Assets/_Project/Tests/EditMode/Parking/CarExitGuideAndWindowPaymentTests.cs`

**Interfaces:**
- Consumes: `CarAIController` (`StartGuidedExit`, `CancelGuidedExit`, `TickGuidedExit`, `TryCollectWindowPayment`), `IInteractable`, `VehicleHitboxUtility.IsMoveBlockedByWorld`, `WalletSystem`
- Produces:
  - `CarExitGuideController` en `Cuidacoches.Gameplay.Parking`:
    - `IsGuiding : bool`
    - `ActiveCar : CarAIController`
    - `ConfigureRuntime(FirstPersonController fps, Camera cam, ParkingDispatchController dispatch, WalletSystem wallet)`
    - `BeginGuidingExit(CarAIController car) : bool`
    - `TickGuideInput(float deltaTime, bool beckonPressed, bool cancelPressed)`
    - `CancelGuiding()`
  - `CarExitInteractable` (`IInteractable`) y `DriverWindowPaymentInteractable` (`IInteractable`)

- [ ] **Step 1: Escribir tests fallidos en `Assets/_Project/Tests/EditMode/Parking/CarExitGuideAndWindowPaymentTests.cs`**

```csharp
[Test]
public void DriverWindowPaymentInteractable_CollectsTipOnce_AndPreventsDoubleCollect()
{
    // Coloca auto en OfferingPayment con propina de 45.
    // Llama Interact() dos veces y verifica Wallet.Balance == 45, CanInteract == false,
    // ParkingTipCollectedEvent emitido una sola vez, y car.State == CarState.Leaving.
}

[Test]
public void CarExitGuideController_BeckonAdvancesToOfferingPayment_AndCancelRestoresPlayerState()
{
    // Inicia guía con BeginGuidingExit(car), prueba CancelGuiding() y verifica que IsGuiding == false
    // y los flags de FirstPersonController quedan restaurados; luego completa guía sin choque y verifica OfferingPayment.
}

[Test]
public void CarExitGuideController_CollisionDuringExit_CancelsTipAndPublishesVandalism()
{
    // Con obstáculo bloqueando el carril, mantiene beckonPressed = true y verifica:
    // car.State pasa a salida sin pago, Wallet.Balance == 0, CrimeCommittedEvent(Vandalism) publicado,
    // e IsGuiding vuelve a false sin bloquear al jugador.
}
```

- [ ] **Step 2: Correr los tests EditMode para confirmar que fallan.**

- [ ] **Step 3: Implementar los interactables, `CarExitGuideController`, cableado y localización.**
  - Crear `CarExitInteractable.cs`: `CanInteract => _car != null && _car.State == CarState.WaitingForExitGuide`, prompt `UI_Strings` / `prompt_guide_exit` (`"E"`), en `Interact` delega a `CarExitGuideController.BeginGuidingExit(_car)`.
  - Crear `DriverWindowPaymentInteractable.cs`: ubicado en offset local izquierdo del conductor (`new Vector3(-halfWidth - 0.15f, 1.05f, 0.25f)`) con `BoxCollider` generoso (`0.9 x 0.9 x 1.1 m`, `isTrigger = true`) y prop visual de billete/mano verde-dorado visible solo cuando `CanInteract` (`_car.State == CarState.OfferingPayment && !_collected`); prompt `UI_Strings` / `prompt_collect_tip` (`"E"`); en `Interact` llama `_car.TryCollectWindowPayment(wallet, out int paid)` con guarda atómica `_collected = true` contra doble cobro.
  - Crear `CarExitGuideController.cs`: mantiene al jugador en primera persona con cámara libre para mirar el tránsito; lee `LMB` (`beckonPressed`) y `RMB`/`Esc` (`cancelPressed`); pasa `VehicleHitboxUtility.IsMoveBlockedByWorld` como callback de colisión a `car.TickGuidedExit(...)`; muestra HUD compacto `OnGUI` (`[LMB] ¡Va, va, dale, dale! · Soltar: Frenar · [RMB/Esc] Cancelar` + barra de progreso); restaura flags en `CancelGuiding()`, `OnDisable` y `PrisonEnteredEvent`.
  - Cablear `CarExitGuideController` en `GameBootstrap.cs`, `ParkingDispatchController.cs`, `ExternalFirstPersonParkController.cs`, `MeleeCombatController.cs` y `ExcretionController.cs`.
  - Agregar claves localizadas ES/EN (`prompt_guide_exit`, `prompt_collect_tip`, `bark_exit_request`, `bark_tip_window`, `bark_exit_impatient`).

- [ ] **Step 4: Correr EditMode tests y verificar PASS en `CarExitGuideAndWindowPaymentTests` y toda la suite.**

- [ ] **Step 5: Commit**
  - `git add ... && git commit -m "feat: agregar guia de salida dale dale y cobro manual en ventanilla"`

---

### Task 5: Verificación Integral PlayMode del Ciclo Completo

**Files:**
- Create: `Assets/_Project/Tests/PlayMode/ParkingExitAndWindowPaymentFlowTests.cs`

**Interfaces:**
- Consumes: todo el flujo de Tasks 1–4 (`ExternalFirstPersonParkController`, `CarAIController`, `CarDriverNpcController`, `CarExitGuideController`, `DriverWindowPaymentInteractable`, `WalletSystem`)

- [ ] **Step 1: Escribir test de integración PlayMode en `Assets/_Project/Tests/PlayMode/ParkingExitAndWindowPaymentFlowTests.cs`**

```csharp
[UnityTest]
public IEnumerator FullCycle_ParkPov_OwnerWalksAndReturns_GuidedExit_ManualWindowPayment()
{
    // 1. Estaciona auto desde ExternalFirstPersonParkController -> Wallet == 0, estado Parked, NPC dueño activo.
    // 2. Avanza estancia -> estado OwnerReturning -> dueño sube -> WaitingForExitGuide.
    // 3. Inicia CarExitGuideController y mantiene beckon hasta completar curva sin tránsito -> OfferingPayment.
    // 4. Interactúa con DriverWindowPaymentInteractable -> Wallet > 0, estado Leaving.
}

[UnityTest]
public IEnumerator ExitFlow_BusyPlayerMissesExit_CarDepartsAutonomouslyAndFreesSpot()
{
    // Deja vencer la paciencia en WaitingForExitGuide sin intervenir y verifica que
    // el auto libera el lugar en CurbSpaceSolver y pasa a Leaving con Wallet == 0.
}
```

- [ ] **Step 2: Correr la suite completa de EditMode y PlayMode.**
  - Verificar 100% PASS en EditMode y PlayMode, 0 errores y 0 warnings nuevos en consola de Unity.

- [ ] **Step 3: Commit**
  - `git add Assets/_Project/Tests/PlayMode/ParkingExitAndWindowPaymentFlowTests.cs && git commit -m "test: agregar pruebas PlayMode del ciclo de salida guiada y cobro manual"`
