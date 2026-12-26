# 02 — Hito 21: Rediseño de Avenidas, Intersecciones, Barrios y Señalización Vial

> **Roadmap:** [`01-roadmap-fase4.md`](01-roadmap-fase4.md)
> **Escena objetivo:** `Neighborhood_01.unity`
> **Guía de estilo:** [`../fase3/00-style-guide-ui-y-arte.md`](../fase3/00-style-guide-ui-y-arte.md)

---

## 1. Diagnóstico actual (problemas a resolver)
- **Falta de conexión real entre calles y barrios:** las vías no forman una red vial continua entre Urbano, Estadio, Peligroso y Ricos.
- **Calles angostas y de un solo sentido:** el ancho actual y el sentido único hacen que la circulación no se sienta como tránsito real ni permita maniobras cómodas.
- **Baja legibilidad vial:** falta diferenciación clara entre calzada, mano/contramano, cruces peatonales y zonas legales vs. prohibidas para estacionar.

---

## 2. Objetivos del rediseño
1. **Rediseñar la red vial completa** (avenidas, calles barriales e intersecciones) para que los 4 barrios queden conectados de forma natural y navegable.
2. **Adoptar doble mano real en avenidas principales** y calles más anchas que permitan circulación fluida, sobrepaso y estacionamiento lateral sin bloquear el carril.
3. **Integrar señalización vial completa:** pintura en el piso, cordones de color y cartelería vertical.
4. **Dejar una base geométrica y lógica limpia** para el Hito 22 (IA de tráfico y estacionamiento fluido) y el Hito 24 (vestido visual de cada barrio).

---

## 3. Especificación propuesta (para iterar)

### 3.1 Jerarquía de vías y anchos sugeridos
| Tipo de vía | Sentido | Ancho de calzada (orientativo) | Función |
|---|---|---|---|
| **Avenida principal** | Doble mano (**2 carriles**: 1 ida + 1 vuelta) | 10–12 m (incluyendo margen/cordón) | Eje conector entre los 4 barrios, flujo constante y semáforos en cruces clave. |
| **Calle barrial** | Doble mano o mano única ancha según cuadra | 8–9 m | Acceso interno a cuadras, estacionamientos y locales de cada barrio. |
| **Acceso / dársena** | Mano única controlada | 5–6 m | Entradas a zonas especiales (Estadio, estacionamientos VIP de Ricos, etc.). |

### 3.2 Conexión entre los 4 barrios
- Definir **al menos una avenida troncal** que articule los 4 barrios (Urbano, Estadio, Peligroso y Ricos) sin callejones sin salida accidentales.
- Garantizar **intersecciones limpias a 90°** (o curvas amplias) con radios de giro aptos para autos de tráfico IA y vehículos del jugador.
- Revisar que cada barrio tenga **entradas y salidas múltiples** para que el tránsito pueda entrar, circular y salir de forma realista.

### 3.3 Intersecciones y semáforos
- Eliminar superposiciones de mallas/veredas en las esquinas.
- Colocar **sendas peatonales** alineadas con las veredas en todos los cruces principales.
- Ubicar **semáforos sincronizados** por eje (Norte-Sur vs. Este-Oeste) en las intersecciones de avenidas principales, con tiempos claros para verde/amarillo/rojo.

### 3.4 Cordones (zonas legales vs. ilegales)
> **Nota de alcance:** En Hito 21 los cordones se implementan **solo a nivel visual** (sin efecto real en el sistema de multas/juego por ahora). **Diseño futuro (backlog):** los colores deberán tener efecto real en la jugabilidad y en la lógica de estacionamiento/multas.
> **Regla de escala (crítica):** Los cordones rojos (**prohibido estacionar**) deben ser **tramos cortos de 1 o 2 lugares de auto** (ej. esquinas, hidrantes, entradas de garaje o rampas) — **nunca tomar una cuadra entera**, dejando el resto de la cuadra disponible para estacionar.

- **Cordón gris / normal:** zona estándar (permitido según señalización). Ocupa la mayor parte de las cuadras.
- **Cordón amarillo:** estacionamiento restringido / zona de precaución (parada breve o prohibición parcial según regla de juego futura).
- **Cordón rojo:** prohibido estacionar en tramos puntuales de **1–2 plazas** (riesgo de multa/grúa, hidrante, esquina, rampa o acceso).
- **Cordón verde / azul (opcional):** zona especial (ej. estacionamiento reservado, valet o VIP en barrio Ricos).

### 3.5 Señalización vial (horizontal + vertical)
- **Pintura en piso:**
  - Doble línea amarilla continua (separación de manos en avenidas).
  - Línea blanca discontinua (separación de carriles del mismo sentido).
  - Líneas de detención antes de sendas peatonales/semáforos.
  - Sendas peatonales.
  - Flechas de sentido en carriles.
- **Cartelería vertical (estética crota/urbana):**
  - Carteles de *Sentido de circulación / Contramano*.
  - Carteles de *Estacionamiento permitido (P)* y *Prohibido estacionar*.
  - Carteles indicadores de *Barrio / Avenida* en accesos principales.

---

## 4. Plan de ejecución (una vez aprobado el diseño)
1. **Auditoría en vivo de `Neighborhood_01.unity`:** mapear la red actual de calles, anchos, conexiones y posiciones de los 4 barrios.
2. **Definir el plano/layout final** (coordenadas de avenidas, intersecciones y límites de cada barrio).
3. **Reconstruir / ajustar geometría** de calzadas, veredas, cordones e intersecciones.
4. **Colocar señalización horizontal, vertical y semáforos.**
5. **Rebakear NavMesh** y actualizar los waypoints/rutas del tráfico base para validar que no queden errores.
6. **Validar:** 0 errores, 0 warnings, EditMode + PlayMode en verde.

---

## 5. Decisiones cerradas
- [x] **Barrios:** Se **redimensionan y redistribuyen** los 4 barrios según el trazado aprobado (**Opción A v2: Cruz + Anillo + Rotonda**).
- [x] **Avenidas:** Solo de **2 carriles** (1 ida + 1 vuelta, doble mano real).
- [x] **Cordones:** En Hito 21 son **solo visuales**; queda documentado que en el futuro deberán tener **efecto real en las reglas de estacionamiento/multas**.
- [x] **Trazado final aprobado (Opción A v2):**
  - **Urbano (NO):** grilla comercial prolija de 3×2 cuadras.
  - **Ricos (NE):** calles amplias con dársena VIP.
  - **Peligroso (SO):** cuadras cortas y asimétricas.
  - **Estadio (SE):** estadio + playa de estacionamiento dedicada.
  - **Guías visuales:**
    - Red y flujo vial: [`assets/hito21-opcion-a-red-y-flujo.png`](assets/hito21-opcion-a-red-y-flujo.png) ([SVG](assets/hito21-opcion-a-red-y-flujo.svg))
    - Cordones y señalización: [`assets/hito21-opcion-a-cordones-y-senalizacion.png`](assets/hito21-opcion-a-cordones-y-senalizacion.png) ([SVG](assets/hito21-opcion-a-cordones-y-senalizacion.svg))
