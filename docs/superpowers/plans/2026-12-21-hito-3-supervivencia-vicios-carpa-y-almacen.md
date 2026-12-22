# Hito 3 — Supervivencia, Mear/Cagar en la Calle, Adicción Permanente, Carpa, Almacén y Save JSON Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Implementar el ciclo de supervivencia cruda y sátira callejera del **Doc 02**: estadísticas vitales (Salud, Estamina, Energía, Hambre, Sed, Vejiga, Intestino), **mear y hacer caca en la calle** (escondido o a la vista con emisión de delito `PublicIndecency`), **adicción permanente y escalable desde el Día 1** (colillas/botellas gratis en la vereda + vicios con buffs/resaca), **carpa de dormir** (stash seguro, recuperación y dormir en cartón si falta/se rompe), **Almacén de Mala Fama**, hotbar/inventario básico y **Save/Load JSON** (`saveVersion: 1`).

**Architecture:** Toda simulación numérica vive en clases C# puras testeadas en EditMode (`SurvivalState`, `AddictionState`, `StatusEffectRunner`, `InventoryBag`, `TentStash`, `SaveDataSerializer`) dentro de `Cuidacoches.Gameplay`, conectadas por `EventBus` y ScriptableObjects localizados (`SurvivalConfigSO`, `ItemSO`, `ConsumableItemSO`, `StatusEffectSO`, `ShopInventorySO`). La UI (`MinimalHudController` + `ShopPanelUI`) solo escucha eventos y nunca bloquea el núcleo.

**Tech Stack:** Unity 6 (`6000.7.1f1`), C#, URP `17.7.0`, New Input System `6.7.0`, uGUI `2.7.0`, `com.unity.localization`, `JsonUtility` / JSON storage, NUnit EditMode, `unityMCP`.

**Spec:** `docs/specs/02-supervivencia-vicios-y-economia.md`, `docs/specs/05-progresion-habilidades-y-ui.md` (§4 micro-iconos HUD + hotbar), `docs/specs/06-arquitectura-unity-y-roadmap-fase2.md` (§1–4, §6–7).

## Global Constraints

- Todo texto visible (ítems, tienda, prompts de excreción, estados, carpa, mensajes de resaca/abstinencia) usa `UI_Strings` / `Items_Strings` en **Español (`es`)** e **Inglés (`en`)**.
- **Adicción permanente y escalable desde Día 1:** el jugador inicia con `Nicotina` y `Alcohol` en nivel base `1.0f` (`Sustancias` arranca en `0f` y se activa al consumir por primera vez). La adicción **nunca decae a 0** y cada consumo incrementa `AddictionLevel`, acelerando el `Craving` y la severidad del debuff `Abstinencia`.
- **Mear (`P`) y Hacer Caca (`Hold K`):** permitidos en cualquier punto de la calle. Escondido → `0` consecuencias. A la vista → emite `CrimeCommittedEvent(CrimeType.PublicIndecency, ...)`. Llegar a `100` en Vejiga/Intestino dispara accidente con debuff **Olor / Vergüenza**. Hacer caca deja un prop físico persistente en el piso.
- **Carpa y recuperación sin softlock:** dormir en la carpa avanza el día, aplica resacas, recupera `100%` Energía y dispara **Save JSON**. Si la carpa está rota o confiscada (o en modo `"Sin Carpa"`), el jugador puede dormir y guardar en un **cartón en la plaza** (`CardboardSleepSpot`, recupera `60%` Energía).
- **Hooks Fase 2 preservados:** `ItemSO` incluye `GearSlot` (con `FaceMask` para el sistema de máscaras de Fase 2) y `bool isIllegal` (confiscable por policía en Hito 4).
- **Save JSON versionado:** `saveVersion: 1` en `Application.persistentDataPath/saves/slot_X.json`.
- Regla de repositorio: todos los mensajes de `git commit` en **español**.
- Automatización Unity 100% por `unityMCP` (`runInBackground = true`, guardar escena y assets antes de correr tests).

## Review Focus

