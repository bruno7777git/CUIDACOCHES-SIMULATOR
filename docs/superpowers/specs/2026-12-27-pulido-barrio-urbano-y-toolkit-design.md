# Diseño — Toolkit de Pulido Urbano y Cierre de Barrio Urbano (`cuadra_2` y `cuadra_3`)

- **Fecha:** 2026-12-27
- **Escena objetivo:** `Assets/_Project/Scenes/Neighborhood_01.unity`
- **Referencia de estándar:** `cuadra_1` (documentada en `docs/reviews/2026-12-26-ultima-pasada-pulido-cuadra1.md`)
- **Alcance de este hito:** Infraestructura compartida de pulido (`CityPolishToolkit`), escalado de iluminación nocturna por distancia/barrio (`TimeOfDaySystem`), y pulido completo de `cuadra_2` y `cuadra_3` para cerrar el **Barrio Urbano**.

---

## 1. Intención y Propósito

`cuadra_1` estableció el estándar visual, arquitectónico, de integración y de verificación de *Cuidacoches Simulator*. El objetivo general es extender ese estándar a las **8 cuadras jugables restantes** del mapa abierto, avanzando **cuadra por cuadra y barrio por barrio**, conservando la personalidad propia de cada barrio (Urbano, Ricos, Peligroso y Estadio).

Este primer documento diseña:
1. La base técnica compartida que evita duplicar código al escalar de 1 a 9 cuadras.
2. El cierre completo del **Barrio Urbano** (`cuadra_2` y `cuadra_3`), manteniendo cohesión porteña con `cuadra_1` pero dando identidad propia a cada calle y comercio.

Los barrios restantes (**Ricos**, **Peligroso** y **Estadio**) se diseñarán y ejecutarán en iteraciones consecutivas apoyándose en este mismo toolkit.

---

## 2. Objetivos, No-Objetivos y Anti-Objetivos

### Objetivos
- **Toolkit reutilizable (`CityPolishToolkit`):** centralizar las primitivas probadas en `cuadra_1` (materiales/texturas arquitectónicas, molduras/marcos/zócalos/persianas/cornisas, árboles low-poly facetados, carteles con `WorldTextDepthTested`, parches orgánicos de asfalto, alineación de luminarias al cabezal real, collarines de señales, alcantarillas/volantes, static batching y captura de vistas estandarizadas).
- **Iluminación nocturna escalable:** actualizar `TimeOfDaySystem` para soportar perfiles de luz por barrio (color e intensidad base por farol) y **culling por distancia** respecto a la cámara/jugador en Play Mode, evitando saturar el límite de luces adicionales de URP Forward o degradar FPS al crecer a 9 cuadras.
- **Cierre de `cuadra_2` y `cuadra_3` al estándar de `cuadra_1`:**
  - `0` clones visuales entre comercios/edificios visibles en una misma cuadra.
  - Relieve arquitectónico real (marcos 3D, alféizares, cajones de persiana, zócalos pegados a la vereda, escalones/manijas, cornisas, vidrios con profundidad y reflejo).
  - Integración limpia sin elementos flotantes (árboles facetados en canteros, parches de asfalto orgánicos sin cortar líneas viales, focos y luces alineados al cabezal real de cada poste, volantes al ras del fuste, collarines en señales verticales).
  - Remate arquitectónico coherente en el tramo Este de `cuadra_3` (lindero a la Comisaría) para eliminar vacíos visuales.
  - Verificación objetiva con capturas comparativas (mañana, mediodía fachadas E/O, atardecer, noche), auditoría de static batching (`>= 95%`) y batería completa de tests en verde.

### No-Objetivos (fuera de este hito)
- No modificar `cuadra_1` ni su jerarquía `Cuadra1_Polish_Root` (ya está cerrada como línea base).
- No pulir aún las avenidas conectoras, la rotonda central ni los barrios Ricos, Peligroso y Estadio.
- No modificar prefabs globales de edificios (`Assets/_Project/Prefabs/Buildings/**`) con cambios que puedan alterar otros barrios; todos los overrides de materiales y piezas arquitectónicas se aplican por instancia de escena.
- No alterar lógica de gameplay, rutas de tráfico, `StreetZone` bounds, NavMesh ni colliders jugables existentes.

