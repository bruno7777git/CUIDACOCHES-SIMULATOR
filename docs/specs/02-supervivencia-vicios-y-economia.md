# 02 — Supervivencia, Mear/Cagar, Vicios, Carpa y Economía

> **Módulos Unity:** `Assets/_Project/Survival/`, `Assets/_Project/Economy/`, `Assets/_Project/Camp/`  
> **Dependencias:** `Core` (EventBus), `Crime` (delitos en vía pública), `World` (temperatura/clima), `Save` (carpa)

---

## 1. Principio de Diseño de Supervivencia

La supervivencia le da la cuota de **crudeza y sátira callejera** al juego, pero **no debe ser un simulador tedioso de barras que bajan cada 10 segundos**. Cada necesidad existe para empujar decisiones interesantes: gastar tus pocas monedas en agua o en vino, aguantar las ganas o mear en un callejón con riesgo de que pase un patrullero, juntar colillas del piso para sacarte el temblor de abstinencia, o arriesgarte a dejar plata en tu carpa.

---

## 2. Estadísticas Vitales (`PlayerSurvivalSystem`)

Todas las barras corren de `0` a `100` `[Propuesta del desarrollador]` (los ratios exactos se balancean en un `SurvivalConfigSO`):

| Stat | Dirección | Qué la modifica | Efecto en estado crítico |
|---|---|---|---|
| **Salud** | `100` = sano, `0` = KO | Peleas, golpes de policía, comida podrida, caídas | Al llegar a `0` → **Nocaut (KO)** (ver Doc `03`) |
| **Estamina** | `100` = llena | Correr, pelear, pedalear; se regenera sola | No podés correr ni pegar golpes fuertes |
| **Energía / Sueño** | `100` = descansado | Baja a lo largo del día (más rápido con frío); sube durmiendo en tu carpa o con drogas/café | `< 20`: bostezos, visión pesada, menor velocidad; `0`: desmayo forzado y robo callejero |
| **Hambre** | `100` = lleno | Baja gradualmente; sube comiendo productos del almacén o basura | `< 20`: ruido de panza, menos estamina máx; `0`: pérdida lenta de salud |
| **Sed** | `100` = hidratado | Baja gradualmente (más rápido con **Calor** y con **Resaca**); sube con agua/bebidas | `< 20`: boca seca, estamina se regenera lentísimo |
| **Vejiga (Mear)** | `0` = vacía, `100` = explotando | Sube al tomar agua y **mucho más rápido al tomar alcohol** | `> 80`: aviso sutil; `100`: te meás encima (debuff **Olor / Vergüenza**) |
| **Intestino (Cagar)** | `0` = vacío, `100` = urgencia | Sube tras comer (y se dispara con **comida barata/vencida** del almacén de mala fama) | `> 80`: ruido de tripas + apuro; `100`: accidente (debuff grave **Olor / Vergüenza**) |

---

## 3. Mecánica de Mear y Hacer Caca en la Calle (`ExcretionSystem`)

El jugador tiene **libertad total** para hacer sus necesidades en cualquier punto del mapa: escondido como corresponde, o en el medio de la vereda si le pinta el caos.

### Controles e Interacción `[Propuesta del desarrollador]`
- **Mear (`P` o desde rueda rápida / tecla dedicada):**
  - El personaje inicia un chorro físico con partículas simples (humor estilo *My Summer Car* / *Postal* pero caricaturesco, nunca gráfico explícito).
  - Podés mover ligeramente la cámara mientras meás; drena `Vejiga` en ~3–4 segundos. Podés cortar antes (`Esc`/moverte) si escuchás un patrullero acercarse.
- **Hacer caca (`Hold K` o selección en rueda rápida):**
  - El personaje se agacha en primera persona (cámara baja), queda vulnerable por ~4–5 segundos mientras drena `Intestino`, y deja un **prop físico persistente** ("regalito") en el piso hasta el cambio de día o lluvia fuerte.

### Sigilo, Delito y Consecuencias
- Ambas acciones disparan continuamente un chequeo de visibilidad hacia NPCs cercanos (`CrimeType.PublicIndecency`):
  - **Escondido** (detrás de un contenedor de basura, en un callejón oscuro, entre dos autos o detrás de un árbol sin línea de visión directa de peatones/policía): **0 consecuencias**, alivio total.
  - **En medio de la vereda / a la vista de peatones o conductores:**
    - Los NPCs que te ven reaccionan con gritos, asco y puteadas (*"¡Qué asco, enfermo!"*).
    - Bajan temporalmente las propinas en esa cuadra y los testigos tienen probabilidad de alertar a la policía.
  - **A la vista de la policía:** delito en flagrancia → te putean y pasan directo a persecución / arresto (o cachiporrazo).
- **Interacción emergente del "regalito":** si hacés caca o meás pegado al auto de un conductor rata que no te pagó, o en el camino de un rival/peatón, quien lo pise dispara una animación/reacción cómica de asco y puteadas.
- **Debuff Olor / Vergüenza (si no llegás a tiempo):** dura hasta lavarte en una fuente/canilla pública o cambiar de día; los conductores te dan menos propina y los clientes VIP se alejan.