- **Abstinencia y adicción nunca se curan ni bajan por error:** consumir una colilla calma `Craving` temporalmente pero sube ligeramente `AddictionLevel`; esperar tiempo sin consumir nunca reduce `AddictionLevel` (pinneado en **Task 2**).
- **Excreción cortada o bloqueada por modo Valet/Limpieza/Pausa:** apretar `P` o mantener `K` mientras se maneja un auto de Valet, se limpia un vidrio o el juego está pausado debe ignorarse de forma segura sin soltar un "regalito" dentro de la cabina ni emitir delito falso (pinneado en **Task 3**).
- **Compra sin saldo o inventario lleno:** intentar comprar en el Almacén con fondos insuficientes o sin espacio de stack no descuenta dinero ni crea ítems fantasma (pinneado en **Task 4**).
- **Carpa destruida/confiscada sin softlock de guardado:** sin carpa activa, `CardboardSleepSpot` sigue permitiendo dormir y guardar en JSON para avanzar al día siguiente (pinneado en **Task 5**).
- **Archivo JSON de guardado corrupto o ausente:** `SaveManager.Load()` debe devolver `false` sin lanzar excepciones ni corromper el estado actual del jugador (pinneado en **Task 6**).

---

## File Structure

| Archivo | Responsabilidad única |
|---|---|
| `Assets/_Project/Core/Types/CoreEnums.cs` | Agregar `NeedType`, `AddictionAxis`, `ItemCategory`, `GearSlot` (incluye `FaceMask` Fase 2), `TentState` |
| `Assets/_Project/Core/Events/GameEvents.cs` | Agregar `SurvivalUpdatedEvent`, `StatusEffectsChangedEvent`, `InventoryChangedEvent`, `PlayerSleptEvent`, `ShopToggledEvent`, `ExcretionPerformedEvent` |
| `Assets/_Project/Data/Survival/SurvivalConfigSO.cs` | Tasas de drenaje base, umbrales críticos, niveles iniciales de adicción |
| `Assets/_Project/Data/Economy/ItemSO.cs` | Base de ítems (`id`, `displayName`, `category`, `gearSlot`, `price`, `isIllegal`, `maxStack`) |
| `Assets/_Project/Data/Economy/ConsumableItemSO.cs` | Deltas de hambre, sed, salud, energía, vejiga, intestino, eje de adicción, `addictionSeverityGain`, `cravingRelief`, `foodPoisonChance`, `statusEffects[]` |
| `Assets/_Project/Data/Survival/StatusEffectSO.cs` | Buffs/debuffs temporales (`durationSeconds`, `isPositive`, `moveSpeedMult`, `meleeDamageMult`, `coldResist`, `parkingShakeAmount`, `aftermathEffect`) |
| `Assets/_Project/Data/Economy/ShopInventorySO.cs` | Lista de ítems a la venta en el Almacén de Mala Fama |
| `Assets/_Project/Gameplay/Survival/SurvivalState.cs` | Lógica pura de vitales (`0..100`), drenajes, accidentes de vejiga/intestino y sueño |
| `Assets/_Project/Gameplay/Survival/AddictionState.cs` | Lógica pura de adicción permanente y escalable (`Nicotine`, `Alcohol`, `Substances`) |
| `Assets/_Project/Gameplay/Survival/StatusEffectRunner.cs` | Buffs/debuffs temporales + encadenamiento automático de resacas/bajones |
| `Assets/_Project/Gameplay/Survival/ExcretionController.cs` | `P` (mear) y `Hold K` (cagar), prop persistente en el piso y emisión `PublicIndecency` |
| `Assets/_Project/Gameplay/Economy/InventoryBag.cs` | Hotbar/bolsillo con stack limit + consulta de ítems ilegales para confiscación futura |
| `Assets/_Project/Gameplay/Economy/ScavengingItem.cs` | Colillas y botellas interactuables en la vereda (`IInteractable`) |
| `Assets/_Project/Gameplay/Economy/ShopInteractable.cs` | Almacén de Mala Fama (`IInteractable`), abre/cierra compra con verificación de saldo y espacio |
| `Assets/_Project/Gameplay/Camp/TentStash.cs` | Contenedor seguro de ítems y efectivo guardado en la carpa (a salvo de KO/policía) |
| `Assets/_Project/Gameplay/Camp/SleepSpotInteractable.cs` | Carpa (`100%` Energía) o Cartón de plaza (`60%` Energía), avanza día + procesa resacas + guarda JSON |
| `Assets/_Project/Gameplay/Save/SaveDataDTOs.cs` | DTOs serializables con `saveVersion = 1` |
| `Assets/_Project/Gameplay/Save/SaveManager.cs` | Lectura/escritura JSON segura en disco con fallback ante archivo corrupto |
| `Assets/_Project/UI/MinimalHudController.cs` | Micro-iconos adaptativos de vitales/abstinencia, hotbar limpia de 6 slots y panel simple de tienda |

