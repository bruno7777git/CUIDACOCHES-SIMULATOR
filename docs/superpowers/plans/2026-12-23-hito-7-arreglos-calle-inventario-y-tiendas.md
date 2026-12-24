# Hito 7 — Arreglos de Calle V1, Inventario Visible, Equipamiento y UI de Tiendas Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Resolver las fricciones inmediatas de V1 (indicadores sobre autos que buscan estacionar, movimiento real de NPCs civiles/cuidacoches y carteles luminosos al derecho) e implementar el sistema visible de **Hotbar Croto**, **Equipamiento** (arma, máscara, ganzúa), **Panel de Inventario/Carpa** y **UI de Tiendas/Reducidor** con persistencia completa en `SaveData v2`.

**Architecture:** Toda regla de estado (`PlayerEquipmentState`, `InventoryBag` extendido, `ShopTransactionService`, `PedestrianPatrolLogic`) vive en C# puro dentro de `Cuidacoches.Gameplay`, desacoplada de uGUI y conectada por `EventBus`. `HotbarHudView`, `InventoryPanelUI` y `ShopPanelUI` viven en `Cuidacoches.UI` reutilizando la estética HUD Croto de V1 (`hud_cardboard_*`, `hud_receipt_dirty`) y el sistema de localización ES/EN. Los arreglos de calle (`CarParkingIndicator`, `PedestrianAI`, `StreetSignBoard`) operan sobre los prefabs y escena `Neighborhood_01.unity` sin romper ningún test V1 existente.

**Tech Stack:** Unity 6 (`6000.7.1f1`), C#, URP `17.7.0`, New Input System `6.7.0`, uGUI `2.7.0`, `com.unity.localization`, NUnit EditMode, `unityMCP`.

**Spec:** `docs/specs/fase2/01-arreglos-calle-inventario-y-tiendas.md`, `docs/specs/fase2/06-edificios-3d-arquitectura-y-roadmap-fase2.md` (§2).

## Global Constraints

- Todo texto nuevo (UI de tiendas, inventario, hotbar, tooltips, indicadores) usa `UI_Strings` en **Español (`es`)** e **Inglés (`en`)**.
- **No romper compatibilidad de enums ni saves V1:** los nuevos valores de `CoreEnums` se agregan al final; `GameSaveData` sube a `saveVersion = 2` migrando automáticamente saves `v1` y completando la restauración de `inventoryItems`, `tentStashItems` y `tentState` al iniciar.
- **Desambiguación de controles en `F`:** tener Ganzúa seleccionada en la hotbar reserva `[F]` para forzar autos (Hito 10); sin ganzúa seleccionada, mantener `[F]` sigue rayando autos como en V1.
- **Estética HUD Croto limpia:** hotbar compacta abajo sin tapar la vista en 1ra persona; paneles de Inventario (`I`) y Tienda (`E`) liberan cursor y se cierran con `Esc` o al alejarse `> 6 m`.
- **Commits:** todos los mensajes en **español**.

## Review Focus

- **Compra con mochila llena o saldo exacto:** comprar cuando `InventoryBag` está lleno no debe descontar plata del `WalletSystem`; comprar con saldo exacto tras recargo por olor o descuento debe funcionar sin error de redondeo (pinneado en **Task 4**).
- **Venta de objetos robados bloqueada en tiendas comunes:** intentar vender un ítem con `IsStolenGoods == true` en Almacén/Feria (`AcceptsStolenGoods == false`) debe devolver `false` sin borrar el ítem ni sumar dinero (pinneado en **Task 4**).
- **Equipar y soltar arma/máscara al quedarse sin ítems:** si se tira o confisca el ítem que estaba equipado como arma o `FaceMask`, `PlayerEquipmentState` debe limpiar la referencia y volver a puños/sin máscara sin `NullReferenceException` (pinneado en **Task 3**).
- **NPCs sin `patrolPoints` asignados:** cualquier `PedestrianAI` o `CuidacochesAI` sin waypoints serializados en escena debe autogenerar un circuito local válido y moverse (`Speed > 0.1f`) en vez de quedar estatua (pinneado en **Task 2**).
- **Save v1 legacy migrado a v2:** cargar un JSON de V1 sin campos de equipo/estrellas debe restaurar `walletCash`, `inventoryItems`, `tentStashItems` y `tentState` con defaults seguros (`equippedMaskItemId = ""`, `activeWeaponHotbarIndex = -1`) sin excepciones (pinneado en **Task 6**).

