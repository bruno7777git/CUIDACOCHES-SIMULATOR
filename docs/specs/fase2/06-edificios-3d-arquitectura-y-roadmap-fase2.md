# 06 — Modelos 3D de Edificios (Estilo Schedule I), Arquitectura Fase 2 y Roadmap de Hitos

> **Hito asociado:** **Hito 13** (Modelos 3D de Edificios — **100% independiente de los Hitos 7–12**) + contratos transversales de Fase 2
> **Módulos Unity:** `Assets/_Project/Art/Models/Buildings/`, `Assets/_Project/Prefabs/Buildings/`, `Assets/_Project/Core/`, `Assets/_Project/Gameplay/Save/`

---

## 1. Hito Independiente: Modelos 3D de Edificios Estilo *Schedule I* (`Hito 13`)

> **Regla fija del autor:** este hito **no depende** de que los otros hitos de Fase 2 estén terminados (puede ejecutarse antes, en paralelo o al final). Los modelos no deben ser ultra HD ni AAA: siguen la **estética estilizada low-poly y medio caricaturesca de *Schedule I***, coherente con los NPCs 3D actuales del proyecto.

### 1.1 Principio de Desacople (`GameplayRoot` + `Visuals`)
Igual que los autos y los NPCs:
- Ningún script de tienda, puerta, cartel o collider de gameplay queda acoplado a una malla específica.
- Cada edificio tiene un contenedor raíz con colliders simples/cajas de interacción (`ShopInteractable`, puerta, `StreetSignBoard`) y un hijo **`Visuals`** donde se enchufa el prefab/FBX 3D del edificio.
- Esto permite reemplazar los bloques greybox de `Neighborhood_01.unity` (y de los 3 barrios nuevos si ya existen, o dejar los prefabs listos para instanciar) sin tocar una sola línea de lógica.

### 1.2 Dirección de Arte y Presupuesto Técnico `[Propuesta del desarrollador]`
- **Estilo visual:** proporciones levemente chunky/exageradas tipo *Schedule I*, bordes biselados limpios, ventanas con marcos hundidos simples, toldos de chapa/lona, aires acondicionados, rejas, antenas y colores planos/materiales URP sobrios (sin texturas 4K fotorealistas).
- **Pipeline de creación:** modelos generados en **Blender** y exportados como `.fbx` en `Assets/_Project/Art/Models/Buildings/` (misma metodología que `Assets/_Project/Art/Models/Characters/`), reutilizando materiales compartidos de URP para mantener bajos los *draw calls*.
- **Presupuesto por edificio:** `400 – 2.500` triángulos por fachada/bloque cerrado (`~4.000` para el Estadio), colliders primitivos limpios (`BoxCollider`), sin MeshColliders pesados.
- **Excepción caminable obligatoria (`Bld_GaritoClandestino`):** a diferencia del resto de los locales (que son fachadas cerradas con interacción en vereda), **`Bld_GaritoClandestino` se modela como una carcasa hueca 3D caminable** (`~12 m × 10 m` interiores) con vano de puerta principal a la vereda, vano de puerta trasera al callejón de escape y **colliders compuestos de paredes/techo** para que el jugador entre caminando directo desde la calle (Hito 12).

### 1.3 Catálogo del Kit Modular de Edificios (4 Barrios)

| Grupo | Prefabs / Modelos FBX a producir | Uso en el mapa |
|---|---|---|
| **Comunes / Barrio Urbano** | `Bld_AlmacenMalaFama`, `Bld_CafeteriaUrbana`, `Bld_Comisaria`, `Bld_FeriaPuesto`, `Bld_ContactoEsquina`, `Bld_DeptoUrbano_A/B/C` (3 variaciones de color/altura), `Bld_LocalComercial_A/B` | Visten por completo el Barrio Urbano actual y relleno entre locales. |
| **Barrio del Estadio** | `Bld_EstadioFachada` (tribuna exterior, portones, torres de luz), `Bld_PuestoChoripan`, `Bld_GalponEstadio` | Identidad inmediata del Barrio del Estadio visible desde lejos. |
| **Barrio Peligroso** | `Bld_BolicheNocturno_A/B` (neones, entrada vallada), `Bld_KioscoReducidor` (rejas, persiana semiabierta), `Bld_GaritoClandestino` (**interior hueco caminable** con puerta delantera y trasera al callejón), `Bld_CasaDeteriorada_A/B` | Ambiente nocturno, sucio y reconocible del Barrio Peligroso. |
| **Barrio de los Ricos** | `Bld_Mansion_A/B` (portón de garaje, muros altos, setos), `Bld_CafeCheto`, `Bld_TorreResidencial`, `Bld_GaritaSeguridad` | Contraste visual inmediato frente al resto de la ciudad. |
| **Mobiliario urbano compartido** `[Propuesta]` | `Prop_BancoParque`, `Prop_TachoBasura`, `Prop_PosteLuz`, `Prop_ParadaColectivo` | Visten parques donde aparecen indigentes reclutables y veredas. |

