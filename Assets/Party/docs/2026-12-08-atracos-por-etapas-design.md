# Atracos por etapas y progresión — diseño

Fecha: 2026-12-08. Acordado con Alain en conversación. Amplía Tasks 17, 29, 30 y 31 del `TASKS.md` y las secciones 3, 4 y 7 del GDD.

## Intención

Que robar sea el centro del juego y que sea divertido seguir jugando. Dos ideas juntas, elegidas por Alain:

1. **Camino de golpes:** cada atraco da dinero; el dinero desbloquea en la guarida armas, herramientas y equipo, y ese equipo abre golpes más difíciles.
2. **Atraco por pisos:** supermercado, joyería y banco tienen varios pisos y se roban por etapas, piso por piso, **en una sola visita** (entrar, subir, escapar con lo logrado).

## Objetivos

- Cerrar el ciclo del GDD: robar → huir → vender → comprar → robar algo más difícil.
- Cada local grande se siente distinto por sus etapas, no solo por tener más dinero.
- Cada entrega se puede jugar y probar sola.

## No objetivos (por ahora)

- Atracos repartidos en varias visitas (descartado por Alain).
- Red y equipo de 4: todo corre local; las decisiones viven en componentes que serán del host cuando llegue Task 02.
- Roles con habilidades, día y noche, compra de información, ciudad que aprende, camión blindado. Siguen en el GDD para después.

## Antiobjetivos (fracaso aunque funcione)

- Un local que queda imposible y sin explicación: siempre debe decir qué falta («Necesitas termita»).
- Perder todo por salir a mitad: lo ya robado en la bolsa se conserva si escapas.
- Etapas que son solo «otra caja fuerte más arriba»: cada piso pide una acción distinta.
- Romper lo que ya funciona (cajas, vitrinas, caja fuerte, policía, autos).

## Restricciones

- Reglas de `CLAUDE.md`: SOLID, eventos, datos en ScriptableObjects, todo en `Assets/Party`, una entrega a la vez con prueba de Alain.
- Reutilizar lo existente: `IInteractable`, `ReviewInteraction`, `LootBag`, `CashRegister`, `DisplayCase`, `Safe`, `SafeCodeNote`, `ShopRestock`, `SecurityCamera`, `ShopAlert`, estrellas de búsqueda, cárcel, inventario e `ItemAssets`.
- Los pisos superiores ya existen en `Art/BlenderScripts/build_upper_shops.py` (supermercado, joyería, banco; 4,40 m por piso). El contenido nuevo de cada piso se modela en Blender (sin descargas).
- Botín y dinero son cosas distintas (GDD): la bolsa lleva botín; el dinero aparece al vender.

## Enfoques considerados

| Enfoque | A favor | En contra |
| --- | --- | --- |
| **A. Economía primero, luego piezas de etapa, luego un local grande por entrega** (elegido) | El ciclo se siente desde la primera entrega con los robos que ya existen; cada local reutiliza las piezas | El primer atraco por pisos llega en la tercera entrega |
| B. Supermercado completo primero con economía mínima | Se ve pronto un atraco por pisos | El dinero no sirve hasta la tienda; piezas hechas para un solo local |
| C. Sistema de etapas genérico sin contenido | Arquitectura limpia | Varias entregas sin nada jugable |

Alain eligió **A**.

## Diseño

### Entrega 1 — Vender, dinero de la banda y tienda de la guarida

- **Reducidor:** un NPC en la ciudad (zona residencial, cerca de la guarida). E con la bolsa: vende todo el botín. Paga el valor del botín más el **bono por golpe limpio** si el golpe no activó la alarma (minimarket y tiendas chicas +25 %, supermercado +30 %, joyería +40 %, banco +60 %; el supermercado no está en la tabla del GDD: valor provisional mío). El botín recuerda de qué local salió y si hubo alarma.
- **Dinero de la banda:** cuenta única (en el futuro, del host). Se muestra en el HUD separado del botín de la bolsa. Lo descuentan la fianza al salir de la cárcel (ya existe `bail` en `Botin.asset`) y las compras.
- **Tienda en la guarida:** un mueble o pizarra con E abre un catálogo (pantalla de UI) por niveles, datos en ScriptableObjects (ítem, precio, nivel):
  - Inicial: palanca, ganzúa, bridas, munición de pistola.
  - Medio (al robar cualquier local chico): escopeta, táser, taladro, cortavidrios, hackeo, humo.
  - Avanzado (al robar la joyería): rifle, termita, gancho, aturdidora, EMP.
  - Precios de partida en el asset; se ajustan jugando.
