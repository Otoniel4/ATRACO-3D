# TASKS.md — Plan de desarrollo de "Alarma"

Reglas: una task a la vez y en orden. Nunca se salta de una task a otra sin la confirmación de Alain. Una task solo se marca `[x]` cuando Alain la probó y funciona. Cada task se cierra con su commit.

Formato de cada task: **Objetivo** · **Patrones / SOLID** · **El agente hace** · **Alain hace** · **Criterios de aceptación**.

Hitos: al terminar cada bloque marcado como **HITO**, se hace una prueba completa con 2 jugadores antes de seguir.

---

## Orden de ejecución vigente — confirmado por Alain

Actualización del 31 de octubre de 2026: Alain pide completar Task 01 y después producir los diseños y modelos en Blender antes de implementar la red y las dinámicas. Esta sección define el orden de trabajo; los números de las tareas se conservan como identificadores.

1. Task 00: entorno (completada).
2. Task 01: arquitectura base (completada y validada por Alain).
3. Task 03: conexión con Blender por MCP y exportación de prueba (completada).
4. Arte: Task 03.1 (estilo), 03.2 (cuerpos y preparación del rig), 03.3 (ropa y variantes), 03.5 (mapa modular), 03.6 (vehículos), 03.7 (accesorios e interiores) y 03.8 (armas y herramientas).
5. Task 03.4: clips y preparación de animaciones una vez aprobados los diseños.
6. Task 02: prototipo de red, antes de integrar dinámicas compartidas.
7. Tasks 04–34: animación en juego, movimiento, interacción, combate, semáforos, tráfico y demás sistemas, en su orden y con sus pruebas online.

Se mantiene una tarea a la vez y la validación de Alain antes del cierre y commit. Ninguna tarea se considera completada por cambiar su prioridad.

### Ampliación autorizada — 2026-11-02

Alain aprueba visualmente vegetación R4 y pide ahora NPC paseando y comprando, junto con interiores más diseñados. Se prepara Ciudad viva R5 como revisión animada de arte y prototipo local aislado: clips propios, rutinas y un constructor de demo. Esta solicitud permite esa preparación ahora. Task 02 continúa antes de integrar decisiones compartidas/sincronización online. No se modifica ninguna casilla ni se da por terminada una task por compilar o renderizar; faltan revisión R5 y prueba en Unity de Alain.

# BLOQUE A — Base técnica

## [x] Task 00 — Entorno y verificación
- **Objetivo:** entorno listo antes de escribir código del juego.
- **El agente hace:** verificar RTK (`rtk gain`) y Caveman; revisar `Packages/manifest.json` y listar paquetes faltantes (AI Navigation, Cloud Save, Timeline); verificar `.gitignore` de Unity e inicializar Git; confirmar con Alain la ubicación de `Party/`.
- **Alain hace:** instalar los paquetes faltantes; activar Relay, Lobby y Cloud Save en Unity Cloud.
- **Criterios:** herramientas activas, paquetes instalados, Git listo, carpeta `Party/` confirmada.

## [x] Task 01 — Arquitectura base
- **Objetivo:** carpetas, namespaces, Assembly Definitions y sistema de eventos.
- **Patrones / SOLID:** Observer (canales de eventos con ScriptableObjects), D (dependencias por eventos e interfaces).
- **El agente hace:** crear en `Party/` las carpetas `Scripts/{Core,Player,Animation,Networking,AI,City,Traffic,Heist,Police,Vehicles,Economy,UI,Audio}`, `Art/{Characters,City,Vehicles,Props,Animations,Materials}`, `Prefabs`, `Scenes`, `Data`; Assembly Definitions por módulo; canales de eventos; interfaces base (`IInteractable`, `IDamageable`, `IDetectable`, `IArrestable`, `IIntimidatable`).
- **Alain hace:** confirmar que compila sin errores.
- **Criterios:** compila; nada fuera de `Party/`; explicación de la arquitectura entregada.

## [ ] Task 02 — Prototipo de red (Relay + Lobby)
- **Objetivo:** dos jugadores conectados por internet con código de sala.
- **Patrones / SOLID:** S (autenticación, sala y conexión como servicios separados), D (la UI depende de interfaces).
- **El agente hace:** inicio de sesión anónimo; crear sala y código de Relay; unirse con código; UI mínima Crear / Unirse.
- **Alain hace:** escena `Boot` con NetworkManager y la UI; cápsula de prueba como prefab de jugador.
- **Criterios:** con Multiplayer Play Mode, ambos jugadores se ven conectados.
- **Avance 2026-12-10:** sesión anónima (`AnonymousSignIn`, perfil por copia), sala por Relay con código (`RelaySessionService`, Multiplayer Services), menú Crear / Unirse (`SessionMenu`, solo conoce `ISessionService`) y escena `Scenes/Boot.unity` con NetworkManager y cápsula de prueba (menú Alarma > Red > Crear escena Boot). Crear sala comprobado en el editor (código y cápsula del host). Falta la prueba de Alain con dos jugadores en Multiplayer Play Mode.

## [x] Task 03 — Conexión Codex ↔ Blender (MCP)
- **Objetivo:** que el agente controle Blender para crear todos los modelos con IA.
- **El agente hace:** guiar la instalación de un servidor MCP para Blender (por ejemplo, el proyecto de código abierto `blender-mcp`) y su registro en la configuración del agente (`~/.codex/config.toml` en Codex); verificar la conexión creando un cubo y tomando una captura del viewport; **desactivar** cualquier integración que descargue assets de internet (bibliotecas de modelos o texturas), porque está prohibido usar modelos ya hechos; crear `Party/Art/README.md` con el estilo visual, la escala (1 unidad = 1 metro) y las reglas de exportación (FBX, eje Y arriba, nombres en inglés).
- **Alain hace:** instalar Blender, el add-on y el servidor MCP; arrancar el servidor desde Blender.
- **Criterios:** el agente crea un objeto en Blender, toma una captura y lo exporta a FBX que se importa bien en Unity.

## [ ] Task 03.1 — Guía de estilo y paleta
- **Objetivo:** definir un estilo low-poly de colores planos, sin texturas, para que todos los modelos combinen.
- **El agente hace:** crear en Blender una paleta de materiales compartidos (un atlas de colores en una sola textura pequeña o materiales planos con nombre), un modelo de referencia de escala (persona de 1,75 m, puerta, auto) y un script de exportación a Unity reutilizable.
- **Alain hace:** aprobar el estilo con capturas.
- **Criterios:** un archivo `.blend` de referencia y un script de exportación que funciona.

## [ ] Task 03.2 — Personajes base (hombre y mujer) y rig con Mixamo
- **Objetivo:** dos cuerpos base low-poly rigeados y listos para animar.
- **El agente hace:** generar con scripts bpy los dos cuerpos en pose T, como una sola malla cerrada, con proporciones humanas; exportarlos a FBX listos para subir a Mixamo; después de que Alain traiga el FBX rigeado, revisar el esqueleto en Blender y preparar la importación en Unity como rig Humanoid.
- **Alain hace:** subir cada FBX a Mixamo (cuenta gratuita de Adobe), colocar los marcadores del auto-rig y descargar el modelo rigeado en FBX con piel.
- **Criterios:** los dos personajes se importan en Unity como Humanoid sin errores de huesos y se deforman bien en una pose de prueba.

## [ ] Task 03.3 — Piezas modulares de personajes y uniformes
- **Objetivo:** combinar piezas para lograr al menos 10 civiles distintos, más guardia, policía y jugador.
- **El agente hace:** generar piezas intercambiables ajustadas al cuerpo base (peinados, gorras, chaquetas, camisas, pantalones, faldas, lentes); uniforme de guardia con porra; uniforme de policía con pistola y gorra; uniforme del jugador con máscara; **asignar cada pieza al esqueleto de Mixamo** del cuerpo base transfiriendo los pesos del cuerpo (Data Transfer en Blender), para que todas las piezas compartan el mismo esqueleto.
- **Alain hace:** aprobar los diseños con capturas.
- **Criterios:** las piezas siguen el esqueleto al animarse, sin atravesar el cuerpo de forma visible; guardias y policías se distinguen a simple vista.

## [ ] Task 03.4 — Animaciones con Mixamo
- **Objetivo:** el set de animaciones del juego, compartido por todos los personajes.
- **Lista:** idle, caminar, correr, agacharse, caminar agachado, apuntar con pistola, disparar, asustado agachado, manos arriba, huir, derribado, levantar compañero, golpe de porra, esposar, caída cómica, sacar del auto, ser sacado del auto, sentarse a conducir, salir corriendo de un auto.
- **El agente hace:** preparar la lista con el nombre de búsqueda sugerido en Mixamo y la configuración de descarga de cada una (FBX, sin piel, 30 fps, "In Place" para las de locomoción); configurar la importación en Unity (rig Humanoid, loop donde corresponde, raíz) y los nombres de los clips; donde no exista una animación adecuada en Mixamo (por ejemplo, sacar del auto), crearla con keyframes por script bpy sobre el esqueleto de Mixamo.
- **Alain hace:** buscar y descargar las animaciones en Mixamo siguiendo la lista; registrarlas en `docs/LICENSES.md`.
- **Criterios:** todas las animaciones funcionan en hombres, mujeres, guardias y policías gracias al retargeting Humanoid de Unity.

## [ ] Task 03.5 — Kit modular de ciudad
- **Objetivo:** piezas para armar toda la ciudad.
- **El agente hace:** generar con scripts bpy calles, cruces, aceras, pasos peatonales, bordillos, semáforos, faroles, señales, bancas, basureros, árboles; módulos de edificio (pared, ventana, puerta, esquina, techo, letrero) que encajen en una cuadrícula de 1 m.
- **Alain hace:** aprobar con capturas.
- **Criterios:** las piezas encajan sin huecos y se exportan como prefabs reutilizables.

## [ ] Task 03.6 — Vehículos
- **Objetivo:** autos civiles variados y patrulla exclusiva.
- **El agente hace:** generar un chasis base con ruedas separadas (para Wheel Collider) y puertas como objetos aparte; variantes sedán, hatchback, camioneta y taxi; patrulla con barra de luces; asiento del conductor marcado.
- **Alain hace:** aprobar con capturas.
- **Criterios:** al menos 4 modelos civiles y 1 patrulla, con ruedas y puertas separadas.

## [ ] Task 03.7 — Props de locales
- **Objetivo:** llenar minimarket, joyería, banco, escondite y locales de escape.
- **El agente hace:** generar estantes, productos variados, cajas registradoras, refrigeradores, vitrinas, joyas, escritorios, sillas, cajeros, caja fuerte, bóveda, cámaras de seguridad, luces de alarma, maniquíes, teléfono, bolsas de botín, celulares.
- **Alain hace:** aprobar con capturas.
- **Criterios:** suficientes props para que ningún local se vea vacío.

## [ ] Task 03.8 — Armas y herramientas propias
- **Objetivo:** diseños low-poly de las armas, herramientas y consumibles del GDD antes de implementar su dinámica.
- **El agente hace:** crear con Blender por MCP los modelos de pistola, escopeta, táser, rifle y porra, más palanca, ganzúa, bridas, taladro, cortavidrios, dispositivo de hackeo, termita, gancho, humo, granada aturdidora y EMP; conservar scripts bpy y exportar con escala correcta, puntos de agarre y piezas móviles separadas donde sea necesario. Sin disparos ni efectos implementados en esta tarea.
- **Alain hace:** aprobar las capturas y revisar la escala y orientación en Unity.
- **Criterios:** modelos propios aprobados y exportaciones reutilizables; los NPC guardias solo llevan porra y los únicos NPC con armas de fuego son los policías.

# BLOQUE B — Jugador

## [ ] Task 04 — Personaje del jugador y Animator
- **Objetivo:** personaje con animaciones sincronizadas en red.
- **Patrones / SOLID:** State (locomoción), S (controlador de animación separado del movimiento).
- **El agente hace:** Animator Controller con Blend Tree de locomoción (idle, caminar, correr), capa de agachado, capa superior para apuntar; componente que traduce el estado del jugador a parámetros del Animator; sincronización con NetworkAnimator.
- **Alain hace:** configurar el prefab del jugador con el modelo y el Animator.
- **Criterios:** las animaciones cambian con fluidez y el otro jugador las ve iguales.

## [ ] Task 05 — Movimiento y cámara en tercera persona
- **Objetivo:** moverse, correr, agacharse y apuntar con cámara Cinemachine.
- **Patrones / SOLID:** S (input, movimiento y cámara separados).
- **El agente hace:** acciones de Input System; movimiento con autoridad del dueño; cámara Cinemachine solo para el jugador local, con modo apuntar.
- **Alain hace:** configurar la cámara Cinemachine.
- **Criterios:** cada jugador controla solo su personaje; movimiento fluido en ambas instancias.
- **Ampliación 2026-11-09 (Alain):** resistencia al correr. Valores de partida en ScriptableObject: unos 8 s de carrera, recuperación en unos 4 s caminando, lentitud breve al agotarse; la bolsa de botín la gasta más rápido. Detalle en `Assets/Party/docs/GDD-REVISION.md`, «Diseño de escape».

## [ ] Task 06 — Inventario rápido e inventario completo
- **Objetivo:** barra de 5 espacios (teclas 1 a 5) y un inventario grande que se abre con Tab.
- **Patrones / SOLID:** Strategy (cada ítem define su uso), O y L (nuevos ítems sin tocar el inventario), ScriptableObjects para los datos.
- **El agente hace:** modelo de inventario de red; barra rápida 1–5 y rueda del mouse; inventario completo con Tab para mover objetos a la barra; ítem visible en la mano del personaje.
- **Alain hace:** crear los assets de pistola, palanca, ganzúa y bridas; enganchar los modelos a la mano.
- **Criterios:** cambiar con 1–5 funciona; Tab abre el inventario completo; el otro jugador ve el ítem en la mano.

## [ ] Task 07 — Sistema de interacción
- **Objetivo:** interactuar manteniendo E.
- **Patrones / SOLID:** I (`IInteractable`), Command (acción pedida por RPC y validada por el host).
- **El agente hace:** detector de interactuables, barra de progreso, validación de distancia en el host.
- **Alain hace:** puerta de prueba.
- **Criterios:** la puerta se abre para ambos; el host rechaza interacciones lejanas.

## [ ] Task 08 — HUD superior: vida y dinero del equipo
- **Objetivo:** barra de vida y dinero compartido arriba de la pantalla.
- **Patrones / SOLID:** Observer (la UI solo escucha eventos).
- **El agente hace:** HUD con vida del jugador local, dinero del equipo y barra rápida del inventario.
- **Alain hace:** acomodar el Canvas.
- **Criterios:** los valores se actualizan en tiempo real e iguales para ambos.

**HITO 1:** dos jugadores animados en red, con inventario, interacción y HUD.

# BLOQUE C — Ciudad

## [ ] Task 09 — Generador de ciudad modular
- **Objetivo:** ciudad de 6×6 cuadras (tamaño configurable) con calles, aceras, cruces peatonales, zonas y edificios.
- **Patrones / SOLID:** O (configuración por ScriptableObject; cambiar a 7×7 es un dato, no código), Factory (piezas por tipo).
- **El agente hace:** script de editor que arma la cuadrícula con piezas modulares de calle, cruces, aceras y edificios según la zona (comercial, financiera, residencial, servicios, afueras); marcadores de puntos clave; capa de navegación para peatones y autos.
- **Alain hace:** ejecutar el generador, corregir detalles a mano y hornear el NavMesh.
- **Criterios:** la ciudad tiene calles continuas, aceras y cruces; se recorre entera en red.

## [ ] Task 10 — Interiores de los locales robables
- **Objetivo:** minimarket, joyería y banco completos y llenos de detalle, no vacíos.
- **El agente hace:** prefabs de cada local con zonas pública y restringida; script de editor que distribuye props (estantes con productos, cajas, vitrinas, escritorios, cajeros) según un ScriptableObject de decoración; puntos de interés para NPC, guardias y cámaras.
- **Alain hace:** revisar y ajustar la decoración a mano hasta que se vea completa.
- **Criterios:** cada local tiene mostrador, productos o vitrinas, zona restringida, puntos de guardia y puntos de cámara; nada se ve vacío.

## [ ] Task 11 — Locales de escape
- **Objetivo:** lugares con interior para esconderse o cruzar durante una persecución.
- **El agente hace:** prefabs de tienda de ropa (modo maniquí), restaurante con puerta trasera, estacionamiento subterráneo, callejones y entrada al alcantarillado; marcadores de escondite.
- **Alain hace:** colocarlos repartidos por la ciudad.
- **Criterios:** hay al menos 5 lugares de escape distribuidos y se puede entrar por un lado y salir por otro.
- **Ampliación 2026-11-09 (Alain):** en la tienda de ropa, cambiar de ropa (cuesta dinero, borra la descripción) y posar como maniquí (mantener una tecla si un policía pasa a menos de 2 m); hacerse pasar por cliente en cualquier local reutilizando el sistema de clientes. La entrada al alcantarillado queda **en duda por Alain**: no construirla hasta que lo confirme.

# BLOQUE D — Atraco

## [ ] Task 12 — NPC dentro de los locales y variantes de personajes
- **Objetivo:** clientes y personal con rutinas, diseños únicos, hombres y mujeres.
- **Patrones / SOLID:** State (comprar, hacer fila, pagar, salir), Factory (crea NPC con variantes), S (percepción, decisión, movimiento y animación separados).
- **El agente hace:** máquina de estados genérica reutilizable; sistema de variantes que combina partes y colores para obtener al menos 10 diseños de civiles (hombres y mujeres); rutinas de cliente y cajera; animaciones conectadas.
- **Alain hace:** preparar las partes modulares y colocar NPC en el minimarket.
- **Criterios:** los NPC cumplen su rutina y no se repite el mismo aspecto en un mismo local.

## [ ] Task 13 — Intimidación, miedo y huida
- **Objetivo:** al apuntar, el NPC se agacha asustado o sale corriendo.
- **Patrones / SOLID:** I (`IIntimidatable`), O (cualquier NPC puede reaccionar sin modificar el sistema).
- **El agente hace:** medidor de valentía; reacción animada (agacharse asustado, manos arriba, huir); amarrar con bridas.
- **Alain hace:** ajustar las animaciones.
- **Criterios:** apuntar produce la reacción correcta y se ve igual en ambas instancias.

## [ ] Task 14 — Guardias con porra
- **Objetivo:** cada local robable tiene sus guardias con uniforme propio y porra (sin pistola).
- **Patrones / SOLID:** State (patrullar, sospechar, perseguir, golpear), Strategy (ataque cuerpo a cuerpo).
- **El agente hace:** patrulla por rutas; reacción al ruido; ataque con porra que quita vida; radio que alerta si queda inconsciente.
- **Alain hace:** modelo de guardia con uniforme distinto al de la policía y porra en la mano.
- **Criterios:** el guardia patrulla, detecta, persigue y golpea; nunca dispara.

## [ ] Task 15 — Cámaras de seguridad y alerta del local
- **Objetivo:** cámaras bien colocadas que vigilan zonas clave y alimentan la alerta.
- **Patrones / SOLID:** State (sigilo → sospecha → alarma → policía en camino → asalto), reutilizar el mismo componente de visión en cámaras, NPC y guardias.
- **El agente hace:** cámaras con modelo, giro y cono de visión; medidor de sospecha; máquina de estados de alerta en el host.
- **Alain hace:** colocar cámaras cubriendo entradas, caja y zona restringida de cada local.
- **Criterios:** ninguna zona restringida queda sin vigilancia; ser visto llena la sospecha.

## [ ] Task 16 — Alarma visual y sonora
- **Objetivo:** cuando salta la alarma se ve y se escucha.
- **Patrones / SOLID:** Observer (luces, sonido y UI escuchan el evento de alarma).
- **El agente hace:** luces giratorias, sirena del local, cambio de música y aviso en el HUD.
- **Alain hace:** colocar las luces de alarma en cada local.
- **Criterios:** al activarse la alarma, ambos jugadores la ven y la escuchan.

## [ ] Task 17 — Caja fuerte y botín
- **Objetivo:** código aleatorio por partida, bolsas que se cargan y se lanzan.
- **Patrones / SOLID:** S (generador de código, caja fuerte y bolsa separados).
- **El agente hace:** nota con el código; caja fuerte con código o palanca (ruido); bolsas que bajan la velocidad 30 % y se lanzan con G.
- **Alain hace:** colocar la caja fuerte y la nota.
- **Criterios:** se abre con el código; la palanca hace ruido; la bolsa pasa entre jugadores.

# BLOQUE E — Combate y policía

## [ ] Task 18 — Disparos, vida, derribo y rescate
- **Objetivo:** disparos hitscan, derribo a 0 de vida y rescate en 5 s.
- **Patrones / SOLID:** State (vivo / derribado / arrestado), I (`IDamageable`).
- **El agente hace:** disparo validado por el host con Raycast; vida en red; derribo con límite de 30 s; levantar compañero; animaciones.
- **Alain hace:** efectos de disparo e impacto.
- **Criterios:** el derribo y el rescate se ven igual en ambas instancias.

## [ ] Task 19 — Policía a pie con pistola y arresto
- **Objetivo:** solo la policía tiene pistola; persigue, apunta, dispara y arresta.
- **Patrones / SOLID:** State (llegar, buscar, perseguir, apuntar, arrestar), Factory y Object Pool.
- **El agente hace:** aparición al terminar la cuenta regresiva; persecución; disparo; arresto con animación de esposar; caída cómica al ser derribado (animación exagerada o ragdoll).
- **Alain hace:** modelo de policía con uniforme exclusivo y pistola.
- **Criterios:** la policía arresta a jugadores derribados; su caída se ve graciosa e igual en ambas instancias.

## [ ] Task 20 — Cárcel y fianza
- **Objetivo:** el arrestado va a la cárcel como espectador y la banda paga la fianza.
- **Patrones / SOLID:** S (cárcel, fianza y cámara de espectador separadas).
- **El agente hace:** traslado a la cárcel, cámara de espectador, pago de fianza en la comisaría.
- **Alain hace:** zona de cárcel y punto de pago.
- **Criterios:** el arrestado vuelve a jugar cuando se paga la fianza.

**HITO 2:** un atraco completo a pie en el minimarket: entrar, intimidar, robar, pelear con guardias, escapar o ir a la cárcel.

# BLOQUE F — Vehículos y ciudad viva

## [ ] Task 21 — Vehículos conducibles
- **Objetivo:** varios modelos de auto que el jugador puede conducir.
- **Patrones / SOLID:** S (entrada, física, asientos y cámara separados), ScriptableObject por modelo de auto.
- **El agente hace:** física con Wheel Collider; subir y bajar con F; autoridad del conductor; cámara de conducción; al menos 4 modelos civiles.
- **Alain hace:** prefabs de cada modelo.
- **Criterios:** dos jugadores en un mismo auto; movimiento estable en ambas instancias.

## [ ] Task 22 — Patrullas policiales
- **Objetivo:** auto exclusivo de policía con sirena y luces.
- **El agente hace:** IA de patrulla que va al punto del atraco y persigue; luces rojas y azules; sirena.
- **Alain hace:** prefab de patrulla.
- **Criterios:** la patrulla llega, persigue y los policías bajan a pie.

## [ ] Task 23 — Semáforos
- **Objetivo:** cruces con semáforos que controlan autos y peatones.
- **Patrones / SOLID:** State (verde, amarillo, rojo), Observer (autos y peatones escuchan al semáforo).
- **El agente hace:** controlador de cruce en el host con ciclos sincronizados; luz visible en el modelo.
- **Alain hace:** colocar semáforos en los cruces principales.
- **Criterios:** los semáforos cambian igual para ambos jugadores.

## [ ] Task 24 — Tráfico de NPC
- **Objetivo:** autos manejados por NPC que circulan y respetan semáforos.
- **Patrones / SOLID:** Object Pool, State (circular, frenar, esperar, huir).
- **El agente hace:** rutas por waypoints; distancia con el auto de adelante; frenar en rojo; aparición y desaparición lejos de los jugadores; conductor NPC visible dentro del auto.
- **Alain hace:** trazar las rutas.
- **Criterios:** los autos circulan sin chocar entre sí y se detienen en rojo.

## [ ] Task 25 — Robar un auto con conductor
- **Objetivo:** sacar al conductor NPC del auto con animación y tomar el auto.
- **El agente hace:** secuencia sincronizada en red: el jugador abre la puerta, saca al conductor (animación), el conductor cae y huye, el jugador entra y conduce; sube la sospecha si hay testigos.
- **Alain hace:** ajustar los puntos de puerta en cada modelo.
- **Criterios:** la secuencia se ve completa y sincronizada en ambas instancias.

## [ ] Task 26 — Peatones en la ciudad
- **Objetivo:** hombres y mujeres con diseños variados caminando por las aceras.
- **Patrones / SOLID:** Object Pool, reutilizar la máquina de estados y las variantes de la Task 12.
- **El agente hace:** peatones que caminan por las aceras, esperan en rojo en los cruces y cruzan en verde; reaccionan a disparos y armas (huyen o graban con el celular).
- **Alain hace:** revisar la densidad de peatones.
- **Criterios:** los peatones respetan el semáforo y reaccionan a los atracos.

# BLOQUE G — Persecución

## [ ] Task 27 — Nivel de búsqueda y escape
- **Objetivo:** estrellas según el local robado y perder a la policía.
- **Patrones / SOLID:** Observer (estrellas notifican a policía, radar y UI), O (los niveles se agregan sin tocar el sistema).
- **El agente hace:** nivel de búsqueda en el host; zona de búsqueda; bajar el nivel tras 30 s fuera de la vista; escondites y cambio de auto.
- **Alain hace:** probar rutas de escape.
- **Criterios:** se puede perder a la policía usando locales de escape o cambiando de auto.
- **Ampliación 2026-11-09 (Alain):** la policía busca una descripción (ropa y auto) y la última posición vista. Estados Visto → Búsqueda → Libre; los trucos de escape solo sirven fuera de la vista. Cinco niveles con respuesta creciente, rehén como escudo, señuelo en equipo y corte del aviso de testigos y cámaras. Tabla y reglas en `Assets/Party/docs/GDD-REVISION.md`, «Diseño de escape». Los policías también tienen resistencia.

## [ ] Task 28 — Radar (minimapa) estilo persecución
- **Objetivo:** minimapa en la pantalla con la policía y su zona de búsqueda.
- **Patrones / SOLID:** S (cámara del minimapa, íconos y efectos separados), Observer.
- **El agente hace:** cámara cenital que dibuja el minimapa; íconos de jugadores, policías, patrullas, locales y escondites; conos de visión de la policía; borde que parpadea rojo y azul durante la persecución; zona de búsqueda visible.
- **Alain hace:** diseño visual de los íconos.
- **Criterios:** el radar muestra a la policía y el parpadeo solo cuando hay búsqueda activa.
- **Ampliación 2026-11-09 (Alain):** el radar distingue Visto (parpadeo rojo) de Búsqueda (círculo en la última posición vista, conos de visión y contador).

**HITO 3:** atraco, huida en auto robado y persecución con radar en una ciudad con tráfico y peatones.

# BLOQUE H — Progresión

## [ ] Task 29 — Economía: reducidor y bonus
- **Objetivo:** vender el botín y cobrar con bonus de golpe limpio según el lugar.
- **Patrones / SOLID:** Strategy (cálculo del bonus por local), S.
- **El agente hace:** cuenta de banda en el host; venta; bonus de 25 % / 40 % / 50 % / 60 % según el lugar.
- **Alain hace:** NPC reducidor en la ciudad.
- **Criterios:** el dinero es igual para todos y el bonus se aplica solo sin alarma.

## [ ] Task 30 — Escondite y tienda
- **Objetivo:** comprar equipo y disfraces con el dinero de la banda.
- **Patrones / SOLID:** O (catálogo en ScriptableObjects).
- **El agente hace:** catálogo por niveles; compra validada por el host; armario de disfraces.
- **Alain hace:** interior del escondite.
- **Criterios:** comprar descuenta el dinero común y el ítem aparece en el inventario.

## [ ] Task 31 — Guardado con Cloud Save
- **Objetivo:** guardar y cargar la banda.
- **Patrones / SOLID:** D (interfaz de guardado con Cloud Save como implementación).
- **El agente hace:** guardar dinero, equipo, disfraces y locales robados al volver al escondite.
- **Alain hace:** probar cerrando y abriendo el juego.
- **Criterios:** el progreso se conserva.

# BLOQUE I — Sonido y cierre

## [ ] Task 32 — Audio
- **Objetivo:** ciudad y atracos con sonido.
- **Patrones / SOLID:** Observer (el audio escucha eventos), S.
- **El agente hace:** lista de sonidos necesarios con el término de búsqueda sugerido; gestor de audio con AudioMixer (música, efectos, ambiente, voces); ambiente de ciudad; pasos; motores; sirenas; alarmas; disparos; gritos; música que cambia con la situación.
- **Alain hace:** descargar sonidos de buena calidad de sitios con licencia clara (por ejemplo, Freesound filtrando por CC0 o CC-BY, Kenney Audio, Sonniss GDC bundles) siguiendo la lista que prepara el agente, y registrar cada uno en `docs/LICENSES.md` con su autor si la licencia pide atribución.
- **Criterios:** cada evento importante tiene sonido; sonido 3D en el mundo.

## [ ] Task 33 — Optimización
- **Objetivo:** que la ciudad corra fluida con NPC, autos y 4 jugadores.
- **El agente hace:** desactivar NPC y autos lejanos; Object Pool; LOD; oclusión; medir con el Profiler y reportar resultados.
- **Alain hace:** probar en su PC y en la de un compañero.
- **Criterios:** rendimiento estable con 4 jugadores en la ciudad.

## [ ] Task 34 — Prueba integral y build
- **Objetivo:** todo el ciclo funcionando con 2 a 4 jugadores en PCs distintas.
- **El agente hace:** revisar errores, limpiar código y documentar en `Party/README.md` cómo jugar y la arquitectura.
- **Alain hace:** build de Windows y prueba por internet.
- **Criterios:** crear sala, robar, escapar o ser arrestado, vender, comprar y guardar, sin errores.

**HITO 4:** juego completo de la versión actual.

## Revisión de personajes con referencias — 2026-10-31

