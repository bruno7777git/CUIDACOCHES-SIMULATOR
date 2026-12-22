# 03 — IA Callejera, Policía, Cuidacoches y Combate

> **Módulos Unity:** `Assets/_Project/AI/`, `Assets/_Project/Combat/`, `Assets/_Project/Crime/`  
> **Dependencias:** `Core` (EventBus), `Parking` (autos y conductores), `Survival` (salud, drogas, excreción), `World` (`StreetZone`, NavMesh)

---

## 1. Arquitectura Compartida de IA y Percepción

Todos los NPCs a pie (conductores que bajan del auto, peatones, policías, cuidacoches rivales y amigos) comparten una base modular sobre **Unity NavMesh** para mantener el código limpio y escalable:

- **`NpcBrain` (FSM liviana):** estados desacoplados (`Idle`, `Patrol`, `WorkStreet`, `ReactToPlayer`, `InvestigateCrime`, `Chase`, `Combat`, `Flee`, `Hangout`, `KnockedOut`).
- **`PerceptionSensor`:**
  - Cono de visión configurable (rango reducido de noche y con lluvia/nieve; bloqueado por paredes, contenedores y autos estacionados → hace funcionar el sigilo al rayar autos o mear/cagar!).
  - Sensor auditivo por radio (alarmas de autos, peleas, gritos, carrito ruidoso).
- **`CrimeWitnessSystem`:** cuando el jugador comete un delito (`CrimeEvent`), se notifica únicamente a los NPCs que realmente lo vieron u oyeron. Nadie tiene "visión de rayos X". El evento incluye un campo `bool culpritMasked` (por defecto `false` en V1) como gancho directo para el sistema de máscaras y reconocimiento policial de Fase 2.
- **Comunicación estilo *Schedule I*:** textos cortos y picantes sobre la cabeza (burbuja minimalista que aparece solo al hablar) + sonidos cortos de voz/insulto sintetizados o grabados, manteniendo el humor ácido sin necesitar miles de líneas dobladas `[Propuesta del desarrollador]`.

---

## 2. Peatones y Conductores a Pie

### Comportamiento
- **Conductores tras estacionar:** bajan del auto, evalúan cómo estacionaste y tu aspecto/carisma, y eligen una reacción:
  - Pagar propina normal o alta (sueltan monedas físicas que podés agarrar o entrega mano a mano).
  - Hacerse el boludo e irse caminando sin pagar.
  - **Putearte** (si chocaste, si les limpiaste el vidrio sin permiso, si estás sucio/borracho o si son del perfil Rata).
- **Testigos de delitos:**
  - Si ven al jugador **rayar un auto**, **pelear** o **mear/cagar en medio de la vereda**, gritan, se alejan con asco/miedo y tienen una probabilidad (mayor en horario comercial) de llamar o alertar al policía más cercano.

---

## 3. La Policía (`PoliceAI`)

La policía es una amenaza constante y graciosa, diseñada con una regla de oro: **te odia, pero nunca es abusiva ni injusta**.

### Estados y Reglas de Comportamiento
1. **Patrullaje Hostil (`Patrol`):**
   - Pueden patrullar a pie (de a 1 o 2) o en patrullero lento por la calle.
   - Al cruzarte a corta distancia, **te tiran una puteada o comentario sobrador** (*"Che, salí de acá que espantás a la gente"*, *"Ya te tengo junado"*).
2. **Acoso / Revisión (`Harass` & `FriskCheck` — no abusivo) `[Propuesta del desarrollador]`:**
   - De vez en cuando (controlado por un **cooldown global de acoso**, ej. mínimo 8–12 minutos reales entre episodios, y nunca si acabás de salir de comisaría o estás con poca vida), un policía con "mal día" te apura y si no te corrés de su camino en 3 segundos o le respondés mal, intenta darte unos golpes con la tonfa.
   - Durante una **Redada / Operativo Policial** (o si te ven sospechoso en estado `Harass`), el policía puede ordenar una **revisión de bolsillos (`FriskCheck`)**: te da 3 segundos para quedarte quieto (si te revisa y llevás drogas o armas ilegales ocultas en los bolsillos → arresto inmediato; si estás limpio → te putea y se va) o **salir corriendo** (dispara `Chase`).
