# 01 — Arreglos de Calle V1, Inventario Visible, Equipamiento y UI de Tiendas

> **Hito asociado:** **Hito 7** (Base jugable de Fase 2)
> **Módulos Unity:** `Assets/_Project/UI/`, `Assets/_Project/Gameplay/Economy/`, `Assets/_Project/Gameplay/Player/`, `Assets/_Project/Gameplay/AI/`, `Assets/_Project/Gameplay/Vehicles/`, `Assets/_Project/Scenes/Neighborhood_01.unity`

---

## 1. Propósito del Módulo

Antes de expandir el mundo a 4 barrios y sumar robos, empleados o cárcel, este bloque resuelve cuatro problemas concretos detectados al jugar V1:
1. Los autos que buscan estacionar no se distinguen visualmente a primera vista.
2. Los NPCs civiles y cuidacoches quedan quietos (solo la policía patrulla).
3. Los carteles luminosos (`TextMesh`) de los locales están rotados 180° y se leen espejados desde la calle.
4. No existe interfaz visual de **Tiendas** ni de **Inventario/Hotbar**, por lo que comprar descuenta plata a ciegas y los ítems no consumibles (armas, máscaras, ganzúas) no se pueden equipar ni vender.

---

## 2. Arreglos de Calle V1

### 2.1 Indicadores sobre Autos que Buscan Estacionar (`CarParkingIndicator`)
- **Componente nuevo:** `CarParkingIndicator` adjunto al prefab/root del vehículo (`Car_Compact`, `Car_Sedan`, `Car_SUV`), escuchando el estado de `CarAIController`.
- **Cuándo se muestra:**
  - Visible únicamente cuando `CarAIController.State` es `Approaching` o `WaitingForSpot` (es decir, el auto está buscando estacionar o esperando señal del cuidacoches).
  - Se oculta automáticamente apenas pasa a `Aligning`, `AutoParking`, `ValetActive`, `GuidedReversing`, `Parked`, `Leaving` o `Despawned`.
- **Diferenciación visual `[Propuesta del desarrollador]`:**
  - Auto normal (guía manual o Auto-Park): cartelito flotante limpio con **`P`** (color amarillo/ámbar, suave flotación vertical `±0.12 m` y billboard hacia `Camera.main`).
  - Auto con oferta de Valet (`IsValetOffered == true`): ícono/texto **`P · LLAVES`** (o ícono de llave verde neón) para que el jugador identifique al instante qué auto ofrece Valet.
  - Auto en semáforo esperando limpieza (`AtTrafficLight == true`): no muestra el indicador de estacionamiento; puede mostrar un micro-ícono de gota/trapo cuando el semáforo está en rojo `[Propuesta del desarrollador]`.
- **Legibilidad:** escala acotada y visibilidad máxima a `28 m` para no ensuciar el horizonte en el mapa de 4 barrios.

### 2.2 Movimiento y Vida Real para NPCs (Civiles y Cuidacoches)
- **Diagnóstico real del código actual:** `NpcBrain.TickPatrol()` solo mueve al NPC si alguien lo invoca en `Update()` y si `patrolPoints` tiene waypoints asignados. Hoy `PoliceAI` sí llama a `TickPatrol()`, pero:
  - Los NPCs civiles no tenían un controlador de caminata urbana activo con ruta de vereda.
  - `CuidacochesAI` cuando no está en combate quedaba en estado quieto sin patrullar su cuadra ni alternar entre caminar y quedarse vigilando/descansando.
- **Solución:**
  1. **`PedestrianAI` (nuevo o completado sobre `NpcBrain` + `Damageable`):**
     - Camina continuamente por circuitos de waypoints de vereda (`patrolPoints`) con pequeñas pausas aleatorias de `1.5–4.0 s` en esquinas/vidrieras (`[Propuesta del desarrollador]`).
     - Si `NpcBrain` no tiene `patrolPoints` asignados manualmente en escena, genera automáticamente un circuito local de 3–4 puntos sobre la vereda alrededor de su posición inicial (fallback anti-NPC-estatua).
     - Reacciona ante agresiones (`Flee` o `Combat` según agresividad del barrio) y alimenta `NpcAnimatorBridge` (`Speed > 0.1f` reproduce animación de caminata).
  2. **`CuidacochesAI` (actualización):**
     - Cuando no está en combate ni KO, ejecuta una rutina viva: camina entre puntos de su `defendedZone` (si tiene zona asignada) o entre `patrolPoints` locales, haciendo pausas de `3–6 s` en estado `WorkStreet` (animación de trabajo) o `Hangout` (si es amigo).
     - Si el jugador se acerca a un rival dentro de su zona defendida, el rival lo encara y camina hacia él en advertencia antes de pelear.
  3. **Verificación en escena:** todos los NPCs presentes en `Neighborhood_01.unity` (civiles, rivales y amigos) reciben rutas válidas de vereda y se valida con test/chequeo que ninguno quede con velocidad 0 permanente durante la simulación.

