# 01 — Core Loop: Estacionamiento, Limpieza, Venganza y Vehículos

> **Módulos Unity:** `Assets/_Project/Parking/`, `Assets/_Project/Vehicles/`  
> **Dependencias:** `Core` (EventBus), `Survival` (modificadores de borrachera/abstinencia), `Crime` (delitos), `Economy` (propinas/dinero)

---

## 1. Resumen del Loop de Trabajo con Autos

El oficio del cuidacoches ocurre en tiempo real en primera persona sobre las cuadras activas (`StreetZone`). Cada vehículo que ingresa a la cuadra sigue un ciclo claro y rápido para mantener el ritmo vivo incluso cuando hay 3 o 4 autos esperando en hora pico:

```
[Spawn en calle]
      ↓
[Buscando lugar] (luz de giro prendida, avanza despacio, toca bocina si espera mucho)
      ↓
  ┌───┴─────────────────────────────────────────┐
  │ A) Estacionamiento rápido / Tetris (~40-50%)│ B) Valet con llaves (~50-60%, 75%+ en VIP/Boliche)
  │ 1. Jugador apunta hueco y lo llama [E]      │ 1. Conductor baja y te tira las llaves [E]
  │ 2. Auto entra y estaciona solo en ~3 s      │ 2. Jugador sube y lo maneja en 1ra persona
  │ 3. Propina según hueco, riesgo y perfil     │ 3. Lo clava en un hueco apretado o doble fila
  │    (libre para ir al semáforo / caos ya!)   │ 4. Opcional: robar monedas del cenicero [F]
  └───┬─────────────────────────────────────────┘
      ↓
[Auto estacionado] → Conductor baja (paga propina / se hace el boludo / te putea)
      ↓
[Acciones opcionales sobre el auto]
  • Limpiar vidrios (interactivo con mouse → cuadra o SEMÁFORO en rojo contrarreloj)
  • Rayar el auto (venganza si no pagó/puteó → riesgo de testigo/policía)
      ↓
[Salida del auto] (tras X minutos in-game; libera el espacio del Tetris)
```

---

## 2. Capa 1: Tetris de Cuadra (`StreetZone` y `CurbSpace`)

En lugar de cajones fijos gigantes donde siempre entra cualquier auto, cada cordón de vereda se modela como un **espacio continuo (o segmentos finos de 0.5 m)** `[Propuesta del desarrollador]` para que el tamaño real del vehículo importe.

### Tipos de espacios en la calle
| Tipo de zona | Comportamiento | Riesgo / Recompensa |
|---|---|---|
| **Cordón habilitado (`LegalCurb`)** | Espacio normal para estacionar | Seguro; optimizar distancias permite meter 1 o 2 autos extra por cuadra |
| **Entrada de garaje (`Driveway`)** | Marcado con portón / cartel "No estacionar" | Permite meter autos cuando la cuadra está llena; cada minuto genera riesgo de que salga el vecino furioso o caiga la policía |
| **Cordón amarillo / Hidrante (`NoParking`)** | Prohibido por ley | Riesgo alto de multa/acoso policial si patrullan la cuadra |
| **Doble fila (`DoubleParkLane`)** | Paralelo a un auto ya estacionado | Solo viable en autos con llaves (Valet) o conductores muy apurados con estadía corta; si un auto interno necesita salir y sigue tapado, el conductor toca bocina 15 s (dándote chance de mover el de doble fila si tenés llaves) y luego fuerza la salida dejando una queja/riesgo policial sin bloquear el tráfico `[Propuesta del desarrollador]` |

### Indicador visual (UI Limpia)
- Sin carteles permanentes en la calle.
- **Únicamente cuando el jugador apunta al cordón mientras hay un auto buscando lugar**, se dibuja una **silueta diegética sutil sobre el asfalto** (verde = entra cómodo, amarillo = entra muy justo, rojo = zona ilegal o no cabe).

---

## 3. Capa 2: Estacionamiento Rápido y Táctico (~3 s) *(Actualizado post-Hito 1)*

> **Decisión de iteración post-Hito 1:** Tras probar la guía manual *"dale… ¡PARÁ!"*, se decidió **combinar gestión rápida + más Valet jugable** para que acomodar autos comunes no se vuelva lento ni repetitivo, liberando al jugador para enfocarse en el **Valet**, el **semáforo** y el **caos de la calle**.

