# 00 — Visión General, Decisiones de Diseño y Arquitectura de Fase 2

> **Proyecto:** Cuidacoches Simulator — **Fase 2 (Expansión Imperio, Crimen, Inventario y Arte de Edificios)**
> **Motor:** Unity 6 (URP `17.7.0`, Input System `6.7.0`, uGUI `2.7.0`, 3D)
> **Prerrequisito cumplido:** V1 completa en `main` (Hitos 1 a 6 + Modo Dios + HUD Croto + modelos 3D de NPCs + cierre de huecos).
> **Estado:** Especificación de diseño Fase 2 (Hitos 7 a 13).

---

## 1. Intención y el "Por Qué"

V1 demostró que el núcleo minuto a minuto en 1ra persona (estacionar autos, limpiar vidrios, sobrevivir en la calle, pelear con rivales y esquivar a la policía en 3 cuadras) es divertido y funciona sobre una arquitectura modular limpia. Sin embargo, al cerrar V1 aparecen dos necesidades claras:

1. **Cerrar las fricciones visibles de V1 que cortan la inmersión:** hoy la tienda descuenta plata sin mostrar qué compraste ni qué llevás encima (no hay UI de tienda ni de inventario/hotbar), los autos que buscan estacionar no tienen indicador claro, varios NPCs civiles y cuidacoches quedan quietos en escena y los carteles luminosos de los locales se leen dados vuelta.
2. **Dar el salto de "sobrevivir en tu cuadra" a "armar tu imperio callejero y vida criminal":** expandir la ciudad a **4 barrios distintos conectados siempre a pie**, defender tus autos de ladrones reales, reclutar indigentes como cuidacoches (y controlarlos para que no sean vagos ni te afanen), sumar robos a autos estacionados y a peatones con máscara, vivir una cárcel rápida y graciosa al caer preso, apostar en un garito clandestino del Barrio Peligroso y vestir los barrios con edificios 3D estilo *Schedule I*.

---

## 2. Objetivos, No-Objetivos y Anti-Objetivos

### Objetivos (Goals)
- **Corregir la legibilidad y usabilidad inmediata de calle:** ver claramente qué comprás, qué tenés equipado, qué autos buscan estacionar, carteles al derecho y NPCs vivos caminando y laburando.
- **Imperio físico y activo, no un menú pasivo:** caminar o ir en bici/motito por 4 barrios con identidades marcadas, ver a tus empleados estacionar autos en vivo y tener que caerles de sorpresa para vigilar que no estén boludeando o robándote plata.
- **Cuidar autos de verdad:** defender los vehículos de tu cuadra corriendo a interceptar ladrones NPC antes de que completen el robo.
- **Riesgo criminal táctil y legible:** forzar autos estacionados para saquear guantera/radio, asaltar peatones con arma y máscara (con estado "marcado" si te descubren sin máscara), vender botín en el kiosco reducidor, apostar en el garito clandestino y caer en una cárcel jugable corta y ágil.
- **Coherencia visual estilo *Schedule I*:** reemplazar el greybox de edificios por un kit modular de modelos 3D low-poly expresivos y "medios boludos", ejecutable de forma independiente sin bloquear el resto de los hitos.

### No-Objetivos de Fase 2
- **Multijugador / Co-op:** Fase 2 sigue siendo 100% single-player.
- **Robar autos para manejarlos y venderlos en desarmadero (estilo GTA):** el robo de autos en Fase 2 es **saqueo de interior** (ganzúa -> entrar sin encender/manejar -> robar guantera y radio). Conducir autos ajenos queda exclusivo del modo Valet.
- **Simulador carcelario largo o complejo:** la cárcel no es un juego aparte ni tiene rutinas de varios días.
- **Escenas aditivas / streaming multi-escena para la ciudad:** toda la ciudad abierta de 4 barrios vive en **una sola escena conectada**; solo la cárcel usa escena aparte.
- **Gráficos fotorealistas AAA o modelos ultra HD:** se mantiene estrictamente la estética estilizada low-poly estilo *Schedule I*.
- **Otros juegos de apuestas más allá de Blackjack y Tragaperras:** quedan diferidos (la arquitectura del garito queda extensible para sumarlos en Fase 3).