---

## 4. Vicios, Adicción, Colillas y Resaca (`AddictionAndEffectsSystem`)

Los vicios son un sistema de **riesgo/recompensa con memoria**: te dan poder inmediato, pero generan dependencia y facturas posteriores.

### 4.1 Adicción Permanente y Escalable (El Debuff de base)
- **Arrancás el Día 1 ya adicto:** el personaje comienza la partida con adicción base activa (Nicotina y Alcohol en nivel inicial; Sustancias se activa al consumir por primera vez `[Propuesta del desarrollador]`), haciendo que juntar colillas y botellas en la vereda importe desde el primer minuto.
- **Permanente y acumulativa:** la adicción **no se cura** — es parte permanente del personaje. Además, cada vez que consumís un vicio sube su **`AddictionLevel` (severidad/tolerancia)**:
  - A mayor `AddictionLevel`, el medidor de `Craving` (ganas / abstinencia) sube más rápido y el debuff de abstinencia se vuelve más molesto, empujándote a consumir dosis mejores o más frecuentes (contrarrestable con la rama *Supervivencia y Vicio* del árbol de habilidades).
- **Debuff `Abstinencia`:** si pasa demasiado tiempo sin consumir, aparece temblor en manos/cámara (dificulta el *"dale… ¡PARÁ!"* y la puntería), irritabilidad (insultos automáticos que bajan propina) y menor recuperación de estamina.
- **Buscar colillas y botellas en la vereda (`StreetScavenging`):**
  - Por las veredas, cordones y alrededor de bares/boliches aparecen **colillas de cigarro** y **botellas a medio tomar** interactuables (`E`).
  - Juntar y fumar una colilla del piso **calma la abstinencia gratis** (vital en el early game sin plata), pero aporta un mini-debuff de tos/salud leve y suma igualmente un poco a tu `AddictionLevel`.

### 4.2 Tabla de Consumibles de Vicio (Buffs + Debuffs Temporales) `[Propuesta del desarrollador]`

| Sustancia | Cómo se consigue | Buff temporal (Activo) | Desventaja mientras dura | Resaca / Bajón posterior |
|---|---|---|---|---|
| **Colilla del piso** | Recogida en la vereda (gratis) | Calma abstinencia de nicotina, +estabilidad leve | Tos ocasional, -2 salud | Ninguna (pero vuelve rápido el craving) |
| **Cigarrillo suelto / atado** | Almacén de mala fama | Calma abstinencia larga, +precisión al guiar autos | Costo en dinero | Ninguna |
| **Vino en cartón / Cerveza barata** | Almacén o cuidacoches amigos | **+Coraje (+daño melee)**, **+resistencia al frío**, ignora insultos | Balanceo suave de cámara, llena rápido la **Vejiga**, señas más torpes | **Resaca** (al bajar efecto o al despertar): sed rápida, -energía máx, tinte/zumbido sutil |
| **Estimulante callejero ("La blanca / Pasti")** | Dealer / amigos cuidacoches | **+35% velocidad**, limpieza de vidrios súper rápida, estamina casi infinita, anula sueño | Paranoia leve (sonidos falsos de sirena), si te revisa la policía vas preso seguro | **Bajón duro**: hambre/sed/sueño caen fuerte, abstinencia elevada |
| **Hierba / Porro** | Dealer / amigos cuidacoches | Calma total (anula estrés e insultos), mejora afinidad con cuidacoches amigos | Reacción más lenta en peleas y Valet, da **mucha hambre** ("bajón") | Sueño leve |

---

## 5. La Carpa / Tienda de Dormir (`CampTentSystem`)

Tu carpa es tu **hogar móvil, punto de guardado y caja fuerte precaria**.

- **Colocación:** podés armar y desarmar tu carpa en zonas aptas del barrio (plaza, baldío, callejón, debajo de un puente o incluso una vereda arriesgada).
- **Funciones de la carpa:**
  1. **Dormir:** avanza el reloj hasta la **Mañana siguiente** (o el próximo bloque horario si hacés siesta), recupera `Energía`, procesa resacas y dispara el **guardado de partida**.
  2. **Stash / Guardado de ítems y plata:** te permite guardar efectivo extra, drogas, armas y equipo para **no perderlos si te dejan nocaut o te arresta la policía**.
- **Riesgo territorial y recuperación `[Propuesta del desarrollador]`:**
  - Si armás la carpa en un lugar muy visible y la policía la desaloja (incluso estando vos en otra cuadra), la pliegan y la llevan a la Comisaría: podés recuperarla pagando una multa baja (perdiendo solo ítems ilegales del stash, nunca tu dinero legal ni bloqueando tu partida).
  - Los **cuidacoches rivales** pueden detectar tu carpa mal escondida e intentar **robar un porcentaje del stash (hasta ~35%) y dañar la carpa** (dejándola rota hasta que la repares barato en la Feria o compres una carpa básica de repuesto, nunca borrando todo de golpe).
  - **Dormir y guardar sin carpa (carpa rota/confiscada o modo `"Sin Carpa"`):** podés dormir en un **cartón en la plaza / banco** (`CardboardSleepSpot`), que igual cierra el día y dispara el guardado automático, pero solo recupera ~60% de `Energía` y tiene un pequeño riesgo de hurto de efectivo de bolsillo.
  - En el almacén/feria podés comprar **carpa básica de repuesto** y **mejoras de carpa** (lona camuflada, candado/trampa casera, colchón que recupera más energía).