### Flujo por defecto (Auto-Park táctico en ~3 segundos)
1. **Elegís el hueco (el Tetris):** mirando un espacio válido en tu cuadra (legal, garaje arriesgado o cordón amarillo), presionás `E` (o clic izquierdo). El personaje hace la seña y el auto **se acomoda solo** con buena animación y sonido de motor en ~2.5–3.5 segundos — **no te deja atado ni bloquea tu movimiento**.
2. **Seguís jugando en caliente:** mientras ese auto se guarda, ya podés atender otro coche, correr al semáforo en rojo, fajarte con un rival o esconderte a mear.
3. **Resolución y pago:** al frenar, el conductor baja y evalúa según el tipo de hueco (si lo apretaste bien en el Tetris deja espacio extra), el equipo (chaleco reflectivo) y su personalidad (**Rata** se hace el boludo y te putea, **Borracho** paga de más, **Apurado** deja propina rápida).

*(Nota técnica: `ParkingGuideSession` construido en Hito 1 queda preservado como módulo opcional por si se reintroduce un modo manual o desafío puntual de guía por voz más adelante, pero deja de ser el cuello de botella del flujo principal).*

### Evaluación de resultado `[Propuesta del desarrollador]`
Se mide la distancia `d` entre el paragolpes trasero del auto y el obstáculo/auto detrás —o, si el cordón está vacío, el borde trasero de la silueta proyectada que apuntó el jugador (ajustada automáticamente al fin del cordón o garaje):

| Resultado | Condición | Propina | Consecuencia en la calle |
|---|---|---|---|
| **Milimétrico** | `0.05 m <= d <= 0.35 m` | `1.5x` + XP extra | Ahorra espacio real para el próximo auto |
| **Bueno** | `0.35 m < d <= 0.90 m` | `1.0x` | Estacionado correcto |
| **Lejos / Mal acomodado** | `d > 0.90 m` o sobresale a la calle | `0.5x` (o `0` si el conductor es rata) | Desperdicia espacio del Tetris y puede estorbar el tránsito |
| **Choque / Toque** | Colisión con otro auto, hidrante o cordón | `0` + puteada garantizada | Suena alarma del auto chocado, sube atención policial, baja reputación momentánea |

### Personalidades de Conductores (`DriverProfileSO`)
Cada auto instancia un `DriverProfileSO` que vuelve cada maniobra distinta:
- **Normal:** velocidad y tiempo de frenado predecibles (`brakeDelay: 0.15s`).
- **Apurado / Estresado:** retrocede rápido, toca bocina si tardás más de 4 s en llamarlo, se va si lo hacés esperar mucho.
- **Borracho (común de noche / boliche):** `brakeDelay` alto (`0.45s - 0.70s`), velocidad irregular, oscila levemente el volante; paga propinas muy altas si sale bien.
- **Abuela / Cauteloso:** retrocede lentísimo, se frena sola cada 2 segundos y tenés que volver a hacerle seña.
- **Nervioso / Novato:** pega acelerones bruscos aleatorios en medio de la marcha atrás.
- **Cheto / VIP:** auto caro, cero tolerancia a toques, propina enorme o te tira llaves para Valet.
- **Rata / Garca:** aunque lo estaciones milimétrico tiene alta probabilidad de hacerse el boludo, no pagar nada y putearte (invita a rayarle el auto o intimidarlo con habilidades).

### Modificadores de Jugador y Equipo
- **De noche sin linterna/baliza:** el conductor reacciona con mayor incertidumbre (`+0.15s` delay). Con **linterna/baliza**, precisión normal o mejorada.
- **Chaleco reflectivo:** aumenta la obediencia del conductor (frenan más rápido) y mejora propina base (`+20%`).
- **Jugador borracho / con abstinencia:** temblor en la seña manual que induce pequeñas variaciones en la velocidad del auto.
- **Lluvia / Nieve:** la distancia de frenado del auto aumenta (`+25%` en lluvia, `+50%` en nieve) por deslizamiento.

