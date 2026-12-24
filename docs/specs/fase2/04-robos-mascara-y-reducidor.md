# 04 — Robo de Autos (Guantera y Radio), Robo a Personas, Máscara y Kiosco Reducidor

> **Hito asociado:** **Hito 10**
> **Módulos Unity:** `Assets/_Project/Gameplay/Crime/`, `Assets/_Project/Gameplay/Vehicles/`, `Assets/_Project/Gameplay/AI/`, `Assets/_Project/Gameplay/Economy/`, `Assets/_Project/UI/`

---

## 1. Propósito del Módulo

Sumar el loop criminal callejero con riesgo/recompensa claro, aprovechando todos los hooks ya previstos en V1 (`IVehicleLockpickMinigame`, `GearSlot.FaceMask`, `CrimeCommittedEvent.CulpritMasked`, `PlayerRecognitionState`) y conectándolo directo con el **Inventario** (Hito 7) y el **Barrio Peligroso** (Hito 8).

---

## 2. Robo a Autos Estacionados (Saqueo de Interior)

> **Regla fija:** el jugador **no puede encender ni manejar** un auto robado. Entrar al auto es únicamente para revisar y saquear su interior.

### 2.1 Requisitos y Entrada (`VehicleBreakInController`)
- **Objetivo:** cualquier auto en estado `Parked` (en cualquier barrio; los del Barrio de los Ricos tienen mejor botín pero más riesgo de alarma/policía).
- **Herramienta requerida:** llevar al menos **1 Ganzúa** (`item_lockpick`, comprable en la Feria, Contacto o Kiosco del Barrio Peligroso `[Propuesta del desarrollador]`) y **seleccionarla en la hotbar**.
- **Desambiguación de controles `[Propuesta del desarrollador]`:**
  - Con **Ganzúa seleccionada en hotbar** mirando un auto estacionado: **`[F] Forzar puerta (Ganzúa)`** (pausa el rayado de autos mientras la ganzúa está en mano).
  - **Sin Ganzúa seleccionada** mirando un auto estacionado: mantener **`[F]`** sigue rayando el auto como en V1 (`CarKeyingController`), y **`[E]`** queda libre para Valet/limpieza.

### 2.2 Minijuego de Ganzúa (`SimpleLockpickMinigame : IVehicleLockpickMinigame`)
- **Diseño (medio fácil y rápido, ~4–8 segundos):**
  - Una barra horizontal sencilla estilo HUD Croto con una **zona verde** (tamaño cómodo; un poco más angosta en autos del Barrio de los Ricos) y un puntero que rebota de lado a lado `[Propuesta del desarrollador]`.
  - Hay que acertar **2 o 3 pernos** pulsando `LMB` / `Space` dentro de la zona verde.
  - **Fallo:** hace ruido metálico, consume durabilidad/1 ganzúa al fallar 2 veces y tiene chance de disparar la **alarma del auto** (atrayendo testigos y policía).
  - **Éxito:** la puerta se destraba con un *clack* y la cámara del jugador pasa limpiamente al **asiento interior del auto** (modo `CarInteriorLoot`, sin control de motor ni conducción).

### 2.3 Interior del Auto: Guantera y Radio (`CarInteriorLootState`)
Cada auto estacionado genera una sola vez su contenido interior al spawnear (persistente mientras sigue estacionado), con **exactamente dos puntos interactuables** dentro de la cabina:
1. **Guantera (a la derecha):** `[E] Revisar guantera`.
   - Puede contener: efectivo suelto (`$15–$120`), un objeto robable (`Reloj barato`, `Celular viejo`, `Lentes de sol`, `Reloj de lujo` en Barrio Rico), un consumible/vicio menor, o **estar vacía**.
2. **Radio / Estéreo (al centro del tablero):** `[E] Arrancar radio` (toma ~1.8 s de palanca con sonido táctil).
   - Puede estar presente (`Radio común` o `Estéreo premium` en Barrio Rico) o **faltar / estar vacía** (auto viejo sin estéreo).
