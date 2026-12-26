# Diseño: Rediseño Paramétrico del Mapa de `Neighborhood_01` (Opción 1)

**Fecha:** 2026-12-26  
**Escena objetivo:** `Assets/_Project/Scenes/Neighborhood_01.unity`  
**Enfoque elegido:** Opción 1 — Reconstrucción limpia desde una grilla matemática única (`CityLayoutSpec`), manteniendo los 4 cuadrantes + rotonda central, compactando escala, mudando el inicio a 1 cuadra dentro del Barrio Comercial y corrigiendo señalización, veredas y tráfico.

---

## 1. Intención y Por Qué

El mapa actual de `Neighborhood_01.unity` arrastra cuatro capas de construcción superpuestas (`Environment_Cuadra1`, `Environment_Buildings3D`, `WorldExpansion_Fase4` y los builders parciales de Hito 21/22/24) con coordenadas hardcodeadas en múltiples scripts sin fuente de verdad única. Esto provoca:
- Calles que se ensanchan o angostan (bases de manzanas con margen extra `+1.6 m` y la vereda vieja de `Environment_Cuadra1` invadiendo `1.25 m` de la avenida Sur).
- Autos estacionados pisando veredas o esquinas de bocacalles.
- Baldíos vacíos (manzana `P_NE` junto a la rotonda sin construir y esquinas de rotonda cortadas).
- Edificios mal ubicados o duplicados/encimados (`Environment_Buildings3D` superpuesto sobre las avenidas, `Garito_Interior` en coordenadas viejas dentro de Ricos, tiendas y carpa en la avenida Sur).
- Veredas sobredimensionadas y vacías (`4–5 m` de losa gris entre las fachadas y el cordón porque los edificios se colocaban a un offset fijo desde el centro de la manzana).
- Calles internas sin señalización ni cartelería legible.
- Inicio del juego en la avenida Sur (entre Peligroso y Estadio) en lugar de **1 cuadra del Barrio Comercial**, además de un bug en `DistrictActivationManager_urbano` (a `101.7 m` de `cuadra_1` con radio `95 m`) que dejaba desactivado el spawner de tráfico inicial y un `ParkingAimFilter` que solo reconocía nombres viejos (`Road`/`Sidewalk`).

El objetivo es reemplazar ese parcheado por una **ciudad paramétrica exacta, densa, señalizada y viva**, fácil de iterar visualmente en ciclos cortos con capturas desde Unity para feedback continuo del usuario.

---

## 2. Objetivos, No-Objetivos y Anti-Objetivos

### Objetivos
1. **Fuente de verdad geométrica única (`CityLayoutSpec`):** todas las medidas (avenidas, anillo, calles internas, rotonda, manzanas, veredas, cordones, cruces, `StreetZone`s, nodos de tráfico, centros de barrios y minimapa) derivan de una única definición matemática exacta.
2. **Anchos uniformes y estacionamiento 100% sobre calzada:** cero escalones en veredas/calles, cero autos pisando cordón o estacionados dentro de bocacalles.
3. **Cero baldíos y cero edificios duplicados/desubicados:** las 4 manzanas que rodean la rotonda (incluyendo `P_NE`) se completan hasta las esquinas con chaflanes limpios; todos los locales/interiores (`Almacén`, `Cafetería`, `Feria`, `Contacto`, `Comisaría`, `Kiosco Reducidor`, `Garito_Interior`, carpa y vehículos pobres) quedan dentro de su barrio y frente a una vereda real.
4. **Inicio en 1 cuadra del Barrio Comercial (NO):** el jugador empieza en `cuadra_1`, ubicada dentro de la calle comercial principal del cuadrante NO, rodeado de comercios y con `cuadra_2` y `cuadra_3` en cuadras vecinas del mismo barrio.
5. **Fachadas alineadas y veredas con vida:** cada edificio se posiciona según su profundidad real (`BoxCollider` / bounds del prefab) pegado a una línea municipal fija (`3.5 m` Comercial, `4.0 m` Ricos, `3.0 m` Peligroso/Estadio), vistiendo la franja exterior con árboles en canteros, faroles, tachos, hidrantes, paradas, bancos, mesitas de cafetería y carteles legibles.
6. **Señalización vial completa y funcional en el 100% de las calles:** pintura horizontal (doble amarilla, líneas de estacionamiento, flechas de sentido, sendas peatonales y líneas de detención en todos los cruces), cordones codificados por color (rojo puntual de 1–2 lugares con hidrante, amarillo de prohibido/garaje, verde VIP en Ricos) **sincronizados con las reglas reales de `StreetZone.specialZones`**, y carteles verticales con gráfica legible (`P`, prohibido estacionar, sentido único, contramano, VIP, nombres de barrio).
7. **Tráfico constante y funcional en las cuadras controladas:** arreglar activación por barrio, hacer circular tráfico IA también por calles internas comerciales, acelerar la llegada de clientes estacionables en `TrafficSpawner` y asegurar que `ParkingAimFilter` reconozca todas las calles/veredas nuevas.
8. **Iteración visual continua:** trabajar por hitos/pasadas sacando capturas desde Unity (cenital, rotonda, calle comercial a altura de jugador, detalle de vereda/estacionamiento y tráfico en PlayMode) para ajustar con feedback del usuario.