### Modo Voz Opcional (`IVoiceCommandProvider`)
- **Totalmente opcional** (toggle en Ajustes + ícono sutil de micrófono cuando está activo). Teclado y mouse siempre funcionan en paralelo.
- Implementación recomendada en Windows/Steam: `UnityEngine.Windows.Speech.KeywordRecognizer` (nativo, offline, latencia mínima, sin modelos pesados) con interfaz `IVoiceCommandProvider` para poder enchufar un adaptador Vosk si se busca soporte multiplataforma/Linux (Steam Deck) más adelante `[Propuesta del desarrollador]`.
- Diccionario corto y **localizado según el idioma activo (Español / Inglés)**:
  - **Español:** Avanzar/retroceder (`"dale"`, `"vení"`, `"atrás"`, `"seguí"`) · Frenar (`"pará"`, `"stop"`, `"frená"`, `"listo"`, `"ahí"`).
  - **Inglés:** Avanzar/retroceder (`"back"`, `"come"`, `"keep going"`, `"reverse"`) · Frenar (`"stop"`, `"hold"`, `"brake"`, `"whoa"`).

---

## 4. Capa 3: Valet Jugable (Mecánica Estrella de Autos)

- **Proporción ampliada `[Decisión post-Hito 1]`:** pasa a ser la acción física estrella del trabajo con autos: **~50–60% de los autos** en días normales (y **75%+** en **Noche de Boliche**, **Recitales** o conductores VIP/borrachos) bajan en la vereda y te tiran las llaves (`[E] Aceptar llaves` / `[Q] Rechazar` para despacharlo en modo rápido si estás ocupado).
- **Flujo en 1 fase `[Propuesta del desarrollador]`:** el dueño espera en la vereda mientras vos manejás el auto en primera persona y lo metés en el hueco que elijas (o en doble fila arriesgada); al bajarte y devolverle las llaves se evalúa (precisión + daño al auto) y cobrás al instante.
- **Conducción táctil y cómica:** física arcade ágil y responsiva (aceleración viva, freno de mano `Espacio` para meterlo de costado, sonido de motor/goma) con límites claros: si intentás alejarte fuera de la cuadra/zona con el auto ajeno, el dueño grita, se cancela el Valet y se dispara `CrimeEvent(CrimeType.CarTheft)` con alerta policial inmediata.
- **Modificador por estado:** si el jugador está borracho o drogado, la dirección tiene deriva o sensibilidad exagerada; en lluvia/nieve el auto patina más.
- **Tentación del Cenicero (`AshtrayLoot`):** mientras estás adentro del auto, mirando la consola central podés apretar `F` para manotear monedas/billetes sueltos o un cigarrillo.
  - Riesgo: si el dueño tiene línea de visión directa hacia el habitáculo o si falla un chequeo de sospecha al devolver las llaves, se da cuenta, te putea, no te paga el Valet y puede llamar a la policía o pegarte.
- **Entrega:** propinas mucho más altas que en auto-park (recompensando meterlo vos sin rayarlo y aprovechando bien el Tetris de la cuadra).

---

## 5. Limpieza de Vidrios Interactiva (`WindshieldCleaningSystem`)

- **Requisito:** tener equipado el **Trapo** o el kit **Trapo + Balde/Secador** (más rápido y limpia un radio mayor).
- **Dónde funciona:**
  1. En autos recién estacionados o esperando lugar dentro de tus cuadras.
  2. En el **semáforo real (`TrafficLightIntersection`)** de la esquina principal del barrio: cuando corta en rojo (~12–15 segundos `[Propuesta del desarrollador]`), el tránsito pasante se detiene en fila y podés salir corriendo entre los carriles a limpiar parabrisas contrarreloj. Si el semáforo cambia a verde antes de que termines, el conductor toca bocina y arranca (cancela la limpieza limpiamente, o te empuja/golpea si seguís parado justo delante del paragolpes).
- **Interacción:**
  1. Mirás el parabrisas y pulsás `E` para iniciar limpieza (la cámara se acerca suavemente sin bloquear el entorno por completo — podés cancelar con `Esc` / clic derecho si ves venir a la policía o un rival).
  2. El parabrisas tiene una capa de mugre (manchas, polvo, gotas de lluvia/barro). Moviendo el **mouse** pasás el trapo físicamente sobre el vidrio, borrando la suciedad en tiempo real con sonido de goma/trapo.
  3. Al limpiar `>= 80%` de la superficie, el parabrisas brilla y finaliza la acción.