- **Distribución realista:** un auto puede tener **guantera + radio**, **solo guantera**, **solo radio** o **nada en ambos** (probabilidades ajustadas por tier de auto/barrio; autos del Barrio de los Ricos rara vez vienen vacíos `[Propuesta del desarrollador]`).
- **Salida:** pulsás `Esc` o `E` mirando la puerta para bajarte inmediatamente a la vereda.
- **Riesgo criminal:**
  - Forzar la puerta o arrancar la radio emite `CrimeCommittedEvent(CrimeType.CarTheft, pos, "Player", visibilityRadius, culpritMasked)`.
  - Si el auto está en una cuadra propia y un conductor/testigo te ve, además perdés reputación en esa cuadra.

---

## 3. Robo a Personas (Asalto Callejero)

### 3.1 Requisitos Obligatorios
- **Arma equipada en mano:** **sí o sí** debés tener un arma seleccionada y equipada en la hotbar (sirve cualquier arma melee como botella rota, palo, faca, fierro o un arma de fuego si existe; **con los puños vacíos no aparece la opción de asaltar**).
- **Víctimas válidas:** peatones civiles (`PedestrianAI`) que no estén KO ni huyendo.

### 3.2 Flujo del Asalto (`PedestrianMuggingController`)
1. Acercándote a un peatón civil no hostil (`<= 3.2 m`) con un arma equipada en mano aparece el prompt **`[F] Asaltar`**. **Desambiguación de controles `[Propuesta del desarrollador]`:** mientras apuntás con arma a un civil no hostil en rango, `[F]` ejecuta el asalto y suprime temporalmente el empujón de `MeleeCombatController`; sin arma equipada o una vez iniciado el combate, `[F]` vuelve a empujar normalmente como en V1.
2. Al disparar el asalto, tu personaje amaga/apunta con el arma y larga un bark (*"¡Quietito, dame todo!"*) mientras el peatón reacciona en ~1 segundo según su perfil y barrio:
   - **Se entrega (~45–60% en Urbano/Ricos, ~30% en Peligroso):** levanta las manos asustado y te suelta plata en efectivo (`$20–$180` según barrio) y/o un objeto robable (`Billetera`, `Celular`, `Cadena`).
   - **Se niega y te pelea (~15–25% en Urbano, ~45% en Peligroso):** te putea (*"¿A quién le venís a robar, gil?"*) y pasa a combate melee contra vos.
   - **Sale corriendo (~25–30%):** grita (*"¡POLICÍA! ¡ME QUIEREN ROBAR!"*) y corre a máxima velocidad alertando a cualquier testigo o policía en un radio amplio (`22 m`).
3. Emite `CrimeCommittedEvent(CrimeType.Mugging, pos, "Player", visibilityRadius, culpritMasked)`.

---

## 4. Sistema de Máscara y Estado "Marcado" (`PlayerRecognitionState`)

Aprovecha y expande el hook `GearSlot.FaceMask` y `PlayerRecognitionState` ya creados en V1:

### 4.1 Ponerse y Sacarse la Máscara
- Las máscaras (ej. **Pasamontañas croto**, **Pañuelo de cara**, **Máscara de payaso boluda** `[Propuesta del desarrollador]`) se compran en la Feria o en el Barrio Peligroso y van al slot `GearSlot.FaceMask`.
- Tecla rápida **`M`** (o desde el panel de Inventario) para ponértela / sacártela.
- **Regla de visibilidad:**
  - Mientras llevás máscara puesta en público cerca de policía, la policía sospecha y te pide que te la saques / te cachea más fácil `[Propuesta del desarrollador]`.
  - Si un policía o testigo **te ve justo en el momento de ponértela o sacártela**, cuenta como que te reconoció igual.

