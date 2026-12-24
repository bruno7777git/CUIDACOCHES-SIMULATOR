# 05 — Cárcel Jugable Rápida y Garito de Apuestas Clandestinas

> **Hitos asociados:** **Hito 11** (Cárcel jugable) y **Hito 12** (Apuestas clandestinas)
> **Módulos Unity:** `Assets/_Project/Gameplay/Prison/`, `Assets/_Project/Gameplay/Gambling/`, `Assets/_Project/Scenes/Prison_01.unity`, `Assets/_Project/UI/`

---

## 1. Cárcel Jugable Rápida (`Hito 11`)

### 1.1 Principio Rector (Restricción Dura del Autor)
> **El juego NO trata sobre estar preso.** La cárcel debe ser una **parada corta, graciosa y con decisiones táctiles de 30 a 90 segundos reales como máximo** — nunca un castigo largo ni aburrido que saque al jugador de la calle.

### 1.2 Flujo de Transición (`PrisonSceneJailHandler : IJailFlowHandler`)
Se reemplaza el `QuickFineJailHandler` de V1 inyectando `PrisonSceneJailHandler` en `PlayerKoHandler` / `PoliceAI` sin tocar la lógica de arresto de V1:
1. **Carga Aditiva (`LoadSceneMode.Additive`) `[Propuesta del desarrollador]`:** cuando la policía te arresta (`HandleArrest(ArrestContext)`):
   - Se confiscan objetos ilegales/robados del inventario (`context.ConfiscateContraband`) y se suspende temporalmente el contenedor raíz de la ciudad (`CityWorldRoot.SetActive(false)`), preservando el **100% del estado vivo** de los 4 barrios, empleados, autos y reloj en memoria sin recargar la escena grande.
   - Se carga aditivamente la escena compacta **`Assets/_Project/Scenes/Prison_01.unity`** (`LoadSceneMode.Additive`) ubicada en un offset seguro y se transporta al jugador dentro de la celda.
   - **Guardado en disco `[Propuesta del desarrollador]`:** el arresto **no** escribe un guardado bloqueado adentro de la cárcel (el guardado en disco sigue ocurriendo al dormir y en "Guardar y Salir" del menú de pausa) para garantizar que nunca puedas quedar encerrado al recargar una partida.
2. **Escena `Prison_01.unity` (compacta y low-poly estilo *Schedule I*):**
   - Una celda con cucheta y puerta con reja, un pasillo corto con el **escritorio del guardia/comisario**, un **preso charlatán** en celda/patio chico y una **rejilla de ventilación / puerta trasera** para fuga. Todo a menos de 15 metros entre sí para cero tiempos muertos.
3. Al salir por cualquiera de las 4 vías, se descarga `Prison_01.unity`, se reactiva `CityWorldRoot` y se coloca al jugador en la puerta de la Comisaría del Barrio Urbano con el tiempo avanzado según la vía usada (sin sumar ingresos remotos de empleados durante el salto temporal).

### 1.3 Las 4 Salidas Posibles de la Cárcel

| # | Salida | Duración real | Cómo funciona | Costo / Consecuencia |
|---|---|---|---|---|
| **1** | **Pagar fianza / coima** | ~10 s | Hablás con el guardia (`[E] Pagar fianza`) y pagás al toque. | Multa proporcional al delito (`$80–$350` `[Propuesta]`). Salís limpio (0 estrellas) y solo pasan 2 horas del día. |
| **2** | **Cumplir condena (acelerada)** | ~15–45 s | Podés acostarte en la **cucheta** (`[E] Dormir condena`) para hacer avanzar el reloj rapidísimo y salir gratis, o hacer 1 actividad corta y boluda en el patio (levantar pesas para ganar `+15 XP`, trapear el piso) que descuenta tiempo de condena. | **$0 de multa**, salís limpio (0 estrellas), pero perdés 1 bloque horario (o amanecés al día siguiente si era de noche) y sube un poco hambre/abstinencia. Siempre garantiza salida sin quedarte trabado si no tenés plata. |
| **3** | **Escaparte** | ~30–60 s | Conseguís un **alambre/llave** adentro (ganándoselo a un preso en pelea corta, cambiándolo por cigarrillos/plata chica o encontrándolo escondido en el patio), esperás a que el guardia mire para otro lado y resolvés un **minijuego corto de fuga** (reutilizando la mecánica simple de ganzúa/barra de timing de Hito 10). | **$0 de multa y sin perder horas**, pero salís afuera con **1–2 estrellas de Marcado** por fuga (tenés que esquivar policía un rato). Si te agarra el guardia intentando fugar, te mete de vuelta a la celda y te suma un recargo pequeño de fianza/tiempo. |
| **4** | **Botonear / arreglo sucio** | ~15–20 s | Hablás con el guardia (`[E] Hacer arreglo`) y entregás un dato de un cuidacoches rival/amigo o le pasás un vicio/soborno menor para que te largue por atrás. | Salís gratis o casi gratis y rápido, pero **baja tu reputación callejera** (`-15` en tus cuadras o `-25` de relación con un cuidacoches NPC) y un rival puede venir a buscarte bronca afuera. |

---

