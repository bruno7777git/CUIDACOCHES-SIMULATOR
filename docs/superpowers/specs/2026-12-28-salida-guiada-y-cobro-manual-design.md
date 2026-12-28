# Diseño: Salida Guiada ("Dale, Dale") y Cobro Manual en Ventanilla

**Fecha:** 2026-12-28
**Estado:** Aprobado
**Enfoque elegido:** Enfoque A — Ciclo de salida modular en `CarAIController` + `CarExitGuideController` + NPC dueño con `NpcBrain`
**Ideas futuras relacionadas:** ver [`docs/IDEAS-FUTURAS.md`](../../IDEAS-FUTURAS.md)

---

## 1. Intención y el porqué

Hoy el bucle de estacionamiento en *Cuidacoches Simulator* corta la fantasía a la mitad: el jugador estaciona el auto desde su POV en la vereda (`ExternalFirstPersonParkController`), la propina se acredita automáticamente en `WalletSystem` en ese mismo instante, y a los ~45 segundos el auto simplemente arranca y se va solo (`CancelAndDepart`).

En la vida real, el rol de cuidacoches tiene tres actos:
1. **Estacionar**: ubicar el auto en el cordón (manteniendo el control desde POV en la vereda actual).
2. **Cuidar**: el conductor se baja y se va; el auto queda estacionado bajo tu vigilancia.
3. **Hacerlo salir y cobrar en mano**: el dueño vuelve, se sube a su auto y necesita que lo vayas guiando para salir hacia el carril (*"va, va, dale, dale"*) evitando choques con el tránsito; recién cuando ya salió al carril, si decide pagarte, te extiende la plata por la ventanilla y tenés que acercarte físicamente a tomarla antes de que se vaya.

Este cambio introduce gestión real de atención y tiempo en la cuadra: si estás ocupado con otro auto cuando un dueño vuelve o cuando te ofrece la plata en la ventanilla, pierde la paciencia y se va sin pagarte.

---

## 2. Objetivos, no-objetivos y anti-objetivos

### Objetivos
- **Eliminar el cobro automático al estacionar** en el flujo estándar de la cuadra: la propina pasa a cobrarse manualmente en la ventanilla al finalizar la salida.
- **Dar vida al dueño del auto**: al estacionar se baja un NPC dueño del vehículo, se aleja por la vereda y vuelve al auto cuando termina su estancia.
- **Guiado de salida con riesgo real de choque**: el NPC sabe maniobrar su auto para salir al carril, pero avanza únicamente cuando el jugador le hace señas (*"va, va, dale, dale"*); si el jugador le da paso cuando viene tránsito u otro vehículo, puede chocar (con la misma lógica real de hitboxes que al estacionar).
- **Cobro físico y condicional en ventanilla**: ya en el carril, el conductor decide si paga o no (según estacionamiento, cuidado, salida sin choque y perfil del conductor). Si paga, ofrece dinero por la ventanilla y el jugador debe acercarse a agarrarlo.
- **Paciencia real**: si el jugador no llega a tiempo a guiar la salida o a agarrar la plata en la ventanilla, el auto se va solo sin pagar.

### No-objetivos
- No cambiar la mecánica actual de estacionar desde el POV del jugador (`ExternalFirstPersonParkController`).
- No implementar reconocimiento de voz ni controles por micrófono para el *"dale, dale"*.
- No construir interiores navegables de edificios para el NPC dueño (basta con que camine por la vereda hasta una puerta/esquina cercana y regrese).
- No rehacer el sistema de tránsito global (`RoadTrafficManager`).

### Anti-objetivos (qué haría fallar la feature aunque compile)
- **Lugares bloqueados para siempre**: un NPC dueño que se traba en el NavMesh y nunca vuelve, o un auto que queda eternamente esperando guía de salida sin irse jamás.
- **Sensación de trámite lento sin tensión**: que la salida sea una animación pasiva sin peligro real de choque con el tránsito.
- **Regresiones en el estacionamiento POV**: romper controles, cámara, alineación o tests actuales de `ExternalFirstPersonParkController`.

---

## 3. Restricciones del proyecto