### No-Objetivos
- No se crean modelos 3D FBX nuevos de edificios ni autos en esta fase (se reutilizan los prefabs 3D existentes de `Assets/_Project/Prefabs/`).
- No se modifica la física/manejo de `ValetDriveController` ni `PlayerPoorVehicleController` (corresponde a Hito 23).
- No se crean tipos nuevos de infracción o tarifas de grúa fuera de la mecánica existente de `CurbSegmentDef` (`Driveway` / `NoParking`, preview rojo, reputación y reacción policial).

### Anti-Objetivos (lo que sería un fallo aunque compile)
- Que cualquier calle cambie de ancho a mitad de cuadra o que una vereda sobresalga sobre el asfalto.
- Que un auto estacionado o circulando pise la vereda o atraviese una esquina/edificio.
- Que queden edificios fantasma/duplicados de capas viejas visibles o con colliders bloqueando calles.
- Que al iniciar una partida nueva en `cuadra_1` pasen más de pocos segundos sin ver autos circulando o acercándose a estacionar.
- Romper cualquiera de los tests EditMode o PlayMode existentes (en especial `SceneVisualSwapIntegrityTests`, `BuildingAssetsValidationTests`, `TopDownMinimapTests` y `NeighborhoodSmokePlayModeTests`).

---

## 3. Enfoques Evaluados y Decisión

Se evaluaron tres alternativas antes de definir este diseño:

| Enfoque | Resumen | Trade-offs | Estado |
|---|---|---|---|
| **Opción 1: Reconstrucción paramétrica limpia manteniendo 4 cuadrantes + rotonda** | Un único generador/plano matemático exacto que reconstruye calzadas, manzanas, fachadas alineadas por profundidad real, señalización total, tráfico en calles internas y reubicación de todos los interactuables, mudando `cuadra_1` al Barrio Comercial (NO). | Elimina el 100% de los desfasajes y permite iterar rápido con capturas en Unity; conserva la orientación clara de los 4 barrios, el minimapa y todos los sistemas ya construidos. | **Elegida por el usuario** |
| **Opción 2: Rediseño urbano desde cero sin cruz ni rotonda** | Descartar la simetría de 4 cuadrantes por una ciudad orgánica más chica con una calle principal comercial. | Potencial sensación más orgánica, pero obliga a rehacer desde cero minimapa, estructura de 9 zonas, rutas y lógica territorial antes de iterar visualmente. | Descartada |
| **Opción 3: Parchear la escena actual** | Tapar `P_NE`, ocultar `Environment_Cuadra1`, mover edificios sueltos y agregar pintura encima. | Cambio inicial rápido pero frágil: conserva medidas irregulares y 4 scripts en conflicto en cada iteración futura. | Descartada |