## 2. Apuestas Clandestinas — Garito del Barrio Peligroso (`Hito 12`)

### 2.1 Ubicación, Interior Caminable Directo y Ambiente
- **Interior 3D caminable sin cortes:** situado en el **Barrio Peligroso** directamente dentro de `Neighborhood_01.unity`. El jugador **entra caminando de una** por la puerta principal desde la vereda (sin teletransporte ni pantalla de carga) a una sala clandestina compacta (~12 m × 10 m) que contiene físicamente la mesa de Blackjack, las 2–3 máquinas Tragaperras, iluminación turbia, un encargado en la entrada y una **puerta trasera física** que da al callejón de escape.
- Cartel luminoso exterior discreto bien orientado hacia la calle.
- Abierto principalmente **Tarde y Noche** (o 24 h en el Barrio Peligroso `[Propuesta del desarrollador]`, para no frustrar al jugador que fue caminando hasta allá).
- Todas las ganancias y pérdidas pasan por `WalletSystem` con **`TransactionSource.Gambling`**.
- **Riesgo ambiental (bajo y gracioso) `[Propuesta del desarrollador]`:** hay una chance baja (~5% por ronda si entraste con estrellas de Marcado o tras muchos turnos seguidos) de que la policía golpee la puerta principal en una mini-redada; tenés `8 s` para salir corriendo por la puerta trasera física hacia el callejón antes de que entren a cachear.

### 2.2 Juego 1: Blackjack (`BlackjackTableController`)
- **Acceso:** mesa física dentro del garito (`[E] Jugar Blackjack`), cámara/UI limpia sobre la mesa con estética HUD Croto (cartas gastadas, billetes sucios).
- **Reglas estándar simples y rápidas:**
  - Apuestas predefinidas ajustables (`$10`, `$25`, `$50`, `$100`, `$250`, `Todo` hasta tope de mesa `$500` `[Propuesta del desarrollador]`).
  - Mazo real barajado (As vale 1 u 11, figuras valen 10).
  - Acciones: **Pedir carta (`Hit`)**, **Plantarse (`Stand`)**, **Doblar (`Double`)** en la primera mano si tenés plata.
  - Croupier pide hasta `17` y se planta en `17+`.
  - **Pagos:** victoria `1:1` (`2x` lo apostado), Blackjack natural (`21` en 2 cartas) `3:2` (`2.5x`), empate devuelve apuesta.
- **Lógica 100% pura en C# (`BlackjackEngine`)** desacoplada de UI para poder testear cada regla (As suave/duro, bust, natural 21, empate, banca) con tests EditMode.

### 2.3 Juego 2: Tragaperras / Slots (`SlotMachineController`)
- **Acceso:** 2 o 3 máquinas físicas dentro del garito (`[E] Tirar palanca`), con sonido táctil de rodillos y luces parpadeantes.
- **Reglas simples y adictivas `[Propuesta del desarrollador]`:**
  - 3 rodillos con símbolos callejeros/crotos (ej. `Limón/Birra`, `Pucho`, `Auto`, `Llave Valet`, `Billete`, `777 Croto`).
  - Apuesta configurable (`$5`, `$10`, `$25`, `$50`).
  - **Tabla de premios (RTP ~92–95% para ser entretenida sin romper la economía):**
    - 2 símbolos iguales de valor medio: devuelve `1x`–`1.5x`.
    - 3 símbolos comunes iguales: `4x`–`8x`.
    - 3 `Billete`: `15x`.
    - 3 `777 Croto` (Jackpot): **`40x`** + sonido loco + luces.
- **Lógica pura en C# (`SlotMachineEngine`)** con tabla de pesos configurable vía `SlotMachineConfigSO`, lista para agregar más máquinas o juegos futuros bajo una interfaz común `IGamblingGame`.

---

## 3. Eventos y Tests Esperados del Módulo

- **Interfaces y Eventos nuevos:**
  - `IGamblingGame` en `Cuidacoches.Core.Interfaces` (para extensibilidad futura: dados, quiniela, partidos).
  - `PrisonEnteredEvent(ArrestReason reason, int bailCost, float sentenceSeconds)`
  - `PrisonExitedEvent(PrisonExitMethod method, int paidAmount, int hoursLost, int wantedStarsOnExit)`
  - `GamblingRoundResolvedEvent(string gameId, int betAmount, int payoutAmount)`
- **Criterios de verificación (EditMode Tests):**
  - `PrisonFlowState` soporta las 4 salidas (`Bail`, `ServeSentence`, `Escape`, `Snitch`), garantizando que ninguna requiera más de `90 s` y que `ServeSentence` siempre permita salir con `$0`.
  - Escapar exitoso sale con `WantedStars > 0`; pagar fianza o cumplir condena limpia `WantedStars` a `0`; botonear aplica penalización de reputación/relación.
  - `BlackjackEngine`: manejo correcto de As (`11` -> `1`), bust > `21`, Blackjack `3:2`, dealer stand en `17`, push/empate y validación de saldo.
  - `SlotMachineEngine`: validación de apuesta/saldo, cálculo exacto de pagos para 2 iguales, 3 iguales y Jackpot, y registro de `TransactionSource.Gambling` en `WalletSystem`.
