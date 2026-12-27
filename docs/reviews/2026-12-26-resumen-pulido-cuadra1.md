# Resumen — Última pasada de pulido de Cuadra 1

**Fecha:** 2026-12-26

Este archivo resume en lenguaje simple los cambios visuales, correcciones y pruebas realizadas para cerrar el pulido de la primera cuadra (`cuadra_1`).

---

## 1. Fachadas con más vida y menos "clones"
- **Identidad propia por local:** se eliminó la repetición de colores entre comercios. Ahora cada frente se distingue claramente:
  - **Vereda Oeste:** Almacén (ocre/rojo), Cafetería (crema/verde con madera), Kiosco 24hs (terracota con toldo bordó/crema) y Contacto (gris gastado).
  - **Vereda Este:** Panadería (menta suave con toldo azul marino/crema y maceta en la puerta), edificio de departamentos (ladrillo con base piedra) y Ferretería (piedra París con toldo verde inglés/crema).
- **Más volumen y relieve:** se agregaron marcos, alféizares y cajones de persiana en ventanas y vidrieras, zócalos de granito apoyados en la vereda, escalones y manijas en las puertas, y cornisas en los remates superiores.
- **Mejor revoque y vidrios:** las paredes suman una textura suave de revoque porteño y los escaparates dejaron de verse como rectángulos amarillos planos, pasando a tener reflejo y sensación de profundidad.

## 2. Todo mejor integrado al escenario
- **Árboles más orgánicos:** se cambiaron las copas redondas tipo "globo" por copas low-poly facetadas, con siluetas y tonos distintos entre sí y troncos bien asentados en los canteros.
- **Parches de asfalto naturales:** se reemplazaron los rectángulos oscuros duros del medio de la calle por parches irregulares y difuminados que no cortan la línea blanca.
- **Sin elementos flotando:**
  - Los focos de los 4 faroles y sus luces nocturnas se alinearon exactamente con sus cabezales reales.
  - Los volantes callejeros se pegaron al ras de los postes de luz.
  - Se agregó un caño de bajada a la caja eléctrica de la pared.
  - Se sumaron bases/collarines a los carteles de tránsito (`P` y `No Estacionar`).

## 3. Bugs reales corregidos en Play Mode
- **Cartel gigante sobre los autos:** el indicador flotante se veía enorme y mostraba un texto interno (`indicator_park_valet`). Se achicó, pasó a mostrar texto limpio (**"VALET"** / **"ESTACIONAR"**) y ahora respeta la profundidad para no atravesar paredes.
- **Radios mudas:** la radio del almacén no arrancaba sola al entrar a jugar. Ahora comienza a reproducirse automáticamente en `Start()`.

## 4. Pruebas y estado general
- **Tests automáticos:** pasaron **464/464 en EditMode** y **1/1 en PlayMode**, incluidos los dos que habían quedado pendientes en el informe anterior.
- **Rendimiento:** ~190–230 FPS en el Editor (`GPU 2.40–3.52 ms`, `97%` de renderers estáticos en `cuadra_1`).
- **Pendiente manual:** realizar la caminata real de 5 minutos con teclado, mouse y auriculares para confirmar al gusto la sensación de cámara/headbob, las interacciones seguidas y el volumen relativo de pasos, ambiente y radio.

---

## Referencias
- Informe técnico completo: `docs/reviews/2026-12-26-ultima-pasada-pulido-cuadra1.md`
- Capturas comparativas: `Assets/Screenshots/pulido-cuadra1-v2/` (`00_initial`, `01_facades`, `02_final`)