---

## File Structure

| Archivo | Responsabilidad única |
|---|---|
| `Assets/_Project/Core/Types/CoreEnums.cs` | Agregar `TransactionSource.FenceSale`, `ItemCategory.StolenLoot`, `ItemCategory.Tool` |
| `Assets/_Project/Core/Events/GameEvents.cs` | Agregar `HotbarSelectionChangedEvent`, `EquipmentChangedEvent`, `ItemSoldEvent` |
| `Assets/_Project/Data/Economy/ItemSO.cs` | Agregar `SellValue`, `IsStolenGoods`, `WeaponDamage`, `WeaponRange`, `DescriptionKey` |
| `Assets/_Project/Data/Economy/ShopInventorySO.cs` | Agregar `AcceptsStolenGoods` y `SellPriceMultiplier` |
| `Assets/_Project/Gameplay/Vehicles/CarParkingIndicator.cs` | Indicador flotante billboard (`P` / `P · LLAVES`) visible solo en `Approaching` y `WaitingForSpot` |
| `Assets/_Project/Gameplay/AI/PedestrianAI.cs` | Rutina de caminata urbana por waypoints (con fallback local) y reacción a agresiones |
| `Assets/_Project/Gameplay/AI/CuidacochesAI.cs` | Agregar patrullaje vivo entre puntos de cuadra + pausas `WorkStreet`/`Hangout` cuando no combate |
| `Assets/_Project/Gameplay/World/StreetSignBoard.cs` | Helper de orientación correcta de carteles `TextMesh` mirando hacia la calle (`-forward`) |
| `Assets/_Project/Gameplay/Economy/InventoryBag.cs` | Agregar `RemoveAtSlot(int, int)`, `MoveSlot(int, int)`, `FindItemSlot(string)` |
| `Assets/_Project/Gameplay/Player/PlayerEquipmentState.cs` | Lógica pura de hotbar seleccionada, arma equipada en mano y slots `GearSlot` (`FaceMask`, etc.) |
| `Assets/_Project/Gameplay/Combat/MeleeCombatController.cs` | Leer daño/alcance del arma equipada en `PlayerEquipmentState` |
| `Assets/_Project/Gameplay/Economy/ShopInteractable.cs` | Agregar `TrySellItem(...)` y `TrySellAllStolen(...)` con validación `AcceptsStolenGoods` |
| `Assets/_Project/Gameplay/Economy/ShopQuickBuyHandler.cs` | Coordinar apertura/cierre de `ShopPanelUI` manteniendo teclas rápidas `1–7` |
| `Assets/_Project/UI/HotbarHudView.cs` | Franja inferior HUD Croto con slots, cantidades, selección y badges de arma/máscara |
| `Assets/_Project/UI/InventoryPanelUI.cs` | Panel (`I` / Carpa Stash) con usar, equipar, tirar y mover ítems/plata a la carpa |
| `Assets/_Project/UI/ShopPanelUI.cs` | Panel de Comprar/Vender con precios finales, descuentos/recargos y feedback inmediato |
| `Assets/_Project/Gameplay/Save/SaveDataDTOs.cs` | Subir `saveVersion = 2` y agregar campos de equipo + migración v1->v2 |
| `Assets/_Project/Gameplay/Core/GameBootstrap.cs` | Completar restauración de inventario/stash/equipo al cargar y cablear nuevas UIs |
| `Assets/InputSystem_Actions.inputactions` | Agregar `ToggleInventory (I)`, `ToggleMask (M)`, `HotbarScroll` y mapa `OverlayUI` |

---

### Task 1: Contratos Base de Hito 7, Indicador sobre Autos (`CarParkingIndicator`) y Carteles al Derecho (`StreetSignBoard`)

