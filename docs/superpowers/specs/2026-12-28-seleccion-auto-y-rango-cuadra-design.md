# Diseño: Selección Manual de Auto en Fila y Rango Completo de Cuadra

**Fecha:** 2026-12-28
**Estado:** Implementado
**Tamaño del cambio:** Cambio pequeño (diseño corto)
**Enfoque elegido:** Enfoque A — Selección en `ParkingDispatchController` + contorno amarillo liviano + extensión de `StreetZone`

---

## 1. Intención y el porqué
Hoy `ParkingDispatchController` siempre obliga a estacionar al primero de la fila (`GetFirstWaitingCar()`), formando embotellamientos cuando el auto de adelante no entra en el hueco libre o no conviene priorizarlo. Además, las `StreetZone` internas recortan `4.5 m` en cada esquina (`CornerSetbackInternal`), impidiendo que el indicador de estacionamiento llegue hasta el principio y fin real de la cuadra.

## 2. Objetivos, no-objetivos y anti-objetivos
- **Objetivos:**
  1. Al apuntar a cualquier auto en espera (`Approaching` / `WaitingForSpot`), mostrar un **contorno amarillo** alrededor del auto (`CarSelectionHighlight`) con prompt `[LMB] Seleccionar auto`.
  2. Hacer **clic izquierdo (`LMB`)** selecciona ese auto (sin disparar golpe en `MeleeCombatController`) y habilita el `ParkingGhostPreview` en el cordón exclusivamente para **ese** auto (`E/R` inicia el estacionamiento POV actual).
  3. Hacer **clic derecho (`RMB`)** deselecciona el auto activo y oculta el ghost preview. Hacer `LMB` sobre otro auto elegible cambia la selección. Si el auto elegido deja de estar esperando (empieza a estacionar o se va por paciencia), la selección se limpia automáticamente.
  4. Extender `StreetZone` en `CityLayoutSpec` (reduciendo `CornerSetbackInternal` de `4.5 m` a `0.5 m`, pasando las cuadras internas de `30 m` a `38 m` y `zone_peligroso_02` de `26 m` a `34 m`, desplazando `SpecialZones` en el mismo delta para mantener alineados los cordones pintados) y sincronizar los `StreetZone` en `Neighborhood_01.unity`.
  5. **Congelar la fila de espera mientras maniobrás**: mientras haya un auto de la cuadra en `ValetActive` (estacionamiento POV) o `GuidedExiting`, `TrafficSpawner.RefreshWaitingQueuePositions()` no adelanta los slots de la fila y los autos en `Approaching` frenan/esperan en su lugar en vez de avanzarte encima mientras estacionás.
- **No-objetivos:** No cambiar el minijuego POV de estacionar ni la salida guiada/cobro en ventanilla.
- **Anti-objetivos:** Tirar piñas al aire al hacer clic izquierdo para elegir un auto; desalinear las zonas rojas/amarillas pintadas en la calle al extender las cuadras; romper tests de `CityLayoutSpecTests` o `ParkingDispatchController`.

## 3. Enfoques considerados
- **Enfoque A (Elegido):** Selección en `ParkingDispatchController` + contorno amarillo liviano por marco/borde 3D adaptado a las dimensiones del auto (`VehicleHitboxUtility`) + extensión de `StreetZone` en `CityLayoutSpec` y escena. *Trade-off:* más simple y prolijo en modelos low-poly con aristas duras, sin duplicar meshes ni tocar materiales originales.
- **Enfoque B (Descartado):** Contorno por *Inverted Hull* duplicando los `MeshFilter` del auto con `Cull Front`. *Trade-off:* genera grietas en vértices no suavizados y duplica draw calls.

## 4. Decisiones técnicas clave
- **`CarSelectionHighlight`:** componente liviano en cada `CarAIController` que dibuja un marco/contorno amarillo brillante alrededor del volumen del auto (con color amarillo más intenso cuando está seleccionado vs. hover) usando líneas/barras unlit sin collider.
- **Bloqueo de `MeleeCombatController`:** si `ParkingDispatchController.IsHoveringSelectableCar` es `true`, `MeleeCombatController` ignora `PrimaryAction` (`LMB`) para que el clic seleccione el auto en lugar de pegar.
- **Retrocompatibilidad:** en tests/flujos donde se llame `DispatchNonValetCar(car, spot)` o `StartExternalFirstPersonPark(car, spot)` directo, siguen funcionando igual; en `Update()` del jugador se requiere haber seleccionado un auto con `LMB` para mostrar el preview en el cordón.
- **Congelamiento de cola durante maniobra:** `TrafficSpawner.RefreshWaitingQueuePositions()` retorna temprano cuando cualquier auto de `_activeCars` está en `ValetActive` o `GuidedExiting`, y `CarAIController` en `Approaching` frena si algún auto par (`_peerCars`) está en `ValetActive` o `GuidedExiting` (así la fila de atrás espera quieta hasta que termines de estacionar o sacar el auto).
- **Localización:** agregar `prompt_select_car` (`"Seleccionar auto"` / `"Select car"`) en `UI_Strings` (ES/EN).

## 5. Queda a criterio del implementador
- Grosor exacto y estilo visual (esquinas/marco) del contorno amarillo en `CarSelectionHighlight`.
- Tests EditMode cubriendo hover/selección con `LMB`, deselección con `RMB`, cambio de selección entre autos, bloqueo de melee al apuntar a un auto elegible, limpieza automática al irse el auto, y rango de punta a punta de la cuadra en `CityLayoutSpecTests`.