Alain rechazó la simplicidad del primer lote y aportó 14 láminas: diez civiles, dos guardias y dos policías. Se creó una revisión separada en `Assets/Party/Art/Characters/ReferenceV2` y `BlenderSources~/Alarma_Characters_ReferenceV2.blend`. La geometría y las capturas están disponibles para corrección y aprobación; aún no igualan todos los detalles de las láminas. Los rig de Mixamo, pesos, Humanoid y clips siguen pendientes. No cerrar Tasks 03.2, 03.3 ni 03.4 hasta cumplir sus pruebas. Mantener Unity 6000.3.27f2 y el resto del arte existente.

## Rechazo explícito de V2 — 2026-10-31

Alain rechazó V2 por falta de similitud y cuerpo deforme. No usarla ni continuar su rig o variantes. Rehacer primero el civil masculino de chaqueta naranja con referencias frontal, lateral y posterior calibradas. No declarar corregido el personaje por tener geometría cerrada o exportar sin errores. Las tareas de personajes y animación permanecen abiertas.

## Foco actualizado: estructura femenina — 2026-10-31

Alain volvió a señalar anatomía deforme y adjuntó la referencia 02 (mujer con chaqueta denim). Priorizar esta mujer y la estructura corporal sobre el rostro. Se creó `FemaleBody_AnatomyStudy`: una única base continua y un rig diagnóstico de 29 huesos para ensayar articulaciones. Es un estudio pendiente de revisión y refinamiento, no el personaje acabado ni el rig Mixamo final. La V2 sigue rechazada. No generar variantes hasta resolver esta base.

## Ajuste de ambas bases autorizado — 2026-10-31

Alain confirmó que la estructura continua femenina va bien y autorizó ajustar cintura y demás proporciones, y crear después una base masculina esbelta. Se conservaron dos copias nuevas en `BodyBases_Refined.blend`, con rigs diagnósticos independientes y pruebas de flexión. La aprobación anterior corresponde a la dirección de la estructura, no al personaje terminado ni a Humanoid. La V2 sigue rechazada; ropa y rig final pendientes.

### Corrección solicitada de ciudad viva R6 — 2026-11-02

Corregir dentro de la ampliación actual: circulación sin bloqueo mutuo, ambas manos, tareas de selección/agarre, compra, cobro y filas. Preparación R6 entregada con demo local y revisión Blender; prueba en Play y aprobación visual pendientes. La petición autoriza esta corrección y sus tareas ambientales ahora; no cierra Task 02 ni autoriza declarar sincronización online. No se cambia ninguna casilla por las pruebas automatizadas.

### Prueba integrada autorizada R7 — 2026-11-02

Alain pide una sola entrada en Alarma para preparar y probar lo creado. Se entrega preparación local con ciudad completa por partes, jugador/cámara de revisión, catálogo, interiores y compras de NPC; corrige el fallo del generador R6. La petición autoriza estos controles locales de revisión ahora, sin dar por terminadas Tasks 02/04/05 ni otros sistemas del GDD. Construcción y Play en Unity deben probarse por Alain antes de cerrar cualquier criterio. No se modifican casillas.

### Corrección de integración R8 — 2026-11-02

R7 rechazada por Alain durante Play. Se corrigen dentro de la prueba integrada actual: animaciones de locomoción, bolsa/cámara, puertas, contactos y rodeos de NPC, población de aceras, grafos de compra, mapa sin traslado y comprobación de vegetación contra asfalto. Entrega en docs/Correcciones-Prueba-R8.md. Verificaciones de fuentes superadas; prueba en Unity y aprobación pendientes. No se modifica ninguna casilla.

### Corrección de prueba R9 — 2026-11-02

R8 rechazada por Alain. Dentro de la misma corrección: mapa 3 × 3 km solicitado, inicio en escondite, cinco comercios reconstruidos con mercancía, fila y caja, calibración espacial FBX, puertas y recorrido de salida, animación de carrera y macetas. Fuentes y pruebas fuera del editor verificadas; comprobaciones físicas integradas en el mismo botón y prueba de Alain pendientes. Ver docs/Ciudad-3km-R9.md. No se cambia ninguna casilla ni se avanza a red.

## Mantenimiento y corrección R9.2 — 2026-11-02

Alain pidió revisar el proyecto, reducir su tamaño (68,8 GB) y corregir el error de «Crear y probar juego» y la locomoción. Unity se mantiene en 6000.3.27f2 por decisión de Alain.
- Error corregido: la comprobación física usaba `SceneManager.CreateScene`, que solo existe en Play; ahora usa `EditorSceneManager.NewPreviewScene` y se detiene si no obtiene física propia.
- Tamaño: el botón dejaba una copia de 2–3,6 GB por clic en `Generated/` y Unity reimportaba cada una (Library 48,7 GB). Se borraron las seis copias, los FBX `export/` de R4–R8 (R9 no los usa; .blend, .json y scripts se conservan) y Library. Resultado: 4,4 GB antes de reimportar.
- Regla nueva: el constructor conserva solo la preparación vigente; si falla, borra su carpeta y escribe `Generated/AlarmaPlaytestFailure.json`. `Generated/` y `Scenes/Backups/` quedan fuera de Git.
- Mallas físicas: vértices soldados entre triángulos vecinos; misma forma, varias veces menos disco y cocinado.
- Locomoción del jugador de revisión: aceleración y frenado graduales, giro 720°/s, velocidad estable al Animator con amortiguación y sin correr en el sitio contra paredes.
Compilado con dotnet contra las DLL instaladas. Prueba en Unity de Alain pendiente; no se cambia ninguna casilla.

### Vegetación ligera R9.3 — 2026-11-03

Alain autorizó aligerar la vegetación para bajar el peso del proyecto. Se mantiene posición, cantidad, colores y viento de cada planta; cambia el detalle de cada malla.
- `PlaytestR9~/lighten_vegetation.py` lee `Villa_Alarma_3000_R9.blend` (sin modificarlo) y guarda `Villa_Alarma_3000_R9_Ligera.blend`. Árboles: por especie, la reducción de LOD que conserva más superficie de hojas con 1800 triángulos. Follaje de macetas: 15 %. Pasto: LOD2 intacto; LOD0/LOD1 limitados a 600.
- Ciudad: 141,6 M → 42,4 M triángulos. FBX de las 153 celdas: 1687 MB → 630 MB. `world.json` conserva piezas, roles, colisiones y viento.
- `export_world.py` acepta `ALARMA_R9_WORLD`; Unity: build `playtest-r9-3`, tangentes desactivadas en la ciudad (colores planos).
- Alain aprobó la vegetación en Unity el 2026-11-03; el respaldo `export/World_R9_Original` se borró. La exportación anterior se regenera desde `Villa_Alarma_3000_R9.blend`.
Capturas Blender antes/después entregadas. Prueba en Unity, medición final de disco y aprobación visual de Alain pendientes; no se cambia ninguna casilla.

### Seguridad y policía sobre Quaternius UBC — 2026-11-03

El ingeniero autorizó personajes de páginas gratuitas. Alain eligió Quaternius Universal Base Characters (CC0) para seguridad y policía, solo hombres; los civiles saldrán de otra página con proporción normal.
- `SecurityUBC~/build_security.py`: ropa como cáscara del propio cuerpo (mismos pesos), piel tapada eliminada, botas cerradas, cinturón, radio, porra (seguridad) y funda con pistola (policía). La ropa no añade masa: +0,2 cm de ancho en el pecho y +2–3 cm en caderas y piernas.
- Salida: `Art/Characters/Humanoid/Security_Male.fbx` y `Police_Male.fbx` (65 huesos, 15,6–17,6 k triángulos). `HumanoidCharacterImport` importa como Humanoid todo FBX de esa carpeta, sin clips propios.
- `PedestrianReach` usa los huesos del avatar Humanoid cuando existe; los rigs Generic anteriores siguen buscándolos por nombre.
- Clips propios en el esqueleto UBC (`ubc_animation.py`, portado de R6/R9): Idle, Walk, Run, Browse, Pay y CarryWalk, más agarre y bolsa en la mano derecha. La copia para la prueba sustituye a NPC11_SecurityMale y NPC13_PoliceMale; NPC12 y NPC14 (mujeres) salen de `characters.json`.
- Prueba `playtest-r9-4`: guardia junto a la puerta de cada comercio y policías frente a la joyería y la comisaría (`ReviewSecurityBuilder`), con su clip de reposo. `RigBones` encuentra pie, brazo y columna en los dos esqueletos.
Alain aprobó la vista en Blender. Pendiente su prueba en Unity; patrullas, detección y arrestos llegan con las tareas de policía. No se cambia ninguna casilla.

### Elenco low-poly modular — 2026-11-03

Alain pidió un único estilo para todo el elenco: low-poly de los packs CC0 Ultimate Modular Men y Women de Quaternius (proporción normal, colores planos, mismo esqueleto de 62 huesos y 24 animaciones).
- `ModularCast~/build_cast.py` combina piezas del pack, las recolorea y añade cinturón, radio, porra o funda, gorra, charreteras y rótulos. Exporta a `Art/Characters/Cast/` y copia al elenco de la prueba con su id.
- Seguridad (`Casual2_Head`, `Worker_Body`, `Swat_Legs`, `Swat_Feet`) y policía (`Suit_Head`, `Casual2_Body`, `Suit_Legs`, `Suit_Feet`): 8,6 k y 7,3 k triángulos, sin vértices sin peso. Clips del pack con alias Browse/Pay = Interact y CarryWalk = Walk, más extras (pistola, saludo, golpes, impacto, muerte).
- Diez civiles según las láminas 01-10 (cinco hombres y cinco mujeres, 5,1-7,1 k triángulos) y los cuatro protagonistas: Don Sigilo (gorro, antifaz y saco), Primo WiFi (gorra con antenas, gafas y mochila), Abuelita Falsa (pelo gris, gafas y bigote) y Toñito (brazos y pecho ensanchados sin tocar el esqueleto, gorrito). Reposo con `Idle_Neutral` (el `Idle` del pack gira el cuerpo).
- Los 16 personajes de la prueba salen de este script; los civiles llevan 6 clips (2,2 MB) y el resto añade los extras de su papel (≈4,4 MB).
- Sustituye a la versión sobre Universal Base Characters (`SecurityUBC~`, `Art/Characters/Humanoid`) y al elenco anterior de Blender, pendientes de borrar con permiso de Alain. `RigBones` usa los nombres del pack. Prueba `playtest-r9-6`.
- Alain aprobó el elenco en Play. Corrección: NPC doblados al caminar. `PedestrianReach` inclinaba la columna cada fotograma y el `Abdomen` del pack no tiene animación que lo reinicie; ahora devuelve columna y brazo a su pose antes del siguiente fotograma. Guardias fuera de los comercios, junto a la entrada. Prueba `playtest-r9-7`.
Pendiente: prueba de Alain de la corrección. No se cambia ninguna casilla.

### Limpieza y ciudad 2,5 × 2,5 km — 2026-11-03