### 2.3 Orientación Correcta de Carteles Luminosos
- **Diagnóstico real del código actual:** `Sign_Contacto`, `Sign_Feria`, `Sign_Comisaria`, `Sign_Boliche` (y cualquier cartel `TextMesh` / `TMP` de locales como Almacén/Cafetería/Kiosco/Garito) tienen el eje `+Z` apuntando hacia el jugador; en Unity `TextMesh` renderiza el texto legible mirando hacia `-Z`, por lo que aparecen dados vuelta/espejados.
- **Solución:**
  - Rotar 180° en el eje Y local todos los objetos `Sign_*` existentes en `Neighborhood_01.unity` para que su cara frontal apunte hacia la calle/vereda desde donde camina el jugador.
  - Crear un componente auxiliar `StreetSignBoard` (o helper de validación Editor) que garantice orientación correcta hacia la calle para todos los carteles nuevos de los 4 barrios (Cafetería, Estadio, Boliches, Kiosco Reducidor, Garito, Tiendas de Barrio Rico) y permita testear en EditMode que el vector `-forward` del cartel apunta hacia la calzada/punto de vista del jugador.

---

## 3. Inventario Visible, Hotbar Croto y Equipamiento

### 3.1 Modelo de Datos Extendido (`InventoryBag` + `PlayerEquipmentState`)
Se extiende el `InventoryBag` existente (sin romper tests V1) y se agrega `PlayerEquipmentState`:
- **Hotbar activa (slots 0..5, ampliables hasta 8 con mochila/habilidades):**
  - Soportan cualquier `ItemSO`: consumibles (`Food`, `Drink`, `Vice`), armas (`Weapon`), herramientas (`Lockpick` / bidón de nafta), equipo equipable (`Gear`: máscara, linterna, chaleco, abrigo) y **objetos robados vendibles** (`ItemCategory.StolenLoot` nuevo en `CoreEnums`).
  - Se selecciona el slot activo con teclas `1–6` (o rueda del mouse `Scroll`), resaltando el slot en pantalla.
  - **Uso contextual del slot seleccionado:**
    - Si es **Consumible**: pulsar `LMB` / `F` o volver a pulsar su tecla rápida lo consume (manteniendo compatibilidad con el flujo rápido de V1) `[Propuesta del desarrollador]`.
    - Si es **Arma**: pasa a estar **equipada en mano** (`EquippedWeapon`), actualizando `MeleeCombatController` (daño, alcance, durabilidad/usos si aplica) y habilitando la acción de **amenazar/robar peatones** (Hito 10). Mostrar modelo simple en mano (o indicador claro en la hotbar).
    - Si es **Ganzúa**: al seleccionarla como slot activo en la hotbar, cambia la acción contextual **`[F]`** sobre autos estacionados de *rayar auto* a **`[F] Forzar puerta (Ganzúa)`** (sin ganzúa seleccionada, mantener `[F]` sigue rayando autos como en V1, evitando cualquier choque con `[E]` de Valet/limpieza) `[Propuesta del desarrollador]`.
    - Si es **Equipo (`GearSlot`)** como `FaceMask`: al usarlo desde hotbar o panel de inventario se equipa/desequipa en el slot de equipo correspondiente.
- **Slots de Equipo dedicados (`PlayerEquipmentState`):**
  - `FaceMask` (máscara puesta/sacada — alternable rápido con tecla `M` o desde inventario; al tenerla puesta se muestra un sutil borde/ícono de máscara en el HUD Croto `[Propuesta del desarrollador]`).
  - `Vest`, `Coat`, `Flashlight`, `Rag` (reflejando equipo comprado en Feria/Almacén).
  - `ActiveWeaponSlotIndex` (índice del arma actualmente empuñada, o `-1` = puños).
- **Nuevos campos en `ItemSO` `[Propuesta del desarrollador]`:**
  - `Sprite Icon` (opcional con fallback de etiqueta/color por categoría para nunca verse vacío).
  - `int SellValue` (precio de venta en el Kiosco Reducidor o tiendas).
  - `bool IsStolenGoods` (true para radios, relojes, billeteras y botín de guantera/peatones; solo se venden en el Kiosco Reducidor y son confiscables si la policía te cachea).

