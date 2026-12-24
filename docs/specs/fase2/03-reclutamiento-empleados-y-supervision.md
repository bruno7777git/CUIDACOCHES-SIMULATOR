# 03 — Reclutamiento de Indigentes, Empleados Cuidacoches y Supervisión Activa

> **Hito asociado:** **Hito 9**
> **Módulos Unity:** `Assets/_Project/Gameplay/Empire/`, `Assets/_Project/Gameplay/AI/`, `Assets/_Project/Core/Interfaces/`, `Assets/_Project/UI/BurnerPhoneUI.cs`

---

## 1. Propósito del Módulo

Permitir al jugador escalar de un solo cuidacoches a jefe de varias cuadras a lo largo de los 4 barrios **sin perder la gracia callejera ni convertir el juego en un "idle clicker" sin esfuerzo**.

El ciclo completo tiene tres patas físicas:
1. **Reclutar indigentes en la calle y parques** (algunos aceptan, otros te mandan a cagar).
2. **Asignarlos a tus cuadras**, donde los ves estacionar autos de verdad cuando estás cerca y simulan ingresos cuando estás lejos.
3. **Caerles de sorpresa a supervisarlos** porque pueden ponerse vagos o afanarte parte de las ganancias.

---

## 2. Reclutamiento Callejero de Indigentes (`HomelessRecruitAI`)

### 2.1 Dónde Aparecen
- En plazas/parques, bancos, esquinas y puertas cerradas de los 4 barrios hay **NPCs Indigentes** (`NpcRole.Homeless` nuevo en `CoreEnums`) haciendo vida de calle (sentados, caminando despacio, revolviendo tachos o charlando).
- Se reponen pocos nuevos cada día si ya reclutaste o espantaste a los de un parque (`cap` controlado para no saturar).

### 2.2 Interacción de Reclutamiento (`[E] Ofrecer laburo`)
Al hablar con un indigente se muestra una interacción directa (sin árboles de diálogo largos):
- **Rechazo ("te mandan a cagar"):** una proporción real (~40–50% `[Propuesta del desarrollador]`) rechaza trabajar para vos con barks callejeros en ES/EN (*"¿Laburar? Tomatelas gil"*, *"Andá a laburar vos, yo estoy piola acá"*, *"Ni en pedo te cuido autos"*). Queda en cooldown o marcado como `Refused`.
- **Aceptación:** el resto acepta trabajar para vos bajo un trato simple:
  - **Costo inicial / sueldo diario:** un pequeño adelanto simbólico o comisión porcentual sobre lo que recaudan (por defecto: **se quedan con el 35% de lo que juntan y te guardan el 65%**, o sueldo fijo bajo `$25/día` `[Propuesta del desarrollador]`).
  - **Perfil oculto al contratar (`WorkerPersonality`):** al reclutarlos solo ves una pista vaga en su frase, pero sus verdaderas mañas se descubren trabajando:
    - **Laburador (`Reliable`):** estaciona rápido, casi nunca se tira a vago y te entrega toda la caja.
    - **Medio Vago (`Slacker`):** cuando no estás cerca (o tras un rato) deja de estacionar autos y se pone a sentarse, fumar, tomar o boludear, bajando muchísimo la recaudación real de esa cuadra.
    - **Mano Larga / Choro (`Skimmer`):** labura normal, pero **se guarda entre el 25% y el 50% de tu plata** y te declara menos ganancias cuando vas a cobrarle.
    - **Pesado / Peleador (`Tough`) `[Propuesta del desarrollador]`:** cobra un poco más de comisión, pero defiende muy bien los autos de ladrones en el Barrio Peligroso.

---

## 3. Trabajo Físico vs. Simulación Remota

### 3.1 Cuando Estás Cerca (Barrio Activo, `<= 95 m`) — `HiredWorkerAI`
- El empleado asignado a una `StreetZone` **está físicamente parado y caminando por esa cuadra** (usando el modelo de cuidacoches con chaleco + `NpcAnimatorBridge`).
- Cuando un `CarAIController` llega a su cuadra en estado `Approaching`/`WaitingForSpot`:
  - Si el empleado está en estado **`Working`**: camina hacia el auto, hace animación de guía (`IsWorking = true`) y ejecuta el estacionamiento automático del auto en un hueco libre de `StreetZone.CurbSolver`, cobrando la propina del conductor y sumándola a su **caja interna (`WorkerLedger.ActualCashCollected`)**.
  - Si el empleado está en estado **`Slacking` (vagueando)**: ignora los autos que esperan (los autos se impacientan y se van sin pagar!) mientras el empleado está sentado en el cordón, apoyado en la pared o fumando/tomando (`IsHangout = true`).
  - Si aparece un ladrón (`CarThiefAI`) en su cuadra: un empleado `Working` intenta interceptarlo (especialmente `Tough`); un empleado `Slacking` mira para otro lado y el celular te manda alerta.

### 3.2 Cuando Estás Lejos (Barrio Remoto, `> 95 m`) — `IStreetIncomeSimulator`
Se implementa el contrato `IStreetIncomeSimulator` previsto en V1:
- Cada tick de simulación remota (ej. cada `10 s` de juego real) calcula para cada cuadra con empleado asignado:
  - **Autos esperados** según el `NeighborhoodConfigSO` (ej. multiplicador alto si es Día de Estadio o noche en Barrio Peligroso).
  - **Autos realmente estacionados** según si el empleado estuvo `Working` o cayó en estado `Slacking`.
  - **Caja real vs. Caja declarada:** si el empleado es `Skimmer`, desvía una fracción (`SkimmedCash`) a su bolsillo oculto y solo reporta `DeclaredCash`.