- **Resultado:**
  - Si el conductor está presente: puede darte una **propina extra**, ignorarte o **putearte** (*"¡No te pedí que me toques el vidrio!"*, más probable con conductores Chetos/Ratas o si el vidrio estaba casi limpio).
  - En clima de **Lluvia / Barro**, los autos llegan mucho más sucios → mayor tasa de aceptación y propinas por limpieza.

---

## 6. Venganza: Rayar el Auto (`CarKeyingSystem`)

- **Cuándo:** en cualquier auto estacionado, especialmente tras un conductor que te insultó o no te pagó.
- **Interacción:** con una llave, moneda filosa o arma blanca equipada (o acción contextual `[Hold F]` junto a la puerta), el jugador raya la pintura en 2.5 segundos con sonido metálico chirriante y decal visible en la chapa.
- **Consecuencias:**
  - Da un pequeño boost de "alivio/ego" (o XP en la rama de Calle/Extorsión).
  - Emite un `CrimeEvent(CrimeType.Vandalism)` en un radio visual/auditivo.
  - Si te ve **el dueño** → corre hacia vos puteando o iniciando pelea / llamando a la policía.
  - Si te ve un **peatón testigo** → te grita y tiene chance de alertar a la policía.
  - Si te ve la **policía** → persecución y arresto inmediato.

---

## 7. Vehículos de Pobre del Jugador (`PlayerVehicleSO`)

Para moverte más rápido por el barrio, huir de la policía, cargar cosas del almacén o llevar tu carpa a otra zona, podés comprar y usar vehículos precarios y cómicos:

| Vehículo | Costo aprox. `[Propuesta]` | Velocidad / Manejo | Ventaja única | Desventaja cómica |
|---|---|---|---|---|
| **Carrito de supermercado** | Muy barato (o robable) | Lento empujando, rápido en bajada | Funciona como **baúl móvil** para ítems/botellas | Una rueda siempre tira para el costado; hace muchísimo ruido |
| **Patineta hecha pelota** | Barato | Rápida en vereda | Súper ágil para escapar de la policía en callejones | Te podés tropezar con pozos/cordones y volar en ragdoll |
| **Bicicleta oxidada** | Medio | Buena velocidad sostenida | No gasta nafta, cabe por cualquier lado | Cadena ruidosa; poca estabilidad si estás borracho |
| **Motito 50cc destartalada** | Caro (mid/endgame) | La más rápida del barrio | Escapás fácil de patrullas a pie, pinta de jefe callejero | A veces tarda en arrancar a patada, gasta nafta barata (bidón recargable comprado en el Almacén/Feria) y llama la atención de la policía |

### Propiedad y persistencia de vehículos de pobre `[Propuesta del desarrollador]`
- Todo vehículo comprado queda registrado como propiedad permanente del jugador y se persiste en `SaveData` junto con su posición y el contenido del carrito de supermercado.
- Los rivales no eliminan ni roban permanentemente tus vehículos comprados (para evitar frustración); si dejás un vehículo lejos o se traba, podés recuperarlo desde la Feria o junto a tu carpa pagando una moneda simbólica.

---

## 8. Contratos de Datos (ScriptableObjects Clave)

> Todos los textos visibles al jugador usan `LocalizedString` (`Unity Localization`) para soportar Español e Inglés desde el Hito 1.

- `VehicleArchetypeSO`: `id`, `displayName (LocalizedString)`, `lengthMeters`, `widthMeters`, `prefab`, `baseTipMultiplier`, `isVipCandidate`, `hasAshtrayLoot`, `dirtinessByWeather`.
- `DriverProfileSO`: `id`, `archetypeName (LocalizedString)`, `reverseSpeed`, `brakeDelaySeconds`, `patienceSeconds`, `tipMultiplier`, `refusePayChance`, `insultChance`, `valetOfferChance`, `aggressionOnScratch`, `voicePitch`, `barkTableEntryKeys[]`.
- `PlayerVehicleSO`: `id`, `displayName (LocalizedString)`, `price`, `maxSpeed`, `storageSlots`, `noiseRadius`, `failStartChance`, `prefab`.
- `ParkingEvaluationResult` (struct): `grade` (`Millimetric`, `Good`, `Poor`, `Crashed`), `gapMeters`, `isIllegalZone`, `tipAmount`, `xpAwarded`.