### Anti-Objetivos (Qué haría fracasar Fase 2 aunque compile y pase tests)
- **Dejar al jugador atrapado en la cárcel mucho tiempo:** la cárcel **nunca** debe superar los **30 a 90 segundos reales** si el jugador quiere salir rápido. El juego trata sobre la calle, no sobre estar encerrado.
- **Convertir el imperio en un "idle clicker" desde un menú:** contratar empleados no debe significar dinero infinito sin fricción; si no los supervisás, se ponen vagos o te afanan parte de la caja.
- **Romper el HUD Croto con menús sobrecargados:** la hotbar visible debe integrarse con la estética sucia/minimalista de V1, y el inventario/tiendas solo abren paneles limpios cuando el jugador los invoca.
- **Que el mapa de 4 barrios se sienta vacío o mate los FPS:** se usa simulación por distancia (cerca = NPCs y autos físicos; lejos = simulación liviana de recaudación y eventos).
- **Que los edificios 3D dependan de completar los hitos de gameplay:** el Hito 13 (Modelos 3D de Edificios) debe poder ejecutarse en paralelo o antes/después de los otros hitos porque reemplaza únicamente la capa `Visuals`.

---

## 3. Enfoques Evaluados y Decisión

Antes de redactar esta suite se evaluaron tres enfoques sobre la arquitectura actual de Unity 6:

1. **Enfoque 1 — Suite Modular estilo V1 + 7 Hitos en orden "Mundo primero" *(ELEGIDO)***
   - *Cómo:* 7 specs en `docs/specs/fase2/` (`00` a `06`) + 7 hitos incrementales (`Hito 7` a `Hito 13`). Primero se cierran arreglos V1 + Inventario/Tiendas (`Hito 7`), luego se construye la escena abierta de 4 barrios + conquista/compra + defensa de autos (`Hito 8`), luego reclutamiento/supervisión de empleados (`Hito 9`), luego robos/máscara/reducidor (`Hito 10`), cárcel rápida (`Hito 11`), garito de apuestas (`Hito 12`) y el kit de edificios 3D independiente (`Hito 13`).
   - *Por qué se eligió:* cada sistema nuevo (empleados, reducidor, garito, picos del estadio, policía estricta de barrio rico) nace directamente en su barrio definitivo sin reubicaciones temporales, y cada hito queda acotado, compilable y cubierto por tests EditMode.
   - *Trade-off:* más archivos de documentación y planes al principio; robos y apuestas entran en la segunda mitad del roadmap.
2. **Enfoque 2 — Suite Modular + 7 Hitos en orden "Crimen primero, 4 barrios después"**
   - *Trade-off:* entregaba robos, cárcel y apuestas antes sobre el barrio inicial, pero obligaba a ubicar temporalmente garito y reducidor en Cuadra 3 y después mudarlos y rebalancear tráfico/economía al crear los 4 barrios.
3. **Enfoque 3 — Un único Spec consolidado + 4 Mega-Hitos agrupados**
   - *Trade-off:* menos documentos que leer, pero cada hito mezclaba demasiados subsistemas (UI, IA, guardado, escena nueva), dificultando el aislamiento de bugs y el testing incremental en Unity.

---

## 4. Decisiones Confirmadas del Autor vs. Decisiones del Desarrollador

### Decisiones fijas del autor
- **Arreglos V1 obligatorios:**
  - Indicadores visibles arriba de los autos que buscan estacionar.
  - Arreglar NPCs civiles y cuidacoches hoy quietos (no solo la policía debe moverse).
  - Dar vuelta los carteles luminosos de los locales para que se lean al derecho desde la perspectiva del jugador.
- **Inventario y Tiendas:** agregar inventario/hotbar visible y UI de tiendas real para ver qué se compra, equipar ítems y vender objetos robados.
- **Estructura del mundo:** toda la ciudad siempre accesible a pie en **una sola escena abierta** (`Neighborhood_01.unity`); la **Cárcel** en **escena aparte** (`Prison_01.unity`).
- **4 Barrios en Fase 2:**
  1. **Barrio Urbano (principal/inicial):** urbano normal con cafetería/comercios.
  2. **Barrio del Estadio:** contiene un estadio con gran movimiento ciertos días de la semana.
  3. **Barrio Peligroso:** boliches nocturnos siempre abiertos, alta agresividad callejera, alto riesgo sobre autos, aloja el **kiosco reducidor** y el **garito de apuestas**.
  4. **Barrio de los Ricos:** zona adinerada.