**Files:**
- Modify: `Assets/_Project/Core/Types/CoreEnums.cs`
- Modify: `Assets/_Project/Core/Events/GameEvents.cs`
- Modify: `Assets/_Project/Data/Economy/ItemSO.cs`
- Modify: `Assets/_Project/Data/Economy/ShopInventorySO.cs`
- Create: `Assets/_Project/Gameplay/Vehicles/CarParkingIndicator.cs`
- Create: `Assets/_Project/Gameplay/World/StreetSignBoard.cs`
- Test: `Assets/_Project/Tests/EditMode/Hito7/StreetIndicatorsAndSignsTests.cs`

**Interfaces:**
- Produces:
  - `CarParkingIndicator.ShouldShow(CarState state, bool atTrafficLight) : bool`
  - `CarParkingIndicator.ResolveLabelKey(bool isValetOffered) : string`
  - `StreetSignBoard.IsFacingTarget(Transform signTransform, Vector3 viewerWorldPos) : bool` (verifica `Vector3.Dot(-signTransform.forward, dirToViewer) > 0f`)

- [ ] **Step 1: Write failing tests in `Assets/_Project/Tests/EditMode/Hito7/StreetIndicatorsAndSignsTests.cs`**
  - `CarParkingIndicator_VisibleOnlyWhenApproachingOrWaiting_AndNotAtTrafficLight`: afirma `true` para `Approaching` y `WaitingForSpot` con `atTrafficLight == false`, y `false` para `Parked`, `Leaving`, `AutoParking`, `ValetActive` y `atTrafficLight == true`.
  - `CarParkingIndicator_DistinguishesValetOffer`: afirma clave distinta para `isValetOffered == true` (`"indicator_park_valet"`) vs `false` (`"indicator_park"`).
  - `StreetSignBoard_FacingCheckDetectsReversedTextMesh`: afirma `false` si `+forward` apunta al espectador y `true` tras rotar `180f` en Y (`-forward` apunta a la calle).
- [ ] **Step 2: Run tests to verify failure** via `unityMCP:run_tests` (EditMode filter `StreetIndicatorsAndSignsTests`).
- [ ] **Step 3: Implement enums, events, `ItemSO`/`ShopInventorySO` fields, `CarParkingIndicator.cs` y `StreetSignBoard.cs`.**
  - `CarParkingIndicator` escucha `CarAIController`, oculta/muestra su canvas/mesh flotante con bob vertical `±0.12 m`, billboard hacia `Camera.main` y visibilidad máxima `28 m`.
  - `StreetSignBoard` expone `AlignFacingStreet(Vector3 streetReferencePoint)` para rotar el `TextMesh` de modo que `-transform.forward` apunte a la calzada.
- [ ] **Step 4: Run tests to verify PASS** via `unityMCP:run_tests`.
- [ ] **Step 5: Commit**
  - `git commit -m "feat: agregar indicador sobre autos buscando estacionar y helper de orientacion de carteles"`

---

### Task 2: Movimiento Real de NPCs (`PedestrianAI` y patrullaje vivo en `CuidacochesAI`)

**Files:**
- Create: `Assets/_Project/Gameplay/AI/PedestrianAI.cs`
- Modify: `Assets/_Project/Gameplay/AI/CuidacochesAI.cs`
- Test: `Assets/_Project/Tests/EditMode/Hito7/NpcMovementTests.cs`

**Interfaces:**
- Consumes: `NpcBrain.MoveTowards(Vector3, float)`, `NpcBrain.TickPatrol()`, `NpcBrain.SetState(NpcBrainState)`, `Damageable`
- Produces:
  - `PedestrianAI.TickRoutine(float deltaTime)`
  - `PedestrianAI.EnsureFallbackWaypoints(Vector3 origin, float radius = 6f)`
  - `CuidacochesAI.TickIdleWorkPatrol(float deltaTime)`