### Anti-Objetivos (qué haría fallar el resultado aunque compile)
- Repetir los mismos comercios o paletas de `cuadra_1` haciendo que `cuadra_2` y `cuadra_3` se vean como copias.
- Dejar huecos vacíos en el frente Este de `cuadra_3` o props bloqueando veredas, rampas de cordón o cajones de estacionamiento.
- Agregar luces puntuales sin culling por distancia ni control de presupuesto (generando popping, exceso de costo GPU o luces apagadas por límite de URP).
- Romper `Neighborhood_01.unity` (debe mantenerse en YAML `ForceText`) o romper algún test de EditMode/PlayMode (especialmente `SceneVisualSwapIntegrityTests`).

---

## 3. Enfoques Evaluados y Decisión

| Enfoque | Descripción | Tradeoffs | Decisión |
|---|---|---|---|
| **A. Toolkit compartido + Aplicador por barrio** | Extraer primitivas reutilizables a `CityPolishToolkit` y crear un aplicador idempotente por barrio (`BarrioUrbanoPolishApplier` para `cuadra_2` y `cuadra_3`), manteniendo `cuadra_1` intacta. | Requiere un paso inicial ordenado para armar el toolkit, pero acelera y estandariza los 3 barrios siguientes sin duplicar código. | **Elegido** |
| **B. Scripts independientes por cuadra** | Copiar `Cuadra1PolishApplier` + `Cuadra1FinalPolishPass` por cada cuadra. | Arranque rápido en `cuadra_2`, pero acumula miles de líneas duplicadas y complica cambios transversales. | Descartado |
| **C. Integrar todo en `CityParametricBuilder.cs`** | Meter el pulido fino dentro del generador estructural del mapa (~2.800 líneas). | Riesgo alto de afectar `cuadra_1`, tráfico o colliders en cada iteración visual. | Descartado |

---

## 4. Diseño Técnico

### 4.1 `CityPolishToolkit` (Editor compartido)
Se creará `Assets/_Project/Editor/CityPolishToolkit.cs` (namespace `Cuidacoches.EditorTools`) como biblioteca estática reutilizable por todos los barrios. Reutiliza los assets generados en `Assets/_Project/Art/Textures/Cuadra1Polish/`, `Materials/Cuadra1Polish/` y `Meshes/Cuadra1Polish/` cuando correspondan (por ejemplo `Mesh_C1_Canopy_A/B/C`, `Mesh_C1_Trunk`, `Tex_C1_PlasterStucco`, `Tex_C1_ShopGlassLit/Dark`, `Tex_C1_ShutterMetal`, `Tex_C1_PlinthGranite`, `Tex_C1_OrganicAsphaltPatch`, `Tex_Sewer_Grate`, `Tex_Street_Flyer`, `Tex_Cardboard_Box`, `Tex_OilStain_Soft`, shader `Cuidacoches/WorldTextDepthTested`), y permite crear materiales específicos por barrio bajo `Assets/_Project/Art/Materials/DistrictPolish/<Barrio>/`.

Primitivas que proveerá `CityPolishToolkit`:
1. **Materiales y overrides locales:** creación/carga idempotente de materiales URP Lit (revoque, vidrio, toldo, chapa, zócalo, madera, hierro) y `OverrideBuildingMaterials(buildingName, map)` sobre `sharedMaterials` de la instancia.
2. **Arquitectura de fachadas:** builders idempotentes para zócalos de granito apoyados a `SidewalkTopY - 0.02f`, escalones y manijas de puerta, marcos 3D con jambas/dintel/alféizar para escaparates y ventanas de planta alta, cajones de persiana metálica, cornisas superiores y carteles comerciales con respaldo de chapa + marco + `TextMesh` usando `Cuidacoches/WorldTextDepthTested`.
3. **Integración ambiental:**
   - Reemplazo de árboles esféricos por árboles low-poly facetados (`Mesh_C1_Canopy_A/B/C` + `Mesh_C1_Trunk`) ocultando los renderers originales sin borrar el GameObject base del builder (idempotente y seguro para referencias).
   - Parches orgánicos de asfalto (decals bajos sobre `RoadTopY + 0.004f`) respetando la línea vial.
   - Alineación de focos emisivos + `PointLight` nocturna a partir de los bounds reales del cabezal de cada `Prop_PosteLuz`, más asignación del componente/perfil de luz.
   - Collarines metálicos de anclaje en la base de señales verticales (`Sign_P_*`, `Sign_NoPark_*`, `Sign_OneWay_*`).
   - Props grounded: alcantarillas en cordón, cajas/cajones, volantes pegados al fuste del poste, cajas eléctricas con caño vertical hasta la vereda, macetones con arbusto facetado.