### 4.2 Estado "Marcado" (Estilo Estrella de GTA) y Regla de Testigos
- **Requisito estricto de testigo visual `[Propuesta del desarrollador]`:** se corrige `CrimeWitnessRouter` de V1 (que registraba crímenes incluso con 0 testigos) y se agrega `PerceptionSensor` a `PedestrianAI`. **Solo** quedás marcado si un testigo (policía, peatón o víctima de asalto) te **ve visualmente la cara descubierta** cometiendo un delito (o si se dispara una alarma y alguien llega a verte antes de escapar). Si forzás un auto vacío de noche **sin testigos** y sin alarma, no sumás estrellas mágicamente.
- **Alcance unificado `[Propuesta del desarrollador]`:** todos los emisores de crímenes graves (V1 y Fase 2: `CarTheft`, `Mugging`, `Assault`, `CivilianAssault`, `PoliceAssault`, `Vandalism`, `PrisonEscape`) consultan `PlayerEquipmentState.IsMasked` y reportan al `PlayerRecognitionState` unificado (reemplazando el `WantedLevel` aislado por oficial de V1).
- **Robar / delinquir SIN máscara ante testigos (o ser visto destapándote):**
  - Activa el estado **Marcado** (`RecognitionLevel`: `1` a `3` estrellas según gravedad/reincidencia) en `PlayerRecognitionState`.
  - Se muestra un **indicador claro de estrellas / marca policial** arriba a la derecha en el HUD Croto.
  - **Efecto:** cualquier policía que entre en línea de visión te reconoce al instante (aunque ya no estés robando en ese momento) y te persigue para arrestarte.
  - **Cómo se limpia la marca `[Propuesta del desarrollador]`:**
    1. Evitar a la policía durante un tiempo de enfriamiento (ej. 1 bloque horario completo o dormir en tu carpa al final del día reduce estrellas).
    2. Caer arrestado y salir de la cárcel (limpia las estrellas al cumplir/pagar).
    3. Sobornar/arreglar en el Contacto del Barrio Peligroso (opcional para estrellas altas).
- **Robar CON máscara:**
  - Si un testigo ve el robo, la policía acude igual a investigar la zona donde ocurrió el delito (alerta local temporal de `~25 s`).
  - Si escapás fuera de la línea de visión policial y te **sacás la máscara (`M`)**, **NO quedás marcado**: podés pasar caminando al lado de un policía dos cuadras más allá sin que te reconozca.

---

## 5. Kiosco Reducidor en el Barrio Peligroso

- Ubicado en una esquina del **Barrio Peligroso** (con cartel luminoso bien orientado hacia la calle).
- Usa la **UI de Tiendas** del Hito 7 con `AcceptsStolenGoods = true`.
- **Qué compra:** todos los objetos `IsStolenGoods == true` (radios comunes, estéreos premium, relojes, celulares, billeteras, lentes, cadenas) pagando efectivo inmediato (`TransactionSource.FenceSale`).
- **Qué vende `[Propuesta del desarrollador]`:** ganzúas, máscaras (pasamontañas/pañuelo), armas callejeras baratas (faca/fierro) y algún vicio.
- **Riesgo de llevar botín encima:** todos los ítems `IsStolenGoods` cuentan como ilegales ante un cacheo policial (`FriskCheck`) — si te arrestan antes de llegar al kiosco reducidor, la policía te los confisca.

---

## 6. Eventos y Tests Esperados del Módulo

- **Enums y Eventos nuevos:**
  - `CrimeType.Mugging`, `ItemCategory.StolenLoot`, `TransactionSource.FenceSale`.
  - `CarLootedEvent(string carId, bool lootedGlovebox, bool lootedRadio, int cashFound)`
  - `PedestrianMuggedEvent(string npcId, MuggingOutcome outcome, int cashTaken)`
  - `PlayerMarkedStateChangedEvent(int wantedStars, bool isMasked)`
- **Criterios de verificación (EditMode Tests):**
  - No se puede iniciar robo de auto sin ganzúa, y dentro del auto nunca se activa conducción/encendido.
  - Un auto no puede ser saqueado dos veces en la misma guantera o misma radio; soporta las 4 combinaciones (ambos, solo guantera, solo radio, ninguno).
  - No se puede iniciar robo a peatón sin arma equipada en `PlayerEquipmentState`.
  - Las 3 reacciones del peatón (entrega, pelea, fuga) ejecutan sus efectos y eventos correctamente.
  - Robar sin máscara incrementa `WantedStars` en `PlayerRecognitionState`; robar con máscara y quitársela fuera de vista mantiene `WantedStars == 0`.
  - El Kiosco Reducidor acepta y paga ítems `IsStolenGoods` mientras el Almacén común los rechaza.