---

## 4. Arquitectura del Plano Maestro (`CityLayoutSpec`)

### 4.1 Sistema de Coordenadas y Escala Compactada
Toda la ciudad se centra en **`Center = (0, 0)`** *(decisión del diseñador para simetría matemática exacta sin offsets heredados)* con huella interior compactada:

- **Cruz de Avenidas Principales (`x = 0` y `z = 0`):**
  - Ancho total de calzada: **`12.0 m`** (`±6.0 m`).
  - Doble línea amarilla central (`±0.14 m`).
  - Mano derecha: carril de circulación centrado en **`±2.0 m`** (`3.2 m` libres); franja de estacionamiento lateral entre `3.6 m` y `6.0 m` (`2.4 m` de ancho), con centro del auto estacionado en **`±4.85 m`** (un sedán de `1.85 m` llega a `5.775 m`, dejando **`22.5 cm` libres antes del cordón**).
- **Rotonda Central (`Center = (0, 0)`):**
  - Radio exterior del asfalto: **`15.0 m`**.
  - Radio interior de la plaza/monumento: **`6.5 m`** (+ cordón amarillo hasta `7.0 m`), dejando **`8.0 m`** de calzada circular.
  - **Chaflanes de esquina en las 4 manzanas centrales (`U_SE`, `R_SW`, `P_NE`, `E_NW`):** las losas de vereda y cordones se extienden hasta el borde exacto de las avenidas (`±6.0 m`) y rodean la rotonda con esquina en chaflán (`R = 15.0 m` a `18.5 m`), con mobiliario y edificios esquineros acompañando la rotonda. Cero baldíos vacíos.
- **Cuadrantes (`x ∈ [±6.0, ±94.5]` = `88.5 m`, `z ∈ [±6.0, ±93.0]` = `87.0 m`):**
  - **Anillo Perimetral Exterior:** calzada de **`11.0 m`** doble mano centrada en `x = ±100.0 m` y `z = ±98.5 m` (borde interior exacto en `±94.5 m` / `±93.0 m`, borde exterior en `±105.5 m` / `±104.0 m`), rodeado de marco perimetral arbolado continuo para que nunca se vea el vacío.
- **Calles Internas Barriales (Mano Única — estilo urbano comercial):**
  - Ancho total de calzada: **`9.0 m`** (`±4.5 m`).
  - **Distribución anti-congestión (decisión del diseñador tras revisión técnica):**
    - Cordón derecho (según sentido de marcha): estacionamiento de **`2.4 m`** (centro del auto en `+3.35 m`, dejando `22.5 cm` libres antes del cordón de `+4.5 m`).
    - Franja central-derecha: carril de aproximación/espera de clientes `CarAIController` (`laneOffsetX = -2.65 m` desde el cordón -> centro en `+0.70 m`, con `0.80 m` de luz lateral respecto a autos estacionados).
    - Franja izquierda: carril libre de sobrepaso/tránsito continuo `RoadTrafficAgent` (centro en `-2.15 m`, dejando `1.00 m` de luz lateral al lado de autos esperando estacionar y `1.425 m` antes del cordón izquierdo). El cordón izquierdo se mantiene libre de estacionamiento en las calles internas para que el tránsito continuo nunca se bloquee ni atraviese clientes.
  - Sentidos alternados en bucle (sin callejones sin salida) señalizados con flechas blancas en piso y carteles de sentido único / contramano en esquinas.

### 4.2 Distribución Exacta de los 4 Barrios