- Unity (C#, asmdefs `Cuidacoches.Core`, `Cuidacoches.Data`, `Cuidacoches.Gameplay`, `Cuidacoches.UI`, tests en `Cuidacoches.Tests.EditMode` y `Cuidacoches.Tests.PlayMode`).
- Los controladores del jugador usan el nuevo Input System (`UnityEngine.InputSystem`), `InteractionRaycaster` + `IInteractable` para interacciones de cercanía, y `EventBus` para barks, prompts y eventos de economía/progresión.
- La detección física de colisiones vehiculares usa `VehicleHitboxUtility` (`IsMoveBlockedByWorld` / `IsPointAheadBlockedByVehicle`).
- Los NPCs de calle usan `NpcBrain` (que soporta `NavMeshAgent` con fallback automático a movimiento directo cuando no hay NavMesh) y `NpcOutfitApplier`.

---

## 4. Enfoques considerados

1. **Enfoque A — Ciclo de salida modular en `CarAIController` + `CarExitGuideController` + NPC dueño con `NpcBrain` *(Elegido)***
   - Separa la salida en un controlador y sesión dedicados (`CarExitGuideController` + `CarExitSession`), amplía `CarState`, usa `IInteractable` para el cobro en ventanilla y `NpcBrain` (con fallback anti-bloqueo) para el dueño.
   - *Trade-off*: agrega nuevos estados a `CarState` (requiere auditar switches/filtros en `TrafficSpawner`, `CarTheftDefenseSystem`, etc.), pero mantiene limpio y aislado el código de estacionamiento actual.
2. **Enfoque B — Reutilizar `ParkingGuideController` para entrada y salida**
   - Extiende `ParkingGuideController`/`ParkingGuideSession` para operar en ambos sentidos.
   - *Trade-off*: `ParkingGuideSession` es matemática 1D marcha atrás sobre el cordón; forzar una curva 2D de salida hacia el carril con tráfico lateral acopla dos problemas distintos y fragiliza código existente.
3. **Enfoque C — Misma arquitectura que A pero con NPC dueño sin NavMesh**
   - El NPC solo camina un tramo recto corto y desaparece.
   - *Trade-off*: evita por completo NavMesh, pero se siente menos integrado que el resto de peatones de la ciudad. Como `NpcBrain` ya tiene fallback cuando no hay NavMesh, el Enfoque A obtiene lo mejor de ambos mundos.

---

## 5. Diseño detallado (Enfoque A)

### 5.1. Fin del cobro automático al estacionar

- En `ExternalFirstPersonParkController`, `ParkingGuideController` y `CarAIController.FinishAutoPark`:
  - Se sigue ejecutando `ParkingEvaluator.Evaluate(...)` al terminar de estacionar para registrar la calidad del estacionamiento (`ParkingGrade`, si chocó, si es zona ilegal, si el jugador llevaba chaleco), **pero ya no se llama a `WalletSystem.AddMoney`** en ese momento y **no se tira todavía `RefusePayChance`** (`RefusedPayment = false` al estacionar; la decisión de pagar o no se evalúa recién al completar la salida).
  - `ParkingCompletedEvent` se sigue publicando al estacionar para otorgar XP y actualizar estadísticas, pero con `TipAmount = 0` y `RefusedPayment = false`. *(Decisión nuestra)*: `MinimalHudController` muestra el grado de estacionamiento sin `+$XX` al estacionar, y `AudioCueRouter` mueve el sonido de monedas (`SfxCueId.Coin`) al nuevo evento `ParkingTipCollectedEvent` al cobrar en ventanilla.
  - `CarAIController` almacena la evaluación pendiente en `PendingParkingEvaluation` (junto con flags de estancia: `IsScratched`, `WasDefendedByPlayer`, `OwnerAttacked`).
  - **Autos chocados al estacionar (`ParkingGrade.Crashed`)** *(Decisión nuestra)*: saltean el ciclo de dueño/estancia/salida guiada y pasan directamente a `Leaving` (sin bajar NPC ni ofrecer propina).
- **Valet (`ValetDriveController`)**: se mantiene implementado en el codebase pero **deshabilitado para su uso en gameplay** (ofertas de valet desactivadas en `ParkingDispatchController` / `CarAIController`), de modo que todos los autos de la cuadra sigan el ciclo de estacionar POV → cuidar → salida guiada → cobro en ventanilla.
- **Defensa contra robos (`CarTheftDefenseSystem.InterruptByPlayer`)**: se elimina el depósito automático inmediato al wallet; en su lugar, marca `WasDefendedByPlayer = true` en el `CarAIController` defendido para sumar el bonus a la propina final en ventanilla y reducir `RefusePayChance` (y se actualizan los tests correspondientes de `CarTheftDefenseTests`).

### 5.2. Máquina de estados ampliada en `CarAIController`

Estados de `CarState` después de `Parked`:

```
Parked (dueño afuera, estancia activa)
  │  [_stayTimer >= parkedStaySeconds - ownerReturnLeadTime]
  ▼
OwnerReturning (NPC dueño camina de vuelta al auto)
  │  [NPC llega a la puerta o expira timeout anti-bloqueo]
  ▼
WaitingForExitGuide (dueño arriba, motor/balizas encendidas, espera guía)
  ├─ [Jugador inicia guía con E] ──────────────────────► GuidedExiting
  └─ [Expira paciencia sin ser atendido] ──────────────► Leaving (sin pago)

GuidedExiting (jugador hace "dale, dale" mientras el auto ejecuta curva 2D al carril)
  ├─ [Completa curva sin choque] ──────────────────────► Evalúa pago final:
  │      ├─ Quiere pagar ──────────────────────────────► OfferingPayment
  │      └─ No quiere pagar (rata / auto dañado) ──────► Leaving (bark de rechazo)
  ├─ [Choca con tránsito u otro vehículo] ─────────────► Leaving (sin pago + bark choque + crimen opcional)
  └─ [Jugador cancela (Esc/RMB) y se agota paciencia] ─► Leaving (sin pago)

OfferingPayment (auto detenido en el carril, mano/billete en ventanilla del conductor)
  ├─ [Jugador se acerca a la ventanilla y cobra con E] ► WalletSystem.AddMoney + Leaving
  └─ [Expira paciencia en ventanilla] ─────────────────► Leaving (sin pago)
```

Reglas de protección:
- Mientras `SuppressAutoDespawn` sea `true` (el jugador está saqueando el auto o hay un intento de robo activo), el auto permanece en `Parked` y el dueño no vuelve hasta que termine.
- Autos ambientales (`IsAmbient == true`) nunca entran en este ciclo (siguen siendo estáticos).

### 5.3. NPC dueño del vehículo (`CarDriverNpcController`)

- Componente asociado al ciclo de `CarAIController` (o spawneado al confirmar `Parked`):
  - **Al estacionar**: aparece junto a la puerta del conductor (lado vereda o lado calle despejado según orientación del cordón), aplica apariencia vía `NpcOutfitApplier` (o un prefab de peatón liviano reutilizable) y camina usando `NpcBrain.MoveTowards` hacia un destino cercano en la vereda (un punto calculado sobre la vereda a 10–18 m del auto, por ejemplo hacia un frente de edificio o esquina). Al llegar, se desactiva/oculta simulando que entró a hacer su trámite.
  - **Al regresar (`OwnerReturning`)**: reaparece en ese punto de la vereda y camina de vuelta hasta la puerta del conductor.
  - **Combate / interacción con el dueño**: el NPC dueño tiene `Damageable` (se lo **puede atacar**), pero **no se le puede robar** (sin componente de asalto/mugging). Si el jugador lo ataca:
    - Marca `OwnerAttacked = true` en el auto (`RefusedPayment = true`, nunca pagará propina).
    - Si el NPC queda noqueado (`IsKnockedOut`) o huye lejos del auto, el vehículo inicia un **temporizador de despeje automático** (~15–20 s) tras el cual ejecuta la salida autónoma y pasa a `Leaving`, garantizando que el lugar del cordón nunca quede bloqueado para siempre.
  - **Seguridad anti-bloqueo**: si el NPC no fue noqueado pero no logra llegar a la puerta tras un timeout máximo (p. ej. 12 s) por algún obstáculo imprevisto, se teletransporta/sube al auto automáticamente para pasar a `WaitingForExitGuide`.
  - **Al subir**: el NPC se oculta/destruye (o se sienta en el asiento del conductor si el prefab del auto tiene interior visible) y el auto pasa a `WaitingForExitGuide` con feedback visual/sonoro (luces de giro/balizas encendidas y un bocinazo corto o bark *"¿Me hacés salir?"*).

### 5.4. Guía de salida *"VA VA DALE DALE"* (`CarExitGuideController` + `CarExitSession`)

- **Inicio**:
  - Cuando un auto está en `WaitingForExitGuide`, expone un `IInteractable` (p. ej. `CarExitInteractable`, prompt `"Hacer salir"` / `[E]`) detectable por `InteractionRaycaster` cuando el jugador se acerca y apunta al auto.
  - También se muestra un indicador sutil sobre el auto (ícono o luz de giro + barra/pulso de paciencia) para que el jugador note desde la cuadra qué auto quiere salir.
- **Mecánica de guía (`CarExitSession`, lógica pura testeable en EditMode)**:
  - Precalcula una **curva 2D suave** desde la pose estacionada del auto hasta una pose alineada en el carril de circulación (`_zone.LaneOffsetX`, apuntando en dirección de avance del carril), con una pequeña maniobra de despegue si tiene un auto estacionado muy cerca adelante (retroceso breve o ángulo de salida más cerrado).
  - **Control del jugador**: el jugador sigue en primera persona en la vereda (puede mirar libremente hacia ambos lados de la calle para vigilar el tránsito que viene).
    - **Mantener clic izquierdo (`LMB`) o tecla asignada**: señala *"¡Va, va, dale, dale!"* → el auto avanza suavemente a lo largo de su trayectoria de salida (con un pequeño tiempo de reacción del conductor tomado de `DriverProfileSO.BrakeDelaySeconds` al frenar).
    - **Soltar**: señala *"¡Frená!"* → el auto desacelera y se detiene en el punto actual de la curva esperando que pase el tránsito.
    - **`Esc` o clic derecho (`RMB`)**: abandona la guía (el auto vuelve a `WaitingForExitGuide` con la paciencia restante, o si ya estaba medio afuera intenta terminar solo y se va sin pagar).
  - **Propiedad de `CarExitSession` y salidas autónomas** *(Decisión nuestra)*: `CarAIController` es dueño de la instancia de `CarExitSession` para poder ejecutar la misma curva 2D tanto cuando lo guía el jugador (`GuidedExiting`) como cuando se retira solo (timeout en `WaitingForExitGuide`, cancelación a mitad de curva o despeje tras KO del dueño), evitando atravesar autos estacionados vecinos al incorporarse al carril.
  - **Riesgo real de choque y relación con `RoadTrafficAgent`** *(Decisión nuestra)*:
    - En cada tick en que el auto avanza sobre la curva, se valida el siguiente paso con `VehicleHitboxUtility.IsMoveBlockedByWorld(...)` (igual que en `ExternalFirstPersonParkController`) contra `RoadTrafficAgent`, otros `CarAIController` y obstáculos sólidos.
    - En `RoadTrafficAgent.IsManeuveringState`: el tránsito que circula por el carril **no** frena preventivamente mientras el auto está en `GuidedExiting` todavía cerca del cordón/asomando, preservando el peligro real de choque si el jugador le da *"dale, dale"* cuando viene un auto por la calle. Si el jugador suelta el botón y el auto frena antes de invadir el carril, el tránsito pasa normalmente; si el auto ya invadió el carril con margen o ya está en `OfferingPayment`, el tránsito frena detrás unos segundos (y no choca a un auto detenido esperando en ventanilla).
    - Si hay colisión durante `GuidedExiting`: el auto frena en seco, reproduce sonido/bark de choque, cancela cualquier propina (`TipAmount = 0`, `RefusedPayment = true`), publica `CrimeCommittedEvent(CrimeType.Vandalism, ...)` si corresponde, y completa salida hacia `Leaving` apenas se despeje.
  - **Feedback en pantalla**: un indicador compacto en HUD mientras guiás (`[LMB] Dale, dale · Soltar: Frenar · [RMB/Esc] Cancelar` + progreso de salida 0–100% y aviso visual cuando el auto está frenando).

### 5.5. Cobro manual en ventanilla (`DriverWindowPaymentInteractable`)

- Al completar la curva de salida sin chocar, el auto frena en el carril (liberando la reserva del cordón en `CurbSpaceSolver`) y calcula la **decisión final de pago**:
  - Toma `PendingParkingEvaluation` + modificadores de estancia:
    - Si `IsScratched`, `OwnerAttacked` o sufrió robo no defendido → `RefusedPayment = true` (no paga, se va enojado).
    - Si `WasDefendedByPlayer` → bonus adicional a la propina y reduce drásticamente `RefusePayChance`.
    - Aplica `DriverProfileSO.RefusePayChance` (el *"si él quiere"*) y `ProgressionRuntime.ApplyTipModifiers(...)`.
- **Si decide NO pagar**:
  - Dispara bark de rechazo (`bark_stingy_refuse`) y pasa directamente a `Leaving` (el jugador queda libre de reaccionar como en el resto del juego).
- **Si decide SÍ pagar (`OfferingPayment`)**:
  - El auto permanece detenido en el carril durante una ventana de paciencia (propuesta: ~10–12 s, configurable).
  - Se activa un `DriverWindowPaymentInteractable` (implementa `IInteractable`) ubicado en la **ventanilla del conductor** (lado izquierdo del auto), junto con un elemento visual claro (mano/billete asomando o brillo/indicador de dinero en la ventanilla) y un bark breve (*"Tomá, maestro"*).
  - El jugador camina hasta la ventanilla, apunta y presiona `E`:
    - Se llama a `WalletSystem.AddMoney(finalTip, TransactionSource.ParkingTip)`.
    - Se dispara feedback de cobro (sonido de billetes/monedas, texto flotante `+$XX`, evento `ParkingTipCollectedEvent`).
    - El auto desactiva el interactable y pasa a `Leaving`.
  - Si se acaba la paciencia antes de que el jugador cobre: el auto guarda el dinero y pasa a `Leaving` sin acreditar nada.

### 5.6. Integración con sistemas existentes

- **`TrafficSpawner`**:
  - Los autos en `OwnerReturning`, `WaitingForExitGuide`, `GuidedExiting` y `OfferingPayment` siguen contando como activos en la cuadra, pero una vez en `OfferingPayment` ya liberaron su espacio en `CurbSpaceSolver`.
- **`ParkingDispatchController` y `ExternalFirstPersonParkController`**:
  - No se puede iniciar el estacionamiento de un auto nuevo mientras `CarExitGuideController.IsGuiding` sea `true` (y viceversa), evitando conflictos de cámara/input/prompts.
  - `MeleeCombatController` y `ExcretionController` chequean `CarExitGuideController.IsGuiding` igual que hoy chequean `ExternalFirstPersonParkController.IsActive`.
- **`GameBootstrap`**:
  - Registra/agrega `CarExitGuideController` en el `Player` y le inyecta `Wallet`, `FirstPersonController`, `Camera`, `InteractionRaycaster` y `ParkingDispatchController`, siguiendo exactamente el patrón actual de `ExternalFirstPersonParkController`.
- **Localización**:
  - Nuevas claves en `UI_Strings` y `Barks_Strings` (prompts de hacer salir, guía *"dale, dale"*, agarrar dinero en ventanilla, y barks de regreso/pago/paciencia agotada).

---

## 6. Decisiones tomadas por nuestra cuenta (para revisar) y qué queda al implementador

### Decisiones tomadas por nuestra cuenta (avisame si querés cambiar alguna)
1. **Tránsito durante `GuidedExiting` y `OfferingPayment`**: mientras el auto está saliendo del cordón, el tránsito que viene por el carril no frena preventivamente (así hay peligro real de choque si le das *"dale, dale"* cuando viene un auto); si el auto ya está en el carril en `OfferingPayment`, el tránsito frena detrás esos segundos mientras cobrás.
2. **Evento y feedback al estacionar (`ParkingCompletedEvent`)**: al estacionar se publica con `TipAmount = 0` y sin tirar `RefusePayChance` todavía; el sonido de monedas y el texto `+$XX` se disparan recién en `ParkingTipCollectedEvent` al cobrar en ventanilla.
3. **Salidas sin jugador (timeout/cancelación/KO del dueño)**: `CarAIController` reutiliza la curva 2D de `CarExitSession` en modo autónomo antes de pasar a `Leaving`, para que el auto no atraviese autos estacionados vecinos.
4. **Choque al estacionar (`ParkingGrade.Crashed`)**: saltea el ciclo de dueño y salida guiada, yéndose directo a `Leaving`.
5. **Paciencia por defecto**: ~15 s esperando en `WaitingForExitGuide`, ~10–12 s ofreciendo dinero en `OfferingPayment`, y ~15–20 s de despeje automático si el dueño fue noqueado.
6. **Ubicación de la ventanilla**: lado izquierdo del auto (asiento del conductor), con collider de interacción generoso para cobrar cómodamente.

### Queda a criterio del implementador
- Geometría exacta de la curva de salida (Hermite/Bezier o arcos de radio mínimo) y tuning fino de velocidades/aceleración de salida.
- Diseño exacto del prop visual del billete/mano en ventanilla y del indicador flotante de *"auto listo para salir"*.
- Estructura exacta de los tests EditMode (`CarExitSession`, evaluación final con cuidado/defensa/choque, timeouts de paciencia) y PlayMode (ciclo completo estacionar → dueño baja/vuelve → salida guiada → cobro en ventanilla).