3. **Detección de Delitos (`Chase` → `Arrest`):**
   - Delitos que disparan persecución inmediata si te ven en el acto:
     - **Rayar un auto** (`Vandalism`).
     - **Mear o hacer caca a la vista** (`PublicIndecency`).
     - **Consumir drogas o exhibir armas frente a ellos** (`IllegalPossession`).
     - **Pelear en la vía pública** (`Assault`), **atacar/atropellar a un peatón o comerciante** (`CivilianAssault` / `VehicularAssault`) o **intentar llevarse un auto de Valet** (`CarTheft`).
     - **Atacar o noquear a un policía** (`PoliceAssault`): sube el nivel de búsqueda y despacha **refuerzos policiales** desde la Comisaría `[Propuesta del desarrollador]`.
     - **Doble fila / tapar garajes reiteradamente** (primero te retan/multan, luego persiguen).
   - **Cómo escapar:** cortar línea de visión usando callejones, autos estacionados, tu bicicleta/patineta o escondiéndote hasta que baje el nivel de alerta (`Search` → pierde interés tras ~20–30 segundos oculto).
4. **Consecuencia de Arresto en V1 (`QuickFineJailHandler : IJailFlowHandler`):**
   - Se dispara tanto si un policía te alcanza en `Chase` como si tu **Salud llega a 0 peleando contra la policía** `[Propuesta del desarrollador]` (nunca dispara robo callejero de KO):
     - Te **confiscan todas las drogas y armas ilegales** que lleves en los bolsillos (lo que dejaste en la carpa está a salvo).
     - Te cobran una **multa** proporcional al dinero que llevás encima (si no tenés plata, quedás en `$0`, nunca deuda imposible).
     - Pasás el resto del bloque horario en la comisaría y salís en la puerta con hambre/sed aumentadas.
   - *Gancho Fase 2:* la interfaz `IJailFlowHandler` permite reemplazar este flujo en el futuro por una escena jugable de cárcel sin tocar `PoliceAI`.

---

## 4. Otros Cuidacoches: Espectro Dinámico (`CuidacochesAI`)

Los demás cuidacoches le dan alma y drama social al barrio. Todos comparten un **único controlador unificado `CuidacochesAI`** gobernado por su **`RelationshipScore`** (`-100` enemigo a `+100` amigo) `[Propuesta del desarrollador]`:
- **`< 0` (Rival):** hostil, invade cuadras y puede atacar tu carpa. Si le ofrecés alcohol/drogas fuera de combate podés intentar desescalarlo hacia Neutral.
- **`0..24` (Neutral / Desconfiado):** no te ataca salvo provocación, te tira comentarios secos y acepta que le convides un cigarro o vino para hacerse amigo.
- **`>= 25` (Amigo):** te tira chismes, se droga/toma con vos y te avisa peligros. Si lo atacás o lo traicionás, su relación cae en picada y pasa a ser **Rival**.

### 4.1 Cuidacoches Rivales y Conquista de Cuadras (`Relationship < 0`)
- **Control inicial de cuadras en V1:** vos empezás siendo dueño solo de **Cuadra 1**. **Cuadra 2 (Boliches/Comercios)** y **Cuadra 3 (Zona Eventos)** arrancan bajo control de cuidacoches rivales estacionados en la zona (`ownerId = RivalCrew`).
- **Ganarte una cuadra por tu cuenta:** podés caminar por Cuadras 2 y 3 o comprar en tiendas, pero si intentás estacionar autos ahí (o encarás al dueño), los rivales defensores te putean y se arma pelea. Al **noquear o hacer huir al/los defensores de esa cuadra**, pasás a ser el dueño (`StreetZone.SetOwner(Player)`), ganás XP y desbloqueás trabajarla tranquilo.
- **Invasiones y reconquista:** periódicamente rivales pueden volver a invadir una de tus cuadras para robarte clientes. Si te ganan (te dejan KO), además de robarte efectivo/drogas **pueden reclamar temporalmente la cuadra** hasta que vuelvas y los saques a las piñas `[Propuesta del desarrollador]`.
- **Robo de tu carpa (`TentRaid`):**
  - Si un rival merodea cerca de tu carpa mal escondida (especialmente de noche o tras perder una pelea con vos), puede acercarse a **robarte parte del stash o dañar la carpa**.
  - Si estás en la zona (o si un amigo te manda alerta al celular descartable), podés correr a defenderla a las piñas.

### 4.2 Cuidacoches Amigos (`Relationship >= 25`)
- Tienen esquinas fijas de descanso (plaza, vereda cerca del almacén o detrás del boliche) con nombres y personalidades graciosas.
- **Interacciones sociales:**
  - **Compartir vicios ("Drogarnos / tomar juntos"):** podés ofrecerles alcohol, cigarrillos o drogas (`[E] Compartir`). Se dispara una breve escena interactiva en primera persona donde toman/fuman juntos: sube fuerte la amistad, te dan un **buff social** (ánimo/carisma) y charlan chismes del barrio.
  - **Beneficios de tener amigos:**
    - Te mandan **mensajes al celular descartable** avisando si viene un operativo policial, si un rival se acerca a tu carpa o cuándo arranca un evento (partido/boliche).
    - Si tenés amistad alta (`>= 70`) y te agarrás a las piñas cerca de ellos, **se meten a ayudarte**.
    - En Fase 2, los cuidacoches amigos serán los candidatos naturales para **contratar en tus calles** y para **apuestas clandestinas**.