1. **NO — Barrio Comercial / Urbano (`x ∈ [-94.5, -6.0]`, `z ∈ [6.0, 93.0]`):**
   - **Calles internas (`9.0 m`):** `Urb_NS_East` (`x = -34.0`, mano Sur), `Urb_NS_West` (`x = -66.5`, mano Norte), `Urb_EW_Mid` (`z = 49.5`, mano Oeste).
   - **6 manzanas exactas de `23.5 m × 39.0 m` (decisión del diseñador: medidas ajustadas a bounds 1:1 reales de prefabs sin escalar):**
     - Columnas X: `[-94.5..-71.0]`, `[-62.0..-38.5]`, `[-29.5..-6.0]` (`23.5 m` = `3.5 m` vereda + `16.5 m` edificables -> entran 2 edificios espalda con espalda de `7.8 m` con `0.9 m` de pulmón interno sin superponerse).
     - Filas Z: `[6.0..45.0]` y `[54.0..93.0]` (`39.0 m` = `3.5 m` vereda + `32.0 m` edificables -> entran **4 fachadas comerciales 1:1 sin escalar** pared con pared).
   - **Puntos de interés en Barrio Comercial:**
     - **Calle Comercial Principal (`Urb_NS_East`, tramo Sur `z ∈ [6..45]`):** aloja **`cuadra_1` (tu cuadra inicial)**, con `Bld_AlmacenMalaFama` (+ `Shop_AlmacenMalaFama`), `Bld_CafeteriaUrbana` (+ `Sign_CafeteriaUrbana`), `Bld_LocalComercial_A/B`, `Bld_ContactoEsquina` (+ `Shop_Contacto`) y `Bld_DeptoUrbano_A/B/C`.
     - **Plaza Barrial Comercial (`U_SW`, mitad oeste de `[-94.5..-71.0, 6..45]`):** verde urbano con bancos, árboles, `Bld_FeriaPuesto` (+ `Shop_Feria`), tu campamento (`CampTent_Player`, `CardboardSleepSpot`, ítems iniciales de scavenging) y los 4 `PoorVehicle_*` estacionados en un rincón accesible junto a la plaza.
     - **Comisaría (`U_NE`, mirando hacia `Av_NS_North`):** `Bld_Comisaria` (`9.19 m` de fondo, ubicada en lote propio con patio trasero despejado para evitar interpenetración) + `ComisariaExitSpawn` sobre vereda válida.

2. **NE — Barrio de los Ricos (`x ∈ [6.0, 94.5]`, `z ∈ [6.0, 93.0]`):**
   - **Calles internas (`9.0 m`):** `Ricos_NS_West` (`x = 34.0`, mano Norte), `Ricos_NS_East` (`x = 66.5`, mano Sur), `Ricos_EW_Mid` (`z = 49.5`, mano Este).
   - **Vereda ancha de `4.0 m`** con canteros prolijos y árboles altos.
   - **6 manzanas (`23.5 m × 39.0 m`):** `R_NC` aloja la **Dársena VIP** asfaltada con cordón verde en la mitad norte (`z ∈ [72..88]`, 4 cajones en batería) + `Bld_CafeCheto` y `Bld_GaritaSeguridad` al sur de la dársena; el resto combina `Bld_TorreResidencial` y `Bld_Mansion_A/B` rodeados de jardines verdes cerrando toda la manzana hasta la línea de vereda.

3. **SO — Barrio Peligroso (`x ∈ [-94.5, -6.0]`, `z ∈ [-93.0, -6.0]`):**
   - **Calles internas quebradas (`9.0 m`):** `Pel_EW_Mid` (`z = -49.5`, **mano Este** para alinear `zone_peligroso_02` frente a `P_SW`), `Pel_NS_East` (`x = -34.0`, mano Norte), `Pel_NS_West_N` (`x = -66.5`, `z ∈ [-45..-6]`, mano Sur), `Pel_NS_West_S` (`x = -56.5`, `z ∈ [-93..-54]`, mano Sur).
   - **Vereda de `3.0 m`** en tono hormigón gastado.
   - **Todas las 6 manzanas construidas (incluyendo `P_NE` en `[-29.5..-6.0, -45.0..-6.0]`, que antes era el baldío de la Foto 1):**
     - `P_SW` (`x ∈ [-94.5..-61.0]` = `33.5 m × 39.0 m`) aloja `Bld_GaritoClandestino` (`12.72 × 10.72 m`) mirando al Norte hacia `Pel_EW_Mid` con **`Garito_Interior` reubicado exactamente dentro de sus paredes/puertas** y un **callejón trasero caminable** saliendo hacia `Pel_NS_West_S`, más `Bld_KioscoReducidor` (con su `ShopInteractable` activo y señalizado) al lado.
     - Resto de manzanas con `Bld_BolicheNocturno_A/B` (con patio trasero en su lote para evitar superposición) y filas compactas de `Bld_CasaDeteriorada_A/B`.