---

## 6. Economía, Almacén de Mala Fama y Tiendas (`EconomySystem`)

### Curva Económica Objetivo
- **Early game (Días 1–4):** economía durísima. Cada moneda cuenta (`$10–$50` por auto). Tenés que elegir entre comida barata, agua o calmar la abstinencia, y juntar colillas/botellas del piso para sobrevivir.
- **Mid game (Días 5–12):** ya compraste chaleco, linterna, trapo/balde y un vehículo de pobre; aprovechás eventos (boliche, partido) y habilidades para facturar mucho más y bancarte peleas.
- **Endgame V1 (Días 13+):** mejor equipo, motito 50cc, árbol de habilidades avanzado, stock de drogas/armas y dominio de las cuadras del barrio (listo para saltar al imperio de Fase 2).

### Comercios del Barrio V1
1. **Almacén de Mala Fama ("Lo del Turco" / "Kiosco 24hs")** `[Propuesta de nombre]`:
   - Vende comida barata (pancho dudoso, empanada vieja — llena hambre pero dispara el intestino), comida decente (más cara), agua, gaseosa, vino en cartón, cerveza, cigarrillos sueltos y **bidón de nafta barata** (para recargar la motito 50cc `[Propuesta del desarrollador]`).
   - Atención malhumorada y humor ácido; si te ve muy sucio o borracho puede cobrarte de más.
2. **Feria / Chatarrería Callejera:**
   - **Equipo callejero:** Chaleco reflectivo, Linterna/Baliza nocturna, Trapo y balde/secador pro, Abrigo de invierno (contrarresta frío/nieve), Poncho de lluvia, **Carpa básica de repuesto** y mejoras para la carpa.
   - **Celular descartable:** compra temprana clave (habilita mapa, alertas de eventos, avisos de amigos y menú limpio de habilidades).
   - **Vehículos de pobre:** Carrito de supermercado, Patineta rota, Bicicleta oxidada, Motito 50cc.
3. **Vendedor Callejero / Contacto (Callejón o Noche):**
   - **Drogas / Sustancias** (distintos tipos y precios).
   - **Armas improvisadas:** Botella rota, Palo con clavos, Cadena de bici, Gas pimienta, Navaja barata (para pelear o rayar autos mucho más rápido).
   - **Ubicación planificada (ya preparada en escena):** *Ranchada del Patio Trasero del Garito* (`P_SW`, detrás de `Bld_GaritoClandestino` en Barrio Peligroso, contenedor `Pel2_PSW_BurnBarrelCamp_Root`, ancla **`Pel2_Camp_DealerAnchor`** en `(-75.20, 0.16, -74.60)`).
   - **Concepto:** grupo de indigentes/transas reunidos alrededor de un barril con fuego (`Pel2_BurnBarrel`) y un refugio precario de lona que servirá como punto de venta clandestino futuro para comprar **drogas/sustancias** (estimulantes, hierba y consumibles de vicio definidos en la Sección 4.2) y artículos ilícitos.
   - **Integración futura prevista:** disponibilidad o stock según horario (mayor movimiento de noche), riesgo policial/razzias del Garito (cercano a `Garito_BackDoor_EscapePoint`) y reputación/afinidad callejera en el Barrio Peligroso.

---

## 7. Contratos de Datos (ScriptableObjects Clave)

> Textos visibles localizados vía `LocalizedString` (`Unity Localization`, Español + Inglés).

- `SurvivalConfigSO`: tasas de drenaje base por minuto in-game, multiplicadores por clima (calor/frío), umbrales de aviso y accidente, niveles iniciales de `AddictionLevel` (`nicotine`, `alcohol`, `substances`) y curva de escalado de abstinencia.
- `ItemSO` (base): `id`, `displayName (LocalizedString)`, `description (LocalizedString)`, `category` (`Food`, `Drink`, `Vice`, `Gear`, `Weapon`, `Vehicle`, `CampUpgrade`), `price`, `icon`, `worldPrefab`, `isIllegal` (confiscable por policía), `maxStack`.
- `ConsumableItemSO : ItemSO`: deltas de `hunger`, `thirst`, `health`, `energy`, `bladderDelta`, `bowelDelta`, `addictionAxis`, `addictionSeverityGain`, `cravingRelief`, `foodPoisonChance`, `statusEffectsToApply[]`.
- `StatusEffectSO`: `id`, `displayName (LocalizedString)`, `durationSeconds`, `isPositive`, `moveSpeedMult`, `meleeDamageMult`, `coldResist`, `parkingShakeAmount`, `cameraWobbleIntensity`, `aftermathEffect` (ej. Resaca).
- `ShopInventorySO`: lista de ítems disponibles, horarios de atención, multiplicadores de precio.