4. **Static Batching:** marcado de `BatchingStatic | OccluderStatic | OccludeeStatic` en los contenedores de pulido por barrio.
5. **Auditoría y capturas (`CityPolishInspector`):** generalizar el flujo de `Cuadra1PolishInspector` para capturar las 7 vistas estandarizadas por cuadra (mañana, vereda/punto focal, vista sur/norte, atardecer, noche, fachada Este mediodía, fachada Oeste mediodía) + reporte técnico (`audit.txt`) en `Assets/Screenshots/pulido-<barrio>/<cuadra>/<etapa>/`.

### 4.2 Iluminación Nocturna Escalable (`TimeOfDaySystem` + `StreetLampProfile`)
Actualmente `TimeOfDaySystem` enciende todos los `Light` con `"StreetLampLight"` en el nombre con una intensidad fija (`9.5f`), lo que no escala a 9 cuadras.

Se introduce:
- **Componente liviano `StreetLampProfile` (`Assets/_Project/Gameplay/World/StreetLampProfile.cs`):** opcional en cada `PointLight` de farol, con:
  - `maxIntensity` (default `9.5f`, configurable por barrio/tipo de farol).
  - `lampColor` (default `#FFB85C` sodio cálido; permitirá blanco LED en Ricos, sodio/neón en Peligroso, reflectores en Estadio).
  - `cullDistance` (default `88f` metros).
  - Fallback total: los faroles existentes de `cuadra_1` sin este componente siguen funcionando con los defaults actuales (`9.5f`, `88f`, color actual).
- **Culling por distancia en `TimeOfDaySystem`:**
  - En **Play Mode**: se cachea la referencia a `Camera.main` (o transform del jugador). Durante la noche (`lampFactor > 0.02f`), solo se habilitan los faroles dentro de `cullDistance` (con transición suave de intensidad en los últimos `15 m` del radio para evitar popping brusco). Si es de día, todos quedan `enabled = false` (0 costo GPU). Se actualiza cuando cambia la hora o cuando la cámara se desplaza más de `3 m` (evitando trabajo innecesario por frame).
  - En **Edit Mode** (ej. capturas de `CityPolishInspector` con cámara temporal): si se invoca `ApplyCurrentAtmosphere(Vector3? focusPosition = null)` con posición de cámara, aplica el culling respecto a esa posición (o los enciende todos si `focusPosition == null`), garantizando capturas nocturnas fieles en cualquier cuadra.
- **Presupuesto por cuadra:** máximo **4 luces puntuales sin sombras** por cuadra (3 en la vereda principal + 1 de balance en la vereda opuesta). Con `cullDistance = 88 m`, en cualquier punto del mapa habrá simultáneamente un máximo práctico de ~6–10 luces encendidas de noche (en su mayoría en cuadras adyacentes), bien dentro del presupuesto de URP Forward.

---

## 5. Diseño Visual y Arquitectónico — Cierre de Barrio Urbano

Ambos tramos viven bajo un nuevo contenedor raíz idempotente: **`BarrioUrbano_Polish_Root`** (con subcontenedores `Cuadra2_Root` y `Cuadra3_Root`), dejando `Cuadra1_Polish_Root` sin tocar.

### 5.1 `cuadra_2` — Calle Comercial Popular (Lindera a Plaza y Feria)
- **Ubicación:** `Urb_NS_West` tramo Sur (`x = -66.5`, `z = 6..45`), mano hacia el Norte.
- **Personalidad:** más barrial, transitada y colorida que `cuadra_1` por su cercanía a la Plaza Barrial y la Feria (`U_SW`).
- **Vereda Este (`x = -62.0`, edificios `Bld3D_U_SC_W_0..3`, de Sur a Norte):**
  - `Bld3D_U_SC_W_0` (DeptoA): edificio residencial revoque arena cálido con zócalo de granito oscuro, marcos de ventana profundos y puerta de consorcio con escalón/manija.
  - `Bld3D_U_SC_W_1` (LocalA): **VERDULERÍA** (revoque verde oliva claro + toldo verde/crema + cartel de chapa + cajones de madera pegados a la línea municipal sin invadir vereda).
  - `Bld3D_U_SC_W_2` (DeptoB): edificio de departamentos ladrillo/piedra gris con cornisas y balcones/ventanas enmarcadas.
  - `Bld3D_U_SC_W_3` (LocalB): **ROTISERÍA** (revoque mostaza suave/ladrillo + toldo bordó/crema + cajón de persiana + cartel con chapa).