4. **SE — Barrio del Estadio (`x ∈ [6.0, 94.5]`, `z ∈ [-93.0, -6.0]`):**
   - **Franja Oeste sobre `Av_NS_South` (`x ∈ [6.0, 20.5]`):** vereda `3.5 m` + fachada comercial/deportiva (`Bld_GalponEstadio` y `Bld_PuestoChoripan` mirando a la avenida, reemplazando los cubos viejos de `Environment_Cuadra1`).
   - **Accesos y Playa de Estacionamiento del Estadio (`x ∈ [20.5, 59.5], z ∈ [-84.0, -15.0]`):** accesos asfaltados de `9.0 m` alineados al borde Oeste (`x ∈ [20.5, 29.5]`, centro `x = 25.0`) hacia `Av_EW_East` (Norte) y `Ring_South` (Sur), dejando un cordón continuo de `30 m` al Este del acceso para `zone_estadio_01`, filas pintadas de estacionamiento y luminarias.
   - **Complejo Estadio (`x ∈ [60.5, 94.5], z ∈ [-93.0, -6.0]`):** explanada, cancha verde interior, tribunas perimetrales, 4 torres de luz, `Bld_EstadioFachada` mirando al Oeste hacia la playa y puestos de choripán en los accesos Norte y Sur.

### 4.3 Distribución de las 9 `StreetZone`s (Cero Superposición con Bocacalles)
Cada `StreetZone` vive íntegramente dentro de un tramo recto de vereda (con mínimo `3.5–4.5 m` libres en cada esquina para sendas peatonales), con `laneOffsetX` exacto para que el auto en espera frene en el carril de aproximación y el auto estacionado quede pegado al cordón derecho:

| ZoneId | Barrio | Ubicación exacta | Largo útil | Dueño inicial |
|---|---|---|---|---|
| `cuadra_1` | Comercial (NO) | `Urb_NS_East` tramo Sur (`x = -34.0`, cordón Oeste mirando Sur, `z ∈ [10.5..40.5]`) | `30 m` | **Player (Inicio)** |
| `cuadra_2` | Comercial (NO) | `Urb_NS_West` tramo Sur (`x = -66.5`, cordón Este mirando Norte, `z ∈ [10.5..40.5]`, frente a Plaza/Feria) | `30 m` | Rival (`Defender_Cuadra2`) |
| `cuadra_3` | Comercial (NO) | `Urb_NS_East` tramo Norte (`x = -34.0`, cordón Oeste mirando Sur, `z ∈ [58.5..88.5]`) | `30 m` | Rival (`Defender_Cuadra3`) |
| `zone_ricos_01` | Ricos (NE) | `Ricos_NS_West` tramo Sur (`x = 34.0`, cordón Este mirando Norte, `z ∈ [10.5..40.5]`) | `30 m` | Rival (Compra) |
| `zone_ricos_02` | Ricos (NE) | `Ricos_NS_East` tramo Norte (`x = 66.5`, cordón Oeste mirando Sur, `z ∈ [58.5..88.5]`, junto a Dársena VIP) | `30 m` | Rival (Compra) |
| `zone_peligroso_01` | Peligroso (SO) | `Pel_NS_East` tramo Norte (`x = -34.0`, cordón Este mirando Norte, `z ∈ [-40.5..-10.5]`, junto a `P_NE` y boliches) | `30 m` | Rival (`Lider_zone_peligroso_01`) |
| `zone_peligroso_02` | Peligroso (SO) | `Pel_EW_Mid` tramo Oeste (`z = -49.5`, cordón Sur mirando Este sobre `P_SW`, `x ∈ [-90.5..-64.5]`, frente a Garito/Reducidor) | `26 m` | Rival (`Lider_zone_peligroso_02`) |
| `zone_estadio_01` | Estadio (SE) | `Av_EW_East` tramo Playa (`z = -6.0`, cordón Sur mirando Este al Este del acceso `x=25`, `x ∈ [32.0..58.0]`) | `26 m` | Rival (`Lider_zone_estadio_01`) |
| `zone_estadio_02` | Estadio (SE) | `Av_NS_South` tramo Estadio (`x = 6.0`, cordón Este mirando Norte, `z ∈ [-41.5..-11.5]`, frente a Galpón/Puestos) | `30 m` | Rival (Compra) |