---

## 2. Contratos Transversales de Arquitectura Fase 2

### 2.1 Nuevos Enums en `Cuidacoches.Core.Types.CoreEnums`
Se agregan sin reordenar valores existentes (para mantener compatibilidad de serialización en Unity y JSON):
- `CrimeType`: agregar `Mugging` (y reutilizar `CarTheft` existente para saqueo de autos).
- `TransactionSource`: agregar `ZonePurchase`, `WorkerIncome`, `FenceSale`, `PrisonBail`.
- `ItemCategory`: agregar `StolenLoot`, `Tool`.
- `NpcRole`: agregar `Homeless`, `CarThief`, `ZoneLeader`, `PrisonGuard`, `Inmate`.
- Nuevos enums:
  - `ZoneAcquisitionMode { Free, ViolentLeader, CashPurchase }`
  - `WorkerPersonality { Reliable, Slacker, Skimmer, Tough }`
  - `WorkerWorkState { Working, Slacking, Defending, Idle }`
  - `MuggingOutcome { Surrendered, FoughtBack, Fled }`
  - `PrisonExitMethod { Bail, ServeSentence, Escape, Snitch }`

### 2.2 Nuevas Interfaces en `Cuidacoches.Core.Interfaces`
- `IStreetIncomeSimulator`: simulación remota de ingresos, vagancia y desvíos de empleados cuando su barrio está fuera de radio activo.
- `IGamblingGame`: contrato común para juegos de apuesta (`Blackjack`, `SlotMachine` y futuros juegos).
- Se implementan los hooks ya existentes de V1:
  - `PrisonSceneJailHandler : IJailFlowHandler`
  - `SimpleLockpickMinigame : IVehicleLockpickMinigame`

### 2.3 Migración de Guardado (`GameSaveData` — `saveVersion: 2`)
Se extiende `SaveDataDTOs.cs` manteniendo **compatibilidad total hacia atrás con saves v1** (`if (data.saveVersion < 2) MigrateV1ToV2(data)`) y completando la carga al inicio en `GameBootstrap.LoadCurrentState()` (que en V1 omitía restaurar `inventoryItems`, `tentStashItems` y `tentState` al arrancar):
- **Nuevos campos en `GameSaveData`:**
  - `int wantedStars` (estado Marcado de `PlayerRecognitionState`).
  - `string equippedMaskItemId`, `int activeWeaponHotbarIndex`, `List<string> equippedGearIds`.
  - `List<SavedHiredWorker> hiredWorkers` (`workerId`, `assignedZoneId`, `personality`, `declaredCash`, `skimmedCash`, `loyalty`, `slackingSuppressedUntilHour`).
  - `List<string> purchasedZoneIds` / `zoneOwners` extendido a las 9 cuadras (distinguiendo cuadras ya compradas para que si las perdés por invasión las recuperes peleando sin volver a pagar).
  - `int totalGamblingNetProfit`, `int timesArrested`, `int carsSavedCount`, `int carsLootedCount`.
- **Migración segura v1 -> v2:** un save de V1 carga sin errores con `wantedStars = 0`, `hiredWorkers` vacío, las 6 cuadras nuevas en su estado inicial (líderes/en venta) y el inventario + stash de carpa restaurados por completo.

### 2.4 Localización Obligatoria (ES / EN)
Cada hito de Fase 2 agrega sus claves nuevas tanto en `UI_Strings_es`/`UI_Strings_en` como en `Barks_Strings_es`/`Barks_Strings_en` (y `Items_Strings` si aplica), manteniendo el selector de idioma funcional en 100% de las pantallas nuevas (Inventario, Tiendas, Reducidor, Empleados, Cárcel, Blackjack, Tragaperras y alertas de robo).