Alain autorizó eliminar lo que ya no sirve, optimizar espacio y rendimiento y empezar la ciudad nueva de 2,5 × 2,5 km.
- Retirado (2,44 GB, 183 elementos) a `C:\Users\Alain\Atraco3D_Retirado\2026-11-03\`, sin borrado definitivo. Incluye: personajes antiguos (`Characters/*.fbx` salvo disfraces, sus prefabs, `ReferenceV2` y `Humanoid`); la regla `HumanoidCharacterImport`; las fuentes de personajes (`CastLegsR3~`, `LowPolyCast~`, `RigLegsR2~`, `TonitoGymR1~`, `Character*~`, `SecurityUBC~` y los scripts sueltos); los mapas anteriores (`Map4Km~`, `Map4KmModernR2~`, `TreesWindR3~`, `PlantersGrassR4~`, `CityLifeR5~`); el pack UBC y los formatos sin usar del pack modular. Catálogo y sumas actualizados.
- Se conservan, porque los usa la prueba actual: `CityLifeR6~`, `PlaytestR7~`, `PlaytestR8~` y `PlaytestR9~`. Se retirarán cuando la ciudad nueva sustituya a la R9. Los disfraces antiguos siguen pendientes de rehacerse en el estilo modular.
- `Assets`: de 7,9 GB a 3,1 GB. `Library` baja al reiniciar Unity.
- Espacio y rendimiento de la ciudad nueva: kit modular instanciado (prefabs reutilizados en vez de 153 celdas FBX con la geometría horneada), colisiones con cajas y planos en vez de mallas, generador que referencia el kit sin copiarlo a `Generated`, materiales compartidos (SRP Batcher e instanciado), LOD de edificios, carga por sectores, y NPC y autos con pool solo cerca de los jugadores.
- `City25~/city_plan.py` genera `city_plan.json` (fuente única de calles, cuadras, zonas, cruces, semáforos, pasos de cebra y locales) y `plano_ciudad.png`. Primera propuesta: 324 cuadras, 361 cruces (217 con semáforo), 1292 pasos de cebra y 27 locales y puntos clave (3 bancos, 3 joyerías, 4 supermercados, 3 minimarkets, escapes, 2 comisarías, taller, reducidor, gasolineras y alcantarilla).
Pendiente: aprobación del plano por Alain antes de modelar el kit. No se cambia ninguna casilla.

### Plano v2 y mapa del juego — 2026-11-03

Alain pidió un trazado menos cuadriculado y un mapa claro, de estilo videojuego: lugares a la vista (robos, tiendas, comida para distraer a la policía, garajes) y su flecha en tiempo real.
- `City25~/city_plan.py` v2: bulevar diagonal hasta la plaza con rotonda, río con 8 puentes y paseo en la ribera, avenidas con curvas, calles curvas en Las Lomas y Villa Sur, parque sin calles internas y naves industriales grandes. Resultado: 245 cuadras; 288 cruces (196 con semáforo, 86 con stop y 6 en la rotonda); 946 pasos de cebra; 35 lugares, entre ellos 6 de comida y 2 talleres.
- Mapa de estilo videojuego (`plano_ciudad.png`): fondo oscuro, zonas, nombres de barrios y avenidas, marcas circulares por categoría y leyenda agrupada (Robos, Servicios, Refugio, Policía). Para el juego genera `Art/UI/Map/mapa_base.png`, los iconos y `map_places.json`.
- `Alarma.UI.Map`: `CityMapDefinition` (datos), `CityMapScreen` (mapa a pantalla completa con zoom, arrastre, leyenda, nombre al pasar el ratón y clic para viajar), `CityMinimap` (esquina con el norte arriba) y `MapUi` (piezas creadas por código). La flecha del jugador gira hacia donde camina.
- En la prueba actual (3 × 3 km), `ReviewMapBuilder` usa el plano R9 con las categorías e iconos nuevos; se retiró el mapa IMGUI. Prueba `playtest-r9-8`.
Pendiente: aprobación del plano v2 y prueba del mapa en Play. No se cambia ninguna casilla.

### Correcciones de prueba y plano 2 × 2 km — 2026-11-03

Alain probó el mapa: pidió una ciudad de 2 × 2 km, techos estables, un HUD limpio y puertas que se abran al querer entrar.
- Techos: se retiró `ReviewRoof`, que ocultaba el techo cuando la cámara entraba en un local y lo mostraba al salir (parpadeo al mover el ratón). Los techos ya no desaparecen; la cámara choca con paredes y techo.
- HUD: se retiraron la cámara libre (V), el catálogo F6 (`ReviewCatalog` y `ReviewModelPreview`), el clic derecho, la lista de controles, los contadores y las cajas de depuración. F1–F4 siguen funcionando sin mostrarse. Esc libera el ratón y un clic lo recupera. Solo quedan el minimapa, el mapa (M), el aviso de carga y «E · Abrir puerta».
- Puertas: `AutomaticShopDoor` pasa a `ShopDoor`, que solo se abre al empujarla y se cierra sola. El jugador abre puertas y persianas con E (`ReviewDoorInteraction`). Los NPC empujan la puerta con la mano al entrar o salir (`ShopActivity.PushDoor` y `PedestrianReach`). La puerta se mantiene abierta mientras alguien sigue en el umbral.
- La prueba ya no copia vehículos ni armas a `Generated` (solo los usaba el catálogo).
- Plano: `CITY_SIZE = 2000`. El trazado se escala desde el diseño de 2,5 km sin cambiar los anchos de calles y aceras: 240 cuadras, 287 cruces y 943 pasos de cebra. Prueba `playtest-r9-9`.
Pendiente: prueba de Alain y aprobación del plano de 2 × 2 km para construir la ciudad en 3D. No se cambia ninguna casilla.

## Ciudad 2 × 2 km — avance 2026-11-03 (lista para probar en Unity)

- Kit de 56 piezas desde R9 en `Assets/Party/Art/City/Kit25` (4,2 MB, `kit.json`, `kit_fbx.py` común). Frente = -Y de Blender = +Z de Unity (comprobado importando en un proyecto vacío).
- `City25~/city_objects.py`: 7985 objetos a lo largo de las calles (curvas y diagonal incluidas): 2469 edificios, 2382 faroles, 608 semáforos, árboles, lotes de gasolinera y estacionamiento, alcantarillas y mobiliario. Puertas de los locales despejadas.
- `City25~/build_ground.py`: suelo en 64 sectores FBX (`Art/City/Ground25`, 4,9 MB): calzadas, aceras con bordillo, líneas, 943 pasos de cebra, río con muros y barandas, puentes, plaza con fuente, parque con estanque. `-- --preview` renderiza `renders/ciudad_*.png`.
- Unity: **Alarma/Crear y probar juego** ahora abre la ciudad de 2 × 2 km (`Scripts/City/Editor/City25`); la R9 queda sin menú hasta trasladar sus comercios con NPC, puertas y guardias. Sectores activados por distancia (`CitySectorStreamer`, 420 m), colisiones, materiales planos (`FlatMaterialLibrary`), 4 protagonistas, mapa y minimapa del plano nuevo, comprobaciones en `Generated/Ciudad2km/Acceptance.json`.
- `IPlayableWorld` (Alarma.Core) desacopla jugador e interfaz de la ciudad concreta; R9 sigue funcionando con el mismo jugador (`ReviewPlayerRig`).
- Pendiente de prueba de Alain en Play. Después: semáforos con ciclo y autos (23–24), peatones por pasos de cebra (26), interiores de supermercado, joyería y banco con cajeros (03.7, 10, 12), guardias y puertas en la ciudad nueva.

## Limpieza y menú de pausa — 2026-11-03

- Ciudad de 2 × 2 km aprobada por Alain («si abre y está bien, me quedo con eso»).
- Retirados a `C:\Users\Alain\Atraco3D_Retirado\2026-11-03\` (datos_mapas_viejos y codigo_R9_R6): ciudades R6–R9 con sus compilaciones, respaldos de escenas y el código que solo las preparaba. `Assets` pasó de 3,2 GB a 483 MB. Alain borra esa carpeta a mano cuando quiera liberar el espacio.
- Se conservan: elenco en `Art/Characters/Cast`, colores en `Art/Materials/FlatColors.json`, shader de viento en `Art/Materials/Shaders`, fuente del kit en `Art/BlenderSources~/Villa_Alarma_R9_Ligera.blend`, y el código de NPC de compras (`Scripts/AI/CityLifeR5`) para trasladarlo a la ciudad nueva.
- Menú de pausa (Esc): continuar, opciones (volumen, sensibilidad, pantalla completa, calidad; guardadas en el equipo con `GameSettings`), controles y salir. No congela el juego porque será online.
- Orden siguiente acordado: 1) peatones por las aceras y pasos de cebra; 2) semáforos con ciclo y autos con conductor que los respetan, con autos rediseñados; 3) locales con puerta, interior lleno de productos y cajeros; NPC que entran, eligen, pagan y salen.

## [x] Ciudad viva 1: semáforos y peatones — 2026-11-03 (confirmado por Alain)

- Alain confirmó la limpieza y el menú de pausa («Sí, funciona»).
- `City25~/city_life.py` → `city_life.json`: 195 semáforos con sus ejes y red peatonal (15 992 nodos, 871 pasos de cebra, 539 con semáforo, 98,6 % conectada).
- `Alarma.Traffic`: `TrafficSignalNetwork` (reloj común: verde, amarillo y todo rojo por eje; tiempos en `Party/Data/TrafficSignalTiming.asset`), `TrafficLightHead` (luces encendibles del modelo).
- `Alarma.AI.Street`: `SidewalkGraph`, `SidewalkWalker` (pasea, no vuelve atrás, espera el rojo de la vía que cruza), `SidewalkPopulation` (pool de 45 peatones alrededor del jugador).
- Contrato `ITrafficSignals` en Alarma.Core: los autos usarán el mismo reloj.
- Semáforos reorientados: las luces miran a los autos que llegan. Árboles de avenida junto al bordillo.
- Siguiente: autos con conductor por carriles que respetan semáforos y pasos de cebra; autos rediseñados.

## [x] Ciudad viva 2: autos con conductor — 2026-11-03 (confirmado por Alain)

- Alain confirmó semáforos y peatones («Sí, funciona»).
- `City25~/city_traffic.py` → `city_traffic.json`: 1518 carriles (circulación por la derecha, rotonda antihoraria), líneas de parada antes de los pasos de cebra, control al final (semáforo con eje, pare, ceda en rotonda) y carriles siguientes; vuelta en los 22 callejones sin salida.
- `Alarma.Traffic`: `RoadNetwork` (carriles), `TrafficCar` (sigue el carril, curva en el cruce, frena ante autos, peatones y jugador, se detiene en rojo y en el pare, ruedas que giran), `TrafficPopulation` (pool de 26 autos alrededor del jugador).
- Autos de `Art/Vehicles` (sedán, hatchback, SUV, taxi) para el tráfico y los estacionados; los autos del kit R9 quedaron retirados.
- Siguiente: rediseño de los autos en Blender (más detalle, ruedas y puertas separadas) con capturas para aprobar; después locales con interior y compras.

## [x] Rediseño de autos — 2026-11-03 (v3 e integración confirmados por Alain)

- Alain confirmó el tráfico y pidió autos menos básicos, distintos entre sí, con conductor visible y luces.
- `Art/BlenderScripts/build_vehicles.py` v3: ocho modelos (sedán, hatchback, SUV, pickup con caja de carga, furgoneta, deportivo con alerón, taxi, patrulla), carrocería curva con molduras de arcos, línea lateral, juntas de puertas, marcos cromados, faros con luz de día, intermitentes, pilotos envolventes y tercera luz de freno; conductor sentado al volante y acompañante opcional; vidrio semitransparente. 4,9–7,3 mil triángulos.
- Convenciones para Unity por nombre de material: `Alarma_Paint_*` (color al azar por auto), `Alarma_Headlight`, `Alarma_TailLight` (más fuerte al frenar), `Alarma_Indicator` (parpadea al doblar), `Alarma_CarGlass`, `Alarma_Driver*`.
- Capturas en `Art/Previews~/autos_v3_*.png`. Tras la aprobación: exportar con `-- --export` y adaptar Unity (colores al azar, luces de freno, intermitentes, acompañante al azar, nuevos modelos en tráfico y estacionados).

- Alain aprobó el diseño v3 («Sí, apruebo»). Se corrigió el lado del conductor (izquierda: se circula por la derecha) y los nombres L/R de puertas y ruedas. Exportados los 8 FBX y `Art/Vehicles/vehicle_materials.json` (67 colores con brillo).
- `Alarma.Vehicles`: `CarPalette` (asset en `Party/Data/CarPalette.asset`), `CarAppearance` (pintura, conductor y acompañante al azar; estacionados fijos por posición), `CarLights` (freno e intermitentes), `IVehicleState` (lo implementa `TrafficCar`).
- Tráfico y estacionados usan los 7 modelos civiles; la patrulla queda para la policía.
- Alain pidió interior con detalle, un NPC real conduciendo y giros suaves. Cabina abierta con piso, puertas por dentro, apoyabrazos, asientos con apoyacabezas, consola, palanca, tablero con relojes y pantalla, retrovisor, parasoles y volante con columna; vidrio más oscuro y sin cara inferior.
- Conductores: civiles reales del elenco sentados con `SeatedPose` (misma regla de direcciones probada en Blender); 3 conductores por modelo (21 variantes) y acompañante al azar.
- `TrafficCar`: frena con calma antes de doblar (llega a 4,5 m/s), curva más suave (16 puntos y mirada hacia adelante), ruedas delanteras que doblan y frenado fuerte solo ante obstáculos.
- Corrección (2026-11-03): la moldura cromada era una placa entera que tapaba la cabina desde arriba (el «blanco»); ahora son dos franjas finas. Vidrio sin brillo ni reflejo del cielo. Taxi y patrulla conservan sus colores (no reciben pintura al azar).

## Locales con interior — 2026-11-03 (en curso)

- Alain confirmó autos con interior y conductor («Sí, se ve»). Ciudad viva completa: tráfico, peatones y semáforos.
- Fase 1 (en curso): minimarket modelo. Blender `build_shops.py` → `Art/City/Shops/Local_<tipo>.fbx` (exterior del mismo estilo, puerta de dos hojas real, interior lleno: estanterías con productos de `Art/Props`, refrigeradores, mostrador con caja) y `shop_layouts.json` (suelo caminable, obstáculos, puntos de estantería y producto, fila, mostrador, caja, cajero, puerta y recorridos).
- Unity: `City25Shops` reemplaza el edificio de cada local por su modelo, crea `ShopDoor` (E para el jugador, los NPC la empujan), `ShopActivity` con sus puntos, cuadrícula interior (`TrafficGraph` + `CityTrafficController`), cajero (`CashierPresentation`) y compradores (`CityPopulationDirector` con `PedestrianActor`), todo reutilizado de `Scripts/AI/CityLifeR5`.
- Fase 2: supermercado, joyería, banco, comida y ropa. Fase 3: guardias en las puertas.
- Fase 1 lista para probar: `build_shops.py` → `Art/City/Shops/Local_Minimarket.fbx` (129 piezas, 108 mil triángulos), `shop_layouts.json` y `shop_materials.json`. Unity: `City25Shops` (rutina con puntos, cuadrícula interior, ajustes de tienda, cajero), prefab del local con colisiones y `ShopDoor`, los 4 minimarkets del mapa reemplazan su edificio, compradores con `CityPopulationDirector` (ajustes en `Party/Data/ShopperSettings.asset`), puertas en `ReviewDoorInteraction` (E).
- Alain confirmó el minimarket («Sí, funciona»). Fase 2 lista para probar: `build_shops.py` reorganizado (base común + amueblado por tipo) con supermercado (verdulería, 6 hileras), joyería (vitrinas, islas, cajas fuertes, láseres, espejo), banco (ventanillas, bóveda, escritorios, fila con cordón, cajeros automáticos), comida (cocina, mesas, menú) y ropa (percheros, maniquíes, probadores). Producto, nombre y precio de cada local van en `shop_layouts.json`. 22 locales del mapa usan su interior.
- Fase 3 pendiente: guardias en las puertas de los locales.
- Alain confirmó la fase 2 («Sí, funciona»; se corrigieron dos puntos bloqueados y nombres de materiales). Fase 3 lista para probar: `City25Security` coloca 17 puestos (2 guardias por banco, 1 por joyería y supermercado, 2 policías por comisaría) con los modelos `Security_Male` y `Police_Male` del elenco; `SentryLook` (Alarma.AI.Security) los hace mirar alrededor sin dejar su puesto.
- Alain confirmó guardias y policías («Sí, funciona», 2026-11-04). Ciudad de 2 × 2 km completa para esta etapa: tráfico, peatones, semáforos, autos con conductor, 22 locales con interior y compras, y 17 puestos de seguridad.

## [x] Pulido de ciudad y NPC — 2026-11-04 (confirmado por Alain)

- Pedido de Alain: personajes lentos, puertas con gesto de empujar, postes unidos a árboles, sillas al revés, NPC quietos y en grupo, parpadeos, no se podía mirar al cielo, NPC fuera de la acera, compradores que solo llegan en grupo.
- Hecho: árboles de acera a más de 4,5 m de postes y semáforos (0 casos); sillas del local de comida hacia la mesa; capas del suelo y de los locales más separadas (sin parpadeo); vereda bajo las esquinas de los cruces (sin triángulos de pasto); cámara con inclinación de -35° a 70°; compradores a ~1,2 m/s, de a uno cada 6–14 s y con camino de llegada solo frente a la puerta (las mesas de la vereda los bloqueaban); el jugador hace el gesto de empujar al abrir con E (`PedestrianReach`).
- Postes sobre la calzada (reporte de Alain con captura): el plano ahora prueba cada poste contra todos los tramos de asfalto y las fachadas. Faroles junto al bordillo (0,7 m dentro de la vereda; 1,5 m del borde en el anillo, que no tiene vereda); si caen en otra calzada, en una fachada o sobre un mueble, no se ponen. Semáforos: si la esquina derecha cae en la calzada, retroceden por la vereda o pasan a la esquina izquierda. Resultado: 2341 faroles y 602 semáforos, 0 en asfalto, 0 en fachadas, 339 de 339 accesos con luz como antes, 0 árboles pegados a postes.

## [x] Ciudad 3.0 — fase A: calles con más objetos — 2026-11-04 (confirmado por Alain)

- Pedido de Alain: versión 3.0 del mapa de 2 × 2 km con más objetos, más dinámica y mejor hecha. Plan en 4 fases (A calles, B barrios y lugares, C dinámica, D revisión automática); Alain aprobó empezar por la A.
- Kit nuevo hecho en Blender (`City25~/build_street_kit.py` → `Art/City/Kit25/Street/*.fbx`, `street_kit.json`, `street_materials.json`): parada de bus con techo, banca y caja de luz; kiosco con toldo, revistas y golosinas; hidrante; buzón; señales PARE, CEDA EL PASO, 40 y 60; fila de bolardos; contenedor de basura; tres carteles publicitarios de locales del juego (Burger Bandido, Banco Sin Prisa, Diamante Azul). Capturas en `City25~/renders/street_kit_*.png`.
- Plano (`city_objects.py`, `street_details`): cada objeto se prueba como rectángulo contra la calzada, las fachadas, la franja por donde caminan los peatones (±0,8 m de su línea), las puertas de los locales y lo ya colocado; si no cabe se corre o no se pone. Colocados: 68 paradas, 12 kioscos, 13 carteles, 716 hidrantes, 162 buzones, 327 PARE, 6 CEDA, 308 de velocidad, 20 filas de bolardos frente a bancos, joyerías, supermercados y comisarías, 12 bicicleteros, 263 contenedores y 815 autos estacionados en las calles. Verificación independiente: 0 sobre la senda peatonal, carriles, fachadas o encimados.
- Carriles de las calles a 2,5 m del eje (`city_traffic.py`) para dejar junto al bordillo la franja de estacionamiento. Los objetos llevan su altura (`z`): vereda 0,14 m, asfalto 0,045 m.
- Unity: `City25Kit.Manifest()` junta los dos kits; colisiones por tipo (malla en parada, kiosco y cartel; poste en señales; un poste por bolardo); autos estacionados con una malla por material (de ~120 piezas a una por material) y luces apagadas, generados en `Generated/Ciudad2km`. Los prefabs anteriores `Kit25/Prefabs/Car_*.prefab` se movieron a `Atraco3D_Retirado/2026-11-04/`.
- Corrección pedida por Alain (captura: contenedor en la calzada, «corrige cosas lógicas»): los contenedores ya no van en la calzada; 319 quedan en el terreno de departamentos, galpones, torres y algunos comercios, al costado del edificio y detrás de la línea de fachada. Otras reglas lógicas: kioscos solo en zonas de comercio y parque (no en antejardines), carteles solo en zonas comerciales, industriales y afueras (no entre casas), taxis no quedan estacionados en calles de barrio, la banca de fachada mira a la calle. Barrido de los muebles antiguos con la misma regla: 51 bancas, basureros, maceteros y mesas que pisaban la franja de los peatones o la calzada se acercaron a la fachada y 6 se quitaron por falta de lugar; ahora quedan a la altura de la vereda. Prueba de la franja peatonal con distancia exacta tramo-rectángulo. Verificación: 0 muebles en la calzada o en la franja peatonal, 0 contenedores en veredas, 0 encimados.
- Alain confirmó en Unity la fase A con las correcciones lógicas y los postes fuera de la calzada («Sí, funciona», 2026-11-04). Siguiente: fase B (barrios con identidad y lugares nuevos), a la espera de su aprobación.

## Ciudad 3.0 — fase B1: barrios con identidad y lugares — 2026-11-04 (pendiente de prueba)

- Alain aprobó la fase B. Se divide en B1 (barrios y lugares, esta entrega) y B2 (callejones como rutas de escape, que cambian el plano, el suelo y la red peatonal).
- Herramientas de modelado comunes en `City25~/kit_parts.py` (materiales con manifiesto, primitivas, texto liviano, unión y exportación); `build_street_kit.py` pasó a usarlas y su salida quedó idéntica.
- Kit nuevo `City25~/build_district_kit.py` → `Art/City/Kit25/District/*.fbx`, `district_kit.json`, `district_materials.json`, capturas `renders/district_kit_*.png`: antejardines de tres estilos (madera, reja sobre muro, seto) para los tres anchos de casa, con portón abierto, canteros con flores y camino; muro del escondite (portón corredizo cerrado, puerta peatonal abierta, cámara, timbre, número); cerca de malla de galpón que deja libres sus portones y su puerta; contenedores marítimos de tres colores, pallets, tambores, grúa horquilla, neumáticos, chatarra; pizarras de oferta; letreros de Don Trueque, Taller de pintura y Garaje Express; gasolinera completa Petro Villa (techo, islas con surtidores, tienda 24 h, tótem de precios) y estacionamiento (caseta, barreras, topes, muros con seto, letrero P).
- Plano (`city_objects.py`, `district_details`): 909 antejardines en casas residenciales y de las afueras, muro del escondite, 75 cercas de galpón, patios industriales (contenedores al costado, pallets, tambores y grúas al frente), reducidor y talleres con letrero, 49 pizarras frente a comercios, 3 gasolineras con dos autos cargando y 2 estacionamientos con modelo. Los detalles usan su propia secuencia aleatoria: la elección de edificios no cambió. El techo plano viejo de la gasolinera se quitó del suelo (`build_ground.py`).
- Verificación independiente: 0 piezas en la calzada, la vereda, la franja peatonal o dentro de fachadas; el detalle de calle sigue sin problemas.
- Unity: `City25Kit.Manifest()` lee los tres manifiestos; colisión con la forma real en cercas, letreros, gasolinera, estacionamiento, grúa y chatarra.
- Corrección pedida por Alain (capturas del escondite: «no está completo», no se podía entrar a la casa ni salir por la puerta, mejor cerrada y con animación): el muro suelto `Yard_Escondite` se reemplazó por un modelo propio `Local_Escondite` (`Art/BlenderScripts/build_hideout.py` → `Art/City/Shops/Local_Escondite.fbx`, `hideout_materials.json`, capturas `Art/Previews~/escondite_*.png`). Casa enterable con interior (mesa de planificación con el mapa, tablero «El golpe», casilleros, herramientas, dinero y caja fuerte, puesto del hacker, sala, cocina, disfraces) y patio con muro completo por los cuatro lados. La puerta de la casa y el portón peatonal están cerrados y se abren con E y el gesto de empujar (`ShopDoor`); el portón del auto se corre de lado con E (`ReviewSlidingDoor` ahora acepta un recorrido lateral). El juego empieza dentro del recibidor. Unity registra todas las puertas de los lugares; la prueba de aceptación mide la casa («Edificio») sin el patio. El muro anterior se movió a `Atraco3D_Retirado/2026-11-04/`.

## Equipo nuevo, Blender MCP y arte con IA gratuita — 2026-11-03

- Proyecto clonado desde GitHub en `C:\Users\Alain\ATRACO-3D`; el equipo anterior (`C:\Users\Alain\Atraco3D`) ya no está disponible. Los `.blend`, los FBX/PNG de carpetas `~` y `Generated/` no estaban en Git y se perdieron: la escena `Atraco.unity` tiene referencias rotas y «Crear y probar juego» no puede preparar R9. Alain decidió rehacer el arte antes de Task 02.
- Blender 4.5.10 LTS y servidor `mcp-for-blender==2.2.6` registrados en `.mcp.json` (telemetría desactivada). Solo Hyper3D Rodin activo con la clave de prueba; el resto de integraciones apagadas. Detalle en `Assets/Party/Art/README.md`.
- El ingeniero autorizó usar **planes gratuitos de IA generativa 3D** (Rodin, Meshy, Tripo) para crear los modelos. Esto amplía la regla de modelos hechos solo con Blender por MCP. Sigue prohibido descargar modelos o texturas ya hechos de bibliotecas. Cada modelo generado se limpia en Blender (low poly, colores planos, 1 unidad = 1 m) y se registra con su licencia en `docs/LICENSES.md`.
- Task 03: puente comprobado con `Art/Validation/ConnectionCube_MCP.fbx` (1 × 1 × 1 m en Blender y en Unity) y captura `docs/Capturas/Task03_ConnectionCube_MCP.png`. Alain confirmó la prueba el 2026-11-03; Task 03 completada.

## Dos copias del proyecto — 2026-11-04

- El commit `task-03` (Blender por MCP, cubo de validación, `.mcp.json`) se hizo en una copia en `C:\Users\Alain\ATRACO-3D`. El trabajo de la ciudad siguió en `C:\Users\Alain\Atraco3D`, que sí conserva los `.blend`, el kit y la ciudad de 2 × 2 km (commits avance-r10 a avance-r12); ahí «Crear y probar juego» funciona y se usa Blender 5.2.
- Las carpetas `~` y `Generated/` siguen fuera de Git: en otra copia faltan esos binarios hasta regenerarlos con los scripts de `Art/BlenderScripts`.


## Respaldo completo y limpieza autorizada — 2026-11-04

Alain pidió respaldar en GitHub el proyecto guardado, incluidos `.blend` y escena vigente, y retirar obsoletos. Confirmó guardado/cierre de Unity y autorizó expresamente los 301 archivos de `Assets/Party/Tools~/cleanup-manifest.json`. Se retiraron tras verificar copia recuperable local; ninguna de las 891 dependencias transitivas de la escena actual se elimina. Se conservan fuentes R9 usadas para regenerar Kit25, los 16 personajes actuales, armas, herramientas y diseños únicos útiles.
- Respaldo vigente: `Generated/Ciudad2km`, fuentes Blender, modelos, `.meta`, capturas, datos y configuración. Solo el `.blend` R9 de más de 100 MiB se restaura desde su ZIP íntegro fragmentado en partes de 48 MiB; el resto se guarda directamente. Herramientas en `Assets/Party/Tools~`, instrucciones en README y `docs/RESPALDO-Y-LIMPIEZA.md`.
- `City25Builder` compara contenido SHA-256 en lugar de fechas para que el clon reutilice la escena guardada; BuildReport migrado sin editar la escena. Build Settings apunta a Ciudad_2km. Recetas comunes con rutas relativas al proyecto.
- Esta solicitud autoriza el commit y la publicación del mantenimiento de respaldo; no aprueba B1 ni cierra tareas de juego. Mantener Unity 6000.3.27f2 y ciudad de 2 × 2 km. Play sigue reservado a Alain.


## Corrección de guarida B1 — 2026-11-04 (pendiente de prueba)

Alain reportó aparición sobre la losa y pidió corregir interior/muebles. Confirmó guardar y cerrar Unity. Motor y aceptación comparten sonda corta cerca de pies y cápsula libre; Awake recupera punto guardado de respawn. Modelo con PlayerSpawn dentro del recibidor y cámara orientada al interior. Constructor ciudad25-18 exige el marcador y reconstruirá una vez con Alarma/Crear y probar juego. Escena guardada: solo se ajustan posiciones iniciales de jugador y cámara.
Soportes de monitores/TV, patas de sillas, cojines, mesa baja, casilleros, dinero/bolsos, cocina y perchas corregidos. Puerta deja margen bajo dintel; detalles pequeños sin collider. Generado por Blender MCP 5.2.3; FBX reimportado (363 mallas, 13.392 triángulos) y viewport revisado. 18 pruebas analíticas y compilación runtime/editor superadas; no son PhysX ni Play. Guía: docs/Guarida-B1-Correccion.md; evidencia en Art/BlenderScripts/HideoutB1Fix~. Mantener Unity 6000.3.27f2 y ciudad de 2 × 2 km. No cerrar B1, avanzar a B2 ni hacer commit/publicación hasta prueba y confirmación de Alain.


## Corrección de recuperación B1 — revisión 19 (pendiente de prueba)

Alain reportó Parent directory must exist al crear Car_Sedan_Alarma_Trim.asset y escena Untitled sin cámara. Editor.log confirma error MakeParked y cierre de última escena en catch. Alain cerró Unity. Se recuperaron 538 archivos Generated faltantes desde Git, reaplicando las posiciones B1 (SHA-256 de escena 5920f16cb8bb45c6b84aa2c851a3d3d2047d8e30ff861fc64a30f87046f4606d); no se sobrescribieron archivos existentes ni se revirtieron materiales escritos por Unity. EnsureFolder registra/verifica carpetas mediante AssetDatabase.CreateFolder y se comprueban los padres antes de crear mallas/materiales/prefabs. City25BuildRecovery conserva copia exacta de salida y metadatos fuera de Assets, recupera antes de restaurar escenas y nunca cierra la última ni borra salida por un error anterior a mutación. Constructor ciudad25-19. Guía actualizada en docs/Guarida-B1-Correccion.md. Sin abrir Unity ni Play; no cerrar B1, avanzar ni hacer commit hasta confirmación.

## Corrección de aceras y acceso B1 — revisión 20 (pendiente de prueba)

Alain probó la revisión 19 y observó peatones atravesando muros y un portón que impedía salir. La revisión 20 recalcula rutas de acera y cruces, valida geometría al construir y comprueba obstáculos en movimiento. La puerta abatible espera contacto de la palma antes de girar y espacio libre antes de cerrar. El exterior de la guarida se ajusta con sendero continuo, poste de lámpara, portón y jardinera. Copia verificada de la ciudad 19 en `Library/Alarma/City25Recovery/AntesRevision20-CiudadGuardada19.zip`. Pruebas y archivos en `Assets/Party/docs/Guarida-B1-Correccion.md`. Pendientes reconstrucción y Play por Alain dentro de B1.

## Corrección B1 de cruces, visitas y garaje — revisión 21 (pendiente de prueba)

Alain probó la revisión 20 y reportó grupos inmóviles en las esquinas. Solicitó visitas de peatones a tiendas y bancos y un garaje en el acceso vehicular. La revisión 21 introduce alternativas ante cruces ocupados y une el paseo, la compra o retiro y el regreso a la acera en el mismo peatón. Garaje cubierto con persiana enrollable. Copia local verificada de la ciudad 20. Procedimiento y resultados en `Assets/Party/docs/Guarida-B1-Correccion.md`.

## Recuperación de la reconstrucción B1 — revisión 22 (pendiente de prueba)

La revisión 21 falló al retirar la carpeta generada y dejó una ciudad parcial. Alain cerró Unity. Se repusieron 534 archivos de la copia de revisión 20 y se verificaron los 538. El constructor 22 usa carpetas independientes para cada intento y publica el informe tras guardar e importar la nueva escena. Pendientes reconstrucción y Play por Alain. Pruebas en `Assets/Party/docs/Guarida-B1-Correccion.md`.

## Clientes en locales y llegada con mapa B1 — revisión 23 (pendiente de prueba)

Alain probó la revisión 22: al llegar con M al supermercado, al banco o a la joyería no había peatones y nadie entraba. Causas: tras el viaje los peatones solo reaparecían a más de 30 m y poco a poco, y cada local admitía un solo cliente con búsqueda de 32 m. La revisión 23 repuebla al instante tras un salto de más de 40 m. Mantiene hasta tres clientes por local a menos de 85 m: uno empieza en la puerta y otro llega caminando por su acera. Libera paseantes lejanos si el cupo está lleno. Solo cambian scripts de Street; no hace falta reconstruir la ciudad. Compilación contra Unity 6000.3.27f2 y 50 pruebas superadas; Play pendiente de Alain. Guía: `Assets/Party/docs/Guarida-B1-Correccion.md`. No cerrar B1 ni hacer commit hasta su confirmación.

## Banco rediseñado y personal en locales B1 — revisión 24 (pendiente de aprobación visual y prueba)

Alain pidió empleados en todos los negocios y diseños menos básicos, empezando por el banco. El banco nuevo se basa en referencias de sucursales reales: ventanillas con vidrio al fondo, zona de personal con bóveda, recepción, turnos, cajeros automáticos aparte, asesores, gerencia y sala de espera. Tiene 8 empleados con uniforme (4 cajeros, 2 asesores sentados, gerente y recepcionista). Los puestos se declaran en `shop_layouts.json` y los coloca `City25Staff`. Constructor `ciudad25-24`. Capturas en `Art/Previews~/local_banco_*.png`. Pendientes: aprobación visual de Alain, reconstrucción y Play. Después, mismo criterio en joyería, supermercado, minimarket, comida y ropa. Guía: `Assets/Party/docs/Guarida-B1-Correccion.md`.

## Joyería rediseñada con personal B1 — revisión 25 (pendiente de aprobación visual y prueba)

Alain aprobó el diseño del banco. La joyería sigue las referencias: circuito de vitrinas con el vendedor detrás, mostrador con taburetes y nichos iluminados al fondo, dos islas, lámpara de araña, escaparates, espera y zona de personal. Tiene 4 empleados con uniforme (cajera, asesora y dos vendedores). Capturas en `Art/Previews~/local_joyeria_*.png`. Pendientes: aprobación visual, reconstrucción y Play. Después siguen supermercado, minimarket, comida y ropa.

## Supermercado rediseñado con personal B1 — revisión 26 (pendiente de aprobación visual y prueba)

Alain aprobó la joyería. El supermercado sigue las referencias: verdulería en la entrada, cuatro pasillos con ofertas, refrigerados al fondo y a la derecha, carnicería y panadería, y tres cajas junto a la salida. Tiene 6 empleados (tres cajeros, reponedor, carnicero y panadera). Son 177.320 triángulos frente a 132.408 antes, por las estanterías existentes; medir con el Profiler en Play. Capturas en `Art/Previews~/local_supermercado_*.png`. Pendientes: aprobación, reconstrucción y Play. Faltan minimarket, comida y ropa.

## Minimarket, comida y ropa rediseñados con personal B1 — revisión 27 (pendiente de aprobación visual y prueba)

Alain aprobó el supermercado. Los tres locales restantes siguen sus referencias:

- **Minimarket:** caja en la entrada, café, bebidas frías y comida caliente.
- **Comida:** mostrador con cocina abierta, retiro, bebidas y reservados, mesa comunitaria y mesas de dos.
- **Ropa:** vidrieras, mesa de entrada, caja a la izquierda, pared derecha de prendas, percheros y probadores.

Los seis tipos tienen personal: 22 cajeros y 76 empleados más en la ciudad. Pendientes: aprobación visual, reconstrucción, Play y Profiler. Guía: `Assets/Party/docs/Guarida-B1-Correccion.md`.

**2026-11-05:** Alain aprobó visualmente los seis locales (revisiones 24 a 27). Pendiente: reconstrucción y Play en Unity de las revisiones 23 a 27, y Profiler. Sin commit hasta su confirmación.


## Venta realista, personal trabajando y clientes que deciden B1 — revisión 28 (pendiente de prueba)

Guion del mostrador compartido por cliente y cajero: producto del estante al mostrador, escaneo, billetes de mano en mano y vuelto. El banco usa número y efectivo por la bandeja. El personal trabaja entre clientes según su rol. Los clientes miran puestos ajenos y el 75 % compra. Hasta 5 clientes por local (sin superar sus puestos), cada 2–5 s. Constructor `ciudad25-28`. 61 pruebas y compilación contra Unity; Play pendiente de Alain. Guía: `Assets/Party/docs/Guarida-B1-Correccion.md`.

## Puertas, locales en marcha y bolsa B1 — revisión 29 (pendiente de prueba)

Alain reportó que las puertas no abrían, que los clientes esperaban afuera, que al llegar con M no había gente comprando y que la bolsa salía en la espalda. Ahora las personas ya no bloquean el giro de la hoja, las alfombras no tienen collider y el revestimiento se separa de la bisagra (seis locales regenerados con planos idénticos). Al llegar, los locales cercanos ya tienen clientes dentro, uno en la puerta y otro en camino. La bolsa queda fija en la mano. Constructor `ciudad25-29`, 63 pruebas y compilación; Play pendiente.

## Accesos comerciales B1 — revisión 30 (pendiente de prueba)

Alain volvió a observar la puerta cerrada y clientes detenidos afuera. La revisión 30 ajusta el marco móvil para liberar el dintel, abre las puertas comerciales por proximidad y libera la reserva cuando un cliente debe volver a la acera. Prueba en Play pendiente.

## Guardado de la escena B1 — revisión 31 (pendiente de prueba)

El aviso de recarga aparecía al importar la escena abierta durante la publicación. La revisión 31 importa una copia antes de abrirla y comprueba su cámara. Se archivó fuera de Assets una revisión generada con 710 archivos y cero referencias desde el contenido conservado. Pendiente la prueba del menú en Unity.

## Animación de apertura comercial B1 — revisión 32 (pendiente de prueba)

Alain pidió el gesto de empujar en todos los negocios. La revisión 32 coordina el paso de llegada, el contacto de la mano, el giro, el cruce y el cierre. Pendiente la comprobación visual en Play.

## Traspasos y marcos comerciales B1 — revisión 33 (pendiente de prueba)

Alain reportó saltos de objetos en caja y hojas que sobresalían. La revisión 33 interpola los traspasos, sincroniza el recorrido de la mano por el lector y ajusta el marco de los seis tipos de local en Blender. Pendiente la comprobación visual en Play.

## Marco de la guarida B1 — revisión de arte 34 (pendiente de prueba)

Modelo y fuente Blender del escondite actualizados para reducir los huecos de la puerta con jambas profundas y dintel. Reimportación y 342 posiciones de giro comprobadas en Blender. La prueba de apertura y cierre en Unity corresponde a Alain. Guía y archivos en `Assets/Party/docs/Guarida-Marco34.md`. B1 permanece abierta.

## Acceso autónomo NPC B1 — 2026-11-05 (pendiente de prueba)

Corregida la búsqueda que detenía al cliente cuando la puerta cerrada desconectaba el interior. Se acerca para activar su gesto de empuje, conservando colisiones y reservas. Regresión reproducida y corregida; prueba visual de entrada y salida pendiente. Archivos y pasos en `Assets/Party/docs/NPC-Acceso-Autonomo-B1.md`.

## Task 06, entrega 1: inventario local — 2026-11-05 (confirmada por Alain el 2026-11-06)

- Corrección posterior de brazos/manos solicitada por Alain: conservar el giro importado del FBX, resolver la muñeca sin desplazar el agarre, calibrar la palma con los nudillos y flexionar dedos. Equipar/guardar y cambio de rol ajustados. 14 pruebas matemáticas y compilación de cinco asambleas superadas; ocho poses de pistola revisadas en Blender. Pasos y lista de archivos en `Assets/Party/docs/Task06-Agarre-Corregido.md`. Sigue pendiente Play y aprobación; no cerrar esta tarea.

- Pedido de Alain: inventario con 5 espacios abajo del personaje, elegidos con 1 a 5, con todas las armas y herramientas para robar los locales. Se divide en: entrega 1 (inventario, barra, mochila y objeto en la mano) y entrega 2 (usar cada herramienta en los locales: caja registradora, vitrinas, caja fuerte, bóveda, cámaras, bridas). La sincronización en red llega con Task 02.
- `Scripts/Player/Items` (Alarma.Player): `ItemDefinition` (ScriptableObject por objeto: tipo, nivel del GDD, pila, ícono, modelo y ajuste en la mano), `InventoryRules` (barra del GDD 8.2: arma, herramienta, herramienta, consumible, libre; mochila de 20), `StartingLoadout`, `Inventory` (modelo sin escena con eventos), `PlayerInventory`, `HeldItemView` (objeto en la palma, punto `Grip_R` de las armas) e `IHandAnchor`.
- `Scripts/UI/Hud` (Alarma.UI): `HotbarView` (barra abajo al centro con tecla, ícono, cantidad y nombre al cambiar), `InventoryScreen` (Tab: mochila 5 × 4, barra y ficha; clic para equipar o devolver, respeta los tipos) e `ItemSlotWidget`.
- Prueba: `ReviewInput` lee 1–5, rueda y Tab; `ReviewInventoryControls`; `ReviewCharacterView` es la mano; `ReviewInterface` coordina Tab con el mapa y la pausa; el aviso de puertas sube sobre la barra.
- Datos: `Scripts/Player/Editor/ItemAssets.cs` crea una sola vez `Party/Data/Items` (15 objetos del GDD sin la porra de los guardias, reglas y equipo inicial con todo en la mochila y la barra pistola, palanca, ganzúa, bridas, taladro). Íconos de `Art/BlenderScripts/build_item_icons.py` → `Art/UI/Items`.
- Pruebas automáticas: `Tests/EditMode/Player/InventoryTests.cs` (tipos por espacio, intercambio, pilas, devolver, rueda).
- Corrección pedida por Alain (captura: pistola enorme flotando al costado, sin pose ni animación): las armas y herramientas se rehicieron a escala real en `Art/BlenderScripts/build_weapons.py` (pistola 19 cm, escopeta 1,05 m, rifle 0,95 m, granadas 12 cm), con más detalle y puntos `Grip_R`/`Grip_L`/`MuzzlePoint` en el lado correcto. `HeldItemView` ya no pega el objeto a la mano: lo ubica frente al pecho según su forma de sostener (`HoldStyle` en cada objeto y `HoldPoseLibrary` en `Data/Items/HoldPoses.asset`, ajustable en el Inspector) y lleva las manos con IK de dos huesos (`TwoBoneIk`), con los dedos rodeando la empuñadura. Pistola y taladro en guardia baja con dos manos, escopeta y rifle con el guardamanos, tablet y termita con dos manos, el resto en una mano. Se balancea al caminar, baja el arma al correr y la saca desde la cadera al cambiar. `ReviewCharacterView` da los huesos (`ICharacterRig`) y crea la palma izquierda; `RigBones` suma pecho y brazo izquierdo. Revisión en Blender con el elenco real: `preview_hold_poses.py` → `Previews~/sostener_*.png` (todas las manos llegan a su agarre).
- Corrección (captura de Alain: nada en la mano): la escena abierta era de una preparación anterior al cambio de código, y sus componentes no tenían los campos nuevos. Ahora «Crear y probar juego» vuelve a preparar la escena cuando cambia el código del jugador, del inventario o de la interfaz (`City25Builder.Stamp` suma esos scripts), y `HeldItemView` avisa en Console si le falta configuración.

## Task 06, entrega 2: guardar, apuntar, disparar y usar herramientas — 2026-11-05 (confirmada por Alain el 2026-11-06; la sincronización en red de Task 06 sigue pendiente de Task 02)

- Pedido de Alain: la misma tecla guarda el arma; clic derecho apunta; disparo con animación; cada herramienta con su función y su animación.
- Guardar: `Inventory.Select` sobre el espacio ya elegido alterna guardado/sacado (`Holstered`, `ActiveStack`); la rueda saca el objeto; `ConsumeActive` gasta granadas, bridas y termita. La barra muestra el espacio guardado apagado y «(guardada)».
- Acciones (patrón Strategy con ScriptableObjects, `Scripts/Player/Items/Actions`): `ItemAction` (duración, momento del efecto, repetir al mantener, curvas de animación, vibración y pieza que gira), `FirearmAction` (dispersión menor al apuntar, fogonazo, trazador, impacto, daño por `IDamageable`, perdigones y corredera de la escopeta, dardo del táser), `ThrowAction` (humo, aturdidora, EMP), `PlaceChargeAction` (termita con mecha y chispas) y `ToolAction` (palanca, ganzúa, taladro con broca que gira, cortavidrios, tablet, bridas, gancho con cuerda). `ItemEffects` dibuja los efectos. Nuevo contrato `Core/Contracts/IItemTarget` para lo que responde a cada objeto (cajas, vitrinas, cámaras, cerraduras, personas).
- `ItemUser`: clic derecho apunta (sube el arma a los ojos e inclina con la cámara; apuntarle a alguien inicia `IIntimidatable`), clic izquierdo dispara o usa y reproduce la acción sobre la pose de `HeldItemView`. Pose de apuntar en `HoldPoseLibrary` (el asset existente se completa sin tocar lo ajustado).
- Prueba: `ReviewInput` da los clics (`IItemControls`); `ReviewCamera` pasa sobre el hombro y cierra el campo de visión al apuntar; `ReviewPlayerMotor` mira hacia la mira y camina más despacio; `CrosshairView` con la mira; los avisos salen sobre la barra.
- Datos: `Player/Editor/ItemActionAssets.cs` crea una vez `Party/Data/Items/Actions/Action_<objeto>.asset` y los asigna a cada objeto. Pruebas nuevas: guardar/sacar y gastar.
- Pendiente para robar de verdad: que las cajas registradoras, vitrinas, cajas fuertes, bóveda, cámaras, cerraduras y empleados implementen `IItemTarget` (siguiente entrega). Munición, recarga y sonidos todavía no.
- Corrección (captura de Alain: mira visible sin apuntar): `CrosshairView` solo aparece mientras se mantiene clic derecho con un arma.
- Corrección (captura de Alain: marcas de bala flotando en el aire, y animaciones pobres de los demás objetos):
  - Impactos: la marca queda pegada a la superficie que recibió el tiro (si es una puerta o un auto, se mueve con ella). Sobre personas no queda marca: solo el polvo, que se desvanece enseguida (`FirearmAction`, `ItemEffects.Impact`).
  - Cuerpo en las acciones: `HeldItemView` inclina y gira el torso desde el abdomen (`ICharacterRig.Spine`) y lleva la mano izquierda a `Grip_L` cuando la acción lo pide (`ActionPose.Lean` y `LeftHand`; curvas `leanForward`, `leanTwist`, `leanSide` y `leftHand`).
  - Animaciones nuevas en un solo archivo de datos, `Data/Items/item_actions.json`, generado por `Art/BlenderScripts/make_item_actions.py`. `ItemActionAssets` crea o pone al día los `Action_<objeto>.asset` cuando sube la versión (ahora 2), sin pisar ajustes hechos a mano mientras no cambie. Palanca: la clava al frente con las dos manos y hace palanca dos veces girando el cuerpo. Ganzúa: inclinado, la izquierda sostiene la llave de tensión y la derecha tantea hasta girar. Taladro: se apoya y empuja con las dos manos. Cortavidrios: inclinado sobre la vitrina, la izquierda en la ventosa y la derecha traza el círculo. Tablet: la acerca, teclea y el código de la pantalla parpadea (`blinkPart`). Bridas: se inclina, pasa el lazo con las dos manos y tira. Gancho: la izquierda lleva la cuerda, lo hace girar y lo lanza. Granadas: la izquierda saca la anilla, el brazo va atrás con el torso girado y la lanza. Termita: se inclina y la aprieta contra la puerta. Las armas suman un leve retroceso del torso.
  - Modelos: `build_weapons.py` agrega `Grip_L` a palanca, ganzúa (con llave de tensión doblada), cortavidrios (con lengüeta en la ventosa), bridas, gancho y granadas.
  - Revisión cuadro a cuadro en Blender con el elenco real y los mismos datos del juego: `preview_item_actions.py` → `Art/Previews~/acciones/<objeto>.png` (tres cuartos y costado) e `informe.json` (las manos quedan a 7 cm o menos de su agarre en todos los cuadros).
  - «Crear y probar juego» vuelve a preparar la escena también cuando cambia `item_actions.json`.
- Cambio pedido por Alain («plan mixto»: animaciones hechas con Blender u otras fuentes, no solo curvas por código):
  - Revisión: las curvas solo pesaban 17 KB, pero movían brazos, torso y muñeca, sin piernas ni cabeza. Además el código movía los huesos sin pasar por el Animator, y CLAUDE.md pide Animator con capas, un componente dedicado y NetworkAnimator. El pack CC0 del elenco (Quaternius Ultimate Modular) trae 24 clips, pero ninguno sirve para lanzar, agacharse o forzar cerraduras.
  - Clips propios con bpy (`Art/BlenderScripts/build_action_clips.py`) sobre el mismo esqueleto del pack (Men y Women). Reimportar el FBX del elenco cambiaba la orientación de casi todos los huesos, así que no sirve de base. Cada cuadro usa los datos del juego y suma lo que antes faltaba: cadera que baja con rodillas dobladas y pies fijos (IK), cabeza que mira el trabajo y brazo izquierdo libre en las granadas (apunta y equilibra). Hay 11 clips: palanca, ganzúa (agachado), taladro, cortavidrios, tablet, bridas, gancho, tres granadas y termita (agachado frente a la puerta). Salida: `Art/Characters/Animations/Alarma_ItemActions_Men.fbx` (3,5 MB), `_Women.fbx` (4,2 MB) e `item_action_clips.json` (qué esqueleto usa cada personaje). Las armas de fuego siguen con su retroceso por código.
  - Datos (`make_item_actions.py`, versión 3): `clip`, `fullBody` y `animationId` por acción, más las curvas que solo usa el clip (`crouch`, `headPitch`, `headTurn` y la mano izquierda libre).
  - Unity: `ItemActionAnimatorAssets` (editor) copia cada clip con la ruta de huesos de cada rol (`<id>_Rig`), solo con giros y la altura del cuerpo, y agrega al Animator los parámetros `Usando`/`Accion` y dos capas: «Acciones torso» (máscara desde el abdomen, se puede caminar: tablet y granadas) y «Acciones cuerpo» (el resto, el jugador se queda quieto mientras dura). `Alarma.Animation.ItemActionAnimator` es el único componente que cambia esos parámetros y los pesos de capa, a partir del evento `ItemUser.ActionChanged`. Así NetworkAnimator podrá sincronizarlos en Task 02.
  - Con clip, `HeldItemView` ya no inclina la columna por código (lo hace el clip). El objeto sigue el mismo recorrido y las manos lo toman con IK. `ICharacterAnimator` da el Animator del cuerpo; `ReviewPlayerMotor.HoldStill` frena al jugador en las acciones de cuerpo completo.
  - Revisión en Blender del archivo exportado (lo mismo que recibe Unity), sobre el personaje real: `preview_item_actions.py` → `Art/Previews~/acciones/`. El clip «Reposo» coincide exactamente con el reposo del elenco (diferencia 0,0), y las manos quedan a 7 cm o menos de su agarre.
  - «Crear y probar juego» vuelve a preparar la escena cuando cambian los clips o su lista.
- Corrección (captura de Alain: pose de bridas rígida, «animaciones más realistas»): los clips ahora tienen mecánica de cuerpo, no solo pose.
  - La inclinación se reparte entre cadera, abdomen, torso y pecho (antes se doblaba en un solo punto). La cadera va atrás para equilibrar el peso y los hombros acompañan al brazo. Hay respiración y un leve vaivén de peso en los clips que no se repiten.
  - Pies: en este esqueleto cuelgan de `Root`, así que se mueven solos y las piernas llegan a ellos con IK, con las rodillas hacia la punta del pie. Curvas nuevas: `kneel` (rodilla derecha al piso: ganzúa y termita) y `step` (pie izquierdo adelante: palanca, taladro, cortavidrios, bridas y gancho). Las bridas se doblan desde la cadera. Datos versión 4.
  - Unity copia también la posición de los pies (`ItemActionAnimatorAssets.Moved`: Body, Foot.L y Foot.R).
- Corrección (Alain: «la animación para amarrar no tiene sentido»): las bridas ahora son un amarre por detrás.
  - El ladrón apoya la rodilla derecha detrás de una persona arrodillada con las manos en la espalda. La izquierda le junta las muñecas, la derecha pasa el lazo alrededor, tira fuerte para cerrarlo (momento del efecto, 1,6 s de 2,2) y se levanta. Medido en Blender con un rehén de prueba: las manos quedan a unos 5 cm de sus muñecas.
  - Solo empieza si hay alguien que acepte las bridas al frente (`ToolAction.requireTarget` y `ItemAction.CanBegin`); si no, avisa y no se mueve. Mientras no existan rehenes (Task 13), en el juego solo aparece el aviso.
  - Para Task 13: el rehén amarrable queda arrodillado con las dos rodillas, las manos en la espalda sobre la cintura, y el jugador se coloca 0,62 m detrás, mirando hacia el mismo lado (como en `preview_item_actions.py`, `PARTNER_DISTANCE`).
  - Curvas: el suavizado de Unity (`SmoothTangents`) se pasaba de largo en los tramos quietos; la cadera de la ganzúa, que debía bajar 40 cm, llegaba a 62. Ahora `ItemActionAssets` y la revisión de Blender usan la misma tangente que no se pasa (plana en picos y tramos quietos). Afecta y mejora todas las acciones. Datos versión 5.

## Task 13, entrega 1: miedo, rendición, bridas y caída — 2026-11-06 (confirmada por Alain el 2026-11-09)

- Pedido de Alain: que los civiles reaccionen a los disparos y a que les apunten, que se pueda amarrar con bridas a quien se rinde y que al recibir un disparo caiga aturdido de forma realista y luego se levante y se vaya. Las entregas 2 (celulares, botón de pánico, cámaras y alarma) y 3 (guardias con porra, vida del jugador, policía y arresto) siguen después; la cárcel (Task 20) espera al online.
- Ruido: canal `Core/Events/NoiseChannel` (Data/Events/Ruido.asset). Las armas avisan su disparo después de los impactos (pistola 35 m, escopeta 45, rifle 40, táser 4) y la aturdidora su estallido (30 m), según `make_item_actions.py` (datos versión 6).
- Civiles (`Scripts/AI/Reactions`, sin tocar el código de la población):
  - `NpcReactionTrigger` va en cada prefab de civil; los peatones son variantes de esos prefabs y lo heredan. Al primer motivo (disparo cerca, mira, bala, táser), reemplaza al civil en el mismo lugar y con la misma pose por su doble de reacción.
  - `NpcReactions` es el cerebro, con una máquina de estados y la valentía en `NpcBravery`:
    - Un disparo cercano baja la valentía: con poca, se agacha suplicando; si no, huye corriendo.
    - Si le apuntan de frente, se arrodilla con las manos en la nuca mirando a quien apunta; si está de espaldas, huye. Cuando dejan de apuntarle recupera valentía y al rato puede huir.
    - Rendido o agachado acepta las bridas: lleva las manos a la espalda y el jugador se coloca solo 0,62 m detrás (`IUseAnchor`, `ReviewPlayerMotor.AlignTo`). La animación de amarre ya hecha lo deja amarrado.
    - Un disparo o el táser lo tumban con física (`NpcRagdoll`: 15 partes con articulaciones, empujado desde el tirador). Pasado el aturdimiento (6–9 s, táser 4–6 s), se acomoda boca arriba o boca abajo, mezcla a un clip de levantarse y se va caminando. Si estaba amarrado, vuelve a quedar amarrado.
  - Movimiento sin NavMesh: `NpcFleeMotor` esquiva con rayos y se pega al suelo. `NpcReactionAnimator` es el único que cambia el Animator del doble (parámetro `Reaccion`).
  - Ajustes en `Data/NPC/ReaccionesCiviles.asset`: valentía, miedo, tiempos, velocidades e impulso.
- Clips propios con bpy (`build_npc_reaction_clips.py`, mismo esqueleto del pack que el elenco): suplicar, rendirse (manos a la nuca y de rodillas), amarrado (manos a la espalda) y levantarse desde sentado (tras caer boca arriba) y desde cuatro patas (tras caer boca abajo). Revisión con el civil NPC01 desde el FBX exportado: `Art/Previews~/acciones/npc_*.png`.
- Editor: `NpcReactionAssets` (`Alarma.AI.Editor`) arma `Prefabs/Reaccion_<id>` con su Animator, su cuerpo con física sobre la pose de reposo y su cerebro, y pone el disparador en los prefabs de civiles. `City25Builder` lo llama después de preparar los personajes. `Core.Editor` reúne la copia de clips por personaje (`ClipRemapper`) y los canales de eventos (`EventAssets`), que usan jugador y NPC.
- Disparos: las balas ya alcanzan la capa de NPC (29); solo excluyen al jugador (30) y la interfaz (31).
- Corrección 2026-11-09 (Alain, tras tres pruebas): apuntado de frente, el civil se arrodilla con las manos atrás y la cabeza gacha (clip `Rendido` rehecho; antes llevaba las manos a la nuca). `Amarrado` parte de esa misma postura y solo junta las muñecas. Se probaron y descartaron dos variantes: desplomarse con física (postura doblada) y tenderse boca abajo con un clip (pies sueltos y cuerpo hundido en Unity); su código y sus clips se retiraron. Capturas: `docs/Capturas/npc_Rendido.png` y `npc_Amarrado.png`. Hay que regenerar los dobles con «Crear y probar juego». Pendiente de prueba en Unity. Cuarta prueba (Alain: al guardar el arma o alejarse seguía arrodillado): el civil original no avisaba a su doble que dejaron de apuntarle (`NpcReactionTrigger.EndIntimidation` estaba vacío); ahora se lo reenvía. Además el rendido ya no depende de la valentía para irse: escapa a los `SurrenderSeconds` (10 s) de que dejan de apuntarle, o a los `SurrenderSecondsUnarmed` (6 s) si quien le apuntaba guardó el arma (contrato nuevo `IArmed`, que implementa `ItemUser`).

## Task 13, entrega 2a: testigos que graban y llaman — 2026-11-09 (pendiente de prueba)

- Pedido de Alain (jugabilidad): los civiles huyen al ver el arma y los de afuera pueden grabar el atraco y llamar a la policía. Esta parte cubre los celulares; botón de pánico, cámaras y alarma (entrega 2b) dependen del arte de los locales (Tasks 15 y 16).
- Grito: cuando a un civil le apuntan, avisa por el canal de ruido (`NoiseKind.Scream`, radio `AimAlarmRadius` = 14 m). Los civiles cercanos reaccionan igual que a un disparo, con menos miedo. Atraviesa paredes: la línea de visión real llega con las cámaras y la policía.
- Testigo: un civil que no se acobarda, está a `WitnessMinDistance` (10 m) o más y saca el azar `WitnessChance` (40 %) pasa al estado `Recording`: mira a la amenaza, levanta el celular (clip propio `Grabar`) y llena la barra de la llamada en `CallSeconds` (8 s). Al completarla avisa por `Core/Events/CrimeReportChannel` (`Data/Events/Denuncias.asset`) y huye. La llamada se corta si le apuntan (se rinde o huye), si la amenaza se acerca a menos de 5 m o si lo aturden.
- `WitnessPhone` muestra el celular y la barra; los arma `NpcReactionAssets.MakePhone` en cada doble (materiales `Data/NPC/Testigo_*.mat`).
- `UI/Hud/CrimeAlertView` muestra «¡Un testigo llamó a la policía!»; lo agrega `ReviewPlayerRig`. La policía y el nivel de búsqueda escucharán el mismo canal (Tasks 19, 22 y 27).
- Captura del clip: `docs/Capturas/npc_Grabar.png`. Hay que ejecutar «Crear y probar juego».
- Corrección 2026-11-10 (prueba de Alain: al apuntarle a uno, otros se agachaban suplicando o seguían caminando): con el grito nadie se agacha, todos corren o graban de lejos; agacharse suplicando queda solo para disparos. `AimAlarmRadius` sube de 14 a 22 m. Pendiente de prueba.
- Corrección 2026-11-10 (segunda prueba: apuntar afuera alarmaba a los de adentro del local, y algunos civiles terminaban parados sobre los estantes): `NoiseReach` mide el alcance con una línea hasta el origen; con una pared o vitrina en medio el grito no llega y un disparo llega al 40 %. `NpcFleeMotor` ya no se sube a nada más alto que 0,35 m y tantea también a la altura de la canilla para esquivar muebles bajos. Pendiente de prueba.
- Corrección 2026-11-10 (tercera prueba: dentro del local corrían pero se amontonaban en un rincón): `ShopEscape` detecta el local por el suelo o el techo y entrega su ruta de salida (`ShopActivity.ExitRoute`) y su puerta; `NpcFleeMotor.MoveThrough` la recorre y después sigue alejándose; el civil empuja la puerta al llegar. Si la amenaza está a menos de 3,5 m de la salida, huye por dentro. Sin NavMesh: va derecho a la puerta esquivando con rayos, así que en locales con muchas góndolas puede trabarse. Pendiente de prueba.
- Corrección 2026-11-10 (cuarta prueba: se estancaban contra góndolas y mesas): `ShopEscape` ahora calcula un camino por la red de pasillos del local (`TrafficGraph`, búsqueda en anchura) desde la casilla más cercana hasta la acera, sin pisar casillas a menos de 3 m de la amenaza; si no hay camino, huye por dentro. En ruta, `NpcFleeMotor` va derecho de punto en punto sin tantear. Pendiente de prueba.
- Corrección 2026-11-10 (quinta prueba: con el jugador en la puerta no encontraban camino, huían por dentro y se trababan): ahora salen siempre. `ShopEscape` prefiere un camino que rodee a la amenaza y, si no existe, usa el más corto aunque pase junto a ella; la casilla de pasillo más cercana se busca hasta 4 m. Pendiente de prueba.

## Animaciones de Quaternius UAL para el elenco — 2026-11-09 (capturas aprobadas por Alain; pendiente de prueba en Unity)

- Pedido de Alain: mejorar las animaciones, que se ven básicas. Se eligió la Universal Animation Library de Quaternius (CC0), versión gratuita: 43 clips. No trae rendirse, suplicar ni celular; esos siguen con clips propios hasta conseguirlos (Mixamo).
- `Art/BlenderScripts/retarget_ual_clips.py` pasa 12 clips al esqueleto del elenco (cada hueso copia el giro de su equivalente respecto del reposo en T; la cadera se escala al largo de pierna del pack; los pies van pegados al final de la pierna). Salida: `Alarma_Locomotion_Men.fbx`, `_Women.fbx` y `locomotion_clips.json`.
- Capturas: `docs/Capturas/UAL/ual_*.png`, aprobadas por Alain el 2026-11-09.
- Unity: `Core/Editor/LocomotionClips` entrega a cada personaje los clips adaptados a su esqueleto y con los pies pegados al final de sus piernas. `CityLifeAnimatorFactory.Create` los recibe como opción y los usa en el Blend Tree de locomoción (reposo, caminar a 1,6 m/s y trotar a 3,6 m/s, a velocidad natural); lo usan peatones, clientes, jugador (`PedestrianPrefabFactory`) y guardias de puesto (`City25Characters`). Los dobles de reacción (`NpcReactionAssets`) usan reposo, caminar y correr (sprint) para huir. Si falta `locomotion_clips.json`, todo sigue con los clips del modelo. Comprar, pagar y caminar con bolsa siguen con sus clips anteriores. Agacharse y sentarse están generados pero aún no los usa ningún sistema. Hay que ejecutar «Crear y probar juego».

## Banco, contacto y marcos de todas las puertas B1 — revisión 36 (pendiente)

Alain reportó bloqueo al abrir/salir del banco y huecos laterales persistentes. Ajustados el hombro real, la palma anatómica, la orientación de muñeca y el acercamiento reservado del NPC. Instalados siete FBX con perfiles completos de pivote y fuente `Alarma_Puertas36.blend`; se conservan los GUID. Constructor `ciudad25-36`. Superadas 145 comprobaciones de código, 180 poses de alcance en los diez civiles y 2.394 muestras geométricas de giro; 1.969 mallas ajenas a las puertas conservadas. Compilación aislada de CityLife y Playtest; Unity/Play y aprobación de Alain pendientes. Archivos, capturas y pruebas: `Assets/Party/docs/Puertas-NPC-B1-R36.md`. No cerrar B1 ni hacer commit de cierre todavía.

## Guarida: salida con E B1 — revisión 37 (pendiente)

Alain reportó que E deja al jugador frente a la puerta sin abrir. El acercamiento se detenía pronto y consultaba el marcador de objetos en vez de la muñeca orientada para empujar. Ajustados alineación del hombro, acercamiento con colisiones, consulta de alcance de superficie, tiempos por fase y cancelación al retroceder. Advertencia única con fase, distancia y obstáculo si falla. Superadas 169 comprobaciones de código y compilación aislada de CityLife/Playtest; la prueba detecta de nuevo el fallo al reponer la consulta antigua. Medidas geométricas en 180 poses de los cuatro roles; Play/PhysX y aprobación siguen pendientes. Sin cambios de modelos o escenas en esta corrección. Archivos y prueba manual: `Assets/Party/docs/Guarida-Salida-E-R37.md`. No cerrar B1 ni hacer commit todavía.

## Corrección: clientes que no salían del local — 2026-11-06 (pendiente de prueba)

- Captura de Alain: los clientes entran, compran y quedan parados junto a la puerta de vidrio sin salir.
- Causa (`AI/CityLifeR5/PedestrianActor.WaitAtDoor`): al cruzar, el cliente solo abría la puerta si su mano tocaba la placa de empuje. Si llegaba en ángulo o por el costado, no encontraba el punto de contacto o el brazo no llegaba, y la puerta nunca se abría.
- Arreglo: sin punto de contacto, empuja la puerta igual y espera a que abra. Si la mano no alcanza la placa en 1,5 s, también empuja. La animación de empujar con la mano se mantiene cuando sí la alcanza.
- Segunda prueba de Alain: siguen atrapados. Otra causa probable: si la puerta se cierra a mitad del paso del cliente, solo volvía a empujar al terminar el paso, y no podía terminarlo con la puerta cerrada. Respaldo `KeepDoorOpen`: quieto en la puerta cruzándola con la puerta cerrada, la empuja a los 1,5 s. Si a los 6 s sigue sin pasar, deja un aviso «Cliente atascado en la puerta…» en Console con su estado, si la puerta está abierta, qué bloquea la hoja, si está al final del paso y si tiene la mano en la placa.
- Tercera prueba de Alain: la puerta se abría sola (sin la mano), los clientes quedaban trancados afuera después de salir y casi nadie entraba.
  - Se quitaron los empujes sin mano. Si la puerta se cerró a mitad de su paso, el cliente vuelve a hacer el empuje con la mano, igual que al entrar (`retryPush`).
  - De vuelta a la acera (`AI/Street/SidewalkWalker`), si el paso recto está ocupado (otra persona de frente, un árbol), esquiva hacia los costados. Si sigue bloqueado 2 s, retoma su camino normal por la vereda.
  - Pocos clientes: quien salía seguía ocupando su lugar en la tienda hasta llegar a la acera; si se trancaba afuera, la tienda parecía llena para siempre. Ahora libera el lugar apenas sale, y el siguiente puede entrar a los 1,5 s.
- Cuarta prueba: el aviso de Console mostró la causa exacta («estado Leaving, puerta abierta False, obstáculo ninguno, al final del paso True, mano en la placa False»). Al salir, el cliente quedaba a más de 0,74 m de la puerta; el código esperaba que terminara de acercarse antes de poner la mano, y la puerta cerrada no lo dejaba acercarse. Ahora, tras 1,5 s parado, se acerca a la placa con `ApproachDoor` (hasta 0,48 m) y empuja con la mano como al entrar.
- Quinta prueba: mismo aviso. Causa real, en los datos de los locales: la entrada cruza por el centro de la puerta doble de 2,2 m (x = 0), pero la salida cruzaba a 1,0 m del centro, casi en el marco. El cliente quedaba a más de 0,95 m del centro, la distancia máxima para poner la mano, y nunca empujaba. Ahora la salida cruza a 0,45 m del centro, frente a su hoja y separada una celda del carril de entrada (`build_shops.py` y `shop_layouts.json`). El aviso de Console agrega la distancia al centro de la puerta.
- Sexta prueba: el aviso mostró «mano en la placa True» a 0,41 m del centro, con la puerta igual cerrada (también al entrar). Causa: un cambio sin commit de la otra herramienta en `PedestrianReach.HasContact` subió la precisión exigida a la palma sobre una superficie de 3,5 cm a 8 mm, y el empuje casi nunca se disparaba. Sin tocar ese archivo, `PedestrianActor` empuja cuando la palma está a menos de 3 cm de la placa (`Touching`). El aviso agrega a cuántos centímetros quedó la palma.
- Rediseño del cruce de puertas (Alain pidió dejar el ensayo y error): la lógica anterior encadenaba cinco condiciones de precisión sin tiempo límite (0,95 m, giro, paso terminado, palma a milímetros, un solo empuje), y cualquier falla dejaba al cliente esperando para siempre. Ahora la decide `Domain/DoorCrossing` (patrón State, sin Unity): girar (máx. 0,6 s), acercarse a la placa (0,7 s), extender la mano y empujar (0,5 s, o antes si toca), esperar que abra (1,4 s) y repetir si no abrió o se cerró antes de pasar. El empuje siempre lleva la mano y lo dispara el tiempo, como un evento de animación. Solo empuja el primero de la fila. `PedestrianActor.WaitAtDoor` solo ejecuta lo que pide la máquina; se quitaron los parches anteriores. Si la puerta no abre tras 3 empujes, avisa qué bloquea la hoja.
- Pruebas `Tests/EditMode/CityLife/DoorCrossingTests` (6), corridas fuera de Unity contra la clase real: 6 de 6 correctas.
- Prueba de Alain: ya abren al salir, pero dan vueltas sin salir. Verificado con un cálculo geométrico: la hoja abierta (1,1 m a 85°, hacia la vereda) quedaba sobre el último tramo de la salida, que iba en diagonal al costado (x = −1,5), con separación 0,00 m. Ahora la salida sigue recta 1,6 m hacia afuera (x = −0,5) y recién ahí gira hacia la vereda: separación 0,43–0,50 m con la hoja, hacia cualquiera de los dos lados de la vereda (`build_shops.py`, `shop_layouts.json`).
- Prueba de Alain: casi todos salen bien, pero algunos empujan, dan una vuelta y vuelven a empujar. Causa calculada: la puerta cuenta como abierta desde 70°, y hasta 70,4° la hoja todavía roza el camino (0,22 m contra 0,23 m de radio de una persona). Si el paso se planeaba en ese instante, el camino recto salía tapado y el cliente rodeaba. Ahora espera con la mano en la puerta a que la hoja abra del todo (`ShopDoor.FullyOpen`, 83°). Si algo la frena a medio abrir, tras dos empujes pasa igual. Pruebas: 7 de 7 correctas.
- Prueba de Alain: todavía abren dos veces o dan la vuelta, también al entrar. Causa exacta, en el planificador de la grilla (`CityTrafficController`/`PedestrianTraffic`): para empujar, el cliente se adelanta hasta 0,48 m fuera del centro de su celda. Ese cuerpo adelantado bloquea los pasos a menos de 0,49 m para que nadie pase por encima, con la única excepción del paso que sale de su propia celda. Al abrirse la puerta, el camino recto pasaba cerca de su propio cuerpo, así que el planificador elegía un rodeo, la puerta se cerraba y volvía a empujar. Ahora el planificador sabe quién planifica (`StepAvoidingOthers`), y su propio cuerpo no le tapa el camino; a los demás sí.
- Prueba `PedestrianTrafficDoorTests` (3). Con la regla anterior, el primer paso iba al costado (celda 0); con la corrección va derecho (celda 4). Pruebas de CityLife: 10 de 10 correctas.

## Corrección: varias cajas por local y cajeros sin animación automática — 2026-11-06 (pendiente de prueba)

- Pedido de Alain: el supermercado tiene 3 cajeros pero solo atendía uno, y los cajeros se movían solos (bug alto).
- Causas: la lógica de compra existía para una sola caja (una fila, un mostrador, un cajero). Los cajeros 2 y 3 eran empleados decorativos con `StaffWork`, que cada 0,5–2,5 s estira la mano hacia la caja como si escaneara, con o sin cliente. El cajero principal hacía lo mismo entre clientes.
- Varias cajas (`Domain/CheckoutLanes`): cada caja tiene su fila; el cliente se pone en la que tiene menos gente y cada caja atiende al primero de su fila. `ShopService` y `PedestrianRoutine` usan las cajas; un local con una caja funciona igual que antes. `ShopActivity` suma `CheckoutStation` por caja extra (fila, mostrador, escáner, boleta, caja registradora y mano del cajero), con un `CounterExchange` y un `CashierPresentation` por caja.
- Constructor (`City25Shops`): crea una caja extra por cada puesto «cajero» de los datos, trasladando la caja principal. Entre las cajas de cobro del supermercado hay pasillos de 0,9 m que la grilla cada 0,5 m no alcanzaba; ahora se abren sus casilleros si quedan a 0,23 m o más de los muebles. Verificado con los datos: el supermercado queda con sus 3 cajas conectadas a la entrada. En el banco, la ventanilla 2 sí entra, pero las 3 y 4 chocan con muebles: quedan con el cajero quieto y un aviso.
- Cajeros: sin rutina automática; solo se mueven mientras atienden a un cliente de su caja.
- Más clientes: el tope por local sale de sus cajas (filas × lugares + 2); el máximo general sube de 5 a 11.
- Pruebas `CheckoutLanesTests` (5): elección de caja, filas llenas, el primero de cada fila, tres clientes que se reparten en las 3 cajas y pagan, y una sola caja como antes. Pruebas de CityLife: 15 de 15 correctas. Versión de la ciudad 37 para que se vuelva a armar.
- Prueba de Alain: ya van a las 3 cajas, pero producto, billetes y boleta aparecían en la caja 1. Error propio: `ShoppingPresentation` guardaba la caja al empezar la visita, antes de que el cliente la eligiera en la fila. Ahora la sigue en cada cuadro.

## Optimización — 2026-11-06 (en curso)

- Pedido de Alain: el juego se siente lento; optimizar sin cambiar lo hecho. Como pide CLAUDE.md, primero se mide: `PlaytestR7/PerformanceProbe` (solo en editor y builds de desarrollo). Con F9 mide 15 s y guarda `Logs/Rendimiento_<fecha>.txt` con el tiempo por cuadro, el costo de cada script y del motor (física, animación, dibujo, sombras), los contadores de dibujo y memoria, y cuántos objetos y componentes activos hay. Las optimizaciones se eligen con ese informe.
- Medición (F9, editor, frente al supermercado): promedio 64–80 fps, pero 36–37 tirones de más de 33 ms cada 15 s. En los tirones, el hilo principal espera al de dibujo. Por cuadro: 9.524 llamadas de dibujo, 5,5 M de triángulos, 17.942 objetos dibujados, 5,3 ms calculando sondas de luz (`CalculateLightProbeSamplingCoordinates`). Los scripts (NPC, autos, animación) suman unos 5 ms y no son la causa. Unos 9 ms son del editor (repintar ventanas) y no existen en el juego compilado.
- Optimizaciones sin cambio visual:
  - `City25RenderBudget`: la escena no tiene sondas de luz horneadas, así que se pone `LightProbeUsage.Off` en la escena y en los prefabs generados. Unity entrega la misma luz ambiente y se ahorra el cálculo por cuadro. Si algún día se hornean sondas, el paso no hace nada.
  - URP (`PC_RPAsset`): se activa el descarte por oclusión en GPU del GPU Resident Drawer, que ya estaba activo. Deja de dibujar edificios e interiores tapados por otras paredes.
  - Versión de la ciudad 38 para que se vuelva a armar. Medido: triángulos de 5,5 M a 2,1 M.
- Segunda medición con el medidor corregido. Antes, en cada tirón anotaba solo los marcadores contenedores (`PlayerLoop`, `Idle`), así que la causa no aparecía. Ahora los excluye y separa el tiempo de cada hilo. Resultado: el hilo principal limita (12,5 ms); el de dibujo (5 ms) y la GPU (4 ms) van holgados. Las órdenes de dibujo no causan el lag.
- Causa de los tirones: `CityTrafficController.LateUpdate`, unos 29 ms por tirón en consultas de cápsula (`CheckCapsule`, `CapsuleCast`, `OverlapCapsule`). Cada local planifica su multitud cada 0,42 s (36 veces en 15 s, igual que los tirones).
  - Regresión del arreglo de puertas: la caché de pasos pasó a guardarse por persona, así que cada cliente repetía todas las consultas físicas del local.
  - Además, los 17 locales planificaban en el mismo cuadro.
- Corrección sin cambiar decisiones:
  - `PedestrianTraffic.StepAvoidingOthers(passage, plannerKey)`: quien no tiene el cuerpo adelantado en una puerta planifica con la clave común y comparte rutas y consultas. Quien empuja conserva su clave propia.
  - `CityTrafficController`: la consulta física se guarda por (desde, hacia); el cuerpo adelantado se revisa aparte, sin física. Cada local arranca con un desfase (proporción áurea del paso), así que planifican en cuadros distintos.
  - Pruebas `PedestrianTrafficSharedPlanTests`: los pasos son idénticos con y sin clave común, se consulta más de 3 veces menos, y quien empuja va derecho. 18/18 correctas.
  - Pendiente: medir de nuevo con F9.


## Animaciones de atención en todos los negocios B1 — revisión 39 (2026-11-07, pendiente)

Seis perfiles editables para minimarket, supermercado, joyería, banco, comida y ropa; asignados a todas sus cajas. Trayectorias de mano por persona, palma anatómica con flexión de dedos, conservación de orientación FBX, traspasos suaves y tiempos proporcionales por negocio. Joyería entrega anillo y gema del modelo existente. Constructor ciudad25-39. Cuatro asambleas compiladas; 36 escenarios de tres visitas completos, 8.382 comprobaciones de dominio, 16 de mano de compra y 96 de puerta. Seis vistas Blender revisadas. La auditoría detecta puntos nominales de mostrador fuera de alcance: contacto con muebles y recorrido completo pendientes de prueba en Unity; no declarar resueltos todos los contactos ni cerrar B1. Guía y lista de archivos: Assets/Party/docs/Animaciones-Negocios-B1-R39.md.

## Contactos de mostrador B1 — revisión 40 (2026-11-10, Play pendiente)

Llegada explícita desde la fila hasta la caja; puestos según dimensiones del mueble; agarre superior y postura adaptada al rig. Los objetos esperan el contacto antes de cambiar de dueño. Cristal de joyería, registradora de comida y ventanillas del banco corregidos al construir. Pruebas: 2.160 contactos con el código real de alcance, 288 comprobaciones de traspaso con ShoppingPresentation real, 8.396 de dominio, 16 de agarre y 96 de puertas; cuatro asambleas compiladas. Vistas Blender de los seis locales revisadas. No se abrió Unity: falta verificar ejecución completa, colisiones y fluidez en Play. Guía: Assets/Party/docs/Mostradores-B1-R40.md.

Alain autorizó expresamente commit y push el 2026-11-10 para respaldar el avance sin esperar la prueba manual. Esta autorización no marca B1 ni otras tareas como completadas. El respaldo conserva la escena guardada, sus dependencias y los avances locales; las revisiones generadas antiguas no requeridas permanecen en disco, excluidas por .gitignore.

## Task 19, entrega 1: policía a pie, vida del jugador y celular de los testigos — 2026-11-10 (confirmada por Alain el 2026-11-10)

- Pedido de Alain: la siguiente task de la policía y que los NPC tengan un celular con diseño y animación propios. Sin red (Task 02 pendiente): todo corre local; las decisiones quedan en componentes que serán del host.
- Celular: `Art/BlenderScripts/build_npc_phone.py` → `Art/Props/Prop_NpcPhone.fbx` y `.json` (7,4 × 15,2 × 0,9 cm, 800 triángulos, funda de un color por personaje). Reemplaza al cubo de `WitnessPhone`; va en la palma derecha con la misma regla en Blender y en Unity (muñeca y nudillos). Clips: `Grabar` rehecho (celular de pie frente a la cara) y `Llamar` nuevo (a la oreja). El testigo graba el 45 % de la llamada (`FilmShare`) y después habla. Capturas: `docs/Capturas/npc_Celular.png`, `npc_Grabar*.png`, `npc_Llamar*.png`.
- Policía (`Scripts/Police`): `PoliceDispatcher` oye `CrimeReportChannel`, cuenta `ResponseSeconds` (20 s) y saca `Officers` (2) de `PoliceOfficerPool` en la calle a 30–45 m. `PoliceOfficer` es el contexto del patrón State (`PoliceStates.cs`: llegar, buscar, perseguir, apuntar, arrestar, caído, retirarse). Ve por línea de visión a quienes están en `Core/Sets/SuspectSet`. Dispara con `PoliceSidearm` (12 de daño, cada 0,9 s, a 16 m). Un disparo del jugador lo tumba con `NpcRagdoll` y un empujón exagerado; a los 7–10 s se levanta. Clip propio `Esposar` (`docs/Capturas/npc_Esposar.png`). Ajustes en `Data/Police/Policia.asset`. Aviso en pantalla: `UI/Hud/PoliceAlertView` por `PoliceResponseChannel`.
- Mínimo de Task 18 que la policía necesita: `Player/Health/PlayerHealth` (100 de vida; a 0 queda derribado 30 s y luego se levanta con 25; arrestado 5 s y vuelve al escondite con la vida completa), `UI/Hud/HealthView` y `ReviewPlayerLife` (no camina ni usa objetos, y cae con el clip `Death` de su rol). El rescate entre compañeros y la cárcel con fianza (Task 20) siguen pendientes.
- `Core/Editor/PoseController` arma el Animator de posturas de civiles y policía. `NpcFleeMotor.MoveTowards` permite ir hacia un punto. Prefab: `Prefabs/Agente_Police_Male`; lo arma `Police/Editor/PoliceAssets` desde `City25Builder` (versión `ciudad25-41`).
- Límites conocidos: sin NavMesh, el agente va derecho al objetivo esquivando con rayos y puede trabarse dentro de locales con muchos muebles; solo llega por denuncia de testigos (cámaras, alarma, patrullas y nivel de búsqueda son Tasks 15, 16, 22 y 27). Hay que ejecutar «Crear y probar juego».
- Corrección 2026-11-10 (Alain: el agarre del celular debe verse realista): dos agarres. Al grabar, la mano va como al dar la mano, con los cuatro dedos doblados por detrás del celular y el pulgar por delante; el celular queda de pie, con las cámaras a la vista. Al hablar va a lo largo de la palma, contra la oreja. `GRIPS` en `build_npc_reaction_clips.py` y `FilmGrip`/`CallGrip` en `NpcReactionAssets` usan los mismos números; `WitnessPhone` acomoda el celular de un agarre al otro en 0,25 s. Capturas rehechas: `docs/Capturas/npc_Grabar*.png` y `npc_Llamar*.png`. Pendiente de prueba.
- Corrección 2026-11-10 (Alain: al entrar a la tienda los de afuera deben poder ver por la ventana y llamar; los de adentro graban al salir corriendo; llaman más los de afuera): `AI/Reactions/Sightline` deja ver a través de las vidrieras (`Storefront`) y las puertas de vidrio de los locales, y `NoiseReach` lo usa para el grito: quien está en la acera con vista al atraco reacciona. `WitnessChance` (en la calle) sube a 60 %; `IndoorWitnessChance` nuevo, 20 %: el de adentro sale corriendo por la puerta y, ya afuera, a más de 10 m y con la amenaza a la vista, se detiene a grabar y llamar. Las paredes siguen tapando. Pendiente de prueba.

## Task 13 y 14: testigos que se sorprenden, personal que se agacha y guardias que defienden — 2026-11-10 (confirmada por Alain el 2026-11-10)

- Pedido de Alain (no veía a nadie grabar): los de afuera miran, se sorprenden y luego graban; el personal de adentro se agacha en su puesto (no le da tiempo a correr) y puede grabar si el jugador está distraído; los guardias deben ir por el jugador para defender el negocio.
- Revisión del registro de Unity: las tres últimas construcciones (`ciudad25-41`) terminaron sin excepciones; no había un error, sino condiciones difíciles de cumplir (10 m o más, 40–60 % de azar y los autos tapando la vista). Cambios: `Sightline` ya no cuenta los autos como pared; `WitnessMinDistance` baja a 7 m y `WitnessChance` sube a 70 %.
- Estados nuevos en `NpcReactions`: `Startled` (clip propio `Sorprendido`, 1,2 s mirando el atraco; después graba o huye) y `SneakRecording` (clip propio `GrabarAgachado`). El personal (`StaffWork` en el civil original → `MarkStaff`) pasa siempre a `Cowering` y se queda mientras la amenaza esté a menos de 15 m; apuntado, se arrodilla aunque esté de espaldas. Agachado, quien saca `IndoorWitnessChance` (30 %) graba a escondidas tras 2,5 s sin que la amenaza lo mire (más de 70° de su frente, o sin vista) y guarda el celular apenas lo miran; el avance de la llamada se conserva.
- Guardias (`Scripts/AI/Security`): `SecurityGuard` es el contexto del patrón State (`GuardStates.cs`: puesto, perseguir, golpear, caído, volver). Sale si ve a alguien con un arma en la mano a 18 m (también por la vidriera) o si hay disparos o gritos a 30 m de su puesto; corre, golpea con la porra (18 de daño por golpe) y no persigue a más de 45 m del local. No golpea a un derribado. Un disparo lo deja inconsciente 8–12 s y su radio avisa por `CrimeReportChannel`. Prefab `Prefabs/Guardia_Security_Male` (`AI/Editor/GuardAssets`); ajustes en `Data/NPC/Guardias.asset`. El policía de la comisaría sigue de puesto fijo. Versión `ciudad25-42`.
- Capturas: `docs/Capturas/npc_Sorprendido.png` y `npc_GrabarAgachado.png`. Hay que ejecutar «Crear y probar juego».

## NPC que rodean los objetos y cámaras de seguridad (Tasks 13, 14, 15 y 19) — 2026-11-10 (confirmada por Alain el 2026-11-10)

- Las casillas de Tasks 13, 14, 15 y 19 siguen sin marcar: faltan la sincronización en red (Task 02), el rescate entre compañeros (Task 18), la máquina de alerta y el medidor de sospecha del local (Task 15), la alarma (Task 16) y la cárcel (Task 20).

- Pedido de Alain: los NPC (también el guardia) se trababan o atravesaban objetos; deben rodearlos al caminar y al correr; quien no pueda salir o esté al fondo se queda agachado; y colocar cámaras.
- `AI/Pathing/GridPathfinder`: buscador de caminos propio, sin NavMesh. Casillas de 40 cm probadas con la física (suelo sin escalón de más de 40 cm y espacio para una persona de pie), A* con ocho direcciones sin rozar esquinas, camino simplificado con barrido de cápsula, casillas recordadas 4 s y compartidas, tope de 3 búsquedas por cuadro. Las puertas de los locales no cuentan como obstáculo.
- `NpcFleeMotor` rehecho sobre el buscador (lo usan civiles, guardias y policías): ir a un punto, alejarse de la amenaza (prueba destinos a 12 m en abanico) y salir de un local. Antes de cada paso comprueba que cabe; si no hay camino queda quieto y avisa con `Blocked`. Empuja las puertas que encuentra.
- Civiles: sin camino, con la salida a más de `MaxEscapePath` (30 m) o con la amenaza a menos de `ExitClearance` (2 m) del camino, no corren: se agachan y siguen así mientras la amenaza esté a menos de 15 m. Guardias: si no hay camino durante 4 s vuelven a su puesto.
- Cámaras (`AI/Security/SecurityCamera`, `City25Cameras`): dos por local con interior, colgadas del techo (sobre la puerta mirando adentro y al fondo mirando a la puerta), modelo `Prop_SecurityCamera`. Barren ±40°, cono de 14 m y 56° con luz verde → amarilla → roja. Si ven 2 s a alguien con un arma en la mano avisan por `CrimeReportChannel` (nuevo `CrimeReportSource`: testigo, cámara o guardia; el aviso en pantalla lo distingue). Ajustes en `Data/NPC/Camaras.asset`. El medidor de sospecha en la interfaz y la máquina de alerta del local (resto de Task 15) y la alarma (Task 16) siguen pendientes.
- Versión `ciudad25-43`. Hay que ejecutar «Crear y probar juego».

## Ajustes de jugabilidad y resto de Task 15: alerta del local y medidor de sospecha — 2026-11-10 (pendiente de prueba)

- Pedido de Alain: desmayo de 10 s por ahora para el jugador, la policía y los guardias; al iniciar, el personaje no lleva el arma en la mano; seguir con las tasks que faltan.
- Tiempos: `Data/Player/Vida.asset` `DownedSeconds` 30 → 10 (el GDD y Task 18 dicen 30 s; valor provisional pedido por Alain); `Data/Police/Policia.asset` y `Data/NPC/Guardias.asset` `StunSeconds` → 10 fijo. Los civiles quedan en 6–9 s.
- Manos libres al empezar: `Inventory.Holster()` y `PlayerInventory` lo llama después de poner el equipo inicial. La tecla del espacio (1) saca el arma; la rueda saca lo del espacio siguiente.
- Alerta por local (`Scripts/Heist/Alert`): `AlertMachine` es el contexto del patrón State (`AlertStates.cs`: sigilo, sospecha, alarma, policía en camino, asalto), sin dependencias de escena y con pruebas (`Tests/EditMode/Heist`). `ShopAlert` va en cada local con cámaras: lee la sospecha más alta de sus `ISuspicionSource` (las cámaras), cuenta las denuncias hechas dentro de su radio y sigue a `PoliceResponseChannel`; publica por `Core/Events/AlertChannel` (`Data/Events/Alerta.asset`). Tiempos en `Data/Heist/Alerta.asset` (alarma 3 s antes de «policía en camino»; 20 s sin policía y vuelve la calma).
- Medidor: `UI/Hud/AlertView`, arriba al centro; barra amarilla → roja mientras una cámara ve al jugador armado y texto del nivel. Solo escucha `AlertChannel`.
- Constructor: `City25Alerts` (versión `ciudad25-45`). Hay que ejecutar «Crear y probar juego».
- Límites: la respuesta policial es una sola para toda la ciudad, así que dos locales en alarma a la vez comparten sus fases. Sin red (Task 02 pendiente). Las luces y la sirena son Task 16. La casilla de Task 15 sigue sin marcar hasta la prueba de Alain y la red.

## Tamaño de los productos y postura en el mostrador — revisión 46 (2026-11-10, pendiente de prueba)

- Pedido de Alain con capturas de Play: productos gigantes sobre el supermercado y errores de animación en las cajas.
- Productos: los 18 FBX de `Art/Props/ShopObjects` salen de Blender en centímetros con el objeto a escala 100 y se importaban sin la escala del archivo (25 cm → 25 m). `City25Products` fuerza `useFileScale` y los `.meta` quedan con `useFileScale: 1`. El script `build_shop_objects_r44.py` sigue exportando así; con el importador corregido no afecta.
- Postura, causa 1: los clips `Pay` y `Browse` abren las piernas en zancada y estiran el brazo; en el mostrador se sumaban a la inclinación por código (piernas dentro del mueble, torso doblado dos veces). Ahora, al tomar el producto y en todo el mostrador, cliente y cajero quedan en `Idle` y solo `PedestrianReach` mueve tronco y mano. `Browse` sigue al mirar la góndola.
- Postura, causa 2: toda la inclinación (hasta 42° medidos, 60° de tope) la hacía un solo hueso (`Abdomen`). `PedestrianReach.LeanToReach` la reparte como bisagra de cadera: cadera 45 %, abdomen 30 %, torso 25 % (giro máximo de un hueso 18,9°); el cuello levanta la mirada (45 %), el brazo libre acompaña 70 % (antes entraba 9 cm en el mueble; ahora queda 9 cm afuera), parte de 0° en vez de 12° y el desvío lateral se limita a unos 40°. Puertas sin cambios.
- Medición y vistas: `Art/BlenderScripts/CounterPosture46~/preview.py` (Blender 5.2 sin ventana, diez personajes × seis mostradores × dos alturas, error de contacto 0). Capturas: `docs/Capturas/Mostrador_Postura_R46_a.png` y `_b.png` (izquierda antes, derecha ahora).
- Regresiones con el código real (`ShopAnimation39~/validate.py`): 2.160 contactos de mostrador, 96 de puertas, 16 de agarre y 8.396 de dominio, en verde; cuatro asambleas compiladas. `CounterContact40~/test_transfers.py` no compila desde el catálogo R44 (no conoce `ShopProductDefinition`); falla ajena a esta revisión, pendiente de actualizar.
- Constructor `ciudad25-46`. Hay que ejecutar «Crear y probar juego». No se probó en Play: las vistas son de Blender con la postura nominal (a 25 cm del mueble).

### Revisión 46, segunda parte — 2026-11-10 (pendiente de prueba)

- Nuevas capturas de Alain: gente doblada casi 90° en las cajas y clientes caminando con el producto en zancadas enormes.
- Llevar el producto: el estado `Carry` usaba el clip propio `CarryWalk` (zancada de 1 m). Con un producto en la mano el cliente camina ahora con la locomoción de la Universal Animation Library (CC0) y la mano la sostiene `PedestrianReach`. `Carry` queda solo para la bolsa colgando, y `CityLifeAnimatorFactory` le pone el caminar real cuando existe.
- Tope humano: `MaxLean` baja de 60° a 48° (los mostradores piden hasta 44° con la persona en su puesto). Si el punto queda fuera de alcance aun así, `PedestrianReach.AtFullReach` lo avisa y `ShoppingPresentation.Contact` acepta el brazo estirado: el objeto recorre el tramo que falta hasta la mano, en vez de doblarse más o esperar diez segundos y cancelar la visita.
- Medición (`CounterPosture46~/preview.py`, 130 casos reales): todos alcanzan el contacto; inclinación total máxima 44°, giro máximo de un hueso 19,8°. Regresiones (`validate.py`): 2.160 contactos, 96 de puertas, 16 de agarre, 8.396 de dominio, en verde.
- Sin resolver por falta de prueba en Play: por qué algunos clientes quedan más lejos de la caja que su puesto (25 cm del mueble). Si pasa, ahora se ve como brazo estirado y no como cuerpo doblado.

### Revisión 46, tercera parte — 2026-11-10 (pendiente de prueba)

- Prueba de Alain en Play: al llegar a la caja los NPC siguen caminando y meten las piernas en el mueble; aviso «Contacto bloqueado en Mercado Grande, caja 2, estado ReceivingReceipt»; el vendedor agarra con el brazo quebrado.
- Caminar en el sitio: `PedestrianReach.AlignSurfaceStand` medía el hombro del cuadro actual (ya inclinado y con el brazo movido, porque la pose se restaura después del `Update` del actor). El puesto cambiaba al acercarse, el ajuste nunca terminaba y el Animator seguía en caminar. Ahora usa la distancia lateral del hombro en reposo (medida una vez en `Configure`) y `PedestrianMovement.ApproachDoor` da por llegado a menos de 1,5 cm.
- Codo: al sostener un objeto, `SolveArm` y `CommerceSupportHand` apuntan el codo abajo, algo afuera y atrás, en vez de seguir la pose del clip. Las puertas conservan su pose.
- Contacto: `ShoppingPresentation.Contact` lleva una espera por persona; si la mano no llega en 1,5 s el objeto va hasta ella. Ya no se llega a los diez segundos que cancelaban la visita.
- Regresiones (`validate.py`) en verde: 2.160 contactos, 96 de puertas, 16 de agarre, 8.396 de dominio; compila. Sin prueba en Play.
- Pendiente: si algún NPC atraviesa un mueble caminando (no parado en la caja), revisar la grilla de obstáculos del local; no se pudo reproducir sin Play.

### Mano al entregar — 2026-11-11 (pendiente de prueba)

- Pedido de Alain: al dar el objeto el brazo se dobla o parpadea.
- Causa hallada en el código: `ShoppingPresentation.ObjectHand` elige el sentido de los dedos según el frente del cuerpo; con el objeto casi de costado ese sentido cambiaba de un cuadro al siguiente y la muñeca daba media vuelta ida y vuelta. Además el agarre pedido vence a los 80 ms y la mano saltaba al agarre genérico.
- `PedestrianReach`: `SetObjectPose` conserva el sentido ya elegido mientras se sigue sujetando, y el giro de la mano se suaviza (`HandTurnRate`); la palma sigue en su punto porque muñeca y giro se calculan juntos. Se quitó `AtFullReach`, que quedó sin uso: la revisión 47 decidió que el objeto no se mueve sin contacto.
- Regresiones (`ShopAnimation39~/validate.py`) en verde: 2.160 contactos, 96 de puertas, 16 de agarre, 8.396 de dominio; compila. Sin prueba en Play: no se confirmó que el parpadeo visto sea este.

## Manos: palma hacia el objeto y poses de dedos — revisión 48 (2026-11-11, pendiente de prueba)

- Pedido de Alain: poses de dedos hechas en Blender; al dar el objeto el brazo se dobla.
- Causa de fondo hallada al medir: `SurfaceHandPose` y `CommerceFingerPose` calculaban la «normal de la palma» con `Cross(across, fingers)`. En Blender (ejes diestros) eso da la palma; en Unity (ejes zurdos) da el dorso. Comprobado con las posiciones de huesos de un prefab generado por Unity (`Generated/Ciudad2km/Prefabs/Player01_Thief_Visual.prefab`): con el brazo colgando la normal apuntaba hacia afuera del cuerpo. En el juego la mano quedaba del lado contrario del objeto, el brazo se retorcía para alcanzarlo y los dedos se cerraban hacia atrás. Las vistas de Blender y las pruebas numéricas no lo detectaban. Corregido el orden del producto en los dos archivos; también cambia la mano que empuja las puertas.
- Poses: `Art/BlenderScripts/build_hand_poses.py` ajusta cinco poses (Cilindro, Caja, Pinza, Plano, Asa) cerrando cada articulación hasta tocar un objeto de prueba, sobre un hombre, y las comprueba en una mujer. Salida `Art/Characters/Animations/hand_poses.json` con la pose de cada uno de los 18 objetos. Capturas: `docs/Capturas/Manos/manos_hombre_*.png` y `manos_mujer_*.png` (pendientes de aprobación de Alain). La pinza deja 3 cm entre pulgar e índice: el pulgar del esqueleto no llega más.
- Unity: `HandPose` (ScriptableObject, un asset por pose en `Art/Props/ShopObjects/HandPoses`), `ShopProductDefinition.Hand`, `City25Products` crea los assets y asigna. `CommerceFingerPose` dobla ahora las tres articulaciones de cada dedo (antes dos) y pasa de una pose a otra de forma gradual. Billetes y papeles sin definición siguen con el cierre parejo.
- Pruebas: `validate.py` (2.160 contactos, 96 de puertas, 16 de agarre, 8.396 de dominio, cuatro asambleas) y `ShopObjectsR44~/test_transfers.py` (288 y 185.296) en verde; se actualizaron sus dobles para la clase nueva. Ninguna de estas pruebas distingue palma de dorso: eso solo se confirma en Play.
- Constructor `ciudad25-48`. Hay que ejecutar «Crear y probar juego». Sin revisar: el agarre de objetos del jugador (`HandGripPose`) y el celular de los testigos usan código aparte y podrían tener el mismo error de sentido.

### Revisión 48, segunda parte: el bolsillo — 2026-11-11 (pendiente de prueba)

- Captura de Alain: clientes acostados sobre la caja con el brazo hacia atrás.
- Causa: al pagar y al guardar el vuelto la mano va al «bolsillo», un punto fijo a 95 cm del piso. Medido en los diez personajes, queda entre 8 y 9,5 cm más lejos de lo que el brazo alcanza (brazos de 42 a 45 cm). El alcance inclinaba el tronco hasta el tope para bajar el hombro, y la mano quedaba en la cadera: el cuerpo acostado con el brazo atrás. Explica también el aviso «Contacto bloqueado … ReceivingReceipt» y las posturas a 90° de capturas anteriores.
- `PedestrianReach.PocketPoint`: el bolsillo sale del largo real del brazo (queda a unos 3 cm dentro del alcance, junto a la cadera derecha). Lo usan `PedestrianActor.Pocket` y `ShoppingPresentation.Pocket`.
- `LeanToReach` ya no inclina el cuerpo hacia puntos que no están adelante (menos de 20 cm por delante del hombro): bolsillo y objeto que ya lleva se alcanzan solo con el brazo.
- `Configure` devuelve la pose antes de volver a medir.
- Regresiones en verde: `validate.py` (2.160 contactos, 96 de puertas, 16 de agarre, 8.396 de dominio, cuatro asambleas) y `test_transfers.py` (288 y 185.296). Sin prueba en Play.

### Revisión 48, tercera parte: llevar lo comprado — 2026-11-11 (pendiente de prueba)

- Captura de Alain: al irse con lo comprado el brazo queda doblado y duro frente al pecho.
- Causa: mientras camina con un producto, el código llevaba la mano a un punto fijo (24 cm a la derecha, 1,22 m de alto, 28 cm adelante) y la mantenía ahí todo el trayecto; el brazo no seguía la animación de caminar.
- Ahora (`PedestrianActor`, `PedestrianReach.CarryRelaxed`): con un producto de una mano y sin nada que alcanzar, el brazo lo mueve el clip de caminar y el alcance solo cierra los dedos con la pose del objeto. `ShoppingPresentation.RidesHand` orienta el producto para que viaje con la mano (elige una vez cuál extremo va adelante). Al llegar a la fila o la caja vuelve el alcance y el producto gira a su posición de entrega.
- Sin cambio: objetos a dos manos (pizza, camiseta) y retiros del banco siguen con la mano guiada.
- Regresiones en verde: `validate.py` y `test_transfers.py`. Sin prueba en Play: falta ver si el objeto roza la pierna al balancear el brazo.

## Limpieza de espacio — 2026-11-12

- El proyecto ocupaba 14,7 GB: 34 ciudades generadas (6 GB), caché `Library` (4,1 GB), `.git` (3,7 GB, de ellos 2,9 GB de respaldos LFS) y arte fuente (1 GB). Con permiso de Alain se borraron la caché `Library`, las ramas locales `backup/avance-r9-*` con `.git/lfs`, cuatro `.blend1` y 32 ciudades viejas. Quedó en 2,4 GB; `Library` se regenera al abrir Unity.
- `City25BuildRecovery.RemoveOlderRevisions`: después de publicar una ciudad nueva retira las anteriores. Conserva la nueva, las de Build Settings y las que `.gitignore` exceptúa (las que están en Git). Lo llama `City25Builder` antes de entrar a Play. Sin compilar ni probar: al borrar `Library` no quedaron las referencias para compilar fuera de Unity.

## Etapa 0 del plan de mejora: revisión con capturas — 2026-11-14 (en curso)

- Acuerdo con Alain: el plan de mejora (objetos de calle, ropa, ciudad, autos, cierre) avanza por etapas y cada diseño se aprueba primero con imágenes; lo entregado debe quedar como la imagen aprobada. Por eso las imágenes de aprobación finales salen del juego real.
- `City/Editor/PlaytestR7/ReviewCapture.cs`: menú **Alarma > Capturar revisión**. Entra a Play, lleva al jugador a la vereda de un local de cada tipo, espera 25 s (acelerados ×3) y guarda 8 pares de capturas de la caja y la vista general, la fachada y la vista inicial del jugador, más `consola.txt` con avisos y errores agrupados. Salida: `docs/Capturas/Revision~/<fecha>/`. También arranca solo si existe `Library/Alarma/capture.request` (opciones `locales=`, `espera=`, `cuadros=`, `ritmo=`), para pedir una revisión desde fuera del editor.
- `Alarma.Playtest.Editor.asmdef` referencia `Alarma.CityLife`. Compila contra las DLL del proyecto; primera ejecución pendiente.
- Resultado (2026-11-15): tercera versión de la herramienta. Espera a que una caja esté atendiendo antes de capturar, revisa un local por tipo de negocio (6) y compila lo pendiente antes de entrar a Play (una recompilación ya dentro de Play llenó una pasada de errores falsos). Requiere Unity fuera de Play y con la ventana al frente.
- Primera pasada (23 locales, `Revision~/20261114_031143`): 115 avisos distintos; 91 eran pagos cancelados porque la palma quedaba 1 cm fuera de tolerancia al ir al bolsillo (el bolsillo de la revisión 48 estaba a 3 cm del límite del brazo). `PedestrianReach.PocketPoint` pasa a 0,8 del alcance.
- Pasada completa (6 locales, `Revision~/20261115_002134`, 127 capturas): 7 avisos. Ningún pago cancelado por el bolsillo. Quedan: mano del cajero al tomar el billete (3, a 5–7 cm), camiseta al recogerla (2), zapatilla en estante bajo (1, a 29 cm) y sobre del banco (1, a 13 cm). Posturas en caja naturales en supermercado, joyería y banco. Pendiente: bulto beige en la espalda del jugador.

## Bloqueos de contacto medidos en Play — 2026-11-15 (pendiente de visto bueno)

- Método: `ReviewCapture` con filtro de locales; los avisos ahora dicen cuánto le falta al brazo (`PedestrianReach.Shortfall`), el error por eje del billete y la distancia de la mano de apoyo (`CommerceSupportHand.Miss`), y la herramienta fotografía a la persona en el momento de cada bloqueo (`bloqueo_NN_*`).
- Corregido y comprobado en Play (`Revision~/20261115_003845`, 4 locales, 165 capturas): billete del cajero (el tope de 6° al pagar dejaba el brazo 8–9 cm corto; `PaymentLean` 22°), zapatilla en estante bajo (`LeanLimit`: hasta 95° para puntos a menos de 1,1 m del piso) y producto al dejarlo en caja (brazo 6–12 cm corto en mostradores de 95 cm; `CounterExchange.Standoff` 19 cm en vez de 25,5 y `ApproachDoor` usa el ancho del torso, 17 cm).
- Sin corregir, con foto (`Revision~/20261115_004444`): sobre del banco (13 cm dentro de la bandeja del mueble), hamburguesa en la máquina de retiro (10 cm dentro del mueble) y objetos a dos manos — camiseta y pizza — donde la mano de apoyo queda a 23–29 cm. Los dos primeros son posición del producto dentro del mueble (constructor de locales); el tercero requiere revisar la mano izquierda.
- `validate.py` falla en una comprobación ajena (`calibrate_market_grips.py.meta` inválido, archivo de otra sesión); los ensamblados compilan y `test_transfers.py` pasa (288 y 185.855).
- Segundo tramo (2026-11-15, `Revision~/20261115_210818`, 4 locales, 117 capturas): 0 contactos bloqueados. Cambios: se quitó la regla que impedía inclinarse hacia puntos poco adelantados (dejaba «inclinado 0 de 0» con el brazo 10 cm corto en la máquina de retiro); `MaxLean` 54°, `CounterExchange.Standoff` 16 cm y torso de 14 cm en `ApproachDoor`. Los avisos muestran grados inclinados y permitidos y el faltante del brazo de apoyo. En esa pasada el banco y el minimarket no tuvieron clientes en caja en 90 s, y no apareció ninguna camiseta: los dos casos de camiseta (perchero con prendas de canto, a dos manos; estante a 63 cm del piso) siguen sin corregir.

## Task 14: uniformados mejor equipados, porra con funda y brazos que no atraviesan el chaleco — 2026-12-06 (confirmada por Alain el 2026-12-06)

- Pedido de Alain: uniformados solo hombres (Eric), mejor equipados; la porra empuja y daña; los brazos no deben atravesar el chaleco (realista, con física); el guardia debe tener la porra en un lugar y sacarla con animación; árboles mal puestos en la ciudad.
- `AI/CityLifeR5/ArmBodyClearance`: mapa de radios del tronco vestido alrededor de la columna (filas de 1,5 cm × 96 sectores). Cada cuadro, después de las poses, saca de ese volumen el brazo, el antebrazo y la mano: gira el codo, acerca la muñeca con IK de dos huesos o, al final, abre el brazo. No actúa con el ragdoll activo. `Core/Editor/TorsoVertices` separa el tronco de los brazos horneando la malla dos veces; lo usan el chaleco (`CityServiceUniform`) y el choque. Medido: reposo y caminar 3,3–3,5 cm → 0 en guardia, patrulla y táctico.
- Porra: funda en la cadera derecha (`Funda_Porra`). Estados nuevos `GuardDrawState` y `GuardHolsterState`; clips horneados `Desenfundar` (0,7 s) y `Enfundar` (0,8 s) en `NativeNpcGestures`; la porra pasa de la funda a la mano en la mitad del gesto (`GuardBody.GrabAt`). Tiempos en `GuardSettings`.
- Ciudad: `City25Clearance` omite los árboles del plano que caen sobre la calzada (14 de 569); `City25Acceptance` los descuenta. Los autos estacionados del plano no se pisan (revisados los 133).
- Capturas: `docs/Capturas/Task1_Guardia_*.png` y `Task1_Policia_*.png`. Herramientas de editor para revisar poses: `AI/Editor/GuardPoseCapture`.
- Pendiente fuera de esta task: autos de tráfico y NPC con fallos sin identificar (Alain no los reportó en la prueba final).

## Robo en los locales, entrega 1: caja registradora, vitrinas, caja fuerte y bolsa (Tasks 07 y 17) — 2026-12-06 (pendiente de prueba)

- Pedido de Alain: seguir con la jugabilidad de robar. Sin red (Task 02 pendiente): todo corre local; las decisiones quedan en componentes que serán del host.
- Tecla E sobre objetos (Task 07): `Core/Contracts/IInteractable` (texto, segundos que se mantiene E, si se puede y resultado). `City/PlaytestR7/ReviewInteraction` busca lo que se mira a 2 m (o lo más cercano delante), completa las acciones largas con E mantenida y el jugador quieto, y tiene prioridad sobre las puertas. `UI/Hud/InteractionPrompt` muestra la tecla, el texto y la barra de avance; los avisos salen sobre la barra rápida (`IFeedbackSource`).
- Botín (`Heist/Loot`, ajustes en `Data/Heist/Botin.asset`): `LootBag` en el jugador (cada robo suma; frena al 70 % con `ISpeedModifier`; delata con `IConspicuous`: cámaras y guardias reaccionan como ante un arma); G la lanza (`DroppedLootBag`, con física; se recoge con E). `UI/Hud/LootView` muestra el valor arriba a la izquierda.
- `CashRegister` en cada cajón de efectivo: E 3 s si el personal no mira (`IVigilant`: la cajera tranquila vigila; asustada o rendida ya no), o la palanca (ruido). `DisplayCase` en las vitrinas de la joyería: cortavidrios en silencio; palanca o disparo rompen el vidrio con ruido (`NoiseKind.Breakage`) y la alarma avisa a la policía (`CrimeReportSource.Alarm`); luego E toma las joyas. `Safe` en joyería y banco: código de 4 cifras por partida en `SafeCodeNote` (junto a la caja o sobre un archivador del banco) o taladro (24 pasadas ruidosas); luego E toma el efectivo.
- Constructor: `City25Loot` (versión `ciudad25-202`). Hay que ejecutar «Crear y probar juego».
- Límites: el botín todavía no se vende (reducidor y dinero del equipo pendientes); una sola bolsa por jugador; sin animación de la cajera abriendo la caja.
- Corrección 2026-12-06 (Alain: la caja no daba dinero, faltaba ver la vida, el daño debe ser por zonas, aviso de ganancia como en GTA y el guardia se trababa en la puerta):
  - Caja: solo vigila la persona más cercana a esa caja (las cajeras de las cajas vecinas bloqueaban el robo); el doble asustado no vigila. La caja se alcanza por encima del mostrador (antes el mueble tapaba la mira).
  - `LootView`: «+$350» y «Total robado» al costado derecho, 5 s y se desvanece. Recoger una bolsa lanzada no cuenta como robo nuevo.
  - Vida: barra del jugador más alta y con número bajo el minimapa. `AI/Security/NpcVitality` en guardias y policías: 100 de vida (`MaxHealth` en sus ajustes), cabeza ×2,5, piernas ×0,6 (`IHitPointDamageable`, el arma pasa el punto de impacto); caen al llegar a 0. `UI/Hud/NpcHealthBars` dibuja su barra sobre la cabeza 6 s después de cada herida (`Core/Sets/HealthBarSet`).
  - Guardia en la puerta: `GuardArmContacts` ya no cuenta las hojas de las puertas como pared (frenaban los brazos y la porra, se rendía a los 4 s y volvía). Causa probable, sin prueba en Play.
  - Versión `ciudad25-203`.
- Corrección 2026-12-06, segunda ronda (Alain: el guardia sigue sin entrar; quiere ver la mano sacando el dinero mientras se llena la barra; los trabajadores muertos deben reaparecer para volver a robar el local):
  - Guardia: `GuardArmContacts.AllowsMotion` mira solo el torso (brazos y porra rozaban el marco y frenaban el avance). Si igual se rinde, `GuardChaseState` escribe en la consola `[Guardias] … deja de perseguir: <motivo>` (`NpcFleeMotor.BlockReason`). Sin prueba en Play.
  - Gesto: `City/PlaytestR7/ReviewGrabGesture` lleva la mano derecha al cajón (o a las joyas o la caja fuerte, `Core/Contracts/IHandTarget`) y la vuelve al costado cada 0,75 s mientras se mantiene E.
  - Reposición: `Core/Contracts/IRestockable` en caja, vitrina, caja fuerte y personal (`NpcReactionTrigger`: destruye su doble y vuelve a su puesto). `Heist/Loot/ShopRestock` en cada local robable repone todo cuando ningún jugador estuvo a menos de 60 m durante 90 s (ajustes en `Botin.asset`); con el sector apagado, al volver a encenderse.
  - Versión `ciudad25-204`.
- Corrección 2026-12-06, tercera ronda (Alain: el gesto se veía mal, la barra no se llenaba y quiere ver el dinero al abrir la caja):
  - La barra no se llenaba por un error de cálculo de su ancho. Se reemplazó por un aro grueso alrededor de la E que se llena en el sentido del reloj (`DoorKeyCircle.ShowProgress`).
  - `Core/Contracts/IGrabSource` (reemplaza a `IHandTarget`): al mantener E, el cajón se desliza afuera y muestra tres fajos (`Prop_CashStack`); la barra se reparte entre los fajos y la mano baja, agarra cada uno, lo lleva a la cintura y lo guarda. Igual con las joyas de la vitrina y con cuatro fajos dentro de la caja fuerte. Al soltar E las piezas vuelven (`Heist/Loot/PieceHome`).
  - Versión `ciudad25-205`.
- Corrección 2026-12-06, cuarta ronda (Alain: la bolsa atravesaba el pecho; quiere una bolsa equipable desde el inventario y llevarla en la mano; el guardia sigue trabado si el jugador está adentro; mejorar caminata e inteligencia de guardia y policía):
  - Bolsa: no se descargó de una biblioteca (las reglas del proyecto lo prohíben salvo personajes). Se rehízo en Blender como bolso deportivo (`Art/BlenderScripts/build_loot_bag.py`, captura `Art/Previews~/Prop_LootBag.png`, ícono con `build_item_icons.py -- Prop_LootBag`). `build_props.py` ya no la exporta.
  - Inventario: `Data/Items/Item_bolsa_botin.asset` (herramienta). `ReviewLootBagItem` la pone en la mochila con el primer robo y la quita al lanzarla (`Inventory.Contains`/`RemoveAll`). `ReviewLootBagView` la cuelga de la mano derecha por las asas si está elegida en la barra y, si no, la lleva en la espalda detrás del pecho. `LootBag` ya no dibuja nada.
  - Guardia: el registro mostró que no se rendía: se quedaba en el ciclo del gesto de abrir la puerta (cada intento reiniciaba la cuenta de bloqueo). `NpcFleeMotor.PushesDoors`: guardias persiguiendo y policías empujan la hoja al pasar (`GridPathfinder.CanStep` sin contar las hojas). `GuardChaseState` va al último lugar donde vio al sospechoso (`SecurityGuard.SeesSuspect`), lo busca girando y vuelve si no lo ve en 5 s; se rinde solo si en 4 s avanza menos de 0,5 m (con registro `[Guardias]`).
  - Caminata: el motor acelera y frena (7 m/s²) y avanza más lento mientras gira hacia el destino.
  - Versión `ciudad25-206`.
- Corrección 2026-12-06, quinta ronda (Alain: el fajo tomado se iba al piso girando y el dinero no entraba en la bolsa): el fajo se hacía hijo de `RightPalm`, que en el personaje principal puede ser el esqueleto oculto. Ahora queda suelto y sigue cada cuadro a la palma resuelta (`PedestrianReach.PalmPosition`; `ReviewGrabGesture` corre en el orden 200, después de la mano). Mientras se roba, `ReviewLootBagView` cuelga la bolsa abierta en la cadera izquierda y la mano deja cada fajo en su boca (`TryGetOpening`). Versión `ciudad25-207`.
- Corrección 2026-12-06, sexta ronda (Alain: agarraba el fajo y a un segundo lo tiraba a la bolsa, sin un llevar realista): `ReviewGrabGesture` mueve un solo marcador por una curva continua en cada tramo: acercarse en arco (30 %), bajar, agarrar y levantar (16 %), llevar en arco hasta la boca de la bolsa (40 %) y meterlo y soltarlo (14 %), con arranque y llegada suaves (`SmoothStep`). Tiempos más largos en `Botin.asset`: caja 4,5 s (1,5 s por fajo), joyas 3 s, efectivo de la caja fuerte 5 s. Sin cambio de versión de la ciudad.
- Corrección 2026-12-06, séptima ronda (Alain: verificar las cámaras y mejorar los avisos en pantalla):
  - Cámaras: el código detecta, sigue y denuncia bien, pero solo reaccionaban a un arma o a la bolsa: vaciar una caja con las manos frente a una cámara pasaba desapercibido. `ReviewInteraction` ahora es `IConspicuous` mientras saca botín (`IGrabSource`) y `Suspicious.Looks` revisa todas las señales del jugador; cámaras y guardias lo notan.
  - Avisos: `UI/Hud/NotificationFeed` dibuja tarjetas arriba a la derecha (franja de color, título y mensaje; entran deslizándose, se apilan hasta 4 y se desvanecen). `CrimeAlertView` (testigo, cámara, guardia, alarma) y `PoliceAlertView` (una tarjeta con la cuenta regresiva que se actualiza, llegada y retirada) ya no escriben textos sueltos. `AlertView`: panel oscuro con el nivel («TE ESTÁN OBSERVANDO», «¡ALARMA!»…) y la barra de sospecha; con alarma el borde late en rojo.
  - Versión `ciudad25-208`.
- Corrección 2026-12-06, octava ronda (Alain: el gesto de sacar el dinero sigue poco realista): se podía robar desde 2 m, con el brazo estirado en el aire y sin mirar el cajón, y la mano cruzaba el cuerpo hasta la cadera izquierda. Ahora `ReviewGrabGesture` acerca al jugador a medio metro y lo pone de frente a la fuente (`ReviewPlayerMotor.AlignTo`), y `ReviewLootBagView.SetDown` apoya la bolsa abierta en el mostrador junto al cajón (busca la superficie a la derecha y si no a la izquierda; si no hay, cadera). La mano va y viene de lado. Versión `ciudad25-209`.
- Corrección 2026-12-06, novena ronda (captura de Alain: el cajón queda del lado de la cajera, a ~0,8 m del hombro del jugador; la mano no llegaba y la bolsa estaba lejos y grande; el registro del guardia: «no avanza, choca con Structure_Divider, sospechoso a 0,4 m»):
  - `City/PlaytestR7/ReviewReachLean` inclina columna y pecho hasta 42° (después de copiar la pose, antes de la mano) cuando el punto queda más allá del brazo: el jugador se inclina sobre el mostrador para sacar el dinero. La bolsa se apoya más cerca del jugador y más chica (62 %).
  - Guardia: el camino daba por llegado a 0,9 m del objetivo, a veces del otro lado de un divisor. `NpcFleeMotor.MoveTowards` acepta tolerancia; la persecución pide 0,35 m (si no hay camino así, vuelve a 0,9 m).
  - Versión `ciudad25-210`.
- Corrección 2026-12-06, décima ronda (Alain: el guardia muerto reapareció y después no recibía daño):
  - Causa: `SecurityGuard.Reappear` no devolvía la vida; `NpcVitality.Hit` con 0 de vida respondía «no murió» y el guardia lo tomaba como herida leve para siempre. Ahora `Reappear` llama a `vitality.Restore()` y `Hit` sin vida cuenta como muerte (no puede volver a quedar inmortal). La policía ya restauraba la vida en `Dispatch`.
  - Registro: 7 veces el guardia de la planta alta del supermercado se trabó contra `Structure_Divider`. `NpcFleeMotor` revisaba el cuerpo con la altura de la cápsula del guardia (hasta 1,98 m) y los caminos se planean para 1,73 m: pasaba bajo una viga en el plano y chocaba con la cabeza. El motor usa ahora la misma altura del planificador.
  - No hay excepciones del juego en `Editor.log` (solo el asistente de IA de Unity sin suscripción y un error antiguo ya corregido). Los avisos `[Visitas] … falló la preparación` de la tienda de donas son de la rutina de clientes, sin cambios en esta ronda.
- Corrección 2026-12-06, undécima ronda (Alain: la bolsa debe existir en el inventario y usarse para robar; no que aparezca sola y bugueada al apretar E):
  - `LootBag` distingue `Owned` (la tiene en el inventario) y `Ready` (elegida en la barra rápida). `ReviewLootBagItem` agrega «Bolsa de botín» al inventario al empezar, la quita al lanzarla con G y la devuelve al recogerla.
  - Caja, vitrina y caja fuerte abierta exigen la bolsa en la mano (`LootBag.ReadyOn`); sin ella el aviso dice «Equipa la bolsa de botín (inventario) para robar». La palanca solo fuerza el cajón (queda abierto aunque mire la cajera); el dinero se saca igual con la bolsa.
  - `ReviewLootBagView`: elegida, cuelga de la mano izquierda por las asas (`Grip_R`); al robar, la mano izquierda la baja al mostrador junto al cajón (primero del lado izquierdo) con IK de dos huesos y la derecha mete cada fajo en la boca. Guardada con botín, va en la espalda; guardada vacía, no se ve.
  - Versión `ciudad25-211`.
- Corrección 2026-12-06, duodécima ronda (Alain: la «mochila» no se podía colocar; el inventario inicial debe tener solo la bolsa y la pistola, en la barra; la pistola no puede tener balas infinitas; la policía debe llegar en 10 s como máximo):
  - Se quitó el objeto «Mochila» (categoría Equipo, no entraba en la barra) con su asset e ícono. El equipo inicial (`ItemAssets`, `StartingLoadout`) es solo la pistola en el espacio 1; la bolsa de botín entra directo al primer espacio libre de la barra (`Inventory.AddToHotbar`). Herramientas, otras armas y consumibles se ganarán con los atracos (tarea pendiente de recompensas).
  - Armas con cargador (`IMagazine` en `FirearmAction`, datos en `make_item_actions.py` versión 7): pistola 12 + 36, escopeta 6 + 18, rifle 30 + 90, táser 1 + 6. `AmmoPouch` cuenta las balas; `ItemUser` gasta una por disparo, no dispara sin balas, recarga con R (o al disparar vacío si hay reserva) con el arma baja e inclinada. La barra muestra «cargador/reserva».
  - Policía: `ResponseSeconds` 10. La patrulla sale a 90 m del lugar (`PatrolStartDistance`) y no desde la comisaría; si a los 10 s no llegó, los agentes que faltan aparecen a pie cerca y el auto sigue de largo (`PolicePatrolTransport.DismissPending`).
  - Versión `ciudad25-212`.
- Corrección 2026-12-06, decimotercera ronda (captura de Alain: la bolsa flotaba acostada al costado de la mano; el guardia empuja en vez de golpear):
  - Causa de la bolsa: el FBX (`bakeAxisConversion` apagado) trae en su raíz el giro de ejes de Blender y `ReviewLootBagView` y `DroppedLootBag` lo pisaban al fijar la rotación: quedaba de costado con las asas hacia la mano. Ahora el modelo va dentro de un pivote propio.
  - `ReviewLootBagView`: la mano izquierda se cierra en las asas (`HandGripPose`, ahora pública) y la bolsa cuelga como péndulo (inercia, gravedad, amortiguación). Se aparta de la pierna (cilindro de 0,15 m) y de paredes, muebles y piso (`Physics.ComputePenetration`). La boca para meter los fajos es el cierre de arriba del cuerpo, no las asas.
  - Guardia: `SwingBaton` es un porrazo de arriba hacia abajo (sube la porra sobre el hombro, la baja en arco hasta el pecho del blanco, sigue de largo y vuelve). El empujón bajó de 4,5 a 1,2 m/s. El jugador reacciona: `PlayerHealth.Hurt` y `ReviewHitReaction` doblan columna, pecho y cabeza hacia atrás del golpe (también con disparos).
  - Versión `ciudad25-213`.
- Corrección 2026-12-07, decimocuarta ronda (Alain: la bolsa se balancea demasiado; no ve vida ni dinero arriba; quiere interfaz profesional y la policía en el mapa como en GTA; la policía debe llegar apuntando o a golpear; el personaje debe mostrar que lo dañan):
  - Bolsa: más amortiguación (0,88) y un tirón que la devuelve a colgar derecha (9/s): se mueve poco. Los dedos de la mano derecha se cierran sobre el fajo mientras lo lleva (`HandGripPose` en `ReviewGrabGesture`).
  - Interfaz arriba a la derecha (`HudLayout`): dinero de la bolsa grande con el signo verde y conteo al subir (`LootView`), barra de vida con marcas, número y franja de lo perdido; bordes rojos al recibir daño y latido con poca vida (`HealthView`); indicador de policía con luces rojo y azul y cuenta regresiva (`PoliceAlertView`). Los avisos bajan debajo del bloque.
  - Radar: `RadarContactSet` (Data/Events/Radar.asset). La central anota agentes y patrullas en servicio; `RadarBlips` los dibuja en el minimapa (pegados al borde si están lejos) y en el mapa grande, parpadeando rojo y azul.
  - Policía: llega y persigue con la pistola en la mano; apunta desde 22 m (antes 16) y a 1,2 m le pega un puñetazo (pose `Golpear`, antes `Empujar`). La guarda al esposar y al retirarse.
  - Reacción al daño más visible (`ReviewHitReaction`): doblez de hasta 38°, giro del torso según el lado del impacto y latigazo de cabeza.
  - Versión `ciudad25-214`.
- Corrección 2026-12-07, decimoquinta ronda (Alain: al caer cerca de la policía quiere ser arrestado con animación lenta, aviso «Te han arrestado» y aparecer en la cárcel; guardias que peguen más cerca; pistola de 10 balas que se recarga con R y con animación):
  - Pistola: cargador de 10 y reserva de 30 (`make_item_actions.py` versión 8), recarga de 2 s. `ReloadMotion`: inclina el arma, el cargador baja por la empuñadura y una copia cae al piso con física, la mano izquierda mete otro y tira de la corredera. `AmmoView` abajo a la derecha: balas en grande, reserva, fila de balas, barra de recarga y avisos («R · RECARGAR», «SIN BALAS»).
  - Arresto: esposar tarda 4 s; al quedar arrestado el juego va a cámara lenta (0,35) y `ArrestScreen` muestra franjas de cine y «TE HAN ARRESTADO», funde a negro y en el negro `ReviewPlayerLife.Imprison` decomisa el botín (`LootBag.Confiscate`) y lleva al jugador de pie a la celda 01 de la comisaría. Celda de 30 s con cuenta regresiva; al salir aparece frente a la comisaría. Derribado dura 15 s. La fianza sigue pendiente (Task 20).
  - Guardias: se detienen a 0,9 m (antes 1,3) y el golpe alcanza 1,3 m (antes 1,9); el porrazo pega con el codo algo doblado.
  - Versión `ciudad25-215`.
- Corrección 2026-12-07, decimosexta ronda (captura de Alain: en plena alarma los clientes quedan encimados en la puerta; pide golpes realistas y de cerca de policías y guardias, con reacción de daño):
  - Causa: `NpcFleeMotor` solo esquivaba paredes y muebles; todos los que huían seguían el mismo camino de casillas hasta la acera y se atravesaban. Ahora cada motor conoce a los demás: hace fila detrás del que va delante en su dirección, esquiva por la derecha al que viene de frente, rodea al que está quieto y se separa si quedan encimados (siempre que el paso quepa).
  - Golpes: `NpcFleeMotor.Lunge` da un paso corto y derecho sin cambiar la pose. El guardia se arrima a 0,75 m mientras levanta la porra (`StrikeContact`); el policía se arrima a 0,75 m antes del puñetazo (`CloseContactDistance`), acepta el golpe con algo menos de alineación y empuja 1,5 m/s (`CloseKnock`).
  - Daño: además del doblez de columna y cabeza, la cámara se sacude hacia el lado del golpe (`ReviewCamera.Jolt`).
  - Versión `ciudad25-216`.
- Corrección 2026-12-07, decimoséptima ronda — bloque A de persecución (Alain: los policías aparecen teletransportados junto al jugador; una patrulla pasó por la avenida y lo ignoró; quiere que lleguen en patrulla, bajen con animación y caminen al local; puntos en vivo en el mapa):
  - Causa: con el límite de 10 s, si la patrulla no llegaba la central hacía aparecer a los agentes a pie y mandaba al auto a «seguir de largo»: ese era el teletransporte y la patrulla que pasó de largo. La patrulla además respetaba los semáforos en rojo.
  - `PoliceDispatcher`: los agentes llegan solo en patrulla, dos por auto, y los refuerzos también. A pie, fuera de la vista, solo si en 8 s ninguna patrulla encuentra camino. Al retirarse todos, las patrullas se van (`Recall`). La cuenta regresiva muestra la llegada estimada de la primera.
  - `TrafficCar`: modo sirena (`Emergency`): cruza en rojo y en los «pare» si el cruce está libre y va 30 % más rápido. `PullOver` frena lo antes posible en su carril.
  - `PolicePatrolTransport`: si una patrulla en camino ve al sospechoso a menos de 30 m, frena ahí. Al llegar abre las dos puertas y baja el conductor y después el acompañante; el auto queda estacionado con las luces hasta el fin del servicio. Ya no pasa de largo.
  - `PolicePatrolCrew`: dos puertas (izquierda y derecha) que se abren por separado; la figura sentada desaparece cuando baja su agente y el conductor vuelve a subir para irse.
  - Agentes: estado `DisembarkState` y pose `BajarAuto` (horneada en `PoliceHumanoidPoses`): empieza sentado y agachado mirando la puerta, se toma del marco, se levanta y queda de pie afuera; después desenfunda y corre al local. Dura `ExitCarSeconds` (1,3 s).
  - Radar: los puntos de patrulla laten para leerse en movimiento.
  - Versión `ciudad25-217`.
  - Prueba de Alain: la patrulla salió («llega en 13 s») pero nunca llegó; la cuenta quedó en 1 s. Se quedó trabada en el camino (`TrafficCar` frena ante cualquier auto o persona delante). Ahora `PolicePatrolTransport` vigila cada patrulla: si no avanza 1 m en 10 s (3 s si ya está a menos de 45 m del lugar) se detiene ahí (`TrafficCar.Halt`) y los agentes bajan y siguen corriendo. Si junto a una puerta no hay lugar, el agente baja por la otra. Cada 5 s la consola muestra «[Patrulla] En camino…» con la velocidad y qué la frena.
- Corrección 2026-12-07, decimoctava ronda — estrellas y patrullas de ronda (Alain: la policía viene lenta desde lejos; deben venir las que están en la ciudad, más agentes y estrellas como en los juegos de mundo abierto). Adelanta parte de Task 27:
  - Registro de la prueba anterior: la patrulla tardaba en los cruces (esperaba el paso y a los autos delante) y a los 30 s seguía a 79 m.
  - Estrellas (0–5): `WantedLevelChannel` (Data/Events/NivelDeBusqueda.asset). `WantedTracker` las sube: denuncia 1, alarma de local 2, cada 3 denuncias más +1 (hasta 3), disparo del sospechoso con búsqueda 2, estallido 3; cada agente caído +1 (la central). Vuelven a cero cuando se retiran todos los agentes.
  - Agentes por estrella (`OfficersPerStar`, Policia.asset): 4, 6, 8, 10 y 12 (`MaxOfficers` 12). La central completa lo que falta al subir de nivel o al caer un agente. Se quitan los refuerzos fijos por muerte.
  - Patrullas de ronda (`CityPatrols` 4): circulan con el tráfico entre 90 y 220 m del jugador y se renuevan al quedar lejos. Ante una denuncia va primero la más cercana, desviándose desde su carril sin saltar (`TrafficCar.Divert`, `PoliceRoadRoute.FromLane`); solo si no hay, sale una nueva a 90 m. Con búsqueda activa se marcan en el radar, y la que ve al sospechoso a menos de 30 m prende la sirena, va hacia él y baja a sus agentes.
  - `WantedView`: cinco estrellas bajo el dinero (textura propia `MapUi.Star`); las nuevas laten en dorado al subir. La vida y el indicador de policía bajan un renglón (`HudLayout`).
  - Versión `ciudad25-218`.
  - Prueba de Alain: los policías existen pero tardan. Consola: las de ronda salían a 155–180 m, esperaban turno en cada cruce, doblaban a 4,5 m/s y algunas daban vueltas (de 163 a 218 m). No se recorta el mapa (1 × 1 km): el problema era la conducción. Ahora con sirena no hacen fila en los cruces (entran si el espacio está libre), van 60 % más rápido y doblan 60 % más rápido; a menos de 35 m del lugar estacionan y siguen corriendo en vez de dar la vuelta a la manzana. Seis patrullas de ronda entre 50 y 140 m del jugador.
- Corrección 2026-12-07, decimonovena ronda — bajada del auto, arresto con encañonamiento, celda cerrada y fianza (Alain: la policía sale del auto bugueada; al caer abatido todos corren a arrestarlo; la reja de la celda se abre antes de los 30 s; el arresto debe cobrar una fianza de $500 del botín):
  - Bajada del auto según estudios de ergonomía de salida de vehículos (Univ. de Utah; tesis McMaster, Leung 2016; SAE 2017-28-1960): gira sobre el asiento, saca primero la pierna de afuera, se agarra del marco con la mano del lado de la puerta, empuja con la otra y se pone de pie. Poses `BajarAuto` y `BajarAutoDerecha` (puerta izquierda o derecha), sin mezcla con la pose anterior; `DisembarkState` mueve asiento → umbral → afuera en 0,3/0,55/0,9 del tiempo.
  - Arresto: con el sospechoso en el suelo, cada agente toma su lugar en un anillo a `ArrestDistance` (2,8 m) y lo apunta al piso (`CoverState`, pose `ApuntarAbajo`). Nadie se acerca a esposarlo; a los `ArrestSeconds` (4 s) aparece «TE HAN ARRESTADO». Se quita la pose `Esposar`.
  - Celda: `ReviewSlidingDoor.Locked` (sin E, sin empujes, se cierra). `ReviewPlayerLife` cierra la reja de la celda 01 al encarcelarlo y la abre al quedar libre.
  - Fianza: `LootSettings.Bail` 500 (Botin.asset). `LootBag.PayBail` descuenta hasta $500 del botín de la bolsa (sin bajar de cero) en lugar de decomisarlo todo. El arresto dice «Pagas $500 de fianza con el botín de tu bolsa».
  - Versión `ciudad25-219`.
  - Prueba de Alain: al verlo en el piso no lo apuntaban y salía directo «TE HAN ARRESTADO». Causa: al arrestarlo, todos los agentes guardaban la pistola y se retiraban en el mismo cuadro en que empieza la pantalla de arresto, y `ApuntarAbajo` tenía la pistola casi a la cadera. Ahora siguen encañonándolo 2,5 s de juego después del arresto (con la cámara lenta, hasta el fundido a negro) y `ApuntarAbajo` usa el agarre a dos manos de `Apuntar` inclinado ~25° hacia el piso.
  - Agacharse (pedido de Alain, sin esqueleto roto ni atravesar cosas): C alterna. `ReviewPlayerMotor` baja la cápsula al 64 % desde el piso, camina a la mitad de la velocidad y no corre (Shift lo levanta); solo se pone de pie si la cápsula entra arriba (`HasHeadroom`), así bajo un mostrador sigue agachado. `ReviewCrouchPose` (orden 75) baja la cadera 40 % del largo de la pierna, inclina el torso, endereza la cabeza y resuelve cada pierna con `TwoBoneIk` hasta el tobillo de la animación (los huesos conservan su largo; el pie mantiene su giro); devuelve la pose cada cuadro. La cámara baja 0,5 m (`ReviewCamera.Lower`). Se anula derribado, arrestado o en acciones de cuerpo completo. Versión `ciudad25-220`.
  - Prueba de Alain (captura): los policías con pistola tenían los brazos cruzados hacia un costado. Causa: `PoliceHumanoidPoses` medía «adelante» con los ejes del objeto del Animator, que en el uniforme viene girado. Ahora los ejes salen del esqueleto (cadera → cabeza, hombro izquierdo → derecho); corrige también `Golpear` y la bajada del auto. Agarre nuevo a dos manos: la derecha empuña al centro y la izquierda la envuelve 4 cm abajo y atrás (`Apuntar` a la altura de los ojos, `ApuntarAbajo` ~25° al piso).
- Corrección 2026-12-07, vigésima ronda — robar y manejar autos (Alain: «que pueda robar un auto y conducir con animación realista»). Adelanta Tasks 21 y 25 en local, sin red:
  - E sobre un auto de tráfico detenido o lento (< 6 m/s): «Robar auto». `DrivableCar` (Alarma.Vehicles, IInteractable) le pide al piloto automático que ceda (`IVehicleAutopilot`, `TrafficCar.HandOver`: suelta cruce y visita) y pasa a física real: cuatro `WheelCollider`, tracción y dirección delanteras, freno de mano atrás, caja levantada del piso, centro de masa bajo. Ajustes en `CarDrivingSettings` (Data/Vehicles/Conduccion.asset). Al volver a la reserva del tráfico todo vuelve a como estaba.
  - Secuencia (`ReviewCarjack`, ICarUser): se para junto a la puerta del conductor, toma la manija y abre (la puerta gira 62°), agarra al conductor del pecho con las dos manos y lo saca dando un paso atrás, entra agachado bajo el techo girando al frente, cierra con la mano de la puerta y toma el volante. E casi detenido (< 2 m/s): abre, sale agachado, se da vuelta y cierra.
  - Conductor (`CarjackedDriver`, ICarOccupant): su cuerpo de peatón sale arrastrado del asiento, volcado hacia el ladrón, huye corriendo 32 m y a los 3 s denuncia el robo (CrimeReportChannel → estrellas). Solo se roban los autos cuyo conductor tiene cuerpo de peatón; patrullas no.
  - Postura (`ReviewCarPose`, orden 97): cadera al asiento, piernas con IK al piso de la cabina, manos a las diez y diez en el volante, girando con la dirección (el volante del modelo también gira); alcanzar con una mano para la manija y el conductor.
  - Manejo: W/S acelerar, frenar y reversa; A/D girar (menos ángulo a más velocidad); Espacio freno de mano. Cámara (`ReviewCamera.Vehicle`): más lejos y alta, ignora el propio auto y vuelve sola detrás del auto a 1,2 s sin mover el ratón. Mientras está en el auto no usa objetos ni inventario.
  - Versión `ciudad25-221`.
  - Prueba de Alain: la policía no lo veía dentro del auto. Causa: la caja de colisión del auto cortaba la línea de vista al pecho del conductor. `SightLine.Clear` (Alarma.Core.Sensing) ignora el collider que envuelve al objetivo (adentro o a menos de 35 cm: se lo ve por los vidrios); lo usan los agentes a pie y las patrullas. Las balas que pegan en esa carrocería hieren al conductor con el 60 % del daño (`PoliceSidearm.Fire` recibe a quién apunta).
- Limpieza 2026-12-07 (Alain: «elimina el pasto agregado aparte y los archivos que hacen pesado el juego»): se quitaron las matas de pasto con viento (`City25Grass`, `CityGrass.fbx`, `grass.json`); el césped pintado del suelo sigue. Generador `ciudad25-222`. Se sacaron de `Assets` a `C:\Users\Alain\Atraco3D_Respaldo_pesado` (2,5 GB, sin borrar): ciudades viejas `Generated/Ciudad2km` y `Ciudad15km`, la revisión CC5 `Generated/CC5Review` (no la usa el generador actual), `_Recovery` y los respaldos de escena salvo los 3 últimos. `Assets` bajó de 4,3 a 1,9 GB. Después se borraron los scripts CC5 que nadie llamaba (`CityCc5Clothes`, `CityCc5Locomotion`, `CityCc5Mixamo`, `CityCc5Playtest`, `CivilRiceReviewBuilder`, `CivilRiceReview`, `CivilRiceThumbGrip`) y `ReviewCharacterView.UsePrimaryAppearance`.

- Plan aprobado 2026-12-07 (Alain: «Sí, empieza»): rondas 21 tráfico en pánico, 22 minimarket (botón de pánico), 23 gasolinera robable, 24 supermercado (caja fuerte con llave del gerente), 25 joyería (vidrio blindado, láseres, persiana), 26 banco (tarjeta, bóveda con código o taladro, botón silencioso).
- Ronda 21 — tráfico en pánico (pendiente de prueba): `TrafficPanic` (Alarma.Traffic) en cada auto civil escucha el canal de ruido; un disparo o explosión a menos de 45 m (y dentro de lo que se oye) pone al auto en pánico 14 s: `TrafficCar.Panicked` va 40 % más rápido, acelera 80 % más, se pega más al de adelante y no espera la luz ni el turno (entra al cruce solo si está libre, como la patrulla). Bocina de dos tonos generada por código, seguida si está atascado. Atascado 2,5 s a menos de 16 m de los disparos, el 60 % de los conductores baja solo (`CarjackedDriver.Abandon`), deja la puerta abierta y huye; el auto queda frenado y se puede tomar con «Subir al auto». Ajustes en `Data/Vehicles/PanicoTrafico.asset`. Las patrullas no entran en pánico. No adelantan ni cambian de carril (el tráfico no tiene carriles paralelos). Generador `ciudad25-223`.
  - Prueba de Alain: la pistola no tenía animación de recarga visible (la mano izquierda nunca soltaba el arma). `ReloadMotion` ahora lleva la mano izquierda a la cintura, saca un cargador nuevo (copia de la pieza `Magazine` en la palma), lo sube a la empuñadura, lo empuja adentro, toma la corredera y tira de ella. `ActionPose` suma `LeftOnItem`/`LeftOnItemWeight` (punto del arma), `Pouch` (cintura) y `LeftHeld` (objeto en la palma); `HeldItemView` los aplica con el IK de la mano izquierda. Sirve también para el rifle; la escopeta sigue igual (sin cargador).
  - Prueba de Alain con lámina de referencia: el policía apuntando tenía los brazos cruzados frente a la cadera (sobre todo al apuntar al jugador en el piso). `PoliceHumanoidPoses.Aim`: brazo derecho estirado al 95 % hacia el blanco (al frente; 25° abajo para el tendido), mano de canto empuñando (dedos adelante-abajo, palma adentro) y brazo izquierdo relajado al costado, como la lámina. Sacar el arma mezcla en 0,3 s. Generador `ciudad25-224`.
  - Recarga del jugador (segunda prueba de Alain: «las manos siguen abajo»): la recarga bajaba el arma 7 cm desde la postura de cintura. Ahora sube al «espacio de trabajo» frente al pecho (+17 cm, cañón algo arriba, culata hacia la izquierda), con portacargadores adelante a la izquierda del cinturón; técnica tomada de guías de recarga rápida.
  - Arresto y cárcel (Alain: arresto lento, cárcel de 10 s, estrellas y policías siguen al salir): `ArrestSeconds` de la policía 4 → 1,5 s encañonándolo; condena de 10 s que cuenta desde la celda (`PlayerHealth.BeginSentence`). El arresto cierra el caso (`PoliceDispatcher.OnArrested`, evento `PoliceOfficer.Arrested`): estrellas a cero, no salen más autos, los agentes se retiran sin perseguir (`StandDown`, `LeaveState(caseClosed)`) y las alertas de los locales vuelven a la calma. Una denuncia que llega con todos presos no abre otro caso. Agentes por estrella 0/2/4/6/8/10 (antes 0/4/6/8/10/12), máximo 10 (`Data/Police/Policia.asset`).
  - Robar autos (Alain: no puede subir ni robar; quiere pararse delante de uno en marcha): solo 12 de 21 modelos civiles tenían `DrivableCar` (pickups, SUV y vans quedaban fuera por el tamaño de la bahía de servicio). Ahora todo auto civil con puerta, asiento, volante y piso de cabina (`City25Traffic.HasParts`) lleva conductor, `CarjackedDriver` y `DrivableCar`. `TrafficCar` frena ante el jugador y se queda frenado mientras este siga a 3 m de la carrocería (`HeldByPlayer`), para que pueda llegar a la puerta; patrullas y autos con sirena no esperan. Robo con el auto a menos de 1,5 m/s (antes 6); en marcha el aviso dice «Párate delante para que frene». Si el jugador sube a un auto (colisionador apagado), deja de esperarlo. Constructor `ciudad25-225`.
  - Entrar al auto como en los juegos de mundo abierto (Alain: revisar la animación de robar, entrar y manejar): antes, al presionar E el jugador se deslizaba 0,3 s hasta la puerta (`AlignTo`), aunque estuviera delante del auto o del otro lado: se trababa contra la carrocería y abría la puerta o se sentaba desde lejos. Ahora `ReviewCarjack.PlanRoute` arma un camino por las esquinas de la carrocería (`DrivableCar.BodyLocal`, 0,6 m de margen) y el jugador camina, o corre si está a más de 3,5 m, con su animación de pasos (`ReviewPlayerMotor.Guide`); en la puerta se acomoda, abre, saca al conductor, entra y cierra. Si algo lo traba más de 6 s se acomoda igual.
  - Robar en carrera y huida con susto (Alain: robar corriendo o caminando, cuerpo y brazos correctos, el conductor debe salir corriendo asustado): si el jugador venía corriendo al presionar E, sigue corriendo alrededor del auto y frena caminando a 1,2 m de la puerta. El conductor sacado (o que abandona por disparos) se da vuelta y huye a 4,2 m/s con el clip de correr: antes la marcha nativa de los peatones (`CivilianLocomotion`) solo caminaba, limitada a 2,2 m/s, y el Animator usaba el clip de caminar acelerado. `PedestrianPresentation` usa la carrera (`CivilianLocomotion.Travel` o el umbral 3,6 m/s del Blend Tree) desde 2,6 m/s. Pendiente de decidir: clips reales CC0 de la Universal Animation Library (`Driving_Loop`, `Sitting_Enter`, `Sitting_Exit`, `Interact`) para entrar, manejar y salir, en lugar de la postura por IK.
  - Animación de autos con clips reales (Alain aprobó usar la Universal Animation Library CC0): `retarget_ual_clips.py` suma `Interact` → «AbrirPuerta» y `Driving_Loop` → «Manejar» (14 clips; la revisión usa `Cast/Police_Male.fbx` si falta el civil). Capturas en `docs/Capturas/auto_*.png`, aprobadas por Alain el 2026-12-07 (falta la prueba en el juego). `CarRideAnimatorAssets` agrega al Animator de cada protagonista la capa «Vehículo» (parámetros `Vehiculo` y `VehiculoTiempo`; abrir, sentarse y bajarse siguen el avance del paso, manejar se repite). `CarRideAnimator` es el único componente que la cambia, leyendo `ICarRidePose` de `ReviewCarjack`; `ReviewHumanoidVisual` copia esa capa al cuerpo visible como cuerpo entero y `ReviewCarPose` solo ajusta cadera, piernas y manos al auto. Constructor `ciudad25-226`.
  - Quién llama a la policía (Alain: disparó en su escondite y vino la policía; al disparar al guardia la policía llega sola; solo deben avisar los testigos con celular, el personal de los locales, o la cámara cuando un trabajador da la alarma): el guardia caído ya no avisa por radio. Un peatón que solo oye un disparo (tras una pared, como en el escondite) huye; graba y llama solo si ve al tirador (`NpcReactions.SeesThreat`). La cámara ya no denuncia: publica en `CameraSightingChannel` (nuevo, `Data/Eventos/Camaras`) y avisa en pantalla «Te grabó una cámara»; el personal del local que esté tranquilo a menos de 25 m de la cámara (`StaffAlarm`, nuevo) aprieta la alarma a los 4 s (fuente Alarm). Si se asusta antes, su doble llama por su cuenta si puede. Una sola alarma por hecho (`TryAnswer`). `CrimeReportSource` queda en Witness y Alarm. Sigue automática la alarma por romper una vitrina (`DisplayCase`). Constructor `ciudad25-227`.
  - Llamada de testigos y clientes en los negocios (Alain: la llamada debe tardar de 8 a 10 s; los NPC deben ir más seguido a los negocios): `NpcReactionSettings.CallSeconds` pasa a un rango (8–10 s, antes 6 s fijo; Alain lo cambió después a 5–6 s) y cada testigo toma su propio tiempo al aparecer. Visitas: hasta 50 peatones visitando locales a la vez (antes 36); cada local quiere 3–6 clientes adentro (antes 2–5) y empieza con 3, o 4 si tiene mesas (antes 2 o 3); después de una visita el peatón vuelve a buscar otro local a los 10–18 s (antes 22–35 s), y si una visita se cancela, a los 4–8 s (antes 8–16 s). Constructor `ciudad25-228`.
  - Imagen y vida en pantalla (Alain: se ve cortado y tosco aun maximizado; mover la vida y mejorar su diseño): el recorte venía del Game view con escala 1,1× (agranda la imagen y corta los bordes, también el HUD de la derecha): se usa 1× o «Play Maximized». Antialiasing MSAA 4× en `Settings/PC_RPAsset.asset` (estaba apagado, bordes dentados). La vida pasa a una tarjeta arriba a la izquierda (`HealthView`): borde, fondo translúcido, franja y corazón del color de la vida (verde → ámbar → rojo), número grande y barra con brillo, marcas y franja de pérdida. La columna de la derecha sube la policía y los avisos al quitar la vida (`HudLayout`).
  - Autos estacionados libres (Alain: también se debe poder entrar a un auto estacionado, con la burbuja redonda E en la puerta y la misma animación): `City25Kit.MakeParked` arma cada auto estacionado con el modelo con puertas (`Vehicles/Fuel`), deja sueltas la puerta del conductor, las 4 ruedas, el volante, el piso de la cabina y las marcas de asiento, junta el resto por material y le agrega `Rigidbody` cinemático, capa 28 y `DrivableCar` sin conductor. `DrivableCar` muestra «Entrar al auto» si no tiene piloto automático; al tomarlo lo saca de su sector de ciudad para que no se apague al alejarse. Revisión: las piezas sueltas (puerta con espejo, ruedas, volante) también llevan las luces apagadas. Constructor `ciudad25-230`.
  - Camioneta del escondite (Alain: un auto en el garaje del escondite, negro, tipo camioneta, para ir solo o en equipo de 4): SUV de cuatro puertas (`Car_SUV`) negra (paleta `Data/Vehicles/CamionetaEscondite`), auto libre con E, guardada mirando a la calle y corrida 0,3 m hacia el tabique para dejar un pasillo del lado del conductor (`City25HideoutCar`); sus mallas llevan su propio nombre para no pisar las de la SUV estacionada. El garaje no alcanzaba (5,0 m para 5,03 m): `build_hideout.py` lo alarga 0,4 m hacia el fondo (`GARAGE_REAR = F + 2.00`) y se regeneró `Local_Escondite.fbx`; captura `docs/Capturas/escondite_camioneta_garaje.png`. `VehicleGateOpener` (nuevo) abre sola la persiana cuando un auto manejado está a menos de 6 m, porque al volante la E sirve para bajarse. Subir de acompañante o atrás llega con la red del equipo (Task 02). Constructor `ciudad25-231`.
  - Caminata más natural (Alain: jugador y NPC caminan rígidos y con ritmo raro; quiere algo realista tipo mundo abierto): `CityCivilianWalk` conservaba poco de la captura UAL. Ahora el torso conserva 55 % (NPC) / 75 % (jugador) de su movimiento (antes 28/54 %, tope ±2,5° → −4…6°), la cadera 30/40 % (antes 10/22 %), las clavículas 40/50 % (antes 16/29 %); los NPC también giran los hombros contra el paso (−7°, jugador −8°); el arco de las manos sube a 28/30 % del brazo con menos compresión y el codo va más flexionado (NPC 13–26°). Ritmo: el clip se grabó a ~1,0 m/s y los peatones lo usaban a 1,4 (piernas 35 % más rápidas); caminar queda en 1,3 m/s para peatones, testigos y jugador, 1,35 guardias y 1,4 policías (`SidewalkWalker`, `ReaccionesCiviles`, `Guardias`, `Policia`, `CityHeistCast`). Constructor `ciudad25-232`.
  - Autos estacionados sin ruedas (Alain lo vio al salir del escondite): `MakeParked` armaba el auto desde una instancia del prefab del modelo y Unity no deja sacar hijos de una instancia, así que la puerta, las ruedas, el volante y las marcas de asiento se borraban con el modelo (y `DrivableCar` quedaba sin piezas). Ahora usa una copia suelta (`Object.Instantiate`) y el constructor se detiene con un mensaje claro si alguna pieza no sobrevive (`ParkedDriveParts.Survived`). Afectaba también a la camioneta del escondite. Constructor `ciudad25-233`.
  - Cuerpo invisible al subir al auto, burbuja al manejar y cámara (Alain: «al subir al auto parece invisible, luego aparece de arriba y entra»; al manejar seguía la burbuja «Entrar al auto»): medido en el juego, la cadera visible quedaba a 45–80 m de altura durante los clips de auto. `ClipRemapper` copiaba la cadera y los pies en metros, pero el esqueleto de los protagonistas se importa con escala ×100 en la raíz del modelo; ahora convierte esas posiciones a las unidades de cada personaje (escala de la cadena de «Root» con el clip puesto en su propio modelo). Arregla los 4 clips de auto y también los de uso de objetos de cuerpo entero (68 clips, ×0,01). Medido después: desplazamiento de cadera entre −0,39 y +0,02 m; se ve abrir la puerta, entrar, manejar con las manos al volante y bajarse. `ReviewInteraction` limpia la burbuja al desactivarse (al manejar). `ReviewCamera` ignora el auto que se maneja (su choque metía la cámara en la cabeza). `ShopAlert.OnDisable` ya no falla en locales que nunca se activaron. Constructor `ciudad25-237`.
  - Atracos por etapas, entrega 1: economía de la banda (diseño `docs/2026-12-08-atracos-por-etapas-design.md`, plan `docs/2026-12-08-entrega1-economia-plan.md`). El botín de la bolsa recuerda de qué local salió y si el golpe siguió limpio (`LootLedger`, `HeistPlace`, `HeistRecord`). Un reducidor en la acera a 55 m de la guarida (marcado en el mapa; se puede viajar a él) compra el botín (no con estrellas de búsqueda); golpe limpio suma bono (25 % chicos, 30 % supermercado, 40 % joyería, 60 % banco) y vender abre niveles de la tienda (`EconomySettings`). Tienda de la banda en el tablero «EL GOLPE» (`StoreTerminal`, `StoreScreen`, catálogo `Data/Economy/CatalogoTienda.asset`, 15 productos en 3 niveles). Dinero «BANDA $X» en el HUD. Guardado local (`BandSave`, `alarma_banda.json`): al vender, comprar, pagar fianza y entrar a la guarida; «Nueva partida» en la pausa lo borra. Arresto: pierde el botín y la banda paga la fianza con lo que tenga, sin deudas. 24 pruebas EditMode nuevas (64/64). Probado en vivo: tienda, compra, guardado al reiniciar, «Nueva partida» y reducidor en el mapa; falta probar en vivo la venta y la fianza con dinero. Constructor `ciudad25-239`.
  - Menú de inicio (Alain: menú para iniciar con «Jugar online» y animación de fondo; eligió el camino A): al empezar, la ciudad viva queda de fondo y la cámara del juego recorre 6 planos lentos cerca de la guarida (vista amplia, locales cercanos sin paredes delante, frente de la guarida) con fundido a negro entre planos (`MenuFlyover`, `FlyoverTimeline`, `City25MainMenu` elige ángulos despejados con física). Botones Jugar, Jugar online, Opciones (la página de opciones de la pausa) y Salir (`MainMenuScreen`). «Jugar online» abre crear sala y unirse con código de 6 letras o números (`JoinCode`); avisa que el online todavía no está disponible hasta la Task 02, que se conectará a `HostRequested` / `JoinRequested`. «Jugar» devuelve la cámara al jugador y el HUD. 3 pruebas EditMode nuevas (67/67). Constructor `ciudad25-241`.
  - Clonar y jugar (Alain: que el ingeniero pueda clonar el repo y probar): civiles, policías y guardias pasan de Renderpeople (licencia sin redistribución) a Microsoft Rocketbox (MIT), todo dentro del repositorio. 12 civiles (6 mujeres, 6 hombres, 3 variantes con lentes o gorra), policía de patrulla `Police_Male_03`, táctico `Police_Male_06` y guardia `Security_Male_01` con su uniforme modelado (`CityRocketboxCast`, `CityUniformMarkers` marca agarre, aro de la porra y pecho). Preparación reproducible con `Art/BlenderScripts/prepare_rocketbox_cast.py`. La marcha horneada vive en `Art/Characters/Locomotion`. Los empleados de los locales conservan su ropa y llevan credencial, delantal y cofia. Constructor `ciudad25-242`.
  - Atropello (Alain: el auto debe derribar a NPC y policías): `CarImpact` en todos los autos manejables; mientras un jugador maneja, las personas que toca la carrocería reciben daño por velocidad vía `IDamageable` (desde 2,5 m/s; 18 de daño por m/s). Civiles caen muertos; guardias y policías pierden vida y caen al llegar a cero; el golpe cuenta como delito del conductor. Guía para bajar sonidos CC0 de Freesound en `docs/SONIDOS-Freesound.md` (pendiente de que Alain los descargue).

## Ronda de mejora general: herramientas, inventario, policía, tutorial, misiones y sonido — 2026-12-08 (pendiente de prueba)
Pedido de Alain: mejorar jugabilidad, animaciones y diseño; corregir bugs; tutorial claro; corregir la policía y el encuentro con el jugador; herramientas e inventario; sonidos. Constructor `ciudad25-243` (hay que regenerar con «Crear y probar juego»).
- Bugs de herramientas (prometían cosas que no hacían): EMP y tablet ahora apagan cámaras (30 s / 45 s; `SecurityCamera` es `IItemTarget` con una esfera trigger), la granada aturdidora aturde a civiles, guardias y policías (`StunnedState`, `GuardStunnedState`: caen, quedan 5 s y se levantan con su clip), el táser también sirve contra guardias y policías, el humo tapa la vista de cámaras, testigos, guardias y policías (`SmokeScreens`; el sonido sigue oyéndose), la ganzúa abre cajas registradoras y vitrinas sin ruido y el gancho sube a azoteas (`GrappleAction` nueva, tipo `grapple` en `item_actions.json` y `make_item_actions.py`; `ReviewPlayerMotor.Hoist`). Cada granada afecta una sola vez a cada objetivo.
- Cada objeto tiene «Cómo se usa» (`ItemDefinition.Usage`, en los assets) y el inventario lo muestra con la descripción (`ItemGuide`).
- Inventario: E frente a caja, vitrina o caja fuerte saca la bolsa sola (antes había que equiparla a mano; `ReviewInteraction.RefusedPress`, `Inventory.Draw`). Los consumibles se rellenan desde la mochila al gastarse, equipar el mismo objeto junta pilas, la rueda salta espacios vacíos, doble clic equipa en el mejor espacio (`QuickEquip`) y los errores dicen para qué es cada espacio. 5 pruebas EditMode nuevas de inventario y 1 de humo.
- Policía y encuentro: al ver al sospechoso da la voz de alto (`ConfrontState`, silbato y aviso «¡Alto, policía!») y espera `WarnSeconds` (3,5 s) sin disparar. Solo dispara si el sospechoso está armado o le disparó (`Hostile`); a uno desarmado lo persigue y lo reduce cuerpo a cuerpo. X rinde al jugador (`LifeState.Surrendered`, manos en alto con IK en `ReviewSurrender`): lo encañonan y lo arrestan sin disparos (fianza). X o moverse lo levanta.
- Tutorial (`ReviewTutorial`, `TutorialPanel`): 11 pasos la primera partida (qué es el juego, moverse, agacharse, mapa, equipo, apuntar, inventario, robar, policía, vender, ayuda); cada paso se cumple haciéndolo; Enter sigue o salta, Retroceso sale. «Cómo jugar (tutorial)» en el menú de inicio lo repite. H abre la tarjeta de controles (`ControlsHelpView`).
- Misiones claras (`ReviewHeistObjectives`, `ObjectiveView`): tarjeta bajo la vida con la misión actual y sus teclas (robar → escapar → vender → comprar; derribado, rendido o preso).
- Sonido (`Alarma.Audio`): `GameAudio` (Object Pool de fuentes 3D) escucha el bus `GameSounds` y los canales de ruido, alerta y búsqueda. Disparos y explosiones de cualquiera, roturas, vidrio, campana de alarma en el local mientras dura, caja registradora, venta, recarga, sin balas, daño, golpes, silbato, EMP, humo, táser, gancho, pasos, clics de menú, motor del auto robado (tono según velocidad), aviso de estrella, fondo de ciudad y música de persecución con estrellas. Todo sintetizado por código (`ProceduralSounds`), sin archivos descargados; `Data/Audio/Sonidos.asset` permite reemplazar cada uno por un archivo CC0.

## Segunda ronda: animaciones, lógica, dificultad y textos de ayuda — 2026-12-08 (pendiente de prueba)
Pedido de Alain: animaciones más realistas, mejor lógica de cada sistema, niveles de dificultad, textos que digan qué hace cada cosa y para qué sirve cada herramienta, y pruebas en su PC. Constructor `ciudad25-246`.
- Pruebas en el PC: puente de editor (`Core/Editor/DevBridge`, solo editor) que refresca, corre pruebas, entra a Play, simula teclado y ratón, saca capturas y lee valores. 73/73 pruebas EditMode.
- Dificultad (`DifficultyLevel`, `DifficultySelection`, `Data/Dificultad/`): Fácil, Normal y Difícil en el menú de inicio, guardada entre partidas. Cambia el daño recibido, la demora y la cantidad de policías, la espera antes de disparar, cuánto obedece un guardia encañonado y el pago del reducidor.
- Guardias: encañonado de cerca levanta las manos (`GuardComplyState`); así se le pueden poner bridas (`GuardTiedState`, 120 s). Si solo te vio sospechoso y guardas el arma (o sueltas la bolsa), te deja ir a los 2 s; si lo atacaste, robaste o le apuntaste, sigue. Daño de porra 18 → 12.
- Textos: mirar a algo (caja, vitrina, caja fuerte, cámara, guardia, policía, civil, reducidor) muestra una tarjeta con qué es y con qué herramienta se resuelve (`IDescribable`, `TargetInfoView`). Al cambiar de objeto, una línea sobre la barra dice para qué sirve (`ItemHintView`, campo «Sirve con» en los 16 objetos). Leyenda del mapa con qué se hace en cada lugar.
- Bugs: la termita no abría la caja fuerte (ahora sí, con explosión), vida 0 en la celda, tarjeta de misión desbordada, «Reducidor» repetido en el mapa, leyenda que prometía disfraz y distraer a la policía (no existen), error «Conductor a pie» al apagar un sector de tráfico, E rechazada mientras sale la bolsa ahora sigue sola.
- Animaciones: brazos que se balancean al caminar contra la pierna, codos algo doblados, agachado más bajo y natural con brazos adelante (`ReviewArmSwing`, `ReviewCrouchPose`); manos en alto y amarradas del guardia (`GuardHandsUp`).
- Prueba de Alain (inventario, tutorial, pasos): no se podía arrastrar del equipo a la barra y los espacios tenían tipo fijo. Ahora los 5 espacios de la barra son libres (`InventoryRules`, asset `Data/Items/InventoryRules.asset`; cambia la regla del GDD 8.2 por pedido de Alain) y cualquier objeto se arrastra entre barra y mochila: intercambia o junta pilas, y el objeto en la mano lo sigue (`Inventory.Move`, `ItemDragCell`, ícono que sigue al puntero en `InventoryScreen`). Tutorial rediseñado: progreso por segmentos, título que dice la acción, una frase corta con lo importante resaltado y teclas dibujadas como teclas reales (`KeyCaps`, también en la tarjeta de controles H); se oculta mientras hay mapa, inventario o controles abiertos. Pasos: el sonido sintetizado era un chasquido de ruido sin ataque (sonaba a disparo); ahora es talón y punta con golpe grave sordo y roce de suela opaco (`ProceduralSounds.Footstep`). 75/75 pruebas EditMode.
- Persecución estilo mundo abierto (Alain: la policía tarda, debe alarmarse al robar un auto, buscarte y encontrarte, y poder perderla después del atraco): `WantedSearch` (nuevo) junta lo que ven agentes y patrullas. Si te ven, la zona de búsqueda y los refuerzos te siguen (`PoliceDispatcher.Track`); si no, la zona queda donde te vieron por última vez (al empezar, donde fue la denuncia) y los agentes la revisan sin retirarse (`PoliceOfficer.CaseOpen`). Fuera de la zona y sin que te vean durante `EvadeSeconds` (10/15/20/28/35 s según estrellas) pierdes a la policía; escondido dentro avanza al 35 %. Al perderla: cero estrellas, agentes y patrullas se retiran (`EndSearch`) y aviso «¡Perdiste a la policía!» / «¡Atraco logrado!» si llevas botín. `PoliceWitness` (nuevo): la policía denuncia sola si oye un disparo tuyo a menos de 55 m (2 estrellas), ve un grito de delito a menos de 35 m (1) o una patrulla te ve con arma o bolsa (1). Robar un auto con conductor lo hace gritar (`CarjackedDriver`, ruido Scream): asusta a la gente y alerta a la policía cercana. Interfaz: círculo rojo en el minimapa, estrellas que parpadean con barra de huida y estado («TE ESTÁN VIENDO», «SAL DE LA ZONA ROJA», «PERDIÉNDOLOS · N s»), misión según la situación. Más rápida: patrulla nueva a 70 m (antes 90), 8 patrullas de ronda (antes 6), demora de la central en Normal 1,5 s (antes 3) y en Fácil 6 s (antes 8). Canal `Data/Eventos/ZonaDeBusqueda`. Constructor `ciudad25-247`.
- Choques, embestida policial, letras más grandes y verificación (Alain: choques realistas sin daño, policías que te chocan de costado, letras legibles a 1920 × 1080, inventario en los 5 espacios y objetos funcionales). Constructor `ciudad25-248`.
  - Choques entre autos (`CarCrash` en autos manejables, `CarShove` en todos): la física sola trataba al auto del tráfico como un muro y el jugador se clavaba. Ahora el golpe se reparte como entre dos autos de peso parecido: el chocado sale empujado y girando según dónde le dieron, frena por el roce y su conductor retoma el carril (`IVehicleStun` en `TrafficCar`); en cadena le pasa parte del golpe al siguiente. Acelerando pegado a un auto detenido, lo empuja despacio. Sonido de choque sintetizado (`SoundCue.Crash`) y sacudón de cámara según el lado. Sin daño.
  - Embestida PIT (`PatrolRam`, Alarma.Police): con estrellas y el sospechoso manejando a menos de 35 m, la patrulla en camino deja su carril, se pone a la par, golpea la cola del auto para hacerlo girar, se aparta y reintenta. Si el sospechoso se detiene, lo pierde o se traba, frena ahí y bajan los agentes. Probado en vivo: 2 embestidas en una persecución.
  - Letras: HUD 20 % más grande y pantallas completas 10 % (`MapUi.HudScale`, `MapUi.ScreenScale`), textos mínimos de 15–19 px, descripción del inventario sin cortes, leyenda del mapa más grande y la misión se oculta con la tarjeta de controles abierta.
  - Verificado en vivo: arrastre por los 5 espacios de la barra y entre barra y mochila; cada herramienta tiene objetivos en la ciudad (cortavidrios 9 vitrinas, ganzúa y palanca 20, tablet y EMP 28 cámaras, taladro y termita 4 cajas fuertes, aturdidora 121 personas). 75/75 pruebas EditMode.
- Estrellas graduales, botín asegurado en la guarida, teclas como botones y bugs de autos (Alain: pocas patrullas con 1–2 estrellas, bancos con más estrellas, el arresto pierde el botín, solo se cobra al llegar al escondite, ESC/F1 dibujadas como botones, verificar el robo de auto y el auto del garaje). Constructor `ciudad25-249`.
  - Estrellas por golpe (`HeistPlace.Heat`): si suena la alarma de un local del que salió botín, la búsqueda sube a minimarket 1, supermercado 2, joyería 3, banco 4. Una denuncia sola da 1 y muchas denuncias de un delito chico suben como mucho a 2 (`WantedTracker`). Agentes por estrella 2-3-5-7-10 y patrullas en servicio limitadas por estrella, contando las de ronda que se suman (`PolicePatrolTransport.Pursue`). Probado: minimarket 1★/2 agentes/1 patrulla, supermercado 2★/3/2, banco 4★/7/4.
  - Atraco exitoso: el reducidor cobra en la guarida (`Fence` sobre la zona de la casa); entrar con botín y sin estrellas paga a la banda, guarda y avisa por `HeistCompletedChannel` («¡ATRACO EXITOSO!»). El reducidor de la calle se quitó; un arresto antes de llegar confisca todo. Misión, tutorial, ayuda y mapa lo explican.
  - Teclas como botones dentro de cualquier texto (`InlineKeys`, «[Esc] Salir»): misión, avisos, fichas, barra, inventario, mapa, tienda, controles, pausa y personajes ([F1]…[F4]). Los avisos crecen con el texto.
  - Garaje de la guarida: el auto detrás de la persiana se tomaba a través de la pared y el jugador quedaba trabado 6 s y aparecía adentro. Ahora no se alcanza nada tras una pared (`ReviewInteraction.Reachable`), si se traba al caminar hacia la puerta se cancela, y la persiana abierta no se cierra mientras el jugador esté cerca (`VehicleGateOpener`). Probado: abre, camina, abre la puerta, entra con la animación y sale a la calle.
  - Robo de auto: el conductor ya no queda rendido en la puerta (su propio grito lo cambiaba por el doble de reacción) y su cuerpo no voltea el auto al salir (sin colisión mientras lo arrastran, `CarjackedDriver`). Probado: sale, huye corriendo, el ladrón entra y maneja.
  - Corregida una excepción por cuadro de `TrafficCar.Remaining` en patrullas desviadas al final de un carril. 74/74 pruebas EditMode (se quitó la del texto del reducidor de la calle).
  - Puñetazos y reto creciente (Alain: poder golpear a NPC, guardias y policías; cada atraco más difícil; mejor barra de vida y animaciones).
    - F: puñetazo (`ReviewMelee`, contrato `IStrikeable`): elige a la persona más cercana delante de la cámara, gira hacia ella, da un paso si está lejos y alterna jab y cross. Brazo con IK sobre el cuerpo visible: guardia arriba, torso que carga y puño estirado a la cara. Un civil cae aturdido al primer golpe; un guardia aguanta 3 seguidos y un policía 4 (`StrikeTally`, valores en `GuardSettings`/`PoliceSettings`); el guardia contraataca y el policía se vuelve hostil. Pegar hace ruido: los civiles cerca huyen y pueden denunciar.
    - Notoriedad de la banda (`Notoriety`, guardada con la banda): cada atraco exitoso la sube (niveles con 1, 2, 4, 6 y 9 atracos). Con cada nivel la policía manda más agentes (+15 %), despacha antes, los golpes dan estrellas extra desde el nivel 2 y el reducidor paga más (+12 %). Se ve junto al dinero de la banda y en el aviso de atraco exitoso; la misión propone el reto siguiente (minimarket → supermercado → joyería → banco).
    - Barra de vida: baja suave, destella en blanco y la tarjeta se sacude con el golpe, el corazón late más rápido con poca vida y el número muestra «/100».
    - Fichas de guardia, policía y civil y controles (ayuda y pausa) explican [F]. 78/78 pruebas EditMode (notoriedad, guardado y aguante).
  - Empezar de cero, tienda por etapas y policía más intensa (Alain: sin pistola ni bolsa al empezar, $1.000; tienda por categorías de robo; cuaderno en la mesa; la policía tardaba y no iba hacia él; muchas marcas con pocas estrellas; conos de visión en el radar; embestir y cortar el paso con más estrellas).
    - Banda nueva: $1.000 (`EconomySettings.StartingMoney`), sin equipo (`ItemAssets.StartingItems` vacío) y sin bolsa (`LootBag.startsOwned` falso). Bolsa $150 y pistola $500 en el tablero; lo comprado va a la barra rápida y se guarda. Sin bolsa, la misión y el HUD dicen dónde comprarla.
    - `HeistGuide` (`Data/Economy/GuiaDeAtracos.asset`): etapas minimarket ★ → supermercado ★★ → joyería ★★★ → banco ★★★★, con cómo se roba, qué hace la policía y qué comprar. La tienda agrupa sus productos por etapa; el cuaderno nuevo de la mesa (`build_hideout.py`, pieza `Notebook`) abre la guía con [E], una hoja por etapa.
    - Policía: las patrullas en camino corrigen el rumbo al último lugar donde lo vieron (cada 2 s); salen de 180 m como máximo. En el radar solo las que vienen por él o lo ven; con 3★ o más también las cercanas.
    - Conos de visión (`IVisionCone`) en agentes (130°, de muy cerca lo notan igual) y patrullas (120° desde el parabrisas): el minimapa y el mapa dibujan el cono, claro mientras buscan y rojo cuando lo ven.
    - Con 3★: le cortan el paso (apuntan adonde va a estar), lo embisten si maneja y dan menos tiempo tras el «¡Alto!»; con 4★ embisten desde más lejos, más fuerte y más seguido.
    - Puente de pruebas: `button:texto` pulsa botones de la interfaz y `invoke` alcanza ScriptableObjects. 80/80 pruebas EditMode.
  - Pelea a puños realista y agacharse con clips reales (Alain: golpear con clic izquierdo y ponerse en guardia con clic derecho; de cerca, el NPC retrocede y huye o contraataca; varios golpes; corregir la C).
    - Jugador (`ReviewMelee`, contrato `IMeleePose`): solo con las manos vacías. Clic derecho: guardia (para el 75 % del daño de frente). Clic izquierdo: combinación jab → cross → gancho → uppercut si se encadena en 0,7 s; da un paso hacia la persona si está a menos de 1,6 m. Jab y cross son clips UAL en la capa Combate (`MeleeAnimator`); gancho y uppercut son esos clips con el brazo guiado por IK. Al recibir un golpe retrocede, la cámara se sacude y se ve el clip `Hit_Head` o `Hit_Chest` según la altura. Se quitó la F.
    - Civiles (`NpcReactions`): cada golpe los hace retroceder con el clip real (`Golpeado`/`GolpeadoCabeza`); la suma de golpes seguidos (`PunchToughness` 2,6) los tumba. Al primero deciden: 40 % se defiende (`Fighting`: se acerca, guardia, jab o cross cada 0,9–1,6 s que daña al jugador; huye si sacas un arma, te alejas o pasan 14 s), el resto huye. El personal en su puesto nunca pelea. Poses horneadas desde `Alarma_Pelea_UAL.fbx` (Humanoid) en `UalFightClips`.
    - Agacharse (C): capa Agachado con los clips UAL `Crouch_Idle_Loop` y `Crouch_Fwd_Loop` mezclados por la velocidad (`CrouchAnimator`); se quitó la pose procedural de piernas y cadera. `ReviewCrouchPose` solo baja la cámara.
    - Constructor de capas `PlayerBodyLayerAssets`; puente de pruebas: `near:Tipo~nombre:metros` y `set:Tipo.Propiedad:valor`.
  - Inventario, testigos, atropellos y caminata (Alain: arrastrar la pistola y la bolsa de la mochila a los números 1 a 5; sacar el arma no asusta, apuntar sí; aviso de la llamada a los 5 s; el auto no mataba al policía; los autos en pánico deben poder atropellar al jugador; caminata poco natural y lenta).
    - Inventario (Tab): el lienzo no tenía `GraphicRaycaster`, así que el ratón no llegaba a las celdas (ni arrastre ni clic). Lo comprado va a la mochila (antes se colocaba solo en la barra). El guardado recuerda el número de la barra de cada objeto (`BandSave.slots`, `Inventory.Layout`/`Place`) y se guarda al cerrar el inventario.
    - Testigos: sacar el arma no asusta a nadie (comprobado en Play); apuntarle a alguien o disparar hace que griten, graben y llamen. La llamada dura 5 s (`CallSeconds`) y el aviso dice «Un ciudadano llamó a la policía.».
    - Atropello (`CarImpact`): el golpe entra al pecho (antes a las piernas, con menos daño) y crece con la velocidad (a 15 km/h unos 55 de vida, sobre 21 km/h mata a un policía). Si sobrevive, cae igual (`IStrikeable`). Los autos del tráfico en pánico no frenan por la gente (`TrafficCar.Reckless`, contrato `IRecklessDriver`) y atropellan a civiles y al jugador.
    - Caminata: marcha UAL `Walk_Formal_Loop` (erguida) en lugar de `Walk_Loop` (inclinada, rodillas dobladas) en `LocomocionHumanoid.json`; `bake_renderpeople_locomotion.py` conserva la carrera ya horneada si falta el FBX de Mixamo. Caminar 1,65 m/s (antes 1,30) y correr 5,6 m/s (antes 4,45).
    - Puente de pruebas: `uidrag` usa el raycast real de la interfaz; nuevos `report` (denuncia) y `place:Tipo@x,z|Otro@x,z|m`. 81/81 pruebas EditMode.
  - Pelea, segunda vuelta (Alain, sin pruebas automáticas: él las prueba).
    - Golpe del NPC de frente: el clip UAL pega con el cuerpo de perfil; al hornearlo (`UalFightClips.PunchTurn`) se gira la cadera para que el puño vaya hacia adelante, donde el civil mira al jugador. También la guardia.
    - NPC en guardia: si el jugador se le planta de cerca en guardia (`IProvokable`, desde `ReviewMelee`), el que se defiende se pone en guardia y pelea; el resto se aleja. Ya cerca se acerca en guardia, no caminando derecho.
    - Guardia del jugador al moverse: brazos y torso de la pelea, piernas de la marcha (`ReviewHumanoidVisual.FightLegsWeight`): los pies dan pasos.
    - Pelea a puños denunciada: `CrimeReportSource.Fight`, máximo 1 estrella (una sola patrulla) aunque llamen muchos testigos.
    - Desplazarse en guardia (Alain): el jugador en guardia mira hacia la cámara como al apuntar (`ReviewPlayerMotor.GuardFacing`) y se mueve en cualquier dirección más despacio. Hacia atrás la marcha se reproduce al revés; de costado o en diagonal las piernas giran hacia donde va (hasta 70°) y la columna compensa para que la guardia siga al frente (`ReviewHumanoidVisual.StepDirection`/`TwistLegs`, también al apuntar). Los NPC en guardia que se mueven caminan con las piernas y mantienen la guardia arriba (`CivilianLocomotion.SampleUpper`).
    - Caminata realista (Alain): `Standard Walk` de Mixamo (`Generated/CC5Review/Caminata_Mixamo.fbx`, fuera de Git) reemplaza `Walk_Formal_Loop` en `LocomocionHumanoid.json`; la usan jugador y civiles. NPC peleando: golpe girado según el frente real de los hombros, guardia caminando sin encorvarse, siempre de frente al rival (`NpcFleeMotor.FaceTarget`) y solo pega con el rival delante y a un brazo.
    - Mixamo, segunda descarga (Alain): carrera `Running`; pelea (guardia de boxeo, jab, cross, gancho, golpe al cuerpo y a la cabeza) para jugador y civiles; posturas con pistola y con arma larga (lista y apuntando) en la capa nueva «Armas» (`WeaponPostureAnimator`, `IWeaponPosture` en `ItemUser`), con las manos todavía por IK sobre el arma. Gancho del jugador con clip real (`MeleePose.Hook`). FBX fuera de Git; sin ellos se usan los clips UAL.
    - Verificación de esqueleto (Alain, 2026-12-09): medidor `stretch:` del puente (13 segmentos por humanoide: brazos, piernas, columna, cuello, hombros, cadera). En juego, 166–209 humanoides (jugador y NPC caminando, corriendo, en guardia, golpeando, con pistola y peleando) sin ningún segmento fuera de ±2 %. El clip de guardia convertido coincide con el de Mixamo (manos, pies y cabeza). Corregido: al moverse de costado en guardia o apuntando, la cintura se retorcía; ahora la columna reparte el giro, el pecho conserva la dirección y las piernas giran hasta 50° (antes 70°). `set:` del puente acepta Vector2 para mover al jugador sin teclado.
    - Clips de Mixamo visibles (Alain: «la caminata sigue igual… los puñetes siguen lo mismo»): la caminata sí se horneaba con Mixamo, pero `CityCivilianWalk` le enderezaba el torso y rehacía el balanceo de brazos y los pasos; ahora una captura completa (`"capture": true` en `LocomocionHumanoid.json`, lo escribe `bake_renderpeople_locomotion.py`) solo se apoya en el suelo y se ve tal cual. Golpes: el combo se reiniciaba al jab si pasaban 0,7 s desde el clic, y como el jab dura 0,6 s casi siempre volvía al jab; la ventana (0,6 s) cuenta ahora desde que termina el golpe, así salen cross (derecha) y gancho. `sinfoco:on` del puente mantiene el juego corriendo con Unity en segundo plano.
    - NPC de frente al golpear (Alain, captura): los clips de boxeo de Mixamo ponen los hombros de perfil (jab 76°, guardia 48°, cross 30°) con el puño hacia adelante, y el civil quedaba de lado aunque su raíz mira al jugador. `UalFightClips.Square` gira la columna hasta dejar el torso a 25° de perfil como mucho; los brazos conservan su dirección (el puño sigue yendo al rival) y las piernas la postura.
    - Armas y policía (Alain, captura): la pistola lista era «Ready Alert Two Hand Pistol Grip» (brazos estirados al frente sin la mano izquierda en el arma); ahora es la pose baja con una mano de «Pistol Aim To Holster Idle». La capa «Armas» va a peso 1 (con 0,85 el balanceo de la marcha movía los brazos de lado a lado). Clips nuevos de Mixamo: sacar pistola y rifle, recargar pistola y rifle (posturas 5–8, avanzan con «ArmaTiempo» según el progreso real; las manos siguen por IK sobre el arma). Policía: las de ronda que ven al sospechoso salen siempre tras él (antes no si la central ya tenía su cupo de autos) y, si no hay ruta desde su carril, frenan al final de la cuadra y bajan; cada 3 s una de ronda cercana por estrella sale a buscarlo al último lugar conocido; ven a 40 m y 140° (antes 30 m y 120°) y lo notan a 14 m alrededor. A pie: ven a 45 m y 150°, persiguen 10 s sin verlo y buscan 40 s en 18 m; la central responde en 7 s y la patrulla sale a 55 m; más agentes por estrella (2, 4, 6, 8, 10).
    - Parpadeo de la pistola y disparos en la guarida (Alain): la pistola lista era un bucle de 3 cuadros que temblaba; ahora es una pose fija (`retarget_ual_clips.py` guarda dos veces el mismo cuadro). El gesto de sacar el arma ya no se repite cuando la mano se ocupa un momento. Guarida insonorizada: `ISoundproofArea` (Core) y `HideoutSoundproof` (Economy, en la caja de la zona de guardado); `NoiseChannel` anota en cada ruido el lugar insonorizado donde se hizo y civiles, guardias, tráfico, testigos de la policía y estrellas lo ignoran desde afuera. El sonido del disparo se sigue oyendo.
    - Guardia al caminar, golpes letales y refuerzos (Alain, captura): caminando en guardia la columna sigue la marcha y cuello, cabeza y brazos conservan la guardia respecto del pecho (antes la columna de boxeo, inclinada sobre su propia cadera, deformaba la cintura). `BeatingTally` (Core): los puñetazos acumulan daño que no se recupera y matan (civil 6, guardia 8, policía 9 de fuerza; tirado cada golpe vale el doble); el policía muerto así cuenta como caído (sube una estrella y llegan más). La central repone cada 4 s los agentes que faltan mientras alguno vea al sospechoso; si nadie lo ve, no repone y se puede escapar.
    - Policía medida, entrada rápida al auto, puntería con fallos y autos que se dañan (Alain): tope de patrullas en servicio = estrellas + 1 (1★ → 2), contando las de ronda; con el tope cubierto la central cancela el pedido sobrante en vez de mandar agentes a pie. «E» del auto solo a menos de 1,7 m de la puerta del conductor; la entrada dura ~1,4 s. Disparo policial: acierta 55 % a 5 m y 15 % al límite, ×0,45 si el blanco corre o maneja; al fallar la bala pasa a 0,5–1,4 m. `CarDamage` (Vehicles) + `IShotSurface` (Core): vidrios se rajan y estallan a balazos o en choques fuertes; la carrocería pierde vida (humo, motor muerto); a quien va dentro le llega el daño según entró por vidrio o chapa.
    - Autos v4 (Alain: más detalle, interior, vidrios y rayones): `build_vehicles.py` agrega `details` (biseles y proyectores, parrilla, antiniebla, limpiaparabrisas, juntas, reversa, difusor, frenos, antena, patentes con letras) e `interior` (asientos en dos tonos con laterales, cinturones, pedales, mampara, tablero con salidas de aire, guantera, radio y agujas, consola con portavasos y freno de mano, techo tapizado, volante con radios, apoyacabezas traseros, reja y computadora en la patrulla, taxímetro). Vidrios con banda negra y burlete; polarizado atrás en SUV, furgoneta y patrulla. Unity: `CarSurface` corta la malla del auto (FBX de autos legibles) para que `CarDamage` ponga telaraña en el vidrio, agujeros con borde pelado en la chapa y rayones en choques, permanentes hasta volver a la reserva. Exportación pendiente de la aprobación visual.
    - Daño de autos y cámara al manejar (Alain): vida 1200 (48 balas de pistola, 100 de policía; choques suman desde 4 m/s). `CarSmoke`: bocanadas redondas suaves (mancha generada en código) que empiezan al 70 % de vida, gris claro → plomo → negro con el motor muerto. Vidrios: cada balazo suma rajaduras quebradas desde el impacto, comprobadas contra la malla; al 4.º estalla. Chapa: agujero con rajaduras finas; choques con rayones, rajaduras oscuras y abolladura (vértices hundidos en una copia de la malla). Las marcas cuelgan del auto sin escala (antes se torcían con la escala del FBX) y las de puertas siguen a la puerta. Cámara: centrada en el auto (no en el asiento), 7,2 m detrás, se acomoda sola a los 0,5 s y abre el ángulo con la velocidad.
    - Búsqueda policial (Alain): `WantedTracker` sube por «violencia» reciente (`Casualties`: muerte 1, policía 2, disparo con búsqueda 0,3; se olvida 1 cada 25 s): 2★ con 4 y 3★ con 8; tope 3★ en la calle, solo el atraco (`RaiseHeist`) abre hasta 5★. Muchos testigos ya no suben estrellas; matar policías ya no suma una estrella fija. Patrullas: el cupo cuenta solo las que todavía traen agentes (las estacionadas vacías bloqueaban a las nuevas) y si no queda nadie en pie la central vuelve a mandar. Arresto: `CloseCase` con 25 s de perdón (llamadas tardías y el arma en la mano no reabren el caso) y los agentes que se retiran salen del mapa.
    - Policía intensa y mapa (Alain): una patrulla de ronda que ve al sospechoso siempre responde; con el cupo lleno, la patrulla en camino más lejana le cede el lugar y el encargo de la central (`Respond`), y si lo ve a menos de 35 m frena ahí. El mapa grande (M) muestra el círculo de búsqueda (`MapUi.SearchRing` compartido con el minimapa; mínimo 40 px).
    - Persecución en auto y escalada gradual (Alain): tope de policías por estrella (`OfficersOnMapPerStar` 0/4/4/8/10/12, a pie más los que vienen) y 2 patrullas con 1 o 2★; 4 patrullas de ronda. Con cualquier estrella embisten al auto (30 m; 40 y 60 con 3 y 4★) y le cortan el paso; los agentes a pie le disparan al auto sin voz de alto (`SuspectDriving`). Estrellas de a una, con 30 s mínimo entre subidas (StepHeat 5, policía 2,5); en la calle la 3.ª solo si mató policías; atraco: local +1 como mucho, y la notoriedad suma 1 como mucho (minimarket, ropa, gasolinera: 1–2★).
    - Pistola recta y mira (Alain): la pose lista ya no copia el brazo del clip (era el tramo de enfundar: codo atrás, muñeca torcida, cabeza atrás); `PistolaLista` toma el 36 % de «Pistol Aim To Holster Idle» (torso y cabeza derechos) y las dos manos van con IK a la guardia baja de `HoldPoses` (frente al cuerpo, cañón 40° abajo). La mira aparece con el arma en la mano y su abertura es la dispersión real (`ItemAction.Spread`: cadera 4°, apuntando 0,6°, moverse abre hasta +80 % a la cadera y +40 % apuntando). Capturas en Play verificadas.

## Mapa sin caminos rotos — revisión 1 (2026-12-09, pendiente de prueba)
- Causa de las caídas (Alain: «caminos rotos, el personaje se cae con auto y no puede salir»): en la ciudad de 1 km el margen del río de `city_plan.py` se medía en coordenadas de diseño (×0,4) y cuatro calles entraban ~8 m en el cauce sin puente. Ahora el margen va en metros reales. `Calle -230` y `Calle +230` cruzan el río con puente propio (`BRIDGED_STREETS`). `Calle -720` y `Calle +730` terminan antes de la ribera.
- Vías cortadas: `snap_ends` prolonga los extremos sueltos hasta el eje de la vía que tienen delante: bulevar diagonal → circunvalación (8,6 m de césped, ahora cruce con semáforo) y Las Lomas → Av. del Puerto. También recorta los que asomaban del otro lado de la avenida (`Calle +600N` en Av. del Puerto, `Calle +730` en Av. Cumbre).
- Suelo (`build_ground.py`): pretil macizo de 0,85 m con baranda en todo el río y en los puentes (antes postes cada 3 m y un caño fino que el auto atravesaba). El paseo de ribera ya no tapa la calzada al cruzar un puente y desaparece el borde de 10 cm del muro del cauce. Las calles sin salida terminan en vereda con bordillo y barrera rayada (`end_caps`). Muro de 2,4 m en el borde del mapa (`edge_wall`): antes se podía caer al vacío fuera de la ciudad.
- `CarRecovery` (Vehicles, nuevo) en todos los autos que se pueden manejar: si el auto queda volcado o por debajo de −0,3 m durante 3 s, vuelve al lugar seguro guardado unos segundos antes.
- Plano regenerado: los edificios se reordenan y los 14 lugares quedan en sus mismas cuadras, algunos en otro edificio. Verificado en Unity (puente `ray:`): barrera, pretiles del río y del puente, y muro de borde con colisión. Capturas `docs/Capturas/mapa_r1_*.png`. Constructor `ciudad25-249`.

## Gráficos, negocios e interfaz — revisión 2 (2026-12-09, pendiente de prueba)
- [ ] Error corregido: `CarDamage` usaba DestroyImmediate en un choque (ahora usa las mallas internas de Unity).
- [ ] Aspecto: posproceso (Neutral, bloom suave, contraste, viñeta), SMAA, cielo procedural con niebla del mismo tono (`City25Look`, `Data/Graphics/AspectoCiudad.asset`).
- [ ] Fluidez: los detalles pequeños se ocultan de lejos (LODGroup) y los menores de 1,3 m no proyectan sombra.
- [ ] Negocios: muros con color por rubro, oro y cromo metálicos, mármol pulido, luces de vitrina más intensas (`Data/Graphics/acabados.json`, pisa a los manifiestos de Blender).
- [ ] Dinero: fajo nuevo con cara de billete, cantos de papel y faja (`build_cash_stack.py`).
- [ ] Interfaz: fuente Inter (OFL), paneles con esquinas redondeadas, fondo para «Notoriedad / Banda».
- [ ] Pendiente: medir con F9 (antes 49 fps en el editor) y ropa del elenco.
- [ ] Parpadeo de muros (z-fighting) corregido al generar la ciudad: `City25DepthFix` adelanta 1 cm la cara menor de cada par coplanar superpuesto (losa, fachada, muros de dos plantas), en varias pasadas. 44 829 vértices corregidos.
- [ ] Ropa: 14 aspectos nuevos de civiles (29 en total) con la prenda principal teñida (`build_outfit_dyes.py`, campo `dye` de `wardrobe.json`, texturas en `Rocketbox/Tintes`). Piel y demás prendas intactas.

## Joyería: asalto a mano armada (2026-12-10, pendiente de prueba)
- [ ] Las vitrinas no se abren ni se vacían mientras alguien del personal esté tranquilo y mirando («El personal te ve: amenázalo…»). `HeistPlace.StaffWatching` revisa la planta del local.
- [ ] Encañonar a un empleado agacha a todo el personal de la joyería (`HeistPlace.UseHoldUp`, canal de intimidaciones): ahí se puede robar.
- [ ] Joyería a 4 estrellas cuando avisan a la policía y hay botín (antes 3). A 4 estrellas vienen 12 agentes con tope de 16 en el mapa (antes 8 y 10); `PoliceSettings`.
- [ ] Verificado en Play (puente): con el vendedor tranquilo las 9 vitrinas quedan bloqueadas; al encañonarlo, todo el personal deja de vigilar y se desbloquean. Falta probar el robo completo y la llegada de la policía a mano.

## Mapa: ficha de misión y guía GPS (2026-12-10, pendiente de prueba)
- [ ] Clic en un lugar del mapa (M) ya no teletransporta: fija la ficha. En los locales que se roban muestra «Misión · Robo», riesgo (bajo, medio, alto, muy alto), estrellas con alarma, botín y lo que hace falta (`MapHeist` en `CityMapDefinition`, datos en `City25Map.Heist`).
- [ ] Doble clic en un lugar o en cualquier punto marca el destino; doble clic en el mismo destino o clic derecho lo quita. `RoadRoutePlanner` (A* sobre los carriles del tráfico, respeta el sentido) y `RouteGuide` recalculan cada 0,75 s desde donde estás y borran la ruta al llegar (18 m). Línea violeta en el minimapa y el mapa; rombo pegado al borde si el destino queda lejos (`RouteLine`, `RouteChannel`).
- [ ] Verificado en Play (puente): ficha del banco, doble clic marca y quita, recálculo tras moverse y borrado al llegar. Capturas `docs/Capturas/Mapa_ficha_y_ruta.png` y `Mapa_ruta_minimapa.png`. El puente no simula clics reales del ratón: se probó llamando al clic con coordenadas.

## Máscaras para atracos (2026-12-09, pendiente de prueba)
- [ ] Modelos propios en Blender (`Art/BlenderScripts/build_masks.py` → `Art/Masks/Mask_*.fbx`): bandana, hockey, calavera y payaso; colores planos, 2.700–3.400 triángulos. Capturas `docs/Capturas/Mascaras_*.png` y `Mascara_*_juego.png`, diseño aprobado por Alain el 2026-12-09.
- [ ] Tienda de la guarida: sección «Máscaras» (60/150/220/280 $), se compran una vez y se elige cuál usar (`MaskCatalog`, `MaskWardrobe`, `MaskPurchase`); se guardan con la banda (`BandSave`).
- [ ] Q pone o quita la máscara (`MaskWearer`): se coloca entre los ojos y se orienta con los huesos de la cabeza (sin ojos en el esqueleto Mixamo: `eyesFromHead`). Aviso en pantalla (`MaskNoticeView`).
- [ ] Policía: con la máscara puesta en la calle, una patrulla lo ve sospechoso (`IConspicuous`); si la policía solo lo vio con máscara y se la quita fuera de su vista, la huida avanza ×2,5 (`IMasked`, `WantedSearch`, `PoliceSettings.UnmaskedEvadeRate`).
- [ ] Inventario (Tab), fila «Accesorios» (Alain): vacía con aviso hasta comprar la primera máscara; luego una sola casilla con la elegida, flechas ‹ › (o ← →) para pasar por las compradas de la más barata a la más cara, y clic o Q para ponérsela o quitársela. Catálogo y tienda ordenados por precio. Íconos con `build_masks.py --icons` → `Art/UI/Items/Icon_Mask_*.png`. Verificado en Play: `docs/Capturas/Mascaras_inventario.png` y `Mascaras_inventario_vacio.png`; guardado de prueba sin máscaras.
- [ ] Verificado en Play (puente): compra, máscara en la cara de las cuatro, aviso y `Conspicuous`. La tecla Q no se pudo simular con el puente (tampoco M); falta probarla a mano.
- [ ] Mira solo al apuntar con clic derecho (`CrosshairView` sigue `AimWeight`).

### Lógica de robos — banco con equipo (revisión 1)
- [ ] Bóveda del banco (`build_bank_vault.py` → `CompactDetails/Boveda_Banco.fbx`) detrás de las ventanillas: reja con lector, puerta blindada, tres estantes de botín (fajos y lingotes).
- [ ] Reja: tarjeta del gerente (escritorio de la gerencia, `AccessCard` + `AccessKeyring`) o dispositivo de hackeo (`KeycardGate`).
- [ ] Puerta blindada: solo termita (`VaultDoor`); ruido de explosión.
- [ ] Estantes: 6000–9000 cada uno con la bolsa en la mano (`VaultLoot`, `LootSettings`).
- [ ] Puertas «Solo personal» abatibles para llegar detrás del mostrador.
- [ ] Cajas fuertes ocultas ya no se roban; misión «Roba el banco» con lista de equipo; guía del cuaderno actualizada.
- [ ] Botón de pánico bajo el mostrador (`PanicButton`, canal `Intimidaciones`): al encañonar a un cajero lo aprieta en 2,5 s; luces rojas, alarma y 4 estrellas. Se evita atándolo, aturdiéndolo o matándolo.
- [ ] Tres cámaras más en el banco: zona del personal (2) y dentro de la bóveda.
- [ ] Bóveda: cada estante 18 000–26 000 (unos $66 000 en total), 10 s con el gesto de meter cada fajo en la bolsa.