*(Decisión del diseñador: cada cuadra jugable queda en un tramo recto de `33.5–39 m` con `26–30 m` útiles, garantizando 4–5 plazas cómodas sin invadir jamás una bocacalle.)*

---

## 5. Alineación de Edificios, Veredas y Señalización

### 5.1 Algoritmo de Alineación de Fachadas (Solución a Foto 2)
- En lugar de ubicar prefabs a un offset fijo del centro de la manzana, el generador mide los bounds reales (`BoxCollider` / `MeshRenderer` en espacio local) de cada prefab y calcula:
  `pos = bordeCordon + normalHaciaAdentro * (anchoVereda + profundidadPrefab * 0.5f)`
- Así, sin importar si un prefab mide `5.5 m` o `9.8 m` de fondo, **su frente siempre toca exactamente la línea municipal** (`3.5 m` en Comercial, `4.0 m` en Ricos, `3.0 m` en Peligroso).
- En la franja exterior de la vereda (`0.5 m .. 1.4 m` desde el cordón) se distribuye mobiliario con espaciado regular (nunca tapando puertas ni esquinas):
  - **Comercial:** árboles estilizados en canteros cuadrados, faroles orientados hacia la calle, tachos de basura, carteles viales legibles, paradas de colectivo en avenidas, bolardos en esquinas y mesitas/pizarras junto a cafeterías y locales.
  - **Ricos:** canteros continuos de césped, árboles altos prolijos, faroles dobles/limpios, carteles VIP verdes.
  - **Peligroso:** veredas oscuras, menos árboles, hidrantes junto a cordones rojos, faroles espaciados y tachos/contenedores.
  - **Estadio:** explanada limpia, puestos de choripán, faroles de playa y cartelería de estadio.

### 5.2 Señalización Horizontal y Vertical Completa
- **Pintura en piso (100% de las vías):**
  - Avenidas: doble línea amarilla central + línea blanca delimitadora de carril de estacionamiento + flechas de mano derecha + sendas peatonales y líneas de detención en **todos** los cruces (rotonda, calles internas y anillo).
  - Calles internas: línea blanca punteada separando franja de estacionamiento (`±2.1 m`), flechas blancas de mano única al inicio y mitad de cuadra, sendas peatonales y líneas de detención en cada intersección.
  - Cordones 3D rodeando los 4 lados de cada manzana (sin tapar bocacalles): gris estándar (`LegalCurb`), amarillo en tramos puntuales de garaje/prohibido (`Driveway` / `NoParking`), rojo puntual de `5–6 m` (1–2 autos) siempre acompañado de un hidrante rojo (`NoParking`), verde en la Dársena VIP de Ricos.
  - **Sincronización visual ↔ jugabilidad (decisión del usuario):** todo tramo de cordón rojo (hidrante) o amarillo (prohibido/garaje) que caiga dentro de cualquiera de las **9 `StreetZone`s** se emite automáticamente desde `CityLayoutSpec` hacia `StreetZone.specialZones` (`CurbSegmentDef` con `CurbZoneType.NoParking` o `CurbZoneType.Driveway`). Ninguna cuadra pierde más de `5–6 m` (1–2 plazas) para garantizar siempre al menos 3–4 lugares legales cómodos.