- **Vereda Oeste (`x = -71.0`, edificios `Bld3D_U_SW_E_0..3`, de Sur a Norte):**
  - `Bld3D_U_SW_E_0` (LocalB): **LAVADERO** (revoque celeste grisáceo porteño + toldo azul/blanco + escaparate con profundidad).
  - `Bld3D_U_SW_E_1` (DeptoC): edificio residencial revoque gris piedra París con molduras crema y zócalo oscuro.
  - `Bld3D_U_SW_E_2` (DeptoA): edificio residencial revoque salmón/terracota apagado (distinto al kiosco de `cuadra_1`) con marcos oscuros.
  - `Bld3D_U_SW_E_3` (LocalA): **PELUQUERÍA** (revoque crema cálido + toldo rojo/blanco + cartel con marco + macetón en entrada).
- **Integración y Dressing de `cuadra_2`:**
  - Árboles: reemplazar `Tree_UrbW_1` por árbol low-poly facetado + sumar 1 árbol facetado en cantero de balance en el extremo norte/sur sin interferir con el cordón estacionable ni señales.
  - Luminarias: alinear focos emisivos + `PointLight` sodio cálido a `Lamp_UrbW_0..2` (vereda Este) y sumar 1 farol de balance (`Prop_PosteLuz` + foco + `PointLight`) en vereda Oeste (`x ≈ -70.0, z ≈ 26.0`) para evitar una vereda en penumbras de noche.
  - Calzada y vereda: 3 parches orgánicos de asfalto sin cruzar la línea vial, 2–3 alcantarillas en cordón, volantes al ras en 2 postes, caja eléctrica con caño en fachada, collarines en `Sign_P_cuadra_2`, `Sign_NoPark_cuadra_2_*` y `Sign_OneWay_Urb_NS_West`, cajones/cajas grounded junto a Verdulería y Rotisería.
  - Entorno visible inmediato: aplicar shader `Cuidacoches/WorldTextDepthTested` y respaldo de chapa a `Sign_Feria` si aún usa texto flotante sin depth test.

### 5.2 `cuadra_3` — Tramo Norte Residencial e Institucional (Lindero a Comisaría)
- **Ubicación:** `Urb_NS_East` tramo Norte (`x = -34.0`, `z = 54..93`), mano hacia el Sur (continuación directa al norte de `cuadra_1`).
- **Personalidad:** un poco más sobria, residencial e institucional que `cuadra_1` y `cuadra_2`, marcada por la presencia lateral de la **Comisaría** en la manzana `U_NE`.
- **Vereda Oeste (`x = -38.5`, edificios `Bld3D_U_NC_E_0..3`, de Sur a Norte):**
  - `Bld3D_U_NC_E_0` (LocalA): **FARMACIA** (revoque blanco roto/piedra clara + toldo verde esmeralda/blanco + cartel limpio + escaparate con profundidad).
  - `Bld3D_U_NC_E_1` (DeptoB): edificio residencial revoque gris cálido con zócalo granito y cornisas marcadas.
  - `Bld3D_U_NC_E_2` (LocalB): **LIBRERÍA** (revoque azul pizarra suave + toldo crema/azul + cajón de persiana + cartel con chapa).
  - `Bld3D_U_NC_E_3` (DeptoC): edificio residencial ladrillo gastado / ocre pálido con marcos oscuros y puerta de consorcio con umbral.