- **Desbloqueos:** se registran por evento «local robado» (al vender botín de ese local). Comprar agrega el ítem al inventario (o a un depósito de la guarida si no cabe, GDD sección 10).
- **Guardado local:** dinero, desbloqueos y equipo comprado se guardan al volver a la guarida, detrás de una interfaz de guardado (Cloud Save llega con Task 31; ahora archivo local).
- Inventario inicial sigue siendo pistola + bolsa.

### Entrega 2 — Piezas de etapa reutilizables

Componentes que cualquier local usa; cada uno con su ScriptableObject de ajustes:

- **Tarjeta / llave:** objeto de inventario de una sola partida (tarjeta del gerente, llave de oficina). Se obtiene de un NPC rendido (E sobre él) o de un cajón.
- **Puerta asegurada:** puerta que no abre sin la tarjeta o llave correcta; alternativas con ruido: palanca (puertas comunes) o taladro (reforzadas). Mensaje claro de qué falta.
- **Sala de seguridad:** consola que con el dispositivo de hackeo (o a golpes, con ruido) apaga las cámaras del local por un tiempo y abre las puertas internas.
- **Bóveda:** puerta grande que se abre con termita (quema con cuenta regresiva y ruido fuerte) o, en el futuro, con dos llaves a la vez en equipo.
- **Etapas del local:** un componente por local grande que conoce sus etapas en orden, publica eventos (etapa abierta, etapa terminada) y avisa en pantalla el objetivo actual («Consigue la tarjeta del gerente»). Cada etapa termina por una condición (puerta abierta, consola usada, bóveda abierta).
- Las herramientas usadas (hackeo, termita) se consumen; ya existen como ítems (`Data/Items`), falta su acción en el mundo.

### Entregas 3, 4 y 5 — Locales grandes, uno por entrega

Propuesta aceptada por Alain en la conversación (los detalles de cada piso se revisan con capturas al empezar cada entrega):

| Local | Piso 1 | Piso 2 | Piso 3 |
| --- | --- | --- | --- |
| Supermercado (entrega 3) | Cajas registradoras (existe) | Oficina del gerente: llave o código | Caja fuerte de la recaudación (botín alto) |
| Joyería (entrega 4) | Vitrinas con cortavidrios (existe) | Sala de seguridad: apagar cámaras con hackeo | Taller y caja fuerte de piezas finas |
| Banco (entrega 5) | Hall: intimidar, rehenes, tarjeta del gerente | Oficinas y sala de seguridad | Bóveda con termita (exige nivel avanzado) |

Reglas comunes:
- Más arriba, más seguridad: más guardias y cámaras, puertas reforzadas.
- Con alarma, la policía llega antes en los locales grandes y sube más estrellas (joyería 3, banco 4, como el diseño de escape).
- Salir a mitad: te llevas lo que tienes en la bolsa; las etapas abiertas no se guardan (una sola visita).
- `ShopRestock` repone también las etapas (puertas cerradas otra vez, tarjetas devueltas).
- Un local grande se puede intentar antes de tiempo; su última etapa pide la herramienta del nivel correspondiente.

## Lo decidido por Alain

- Las dos ideas juntas (camino de golpes + atraco por pisos).
- Atraco grande en una sola visita.
- Enfoque A: economía primero, después piezas de etapa, después supermercado, joyería y banco.
- Etapas por piso propuestas en la tabla (aceptadas como dirección).

## Decisiones mías (Alain puede corregirlas)

- Bono del supermercado +30 % (no está en el GDD).
- El nivel medio se desbloquea con cualquier local chico robado y vendido; el avanzado con la joyería (GDD).
- Desbloqueo cuenta al **vender**, no al robar (si te arrestan, no aprendiste nada).
- La tienda es una pantalla de catálogo dentro de la guarida, abierta con E.
- Guardado en archivo local hasta Task 31.
- Reducidor como NPC fijo cerca de la guarida.
- Si el dinero no alcanza para la fianza, se paga lo que haya (sin deuda).
- Al ser arrestado se pierde el botín (ya pasa) pero se conserva el equipo comprado (GDD, golpe fallido).
- Un solo guardado; el menú de pausa tendrá «Nueva partida» para empezar de cero.

## Lo que queda a quien construye

- Precios exactos, posición del reducidor y del mueble de la tienda.
- Modelos nuevos de cada piso (oficina, sala de seguridad, bóveda, consola, tarjeta) en Blender, con captura para aprobación.
- Cómo se ve cada acción (animaciones con clips existentes cuando sirvan).
- Partir cada entrega en rondas más chicas si conviene para probar.