- [ ] **Step 1: Write failing tests in `Assets/_Project/Tests/EditMode/Hito7/NpcMovementTests.cs`**
  - `PedestrianAI_WithoutPatrolPoints_GeneratesFallbackAndMoves` (Review Focus #4): crea `PedestrianAI` sin `patrolPoints`, ejecuta ticks por `2.0f` segundos y afirma `Vector3.Distance(startPos, endPos) > 0.5f` y `NpcBrain.CurrentState == NpcBrainState.Patrol`.
  - `CuidacochesAI_IdleNonCombat_PatrolsAndAlternatesWorkState`: afirma que un cuidacoches sin combate se desplaza entre puntos de su cuadra y entra en `WorkStreet`/`Hangout` en pausas.
  - `PedestrianAI_OnDamaged_TransitionsToFleeOrCombat`: afirma transición desde `Patrol` al recibir daño.
- [ ] **Step 2: Run tests to verify failure.**
- [ ] **Step 3: Implement `PedestrianAI.cs` y actualizar `CuidacochesAI.cs`** para que nunca queden congelados cuando no están en combate ni KO, respetando `NpcAnimatorBridge` (`Speed > 0.1f`).
- [ ] **Step 4: Run tests to verify PASS.**
- [ ] **Step 5: Commit**
  - `git commit -m "fix: activar movimiento y patrullaje real para NPCs civiles y cuidacoches"`

---

### Task 3: `InventoryBag` Extendido, `PlayerEquipmentState` e Integración con `MeleeCombatController`

**Files:**
- Modify: `Assets/_Project/Gameplay/Economy/InventoryBag.cs`
- Create: `Assets/_Project/Gameplay/Player/PlayerEquipmentState.cs`
- Modify: `Assets/_Project/Gameplay/Survival/SurvivalRuntime.cs`
- Modify: `Assets/_Project/Gameplay/Combat/MeleeCombatController.cs`
- Test: `Assets/_Project/Tests/EditMode/Hito7/InventoryAndEquipmentTests.cs`

**Interfaces:**
- Consumes: `InventoryBag`, `ItemSO`, `EventBus`
- Produces:
  - `InventoryBag.RemoveAtSlot(int slotIndex, int quantity) : int`
  - `InventoryBag.MoveOrSwapSlots(int fromIndex, int toIndex) : bool`
  - `PlayerEquipmentState.SelectHotbarSlot(int index)`
  - `PlayerEquipmentState.ToggleMask() : bool`
  - `PlayerEquipmentState.IsMasked : bool`
  - `PlayerEquipmentState.IsLockpickActive : bool`
  - `PlayerEquipmentState.HasWeaponEquipped : bool`
  - `PlayerEquipmentState.GetEquippedWeapon() : ItemSO`
  - `PlayerEquipmentState.ReconcileWithInventory(InventoryBag bag)`

- [ ] **Step 1: Write failing tests in `Assets/_Project/Tests/EditMode/Hito7/InventoryAndEquipmentTests.cs`**
  - `Equipment_SelectingWeaponSlot_UpdatesMeleeDamageAndHasWeapon`: afirma `HasWeaponEquipped == true` y aumento de daño en `MeleeCombatController`.
  - `Equipment_RemovingEquippedWeaponOrMask_ClearsSafely` (Review Focus #3): afirma que al remover/confiscar el arma o máscara del `InventoryBag`, `ReconcileWithInventory` deja `HasWeaponEquipped == false` e `IsMasked == false` sin excepciones.
  - `Equipment_ToggleMask_RequiresMaskItemAndPublishesEvent`: afirma que sin `FaceMask` devuelve `false` y con máscara alterna `IsMasked` publicando `EquipmentChangedEvent`.
  - `Equipment_SelectingLockpickSlot_SetsIsLockpickActive`: afirma `IsLockpickActive == true` solo cuando el slot seleccionado contiene `ItemCategory.Tool` con id `"item_lockpick"`.
- [ ] **Step 2: Run tests to verify failure.**
- [ ] **Step 3: Implement `InventoryBag` extensions, `PlayerEquipmentState.cs`, conexión con `SurvivalRuntime` y `MeleeCombatController`.**
- [ ] **Step 4: Run tests to verify PASS.**
- [ ] **Step 5: Commit**
  - `git commit -m "feat: agregar PlayerEquipmentState y soporte de armas, mascaras y ganzuas en inventario"`

---

### Task 4: Compraventa en Tiendas (`ShopInteractable` + `ShopTransactionService`) y Reducidor

**Files:**
- Modify: `Assets/_Project/Gameplay/Economy/ShopInteractable.cs`
- Modify: `Assets/_Project/Gameplay/Economy/ShopQuickBuyHandler.cs`
- Test: `Assets/_Project/Tests/EditMode/Hito7/ShopBuySellTests.cs`

**Interfaces:**
- Consumes: `WalletSystem`, `InventoryBag`, `ShopInventorySO`
- Produces:
  - `ShopInteractable.TrySellAtSlot(int slotIndex, int quantity, WalletSystem wallet, InventoryBag bag) : bool`
  - `ShopInteractable.TrySellAllStolen(WalletSystem wallet, InventoryBag bag) : int`
  - `ShopInteractable.GetBuyPrice(ItemSO item, bool isDirty) : int`
  - `ShopInteractable.GetSellPrice(ItemSO item) : int`

- [ ] **Step 1: Write failing tests in `Assets/_Project/Tests/EditMode/Hito7/ShopBuySellTests.cs`**
  - `Shop_BuyWhenBagFull_DoesNotDeductMoney` (Review Focus #1): bolsa llena devuelve `false` y `wallet.Balance` queda idéntico.
  - `Shop_BuyWithExactCashAfterDirtyMultiplierAndDiscount_Succeeds` (Review Focus #1): verifica cálculo exacto de `GetBuyPrice` y compra exitosa con saldo justo.
  - `Shop_SellStolenGoods_RejectedByNormalShop_AcceptedByFence` (Review Focus #2): `AcceptsStolenGoods == false` devuelve `false` sin consumir ítem; `AcceptsStolenGoods == true` consume el ítem, suma `SellValue` con `TransactionSource.FenceSale` y publica `ItemSoldEvent`.
  - `Shop_SellAllStolen_SellsOnlyStolenItemsAndLeavesLegalItemsIntact`.
- [ ] **Step 2: Run tests to verify failure.**
- [ ] **Step 3: Implement `TrySellAtSlot`, `TrySellAllStolen`, `GetBuyPrice`, `GetSellPrice` en `ShopInteractable.cs` y actualizar `ShopQuickBuyHandler.cs`.**
- [ ] **Step 4: Run tests to verify PASS.**
- [ ] **Step 5: Commit**
  - `git commit -m "feat: implementar venta de objetos y precios transparentes en tiendas y reducidor"`

---

### Task 5: UI Visible — `HotbarHudView`, `InventoryPanelUI` (y Stash de Carpa) y `ShopPanelUI`

**Files:**
- Create: `Assets/_Project/UI/HotbarHudView.cs`
- Create: `Assets/_Project/UI/InventoryPanelUI.cs`
- Create: `Assets/_Project/UI/ShopPanelUI.cs`
- Modify: `Assets/_Project/UI/MinimalHudController.cs`
- Modify: `Assets/InputSystem_Actions.inputactions`
- Test: `Assets/_Project/Tests/EditMode/Hito7/InventoryAndShopUiTests.cs`

**Interfaces:**
- Consumes: `InventoryBag`, `PlayerEquipmentState`, `ShopInteractable`, `TentStash`, `LocaleService`, `EventBus`
- Produces:
  - `HotbarHudView.Refresh(InventoryBag bag, PlayerEquipmentState equipment)`
  - `InventoryPanelUI.Open(bool includeTentStash)` / `Close()`
  - `ShopPanelUI.Open(ShopInteractable shop, WalletSystem wallet, InventoryBag bag, bool isDirty)` / `Close()`

- [ ] **Step 1: Write failing tests in `Assets/_Project/Tests/EditMode/Hito7/InventoryAndShopUiTests.cs`**
  - `HotbarHudView_ReflectsSlotCountsAndActiveSelection`: afirma actualización de texto/cantidad/resaltado tras `InventoryChangedEvent` y `HotbarSelectionChangedEvent`.
  - `InventoryPanelUI_ToggleAndTentMode_TransfersItemsCleanly`: afirma mover un ítem de `InventoryBag` a `TentStash` y viceversa.
  - `ShopPanelUI_DisplaysCatalogAndExecutesBuySell`: afirma renderizado de precios y ejecución de compra/venta con feedback localizado.
- [ ] **Step 2: Run tests to verify failure.**
- [ ] **Step 3: Implement `HotbarHudView.cs`, `InventoryPanelUI.cs`, `ShopPanelUI.cs`, actualizar `InputSystem_Actions.inputactions` (`ToggleInventory I`, `ToggleMask M`, `OverlayUI`) y añadir las claves ES/EN en `UI_Strings`.**
- [ ] **Step 4: Run tests to verify PASS.**
- [ ] **Step 5: Commit**
  - `git commit -m "feat: agregar Hotbar Croto, panel de Inventario/Carpa y UI completa de Tiendas"`

---

### Task 6: Migración `SaveData v2`, Cableado en `Neighborhood_01.unity` y Verificación Final Hito 7

**Files:**
- Modify: `Assets/_Project/Gameplay/Save/SaveDataDTOs.cs`
- Modify: `Assets/_Project/Gameplay/Save/SaveManager.cs`
- Modify: `Assets/_Project/Gameplay/Core/GameBootstrap.cs`
- Modify: `Assets/_Project/Scenes/Neighborhood_01.unity`
- Modify: `Assets/_Project/Prefabs/Car_Compact.prefab`, `Car_Sedan.prefab`, `Car_SUV.prefab`
- Test: `Assets/_Project/Tests/EditMode/Hito7/SaveV2MigrationTests.cs` + suite completa EditMode

**Interfaces:**
- Produces:
  - `SaveManager.MigrateIfNeeded(GameSaveData data) : GameSaveData` (v1 -> v2)
  - `GameBootstrap.RestoreLoadedState(GameSaveData data)` (restaura inventario, stash, carpa, equipo y dinero)

- [ ] **Step 1: Write failing tests in `Assets/_Project/Tests/EditMode/Hito7/SaveV2MigrationTests.cs`**
  - `SaveManager_LoadsLegacyV1Json_RestoresInventoryTentAndDefaultsV2Fields` (Review Focus #5): deserializa un JSON v1 real, migra a `saveVersion == 2` y verifica restauración de `inventoryItems`, `tentStashItems`, `tentState` y defaults seguros de equipo.
  - `SaveManager_RoundTripV2_PreservesMaskWeaponAndStolenItems`: guarda y recarga `equippedMaskItemId`, `activeWeaponHotbarIndex` y objetos robados.
- [ ] **Step 2: Run tests to verify failure.**
- [ ] **Step 3: Implement `SaveData v2` migration + `GameBootstrap.RestoreLoadedState`.**
- [ ] **Step 4: Cablear en `Neighborhood_01.unity` y prefabs de autos vía `unityMCP:execute_code`:**
  - Adjuntar `CarParkingIndicator` a `Car_Compact`, `Car_Sedan` y `Car_SUV`.
  - Rotar 180° en Y y adjuntar `StreetSignBoard` a `Sign_Contacto`, `Sign_Feria`, `Sign_Comisaria`, `Sign_Boliche` y Almacén, verificando orientación hacia la calle.
  - Adjuntar `PedestrianAI` con waypoints de vereda a todos los NPCs civiles y waypoints de cuadra a los cuidacoches.
  - Crear/vincular `HotbarHudView`, `InventoryPanelUI` y `ShopPanelUI` en el Canvas HUD Croto y guardar escena + assets.
- [ ] **Step 5: Correr suite completa EditMode** vía `unityMCP:run_tests` y verificar 100% PASS + 0 errores de consola.
- [ ] **Step 6: Commit**
  - `git commit -m "feat: completar Hito 7 con SaveData v2, arreglos en escena y UI de inventario y tiendas"`