- **Carteles verticales legibles (con texturas procedurales generadas como assets `.png`):**
  - `Sign_P` (azul con `P` blanca), `Sign_NoPark` (círculo rojo con `E` tachada), `Sign_OneWay` (flecha blanca sobre fondo azul/negro en esquinas de calles internas), `Sign_WrongWay` (círculo rojo con barra blanca), `Sign_VIP` (verde con `VIP`), más carteles `StreetSignBoard` de entrada a cada barrio y locales clave.

---

## 6. Tráfico Vivo, Spawners y Compatibilidad de Sistemas

1. **Corrección de `DistrictActivationManager`:**
   - Centrar cada uno de los 4 managers exactamente en el centro geométrico de su cuadrante (`(-50.25, 0, 49.5)` Comercial, `(50.25, 0, 49.5)` Ricos, `(-50.25, 0, -49.5)` Peligroso, `(50.25, 0, -49.5)` Estadio).
   - **Calibración de radios en la escena (decisión del diseñador):** configurar en las instancias de escena `activateRadius = 72 m` / `deactivateRadius = 86 m` (manteniendo los defaults estáticos `95 / 108` de `DistrictActivationEvaluator` para compatibilidad con tests). Desde `cuadra_1` (`28.9 m` al centro de Comercial), Comercial está siempre activo, Peligroso se despierta al acercarse al límite, y Ricos/Estadio permanecen dormidos ahorrando CPU/NavMesh hasta acercarte.
   - No desactivar contenedores visuales de edificios (`neighborhoodRoots` vacío para que los edificios de otros barrios se vean siempre en el horizonte, dejando a `DistrictActivationManager` controlar únicamente los `trafficSpawners`).
2. **Tráfico continuo también por calles internas (`Hito22RoadGraphBuilder` + `RoadTrafficManager`):**
   - El grafo `RoadWaypointNode` incluye la cruz de avenidas, la rotonda central, el anillo perimetral **y las calles internas de mano única** circulando por la franja izquierda libre (`-2.15 m`) con giros limpios de 90° sin diagonales y semáforos sincronizados en la rotonda.
   - `RoadTrafficAgent.HasBlockingVehicleAhead()` detecta también vehículos `CarAIController` en maniobra (alineando/reversando) para nunca atravesarlos.
   - `targetTrafficCars = 24` repartidos en la ciudad compactada para que siempre haya tránsito visible pasando por tu cuadra comercial.
3. **Clientes estacionables con mejor ritmo (`TrafficSpawner` + `CarAIController`):**
   - **Fórmula de frecuencia (decisión del diseñador):** `StreetZoneConfigSO.BaseTrafficRateByBlock` se interpreta como **autos por minuto** según bloque horario (`interval = Mathf.Clamp(60f / rate, 2.5f, 8.0f)` -> en `cuadra_1` con `[12, 10, 14]` da `5.0 / 6.0 / 4.3 s`), usando `spawnIntervalSeconds = 4.5 s` como fallback y dividiendo luego por `CityEventSystem.GetTrafficMultiplierForZone`. El timer inicial arranca al `85%` para que el primer cliente llegue en ~1 s al entrar a la cuadra.
   - **Cola dentro de la cuadra (decisión del diseñador):** `maxWaitingCars = 2` y `CarAIController.Initialize()` ubica los puntos de espera dentro del tramo recto de la cuadra (`waitZ = Mathf.Clamp(14f - waitQueueIndex * 6.5f, 3.0f, curbLength - 4.0f)`) para que ningún auto en espera invada jamás la bocacalle anterior.
   - El auto espera en `laneOffsetX` (franja central-derecha) y estaciona en `0` (centro de la franja de estacionamiento a `1.15 m` del cordón derecho).