### 3.2 HUD Croto — Hotbar Siempre Visible (`HotbarHudView`)
- **Ubicación:** franja inferior centrada, compacta (6 cajas estilo cartón/cinta sucia coherentes con los assets `hud_cardboard_*` de V1), sin tapar la vista en 1ra persona.
- **Cada slot muestra:**
  - Número de tecla (`1`..`6`).
  - Ícono o sigla legible + nombre corto del slot seleccionado arriba de la barra (se desvanece tras `2 s` para mantener pantalla limpia `[Propuesta del desarrollador]`).
  - Cantidad apilada (`x3`) en esquina inferior derecha.
  - Borde resaltado en el slot activo (y marca roja sutil si el ítem es ilegal/robado).
- **Indicador de Máscara / Arma activa:** micro-badge discreto junto a la hotbar cuando llevás máscara puesta o arma en mano.

### 3.3 Panel de Inventario y Carpa (`InventoryPanelUI`)
- **Apertura:** tecla `I` (o `Tab` si se elige pestaña dedicada, manteniendo `Tab` para el Celular para no romper costumbre de V1 -> **`I` abre Inventario/Mochila** `[Propuesta del desarrollador]`). Libera cursor, pausa rotación de cámara (no congela obligatoriamente el mundo para mantener tensión callejera, o pausa suave según convenga `[Propuesta del desarrollador]`).
- **Secciones:**
  1. **Mochila / Hotbar:** lista/grilla de slots con nombre localizado, descripción, categoría, peso/stack, precio estimado de venta y botones rápidos: `Usar / Equipar`, `Tirar`, `Mover a Carpa` (cuando se abre desde la carpa).
  2. **Equipo puesto:** `Arma en mano`, `Máscara`, `Chaleco`, `Abrigo`, `Linterna`, `Trapo`.
  3. **Stash de la Carpa (modo Carpa):** al interactuar con la carpa (`[E] Abrir Stash`), se abre el mismo panel en doble columna (`Mochila <-> Stash de Carpa` + `Guardar/Retirar plata`), reemplazando la interacción ciega de V1.

---

## 4. UI de Tiendas y Kiosco Reducidor (`ShopPanelUI`)

Reemplaza la compra a ciegas de `ShopQuickBuyHandler` (manteniendo compatibilidad de teclas rápidas `1–7` si el jugador las prefiere):
- **Cuándo se abre:** al interactuar con `[E]` en **Almacén de Mala Fama**, **Feria**, **Contacto**, tiendas nuevas de los barrios (Cafetería, Kiosco Rico) o el **Kiosco Reducidor del Barrio Peligroso**.
- **Qué muestra:**
  - Encabezado con nombre del local, tu dinero actual (`$`) y aviso si hay recargo por olor/suciedad o descuento activo (ej. por haber frenado un robo en el almacén).
  - **Pestaña Comprar:** lista clara de todos los ítems en venta con nombre localizado, descripción corta/efecto (ej. `+35 Hambre`, `Arma Melee · Daño 18`, `Oculta identidad en robos`, `Abre autos estacionados`), precio final y botón `Comprar` (o tecla `1–7`). Muestra feedback inmediato cuando comprás (`+1 Pancho`, `¡Sin plata!`, `¡Mochila llena!`).
  - **Pestaña Vender (activa en Kiosco Reducidor y tiendas que acepten reventa):** muestra los ítems vendibles de tu inventario (`StolenLoot` en el Reducidor: radios, relojes, celulares, objetos de guantera), su valor de pago y botones `Vender 1` / `Vender todo`.
- **Cierre:** `Esc`, `E` o botón `Cerrar` (o alejarse más de `6 m`).

---

## 5. Eventos y Tests Esperados del Módulo

- **Eventos nuevos en `GameEvents.cs`:**
  - `HotbarSelectionChangedEvent(int selectedSlotIndex, string itemId)`
  - `EquipmentChangedEvent(GearSlot slot, string itemId, bool equipped)`
  - `ItemSoldEvent(string shopId, string itemId, int quantity, int totalRevenue)`
- **Criterios de verificación (EditMode Tests + verificación en escena):**
  - Comprar en tienda actualiza `InventoryBag`, dispara `InventoryChangedEvent` y descuenta plata con recargo/descuento correcto.
  - Vender ítems `IsStolenGoods` solo se permite en tiendas marcadas como `AcceptsStolenGoods = true` (Kiosco Reducidor) y suma plata con `TransactionSource.FenceSale`.
  - Equipar/desequipar `FaceMask` y armas actualiza `PlayerEquipmentState` y `MeleeCombatController`.
  - `CarParkingIndicator` se enciende en `Approaching`/`WaitingForSpot` y se apaga en `Parked`/`Leaving`.
  - NPCs civiles y cuidacoches se desplazan en simulación sin quedar congelados en posición inicial.
  - Todos los carteles `Sign_*` de la escena miran con su frente legible hacia la calle.