- Cuando entrás de nuevo al barrio (`<= 95 m`), el empleado reaparece físicamente en la cuadra reflejando su estado real actual (¡así que podés **agarrarlo in fraganti** sentado boludeando cuando caés de sorpresa!).
- **Regla anti-exploit (solo tiempo real jugado) `[Propuesta del desarrollador]`:** `IStreetIncomeSimulator` **solo corre durante tiempo real jugado** — se pausa durante saltos discretos de tiempo (dormir en la carpa o cumplir condena en la cárcel) para evitar exploits de dormir en bucle para imprimir dinero gratis.
- **Defensa territorial contra invasiones:** durante una invasión rival (Doc 02 §2.3), un empleado `Working` (y especialmente `Tough`) defiende la cuadra; un empleado `Slacking` deja pasar a los rivales, exponiendo la cuadra a perder su propiedad (`OwnerId` revierte al rival) si el jugador no llega a tiempo tras la alerta del celular.

---

## 4. Supervisión Activa: Chequear, Auditar, Apurar y Rajar

Este es el corazón jugable del manejo de empleados:

### 4.1 Detectar Problemas (Pistas Claras, No Adivinanza)
1. **Verlo con tus propios ojos:** llegás a tu cuadra y ves autos esperando con el indicador `P` mientras tu empleado está tirado tomando birra o boludeando.
2. **Auditar las ganancias (`WorkerLedger`):** al hablar con el empleado (`[E] Revisar / Cobrar`) o mirar el reporte en la app **Equipo** del celular descartable, ves dos datos clave:
   - **Recaudación que declara entregarte** (ej. `$45`).
   - **Tráfico real que pasó por esa cuadra hoy** (ej. *"Pasaron ~18 autos · esperado ~$180"*).
   - Si el tráfico fue alto pero te entrega monedas, sabés al instante que **o no estuvo laburando o te está afanando**.

### 4.2 Acciones de Supervisión al Hablar con el Empleado (`[E]`)
Al acercarte a un empleado tuyo se abre una barra/menú radial o panel corto de 4 acciones directas:
1. **Cobrar caja:** te entrega su `DeclaredCash` (`TransactionSource.WorkerIncome`).
2. **Apurarlo / Retarlo ("¡Ponete a laburar!"):**
   - Si estaba `Slacking`, lo obligás a volver inmediatamente a estado `Working` y le reduce la chance de vaguear durante los próximos `1–2` bloques horarios `[Propuesta del desarrollador]`.
   - Si estaba laburando bien y lo puteás igual, baja un poco su lealtad/moral.
3. **Revisarlo / Reclamarle la plata robada ("¿Dónde está el resto?"):**
   - Si realmente te estaba afanando (`SkimmedCash > 0`): lo apretás y podés recuperar el dinero robado (según su temperamento: te lo devuelve asustado o se retoba y te tenés que agarrar a las piñas para sacárselo + recuperar tu plata).
   - Si lo acusás falsamente (`SkimmedCash == 0`): se enoja fuerte y puede renunciar o putearte.
4. **Reasignar cuadra o Despedir:** moverlo a otra cuadra tuya (ej. mandarlo al Barrio del Estadio un día de partido) o rajarlo para liberar el puesto y buscar a otro indigente.

### 4.3 Capacidad Máxima de Empleados `[Propuesta del desarrollador]`
- Hasta **1 empleado por cuadra propia** (o 2 en cuadras grandes del Estadio si se desbloquea por progresión), con un máximo cómodo de **1 empleado por cada cuadra que poseas** (hasta 8 empleados si tenés todas las cuadras extra, ya que vos laburás la tuya o patrullás el imperio).

---

## 5. Integración con el Celular Descartable (`BurnerPhoneUI`)

Se agrega (o integra dentro de `Map`/`Stats`) una vista compacta de **Empleados (`Crew`)** en el celular:
- Lista tus empleados contratados, en qué cuadra están, cuánto dinero tienen acumulado declarado, el tráfico estimado de su cuadra y alertas (*"Autos yéndose sin estacionar en Cuadra Peligroso 1"*).
- Desde el celular podés **reasignar** o **despedir**, pero **cobrar, apurar in fraganti y reclamar plata robada requiere ir físicamente** a la cuadra (reforzando recorrer la ciudad).

---

## 6. Eventos y Tests Esperados del Módulo

- **Interfaces y Eventos nuevos:**
  - `IStreetIncomeSimulator` en `Cuidacoches.Core.Interfaces`.
  - `WorkerHiredEvent(string workerId, string assignedZoneId)`
  - `WorkerFiredEvent(string workerId, string zoneId)`
  - `WorkerCollectedEvent(string workerId, int declaredPaid, int skimmedRecovered)`
  - `WorkerSlackDetectedEvent(string workerId, string zoneId)`
- **Criterios de verificación (EditMode Tests):**
  - Reclutamiento respeta rechazo vs aceptación y no permite volver a contratar a un NPC que te mandó a cagar durante su cooldown.
  - `StreetIncomeSimulator` genera diferencias medibles entre `Reliable`, `Slacker` (menos autos estacionados) y `Skimmer` (`SkimmedCash > 0` mientras declara menos).
  - Apurar a un empleado `Slacking` lo devuelve a `Working` y suprime la vagancia temporalmente.
  - Reclamar plata robada recupera `SkimmedCash` (o dispara confrontación) cuando hubo afano, y penaliza lealtad si fue acusación falsa.
  - Cobrar vacía `DeclaredCash` y suma a `WalletSystem` con `TransactionSource.WorkerIncome`.