---

## 5. Combate Cuerpo a Cuerpo y Violencia Sandbox (`MeleeCombatSystem`)

Combate en primera persona **simple, físico, responsivo y gracioso** (inspirado en *Schedule I*), con **libertad total de violencia sandbox**:

### Reglas de Violencia Sandbox (Todos los NPCs son atacables)
- **Todos los NPCs implementan `Damageable` y ragdoll de nocaut:** podés pegarle, usar armas improvisadas o atropellar (con autos de Valet o tus vehículos de pobre) a **rivales, policías, conductores, peatones comunes y comerciantes**.
- **Guardrails de balance para no romper el juego `[Propuesta del desarrollador]`:**
  - **Peatones / Conductores inocentes:** huyen gritando o se defienden según su perfil; en V1 dejan caer muy pocas monedas o nada (para que pegarles al azar no reemplace el oficio; el **robo dedicado a personas con máscara** se incorpora como mecánica completa en Fase 2) y disparan alerta policial fuerte (`CivilianAssault` / `VehicularAssault`).
  - **Policías:** pueden ser peleados, aturdidos con gas pimienta o incluso noqueados, pero golpear a un policía activa inmediatamente **`PoliceAssault`** con refuerzos desde Comisaría y multa mucho más alta si te agarran.
  - **Comerciantes (Almacén / Feria / Contacto):** si los atacás, se defienden con un palo o salen corriendo llamando a la policía, y su tienda **cierra temporalmente hasta el próximo bloque horario o la mañana siguiente** (nunca mueren permanentemente ni bloquean la partida).

### Controles `[Propuesta del desarrollador]`
- **Clic Izquierdo (tap):** piña / golpe rápido (bajo gasto de estamina).
- **Clic Izquierdo (mantener):** golpe cargado / revoleo fuerte (rompe guardia, más daño, puede noquear en ragdoll).
- **Clic Derecho (mantener):** cubrirse / bloquear (reduce daño recibido un 70%).
- **`F` / Botón auxiliar en combate:** empujón o patada corta (separa al rival, ideal para tirarlo al piso o despejar salida para escapar).

### Armas Improvisadas
| Arma | Alcance | Daño | Durabilidad | Extra |
|---|---|---|---|---|
| **Puños** | Corto | Bajo | Infinita | Nunca cuenta como arma ilegal para la policía |
| **Botella de vidrio** | Corto | Medio-Alto | 2–3 golpes | Se rompe con sonido cómico y puede aplicar sangrado leve |
| **Palo / Escoba rota** | Medio | Medio | 12 golpes | Buen empuje para defender la cuadra |
| **Cadena de bicicleta** | Medio | Alto | 20 golpes | Intimida a rivales débiles; **ilegal** ante la policía |
| **Gas pimienta** | Corto-Medio (cono) | Nulo | 4 usos | Aturde y ciega a un rival (o policía) por 5 segundos para poder escapar |

### Estado Nocaut (KO) del Jugador
- Si tu **Salud llega a 0** en una pelea contra un rival (o cliente furioso):
  1. La cámara cae de costado (efecto borroso / fade corto de 3 segundos) y perdés el conocimiento.
  2. El atacante **te revisa los bolsillos y te roba un porcentaje del efectivo que llevabas encima (ej. 40–60%) y tus drogas portadas** `[Propuesta del desarrollador]`.
  3. Despertás en la misma calle (o cerca de tu carpa si te arrastró un amigo) con ~25% de salud y 1 hora in-game avanzada.
  4. *Nota:* Lo guardado en tu carpa no se pierde por quedar KO en la calle.

---

## 6. Contratos de Datos (ScriptableObjects Clave)

- `NpcArchetypeSO`: `id`, `displayName (LocalizedString)`, `role` (`Pedestrian`, `Police`, `Cuidacoches`, `Shopkeeper`), `initialRelationshipScore`, `maxHealth`, `moveSpeed`, `visionRange`, `visionAngle`, `meleeDamage`, `barkTableKeys[]`, `prefab`.
- `WeaponSO : ItemSO`: `damageLight`, `damageHeavy`, `staminaCost`, `rangeMeters`, `maxDurability`, `knockbackForce`, `isIllegal`.
- `CrimeDefinitionSO`: `crimeType`, `severity`, `fineAmount`, `confiscatesContraband`, `spawnsPoliceReinforcements`, `witnessAlertChance`, `policePursuitDuration`.