4. **Superficies de puntería (`ParkingAimFilter`):**
   - Todos los tramos de calzada generados llevan prefijo `Road_` y todas las veredas/bases llevan prefijo `Sidewalk_` (y reforzamos `ParkingAimFilter.IsStreetSurface` si hace falta) para garantizar que el raycast de estacionamiento funcione en el 100% de las 9 cuadras.
5. **Minimapa (`TopDownMinimapUI`):**
   - Actualizar `TopDownMinimapUI` para leer directamente las geometrías y límites desde `CityLayoutSpec`, garantizando correspondencia píxel a píxel entre la escena 3D y el minimapa cenital (con `cuadra_1` en verde dentro del cuadrante NO).
6. **Limpieza segura y tests en verde:**
   - Reemplazar los edificios duplicados/encimados de `CityWorldRoot/Environment_Buildings3D` colocando los edificios 3D reales del Barrio Comercial (al menos 25 `Bld3D_*` con `BoxCollider` sólido activo) dentro de `Environment_Buildings3D`, y mantener `Environment_Cuadra1/Building_Left_0` inactivo visualmente (con `MeshRenderer` y `BoxCollider` desactivados) mientras se desactivan el resto de cubos/calles heredados de `Environment_Cuadra1` y `WorldExpansion_Fase4`.
   - Mantener intactos y reubicados los `>= 3` `ShopInteractable`, `>= 2` `DiegeticRadio`, `Garito_Interior`, `SleepSpotInteractable`, `PoorVehicle_*`, `ComisariaExitSpawn` y todos los NPCs (`Defender_*`, `Lider_*`, `Broker_*`, `Homeless_*`, `Pedestrians_Civiles`).
   - Rebakear `NavMeshSurface_Neighborhood` al final de cada reconstrucción.

---

## 7. Plan de Iteración Visual con Feedback

Para cumplir el pedido explícito del usuario de iterar mucho con fotos y feedback:
1. **Iteración 1 (Estructura vial + manzanas + inicio comercial):** implementar `CityLayoutSpec` y el generador unificado de red vial + manzanas + fachadas alineadas + limpieza de capas viejas + reubicación de `cuadra_1` y puntos de interés. Sacar y mostrar **4 capturas desde Unity** (vista aérea cenital, rotonda + `P_NE`, vista a altura de jugador en `cuadra_1` comercial, y detalle de cordón/estacionamiento).
2. **Iteración 2 (Señalización completa + vestido de veredas):** generar texturas legibles de carteles viales, pintar el 100% de las calles internas y cruces, vestir veredas por barrio (canteros, mesitas, hidrantes, paradas, faroles) y actualizar minimapa. Mostrar **4 nuevas capturas** para feedback.
3. **Iteración 3 (Tráfico fluido + verificación en PlayMode):** reconstruir grafo vial incluyendo calles internas, calibrar `DistrictActivationManager` y `TrafficSpawner`, verificar en PlayMode que pasan autos por `cuadra_1`, que se puede estacionar sin tocar veredas y correr toda la suite EditMode + PlayMode (0 errores, 0 warnings). Mostrar capturas en vivo con tráfico circulando y estacionado.

---

## 8. Qué Queda a Criterio del Implementador
- Paleta exacta de materiales/colores URP Lit para canteros, mesitas, pizarras y detalles menores de props (manteniendo la guía de estilo *Croto / Villero Estilizado* de Fase 3).
- Organización interna de los archivos C# del generador Editor (ej. dividir `CityLayoutSpec` en Runtime/Data y el builder modular en `Assets/_Project/Editor/CityBuilder/`).
- Posiciones exactas de los peatones civiles y autos estacionados ambientales dentro de las reglas geométricas definidas (siempre sobre vereda libre o cajón de estacionamiento a `1.15 m` del cordón).