---

### Task 1: Contratos Hito 3, Input (`P`, `K`, `1-6`), Tablas `Items_Strings` y ScriptableObjects
- [ ] Escribir `Hito3ContractsTests.cs` (RED) validando enums (`GearSlot.FaceMask`), eventos, bindings (`Pee`, `Poop`, `Hotbar1..6`), claves ES/EN (`Items_Strings` + `UI_Strings`) y los assets iniciales (`SurvivalConfig`, `StatusEffect_*`, `Item_*`, `Shop_Almacen`).
- [ ] Refrescar y confirmar FAIL.
- [ ] Implementar enums, eventos, bindings, ScriptableObjects y generar los assets iniciales vía `unityMCP:execute_code` (agua, pancho dudoso, empanada vieja, vino en cartón, cerveza, cigarrillo suelto, colilla del piso, botella a medio tomar, estimulante, porro, resaca, bajón, olor/vergüenza, abrigo, bidón de nafta).
- [ ] Verificar PASS en EditMode y commitear en español.

### Task 2: `SurvivalState`, `AddictionState` (Permanente) y `StatusEffectRunner` (Buffs/Resaca)
- [ ] Escribir `SurvivalAndAddictionTests.cs` (RED) verificando: drenaje de vitales, accidente al llegar a `100` en vejiga/intestino (`SmellDebuff`), adicción permanente inicial (`Nicotine=1`, `Alcohol=1`, `Substances=0`), consumo sube `AddictionLevel` y calma `Craving`, abstinencia nunca cura `AddictionLevel` (Review Focus #1), y resaca automática al vencer el buff de alcohol/estimulante.
- [ ] Confirmar FAIL → Implementar clases puras → Confirmar PASS → Commit en español.

### Task 3: `ExcretionController` (`P` mear / `Hold K` cagar) y Recolección de Colillas
- [ ] Escribir `ExcretionAndScavengingTests.cs` (RED) verificando: mear drena vejiga, cagar requiere `Hold K` ~4 s y genera prop físico + `CrimeCommittedEvent(PublicIndecency)`, bloqueo seguro mientras maneja Valet / limpia vidrios / pausado (Review Focus #2), y recoger colilla calma abstinencia gratis.
- [ ] Confirmar FAIL → Implementar → Confirmar PASS → Commit en español.

### Task 4: `InventoryBag`, Hotbar y Almacén de Mala Fama (`ShopInteractable`)
- [ ] Escribir `InventoryAndShopTests.cs` (RED) verificando: stack limits, consumo de ítems desde hotbar, rechazo de compra sin dinero o sin espacio sin descontar saldo ni duplicar ítems (Review Focus #3), y listado de ítems ilegales.
- [ ] Confirmar FAIL → Implementar → Confirmar PASS → Commit en español.

### Task 5: Carpa de Dormir, `TentStash` y Cartón de Plaza (`SleepSpotInteractable`)
- [ ] Escribir `CampTentTests.cs` (RED) verificando: guardar efectivo/ítems en `TentStash`, dormir en carpa recupera `100%` Energía y dispara evento de guardado; dormir en `CardboardSleepSpot` sin carpa recupera `60%` Energía y también dispara guardado sin softlock (Review Focus #4).
- [ ] Confirmar FAIL → Implementar → Confirmar PASS → Commit en español.

### Task 6: Sistema de Guardado JSON (`SaveDataDTOs` + `SaveManager`)
- [ ] Escribir `SaveManagerTests.cs` (RED) verificando: roundtrip completo (`saveVersion: 1`, dinero, inventario, adicciones, vitales, carpa y stash), y manejo limpio de archivo inexistente o JSON corrupto sin excepciones (Review Focus #5).
- [ ] Confirmar FAIL → Implementar → Confirmar PASS → Commit en español.

### Task 7: Integración en `Neighborhood_01.unity`, HUD de Supervivencia y Verificación Final
- [ ] Agregar en la escena: **Almacén de Mala Fama** en la vereda, **Plaza/Baldío** con **Carpa** + **Cartón alternativo**, **colillas y botellas** tiradas en veredas, micro-iconos discretos + hotbar de 6 slots + panel minimalista del Almacén en `MinimalHudCanvas`.
- [ ] Cablear `GameBootstrap`, correr `refresh_unity`, `read_console` (0 errores) y suite completa `Cuidacoches.Tests.EditMode`.
- [ ] Commitear en español.