- **Defensa de autos cuidados:** ladrones NPC intentan robar autos cuidados con una ventana de varios segundos para llegar corriendo y pelear contra el ladrón.
- **Adquisición y defensa territorial de cuadras:** mixta — algunas cuadras se ganan violentamente (derrotando al líder de la cuadra) y otras se compran con dinero; además, **si dejás una cuadra sin vigilancia o con un empleado vago, un rival te la puede volver a sacar** (con alerta al celular para defenderla o recuperarla peleando).
- **Contratación y supervisión de cuidacoches NPC:** reclutar indigentes en calles y parques (algunos aceptan, otros te mandan a cagar); trabajan físicamente estacionando autos en sus cuadras; pueden ponerse vagos o robar parte de las ganancias, obligando al jugador a ir a chequearlos.
- **Cárcel jugable rápida:** duración muy corta (el juego no trata de estar preso) con **4 salidas** — pagar, cumplir/acelerar condena, escaparse (con minijuego simple) y botonear/arreglo sucio.
- **Apuestas clandestinas:** ubicadas en un **garito de interior 3D caminable directo** en el Barrio Peligroso (se entra caminando desde la calle), inicialmente **Blackjack** y **Tragaperras**.
- **Robo de autos:** forzar con ganzúa en minijuego fácil, meterse adentro (sin poder encenderlo ni manejarlo) y robar **guantera** y/o **radio** (puede tener ambos, uno o nada).
- **Robo a personas y Máscara:** requiere llevar un **arma equipada** (no necesariamente de fuego); usar **máscara** para evitar quedar **marcado** (estilo estrella de GTA); las víctimas pueden entregar cosas, negarse y pelear, o escapar corriendo. Todo lo robado se vende en un **kiosco del Barrio Peligroso**.
- **Modelos 3D de edificios:** último hito, **independiente** de los demás hitos de Fase 2, estética estilizada low-poly tipo *Schedule I* (no ultra HD ni AAA).

### Convención para decisiones del desarrollador
Cualquier parámetro numérico inicial, fórmula de balance o detalle técnico no dictado explícitamente por el autor aparece marcado como **`[Propuesta del desarrollador]`** para poder tunearse libremente en playtest.

---

## 5. Índice de Documentos de Fase 2 y Mapeo a Hitos

| Doc | Archivo (`docs/specs/fase2/`) | Qué especifica | Hitos asociados |
|---|---|---|---|
| **00** | `00-vision-y-arquitectura-fase2.md` | Visión, goals/anti-goals, enfoques evaluados, decisiones fijas e índice maestro | General |
| **01** | `01-arreglos-calle-inventario-y-tiendas.md` | Indicadores sobre autos, movimiento de NPCs, carteles al derecho, Hotbar Croto, Inventario/Equipamiento, Stash y UI de Tiendas/Reducidor | **Hito 7** |
| **02** | `02-mapa-4-barrios-territorio-y-defensa-autos.md` | Escena abierta de 4 barrios, activación por distancia, adquisición de cuadras (líder + compra) y defensa de autos contra ladrones | **Hito 8** |
| **03** | `03-reclutamiento-empleados-y-supervision.md` | Indigentes reclutables, asignación de cuadras, trabajo físico + simulación remota, vagancia/robo interno y supervisión activa | **Hito 9** |
| **04** | `04-robos-mascara-y-reducidor.md` | Ganzúa + saqueo interior (guantera/radio), asalto a peatones con arma, máscara + estado "Marcado" y kiosco reducidor | **Hito 10** |
| **05** | `05-carcel-jugable-y-apuestas.md` | Cárcel jugable rápida (`Prison_01.unity`, 4 salidas) y Garito clandestino (Blackjack + Tragaperras) | **Hitos 11 y 12** |
| **06** | `06-edificios-3d-arquitectura-y-roadmap-fase2.md` | Kit modular 3D de edificios estilo *Schedule I* (independiente), contratos C#, `SaveData v2`, localización y roadmap completo de Hitos 7–13 | **Hito 13** + Transversal |