### 2.5 Input System (Extensiones limpias)
Sobre `Assets/InputSystem_Actions.inputactions` (manteniendo los mapas de V1 intactos):
- `OnFoot`: agregar `ToggleInventory (I)`, `ToggleMask (M)`, `HotbarScroll (Mouse Scroll)` y desambiguar `ContextCrime (F)` por herramienta/contexto:
  - Auto estacionado + **Ganzúa activa en hotbar** -> `Forzar puerta`.
  - Auto estacionado sin ganzúa activa -> mantener `F` sigue **rayando el auto** (V1 intacto).
  - Peatón civil no hostil en rango + **Arma equipada en mano** -> `Asaltar` (suprime empujón solo en ese contexto).
  - En combate o sin arma -> `F` sigue haciendo **Empujón** (V1 intacto).
- Nuevo Action Map `OverlayUI` (compartido por Inventario, Tiendas, Blackjack, Tragaperras y Menú de Empleado): cursor libre, `Close (Esc)`.
- Nuevo Action Map `LockpickMinigame`: `PinStrike (LMB / Space)`, `Cancel (Esc / RMB)`.

---

## 3. Roadmap Maestro de Hitos — Fase 2 (Hitos 7 a 13)

| Hito | Nombre | Specs cubiertos | Dependencias | Entregable jugable e independiente |
|---|---|---|---|---|
| **Hito 7** | **Arreglos de Calle V1, Inventario Visible y UI de Tiendas** | `01` | Ninguna (sobre `main` V1) | Indicadores sobre autos que buscan estacionar, NPCs con movimiento real, carteles luminosos al derecho, Hotbar Croto + Equipamiento + Panel Inventario/Carpa + UI de Tiendas (compra y venta). |
| **Hito 8** | **Mapa Abierto de 4 Barrios, Territorio y Defensa de Autos** | `02` | Hito 7 (UI/notificaciones) | `Neighborhood_01.unity` expandida con los 4 barrios caminables (Urbano, Estadio, Peligroso, Ricos), optimización por distancia, conquista violenta + compra de cuadras y defensa física de autos contra ladrones NPC. |
| **Hito 9** | **Reclutamiento de Indigentes, Empleados y Supervisión** | `03` | Hito 8 (9 cuadras y 4 barrios) | Indigentes reclutables en plazas/calles (aceptan o te mandan a cagar), empleados estacionando autos en vivo + simulación remota, vagancia/afano interno y supervisión física + pestaña de equipo en el celular. |
| **Hito 10** | **Robos (Autos y Peatones), Máscara y Kiosco Reducidor** | `04` | Hito 7 (Inventario/Equipo/Tiendas) + Hito 8 (Barrio Peligroso) | Ganzúa + minijuego fácil + saqueo interior (guantera/radio sin manejar), asalto a peatones con arma (entrega/pelea/fuga), máscara + estado Marcado tipo estrella y Kiosco Reducidor vendiendo lo robado. |
| **Hito 11** | **Cárcel Jugable Rápida (`Prison_01.unity`)** | `05` (§1) | Hito 10 (minijuego fuga + Marcado) | Escena compacta de cárcel (`30–90 s`), `PrisonSceneJailHandler` conectado a arrestos reales, las 4 salidas (fianza, condena/cucheta, fuga rápida, botonear) y retorno limpio a la Comisaría. |
| **Hito 12** | **Garito Clandestino de Apuestas (Blackjack y Tragaperras)** | `05` (§2) | Hito 8 (Barrio Peligroso) | Garito en Barrio Peligroso con Blackjack completo, máquinas Tragaperras con premios/Jackpot, `TransactionSource.Gambling` y mini-redada rara. |
| **Hito 13** *(Independiente)* | **Modelos 3D Low-Poly de Edificios (Estilo *Schedule I*)** | `06` (§1) | **Ninguna** *(ejecutable en cualquier orden)* | Kit modular de edificios 3D FBX/prefabs estilo *Schedule I* para los 4 barrios (Urbano, Estadio, Peligroso, Ricos + mobiliario urbano), enchufados bajo `Visuals` reemplazando los bloques de greybox. |