- **Vereda Este (`x = -29.5`):**
  - Norte (`z = 82.0`, `Bld3D_U_NE_W0`, LocalB): **GESTORÍA / BAR DE ESQUINA** (revoque piedra París + toldo verde oscuro/crema + marcos, zócalo, persiana y cartel).
  - **Remate coherente tramo Sur-Centro (`z ≈ 57..75`, frente lateral de la manzana de la Comisaría `U_NE`):**
    - Muro perimetral bajo de mampostería revocada con zócalo de granito, pilares regulares y reja metálica superior oscura acompañando la línea municipal (sin invadir la vereda ni el `StreetZone`).
    - Portón metálico vehicular de servicio cerrado con cartel institucional de chapa (`COMISARÍA 4ª — ANEXO / SALIDA DE PATRULLEROS`) usando `WorldTextDepthTested`.
    - 1–2 macetones / canteros bajos y 1 árbol facetado alineados a la vereda para continuidad visual desde `cuadra_1` hacia `cuadra_3`.
    - Colliders simples en el muro perimetral para que el jugador no lo atraviese.
- **Integración y Dressing de `cuadra_3`:**
  - Árboles: reemplazar `Tree_UrbE_4` por árbol low-poly facetado + 1 árbol facetado en vereda Oeste/Este respetando zonas de estacionamiento.
  - Luminarias: alinear focos emisivos + `PointLight` sodio cálido a `Lamp_UrbE_3..5` (vereda Oeste) y sumar 1 farol de balance en vereda Este (`x ≈ -30.5, z ≈ 68.0`).
  - Calzada y vereda: 3 parches orgánicos de asfalto sin cortar línea vial, 2–3 alcantarillas en cordón, volantes al ras en postes, caja eléctrica con caño, collarines en `Sign_P_cuadra_3` y `Sign_NoPark_cuadra_3_*`, y un par de props sobrios (tacho, cajas junto a Librería, bolardos discretos junto al portón de Comisaría).
  - Entorno visible inmediato: aplicar shader `Cuidacoches/WorldTextDepthTested` y respaldo de chapa a `Sign_Comisaria` si aún usa texto sin depth test.

---

## 6. Criterios de Verificación y Aceptación

1. **Capturas comparativas estandarizadas (Before / After):**
   - `Assets/Screenshots/pulido-urbano/cuadra_2/{00_before,01_after}/` (7 vistas + `audit.txt`).
   - `Assets/Screenshots/pulido-urbano/cuadra_3/{00_before,01_after}/` (7 vistas + `audit.txt`).
   - Revisión visual de todas las vistas para confirmar 0 clones, 0 elementos flotantes, lectura limpia de carteles y buena iluminación nocturna.
2. **Rendimiento y Static Batching:**
   - Static batching `>= 95%` en `cuadra_2` y `cuadra_3` (y `cuadra_1` sin regresión).
   - Culling nocturno verificado: de día `0` faroles encendidos; de noche solo se encienden los faroles dentro de `cullDistance` respecto a la cámara/jugador.
3. **Tests automáticos:**
   - Nuevos tests EditMode para `TimeOfDaySystem` + `StreetLampProfile` (encendido por distancia, apagado de día, respeto de `maxIntensity` y fallback sin componente).
   - Suite completa en verde (`EditMode` + `PlayMode`), incluyendo `SceneVisualSwapIntegrityTests`.
4. **Higiene de escena:**
   - `Neighborhood_01.unity` guardada en YAML `ForceText` limpio y con atmósfera inicial coherente (mañana 10:30).

---

## 7. Decisiones Dejadas al Implementador

Quedan a criterio del implementador durante la ejecución (respetando las reglas anteriores):
- Códigos hexadecimales exactos de cada fachada dentro de la paleta porteña definida.
- Coordenadas finas de cada prop de vereda (respetando siempre pasillo libre de circulación peatonal y sin obstruir cajones de estacionamiento ni triggers de tiendas).
- Nombres/textos específicos de comercios secundarios mientras sean coherentes con el rubro y el tono argentino del juego.
- Desglose interno de clases helper dentro de `CityPolishToolkit.cs` / `BarrioUrbanoPolishApplier.cs`.

---

## 8. Próximos Barrios (Secuencia Acordada)

Una vez cerrado y validado el **Barrio Urbano**, se continuará en el mismo formato (diseño breve de identidad por barrio → ejecución con `CityPolishToolkit` → verificación visual y de tests) sobre las 6 cuadras jugables restantes:
1. **Barrio de los Ricos** (2 cuadras)
2. **Barrio Peligroso** (2 cuadras)
3. **Barrio del Estadio** (2 cuadras)
4. *(Opcional posterior)* Avenidas conectoras y rotonda central.
